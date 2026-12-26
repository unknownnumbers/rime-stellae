-- Export query information independently from the shortened UI comment.
-- Both schemas observe their query menus here, before the native selector.
local M = {}
local stock_preedit = false
-- Engine sessions in the same process share the immutable deployed tables.
-- Like u_translator's readings, a service restart refreshes deployed data.
local stroke_cache, reading_cache = {}, {}

local function exact_ctrl_return(key)
  return (key.keycode == 0xff0d or key.keycode == 0xff8d)
      and key:ctrl() and not key:shift() and not key:alt()
      and not key:super() and not key:release()
end

local function exact_shift_return(key)
  return (key.keycode == 0xff0d or key.keycode == 0xff8d)
      and key:shift() and not key:ctrl() and not key:alt()
      and not key:super() and not key:release()
end

local function exact_comment_return(key)
  return (key.keycode == 0xff0d or key.keycode == 0xff8d)
      and key:ctrl() and key:shift() and not key:alt()
      and not key:super() and not key:release()
end

local function readable_japanese_comment(comment)
  return ((comment or ''):gsub('^%[jp:[^%]]*%]', '')
    :gsub(' | _訓 ', ' | 訓 '):gsub(' | _音 ', ' | 音 '):gsub(' | _中 ', ' | 中 '))
end

local function load_tsv(path)
  local result = {}
  local file = io.open(path, 'r')
  if not file then return result end
  for line in file:lines() do
    local text, information = line:match('^([^\t]+)\t([^\t\r]+)')
    if text then result[text] = information end
  end
  file:close()
  return result
end

-- A trailing reading marker changes annotations, not the lookup key.
local function lookup(raw, japanese)
  if not japanese then return raw:match("^uU([a-z]+)U?'?$") end
  local prefix = raw:sub(1, 2)
  if prefix == 'vV' then return (raw:gsub('^(vV.+)[vV]$', '%1')) end
  if prefix == 'qQ' or prefix == 'xX' or raw:match("^q[a-z' ]+$")
      or (prefix ~= 'vu' and raw:match("^v[a-z' ]+$")) then return raw end
end

