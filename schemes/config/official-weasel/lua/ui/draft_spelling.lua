-- SPDX-License-Identifier: GPL-3.0-only
-- Raw key order is for editing. Each letter boundary owns its spelling
-- constraints and its ordered bracket strokes, independently of each other.
local M = {}
local signs = "['/;%[%]]"

function M.mixed(raw)
  return raw:match("^v[a-z]") and raw:sub(1,2) ~= 'vu'
      and raw:find("'", 1, true) ~= nil
end

function M.duplicate(raw, caret, confirmed, key)
  local before = raw:sub(confirmed+1, caret):match(signs .. '*$')
  local after = raw:sub(caret+1):match('^' .. signs .. '*')
  return (before .. after):find(key, 1, true) ~= nil
end

local function prefix_of(raw)
  return raw:match('^qQ') or raw:match('^vV') or raw:match('^xX')
      or raw:match('^q') or (raw:sub(1,2) ~= 'vu' and raw:match('^v')) or ''
end
M.mode_prefix = prefix_of

-- offsets maps every byte of a native lookup back to the end of its raw
-- boundary. In particular, Tab never lands between the signs of one group.
function M.parts(raw, japanese, mixed)
  local parts, part, inherited = {}, nil, ''
  for first, letters, group, after in raw:gmatch("()([A-Za-z]+)([' /;%[%]]*)()") do
    if not part then
      part = {start=first-1, spelling=inherited, offsets={}, moves=''}
      parts[#parts+1] = part
    end
    for i=1,#letters do part.offsets[#part.spelling+i] = first+i-1 end
    part.spelling = part.spelling .. letters
    local split = mixed and group:find("'", 1, true)
    local moves = group:gsub('[^%[%]]','')
    local marks = group:gsub('[%[%]]','')
    if split then marks = marks:gsub("'", '') end
    local boundary = #part.spelling
    part.spelling = part.spelling .. marks
    part.last, part.moves = after-1, part.moves .. moves
    for i=boundary,#part.spelling do part.offsets[i] = part.last end
    if split or moves ~= '' then
      inherited = japanese and not split and prefix_of(part.spelling) or ''
      part = nil
    end
  end
  return parts
end

local mora_codes, max_code
local function complete_kana(raw)
  if not mora_codes then
    mora_codes, max_code = {}, 0
    for line in io.lines(require('shared.scheme_data').path('jp_romaji.dict.yaml')) do
      local text, code = line:match('^(.-)\t([a-z]+)%s*$')
      local cp = code and utf8.codepoint(text)
      if cp and (cp >= 0x3041 and cp <= 0x3096 or text == 'ー') then
        mora_codes[code] = true
        max_code = math.max(max_code, #code)
      end
    end
  end
  local good = {[0]=true}
  for i=1,#raw do
    for n=1,math.min(max_code,i) do
      if good[i-n] and mora_codes[raw:sub(i-n+1,i):lower()] then good[i]=true; break end
    end
  end
  return good[#raw] == true
end

-- Private JP readers always receive native spellings. An explicit boundary
-- after syllabic n survives conversion even when the following letter is y.
function M.prepare(part, japanese)
  local spelling = part.spelling
  part.query = spelling
  if not japanese then return true end
  part.require_full = spelling:find(';', 1, true) ~= nil
  if not spelling:find('[/;]') then
    part.query = spelling:gsub("'+$", '')
    part.offsets[#part.query] = part.last
    return true
  end
  local prefix = prefix_of(spelling)
  local body = spelling:sub(#prefix+1)
  local closing, removed = '', nil
  if prefix == 'vV' then
    local pos, key, tail = body:match("()([vV])([' /;]*)$")
    if pos then closing, removed, body = key, pos, body:sub(1,pos-1) .. tail end
  end
  local function body_offset(pos)
    return part.offsets[#prefix+pos+(removed and pos >= removed and 1 or 0)]
  end
  local pinyin = prefix == 'v' or prefix == 'vV'
  if pinyin then
    part.pinyin = body:lower()
    part.plan = require('cn.cn_exact_spelling').parse(part.pinyin)
    if part.plan and part.plan.invalid then return false end
  end
  local query, offsets = prefix, {}
  for i=1,#prefix do offsets[i]=part.offsets[i] end
  for first, letters, group, after in body:gmatch("()([A-Za-z]+)([' /;]*)()") do
    local marked = group:find('[/;]') ~= nil
    if marked and not pinyin and not complete_kana(letters) then return false end
    for i=1,#letters do offsets[#query+i]=body_offset(first+i-1) end
    query=query .. letters
    local next_letter=body:sub(after,after):lower()
    local explicit_nasal=letters:sub(-1):lower()=='n' and next_letter:match('[aeiouy]')
    if after <= #body and group ~= '' and (pinyin or explicit_nasal or not marked) then
      query=query .. "'"
    end
    offsets[#query]=body_offset(after-1)
  end
  part.query=query .. closing
  if closing ~= '' then offsets[#part.query]=part.offsets[#spelling] end
  part.offsets=offsets
  return true
end

function M.accept(part, row)
  if part.plan then
    local matches = require('jp.jp_learning_match').pinyin(row.text, part.pinyin, nil, part.plan)
    return matches[#part.pinyin] ~= nil
  end
  return true
end

return M