-- Stock librime puts the caret at the end of a whole-segment preedit.
-- Show the right-hand spelling as a prompt without changing commit spans.
local function stock_caret(ctx, seg, candidate, env)
  local raw, caret, last = ctx.input, ctx.caret_pos, candidate._end
  if seg.prompt ~= '' and raw:sub(-#seg.prompt) ~= seg.prompt then return end
  local split = caret > seg.start and math.min(caret, last) or last
  candidate:get_genuine().preedit = raw:sub(seg.start + 1, split)
  seg.prompt = raw:sub(split + 1, last)
  -- A partial Japanese match leaves a literal tail. Let Rime append it
  -- after the caret, then restore the full spelling before commit or edit.
  local active = math.max(caret, last)
  if active < #raw and env.query_info_jp then
    env.whole_query = raw
    seg._end = active
    ctx.composition:toSegmentation().input = raw:sub(1, active)
  end
end

local function restore_query(ctx, env)
  local raw = env.whole_query
  env.whole_query = nil
  if not raw or ctx.composition:empty() then return end
  ctx.composition:toSegmentation().input = raw
  local seg = ctx.composition:back()
  seg._end, seg.prompt = #raw, ''
end

-- A grouped slot runs before Rime recomposes. At this point the menu
-- already has the newly highlighted row, even for a mouse/page action.
local function before_lookup(ctx, env)
  env.row = nil
  if env.whole_query then restore_query(ctx, env) end
  if ctx.composition:empty() then return end
  local seg = ctx.composition:back()
  if seg.selected_index == 0 or seg:has_tag('stellae_bracket') then return end
  local query = lookup(ctx.input, env.query_info_jp)
  if query and query == lookup(ctx.composition:toSegmentation().input, env.query_info_jp) then
    env.row = {start=seg.start, index=seg.selected_index, text=seg:get_selected_candidate().text}
  end
end

local function after_lookup(ctx, env)
  local row = env.row
  env.row = nil
  if not row and not (stock_preedit and lookup(ctx.input, env.query_info_jp)) then return end
  if ctx:get_option('ascii_mode') or ctx:get_option('research_english') or not ctx:has_menu() then return end
  local seg = ctx.composition:back()
  if row and row.start == seg.start then
    local candidate = seg.menu:get_candidate_at(row.index)
    if candidate and candidate.text == row.text then seg.selected_index = row.index end
  end
  if stock_preedit then stock_caret(ctx, seg, seg:get_selected_candidate(), env) end
end

function M.init(env)
  env.query_info_dir = rime_api.get_user_data_dir()
  -- The ordinary Chinese scheme need not load the Japanese dictionaries.
  local schema = env.engine.schema
  if schema.schema_id == 'jp_stellae' or schema.config:get_bool('query_info/japanese_v') then
    env.query_info_jp = require('jp.jp_v')
  end
  if stock_preedit and env.query_info_jp then
    local function restore(ctx) restore_query(ctx, env) end
    env.before_select = env.engine.context.select_notifier:connect(restore, 0)
    env.before_commit = env.engine.context.commit_notifier:connect(restore, 0)
  end
  local updates = env.engine.context.update_notifier
  env.before_lookup = updates:connect(function(ctx) before_lookup(ctx, env) end, 0)
  env.after_lookup = updates:connect(function(ctx) after_lookup(ctx, env) end)
end

function M.fini(env)
  env.before_lookup:disconnect()
  env.after_lookup:disconnect()
  if env.before_select then env.before_select:disconnect() end
  if env.before_commit then env.before_commit:disconnect() end
  env.query_info_jp = nil
end

function M.information(text, kind, env)
  if kind == 'unicode' then
    local values = {}
    for _, cp in utf8.codes(text) do values[#values + 1] = string.format('U+%04X', cp) end
    return table.concat(values, ' ')
  elseif kind == 'reading' then
    local readings = reading_cache[env.query_info_dir]
    if not readings then
      readings = load_tsv(require('shared.scheme_data').path('u_readings.tsv', true))
      reading_cache[env.query_info_dir] = readings
    end
    return readings[text] or '*讀音未收錄'
  end
  local strokes = stroke_cache[env.query_info_dir]
  if not strokes then
    strokes = load_tsv(require('shared.scheme_data').path('query_strokes.tsv', true))
    stroke_cache[env.query_info_dir] = strokes
  end
  return strokes[text] or '筆畫未收錄'
end

-- Snapshot every byte range and the already selected prefix before clearing.
-- Offsets are librime's zero-based byte offsets, not UTF-8 character counts.
function M.snapshot(ctx, candidate)
  local parts = {}
  for _, seg in ipairs(ctx.composition:toSegmentation():get_segments()) do
    if seg._end > candidate.start then break end
    local prior = seg:get_selected_candidate()
    parts[#parts + 1] = prior and prior.text or ctx.input:sub(seg.start + 1, seg._end)
  end
  return {prefix = table.concat(parts), text = candidate.text,
          start = candidate.start, finish = candidate._end,
          tail = ctx.input:sub(candidate._end + 1)}
end

function M.submit(ctx, candidate, kind, env)
  local state = M.snapshot(ctx, candidate)
  local information = M.information(state.text, kind, env)
  env.engine:commit_text(state.prefix .. state.text .. ' (' .. information .. ')')
  -- Deliberately do not confirm a synthetic annotated candidate: parentheses
  -- and exported metadata must never become a learned dictionary phrase.
  require('shared.privacy').replace(ctx, state.tail)
end

function M.func(key, env)
  local ctrl, shift = exact_ctrl_return(key), exact_shift_return(key)
  local comment_return = exact_comment_return(key)
  if not ctrl and not shift and not comment_return then return 2 end
  local ctx = env.engine.context
  if ctx:get_option('ascii_mode') or ctx:get_option('research_english') then return 2 end

  local jp = env.query_info_jp
  local state = jp and jp.parse(ctx)
  if state and state.active then
    if comment_return then
      local candidate = ctx:get_selected_candidate()
      if candidate then
        jp.submit(ctx, candidate, readable_japanese_comment(candidate.comment), env.engine, false)
      end
      return 1
    end
    -- Whole-word V has sourced readings without on/kun classification.
    -- Both modifiers export that same complete list.
    local candidate = ctx:get_selected_candidate()
    if candidate then
      local group = state.mode == 'char' and (shift and 'on' or 'kun') or nil
      local text, tail = jp.reading_parts(candidate)
      local description = jp.describe(text, state.mode, group)
      jp.submit(ctx, candidate, description.commit .. tail, env.engine, text)
    end
    return 1
  end

  -- Shift is a new Japanese-char query action only. All other schemes and
  -- tools keep their native Shift+Return CommitScript behavior (e.g. nv).
  if not ctrl then return 2 end

  if ctx.composition:empty() then return 2 end
  local seg = ctx.composition:back()
  local candidate = ctx:get_selected_candidate()
  local raw = ctx.input:sub(seg.start + 1, seg._end)
  local kind
  if seg:has_tag('tool_unicode') and raw:match('^U%x*$') then
    kind = 'unicode'
  elseif seg:has_tag('u_lookup') or seg:has_tag('reverse_lookup') then
    local body, marker = raw:match("^uU([a-z]*)(U?)'?$" )
    if body then kind = marker == 'U' and 'reading' or 'stroke' end
  end
  if not kind then return 2 end
  if candidate then M.submit(ctx, candidate, kind, env) end
  -- Bare prefixes / missing candidates stay as a draft instead of falling
  -- through to native CommitScript and leaking a control prefix.
  return 1
end

return M
