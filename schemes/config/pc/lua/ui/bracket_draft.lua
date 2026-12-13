-- SPDX-License-Identifier: GPL-3.0-only
-- Brackets edit the spelling. Candidate text is always the text Rime will commit.
local M = {processor={}, segmentor={}, filter={}}
local contexts, serial = {}, 0
local owner_property = 'stellae_bracket_owner'
local reader_option = '_stellae_bracket_reader'
local lookup
local privacy = require('shared.privacy')
local spelling = require('ui.draft_spelling')

local function han(cp)
  return cp == 0x3007 or (cp >= 0x3400 and cp <= 0x9fff)
      or (cp >= 0xf900 and cp <= 0xfaff) or (cp >= 0x20000 and cp <= 0x3347f)
end

local function marked(raw, japanese)
  return (raw:find('[%[%]]') or japanese and (raw:find('[/;]') or spelling.mixed(raw)))
      and raw:match("^[A-Za-z][a-zA-Z'/; %[%]]*$")
end

local function record(candidate, start, ctx, japanese)
  local genuine = candidate:get_genuine()
  local phrase = genuine:to_phrase()
  local spans
  if japanese then
    local nav = require('jp.jp_v').navigation(ctx)
    spans = nav and nav.candidates[candidate.text .. '\t' .. candidate._end]
  end
  spans = spans or candidate:spans()
  local stops = {}
  for _, vertex in ipairs(spans.vertices) do
    if vertex > start then stops[#stops + 1] = vertex - start end
  end
  return {text=candidate.text, comment=candidate.comment, canonical=genuine.text,
          stops=stops, code=phrase and phrase.code:print() or '', finish=candidate._end - start}
end

-- Internal lookups pass ordinary canonical spellings and byte endpoints back
-- through the public C API. Only an internal read-only session sees this header.
local function unpack_source(row)
  local finish, code, boundaries, size, at = row[2]:match('^%[sbr:(%d+):([%d,]*):([%d,]*):(%d+)%]()')
  if not finish then return {text=row[1], canonical=row[1], code='', stops={}, comment=row[2]} end
  size = tonumber(size)
  local stops = {}
  for pos in boundaries:gmatch('%d+') do stops[#stops + 1] = tonumber(pos) end
  return {text=row[1], finish=tonumber(finish), code=code, stops=stops,
          canonical=row[2]:sub(at, at + size - 1), comment=row[2]:sub(at + size)}
end

local function read_rows(owner, raw, first, count)
  if not lookup then
    local file = 'lua/ui/stellae_bracket_lookup.dll'
    local loader = package.loadlib(rime_api.get_shared_data_dir() .. '/' .. file,
                                   'luaopen_stellae_bracket_lookup')
    if not loader then
      loader = assert(package.loadlib(rime_api.get_user_data_dir() .. '/' .. file,
                                      'luaopen_stellae_bracket_lookup'))
    end
    lookup = loader()
  end
  return privacy.read(owner.engine.context, lookup, owner.schema, raw, first, count, owner.simplified)
end

local function source_for(owner, raw, rows)
  local source = owner.sources[raw]
  if source then return source end
  rows = rows or {}
  source = function(index)
    if not rows[index] and not rows.done then
      -- A five-row continuation usually uses three words from a new suffix.
      -- Further pages remain available from the same dictionary cursor.
      local count = #rows == 0 and (owner.page_size // 2 + 1) or owner.page_size
      local batch = read_rows(owner, raw, #rows, count)
      for _, item in ipairs(batch) do rows[#rows + 1] = unpack_source(item) end
      rows.done = #batch < count
    end
    return rows[index]
  end
  return source
end

local function stream(next_row)
  local values, done = {}, false
  return function(index)
    while not done and #values < index do
      local value = next_row()
      if value then values[#values + 1] = value else done = true end
    end
    return values[index]
  end
end

local function remember_menu(ctx, owner, seg, preferred, moves)
  owner.forget = privacy.forget(ctx)
  local raw = ctx.input:sub(seg.start + 1, ctx.caret_pos)
  local menu, rows = seg.menu, {}
  local count = math.max(menu:candidate_count(),
      (seg.selected_index // owner.page_size + 1) * owner.page_size + 1)
  local selected = 0
  for i=0,count-1 do
    local row = menu:get_candidate_at(i)
    if not row then rows.done=true; break end
    local saved = record(row, seg.start, ctx, owner.japanese)
    rows[#rows+1] = saved
    if moves and i < seg.selected_index and saved.finish == #raw then
      for _, cp in utf8.codes(saved.text) do
        if han(cp) then selected = selected+1; break end
      end
    end
  end
  owner.sources = {}
  local source = source_for(owner, raw, rows)
  owner.sources[raw] = source
  if preferred then
    -- Moving the caret can reorder the shorter menu. Keep the word the user highlighted.
    local index = -1
    owner.sources[raw] = stream(function()
      if index < 0 then index = 0; return preferred end
      while true do
        index = index + 1
        local row = source(index)
        if not row or row.text ~= preferred.text or row.code ~= preferred.code then return row end
      end
    end)
    return 0
  end
  return selected
end

local function position(text, moves)
  local positions, ordinals = {}, {}
  local ordinal = 0
  for byte, cp in utf8.codes(text) do
    ordinal = ordinal + 1
    if han(cp) then
      positions[#positions + 1] = byte
      ordinals[#positions] = ordinal
    end
  end
  if #positions == 0 then return end
  local left = moves:sub(1,1) == '['
  local _, width = moves:gsub(left and '%[' or '%]', '')
  local steps = #moves-width
  width = math.min(width, #positions)
  steps = math.min(steps, #positions-width)
  local index = left and steps+1 or #positions-width-steps+1
  local last = index+width-1
  return positions[index], (utf8.offset(text, 2, positions[last]) or #text+1), ordinals[index], ordinals[last]
end

local function option(row, moves)
  local result = {text=row.text, canonical=row.canonical, code=row.code, comment=row.comment}
  if moves == '' then return result end
  local first, after, ordinal, last = position(row.text, moves)
  if not first then return end
  result.display, result.start, result.finish = row.text, first - 1, after - 1
  result.text = row.text:sub(first, after - 1)
  result.canonical, result.code = result.text, ''
  if utf8.len(row.canonical) == utf8.len(row.text) then
    local canonical = utf8.offset(row.canonical, ordinal)
    result.canonical = row.canonical:sub(canonical, (utf8.offset(row.canonical, last+1) or #row.canonical+1)-1)
    local codes = {}
    for id in row.code:gmatch('%d+') do codes[#codes + 1] = id end
    if #codes == utf8.len(row.canonical) then result.code = table.concat(codes, ',', ordinal, last) end
  end
  return result
end

local function choices(source, part, continuing, nav)
  local seen, index = {}, 0
  return stream(function()
    while true do
      index = index + 1
      local row = source(index)
      if not row then return end
      local item = option(row, part.moves)
      if item and (not row.finish or row.finish == #part.query)
          and spelling.accept(part, row) then
        local key = item.text .. '\t' .. item.code
        if not continuing or not seen[key] then
          seen[key] = true
          if nav then
            item.stops = {}
            for _, vertex in ipairs(row.stops) do
              local stop = part.offsets[vertex]
              if stop and stop < part.last then
                item.stops[#item.stops+1] = nav + stop
              end
            end
            item.stops[#item.stops+1] = nav + part.last
          end
          return item
        end
      end
    end
  end)
end

-- Diagonal traversal gives each alternative prefix and each suffix a turn.
-- Fetch more dictionary entries only when the menu asks for another result.
local function combine(left, right, preview)
  local diagonal, index, last_left, last_right = 2, 0, math.huge, math.huge
  local seen = {}
  return stream(function()
    while diagonal <= last_left + last_right do
      index = math.max(index + 1, diagonal - last_left)
      if index > math.min(diagonal - 1, last_right) then
        diagonal, index = diagonal + 1, 0
      else
        local i = diagonal - index
        local a, b = left(i), right(index)
        if not a then last_left = i - 1 end
        if not b then last_right = index - 1 end
        if last_left == 0 or last_right == 0 then return end
        if a and b then
          local text = a.text .. b.text
          local display = preview and b.display and (a.text .. b.display)
          local key = (display or text) .. '\t' .. text
          if not seen[key] then
            seen[key] = true
            local stops
            if a.stops then
              stops = {table.unpack(a.stops)}
              for _, pos in ipairs(b.stops) do stops[#stops+1] = pos end
            end
            return {text=text, stops=stops, canonical=a.canonical .. b.canonical,
              code=a.code ~= '' and b.code ~= '' and (a.code .. ',' .. b.code) or '',
              comment=b.comment, display=display, prefix=#a.text,
              start=b.start and #a.text + b.start, finish=b.finish and #a.text + b.finish}
          end
        end
      end
    end
  end)
end

local function composition(raw, owner, navigation_start, start)
  local mixed = owner.japanese and spelling.mixed(owner.engine.context.input)
  local blocks, retained = spelling.parts(raw, owner.japanese, mixed), {}
  local focused = mixed and owner.focus and owner.focus == (start or 0)+#raw
  local result
  for n, part in ipairs(blocks) do
    if not spelling.prepare(part, owner.japanese) then return function() end end
    local source = source_for(owner, part.query)
    retained[part.query] = source
    local items = choices(source, part, n < #blocks, navigation_start)
    if focused and n < #blocks then
      local head = items(1)
      items = function(i) if i == 1 then return head end end
    elseif focused and n == #blocks and n > 1 then
      local prior = result and result(1)
      if not prior then return function() end end
      -- The panel shows the focused field. Native selection confirms the
      -- matching prefix through this field, just as in Chinese composition.
      local index = 0
      result = stream(function()
        index = index+1
        local item = items(index)
        if not item then return end
        local displayed = item.display or item.text
        return {text=prior.text .. item.text, canonical=prior.canonical .. item.canonical, code='',
          display=displayed, start=item.start or 0, finish=item.finish or #displayed,
          comment=item.comment, stops=item.stops}
      end)
      break
    end
    result = result and combine(result, items, n == #blocks and part.moves ~= '') or items
  end
  -- A focused field may show only a prefix of the draft. Keep the other
  -- fields' rows for the next Tab. A full query replaces the bounded cache.
  if (start or 0)+#raw == #owner.engine.context.input then owner.sources = retained end
  return result or function() end
end

local function project(item, seed, owner)
  local meta = item.comment or ''
  if item.display then
    meta = ('[stellae-pick:%d:%d:%d:%d]'):format(item.prefix or 0, item.start,
        item.finish, #item.display) .. item.display .. meta
  end
  local raw = seed.preedit
  local candidate
  if owner.japanese then
    local memory = require('jp.jp_memory')
    if not owner.jp then owner.jp = memory.acquire(owner.engine) end
    local entry = memory.entry(owner.jp, item.text)
    candidate = Phrase(owner.jp.mem, 'bracket_pick', seed.start, seed._end, entry):toCandidate()
  elseif item.code ~= '' then
    local decoder = require('cn.cn_preedit_spacing').decoder(owner.engine.context)
    if decoder then
      local entry = DictEntry()
      entry.text = item.canonical
      -- DictEntry exposes a value copy of its Code. Write that value back so
      -- the native Phrase learns the projected spelling when it is committed.
      local code = entry.code
      for value in item.code:gmatch('%d+') do code:push(tonumber(value)) end
      entry.code = code
      candidate = Phrase(decoder, 'bracket_pick', seed.start, seed._end, entry):toCandidate()
    end
  end
  if candidate then
    candidate.preedit = raw
    return ShadowCandidate(candidate, 'bracket_pick', item.text, meta)
  end
  candidate = Candidate('bracket_pick', seed.start, seed._end, item.text, meta)
  candidate.preedit = raw
  return candidate
end

function M.filter.func(input, env)
  local ctx = env.engine.context
  local internal = ctx:get_option(reader_option)
  for candidate in input:iter() do
    if candidate.type == 'bracket_seed' then
      local owner = contexts[ctx:get_property(owner_property)]
      if owner then
        local forget = privacy.forget(ctx)
        if forget ~= owner.forget then
          owner.sources, owner.navigation, owner.forget = {}, nil, forget
        end
        local get = composition(candidate.preedit, owner, nil, candidate.start)
        local i, item = 1, get(1)
        while item do
          yield(project(item, candidate, owner))
          i = i + 1
          item = get(i)
        end
      end
    elseif internal then
      local row = record(candidate, 0, ctx, env.engine.schema.schema_id == 'jp_stellae')
      local meta = ('[sbr:%d:%s:%s:%d]'):format(row.finish, row.code,
          table.concat(row.stops, ','), #row.canonical)
      yield(ShadowCandidate(candidate, candidate.type, row.text, meta .. row.canonical .. row.comment))
    else yield(candidate) end
  end
end

function M.filter.tags_match(seg, env)
  return seg:has_tag('stellae_bracket') or env.engine.context:get_option(reader_option)
end

function M.ordinary_segment(seg)
  return not seg:has_tag('stellae_bracket')
end

function M.segmentor.func(segmentation, env)
  local ctx = env.engine.context
  local japanese = env.engine.schema.schema_id == 'jp_stellae'
  if not marked(ctx.input, japanese) then return true end
  if ctx:get_option('ascii_mode') or ctx:get_option('research_english') or ctx:get_option(reader_option) then return true end
  local start = segmentation:get_current_start_position()
  local full = ctx.input:sub(start + 1)
  local jp_draft = japanese and marked(full, true)
  local mixed = japanese and spelling.mixed(ctx.input)
  -- Held qQ and v queries normally keep the entire menu while their caret
  -- moves. Leave that behavior intact for a marked query as well.
  if not mixed and jp_draft and (full:sub(1,1) == 'v' or full:sub(1,2) == 'qQ') then
    segmentation.input = ctx.input
  end
  local raw = segmentation.input:sub(start + 1)
  if not marked(raw, japanese) and not (mixed and raw:match("^[A-Za-z][A-Za-z'/;%[%] ]*$"))
      and not (jp_draft and raw:match("^q[a-z' ]+$")) then return true end
  local seg = Segment(start, #segmentation.input)
  seg.tags = Set({'stellae_bracket', 'raw_preedit'})
  segmentation:add_segment(seg)
  return false
end

-- Dispatch from a translator the schema already runs. A separate Lua
-- translation would allocate and collect a coroutine even for plain pinyin.
function M.with_translator(base)
  return {init=base.init, fini=base.fini, func=function(input, seg, env)
    if not seg:has_tag('stellae_bracket') then return base.func(input, seg, env) end
    local seed = Candidate('bracket_seed', seg.start, seg._end, input, '')
    seed.preedit = input
    yield(seed)
  end}
end

function M.processor.init(env)
  serial = serial + 1
  local ctx = env.engine.context
  local owner = {engine=env.engine, schema=env.engine.schema.schema_id,
                 page_size=env.engine.schema.page_size, sources={}}
  owner.japanese = owner.schema == 'jp_stellae'
  env.id, env.owner = tostring(serial), owner
  contexts[env.id] = owner
  ctx:set_property(owner_property, env.id)
  owner.select = ctx.select_notifier:connect(function() owner.focus=nil end)
  owner.update = ctx.update_notifier:connect(function()
    local simplified = ctx:get_option('simplification')
    if ctx.input == '' or owner.simplified ~= simplified then
      owner.sources, owner.navigation = {}, nil
    elseif owner.navigation and owner.navigation.raw ~= ctx.input then owner.navigation=nil end
    if owner.focus_raw ~= ctx.input then owner.focus, owner.focus_raw = nil, nil end
    owner.simplified = simplified
  end)
end

function M.processor.fini(env)
  local owner = env.owner
  owner.update:disconnect()
  owner.select:disconnect()
  if owner.jp then require('jp.jp_memory').release(owner.jp) end
  owner.sources = {}
  contexts[env.id] = nil
end

local shifted = {['!']=1,['@']=2,['#']=3,['$']=4,['%']=5,['^']=6,
                 ['&']=7,['*']=8,['(']=9,[')']=10}
local function slot(code, shift)
  if code >= 0x30 and code <= 0x39 then return (code - 0x31) % 10 + 1 end
  if code >= 0xffb0 and code <= 0xffb9 then return (code - 0xffb1) % 10 + 1 end
  if shift and code < 128 then return shifted[string.char(code)] end
end

local function navigate(ctx, owner, backwards)
  local raw = ctx.input
  local confirmed = ctx.composition:toSegmentation():get_confirmed_position()
  local pending = raw:sub(confirmed + 1)
  if owner.japanese and spelling.mixed(raw) then
    local parts = spelling.parts(pending, true, true)
    local spans = Spans()
    spans:add_span(confirmed, #raw)
    for _, part in ipairs(parts) do spans:add_vertex(confirmed+part.last) end
    local caret = ctx.caret_pos
    local target
    if backwards then target = caret <= confirmed and #raw or spans:previous_stop(caret)
    else target = spans:next_stop(caret == #raw and confirmed or caret) end
    owner.focus, owner.focus_raw = target, raw
    ctx:clear_non_confirmed_composition()
    ctx.caret_pos = target
    return true
  end
  if not marked(pending, owner.japanese) then return false end
  local nav = owner.navigation
  if not nav or nav.raw ~= raw or nav.confirmed ~= confirmed then
    local index = 0
    if not ctx.composition:empty() then index = ctx.composition:back().selected_index end
    local get = composition(pending, owner, confirmed, confirmed)
    local chosen = get(index + 1) or get(1)
    local spans = Spans()
    spans:add_span(confirmed, #raw)
    if chosen then
      for _, pos in ipairs(chosen.stops) do spans:add_vertex(pos) end
    end
    nav = {raw=raw, confirmed=confirmed, spans=spans}
    owner.navigation = nav
  end
  local caret, spans = ctx.caret_pos, nav.spans
  ctx:clear_non_confirmed_composition()
  if backwards then
    ctx.caret_pos = caret <= confirmed and #raw or spans:previous_stop(caret)
  elseif caret == #raw and confirmed > 0 then
    ctx:confirm_previous_selection()
    ctx.caret_pos = confirmed
  else
    ctx.caret_pos = spans:next_stop(caret == #raw and confirmed or caret)
  end
  return true
end

local function reading_text(jp, text, group)
  local pieces, previous_han = {}, false
  for _, cp in utf8.codes(text) do
    local char, is_han = utf8.char(cp), han(cp)
    if is_han and previous_han then pieces[#pieces+1] = ' ' end
    pieces[#pieces+1] = is_han and jp.describe(char, 'char', group).commit or char
    previous_han = is_han
  end
  return table.concat(pieces)
end

function M.processor.func(key, env)
  local ctx, owner = env.engine.context, env.owner
  if key:release() or key:alt() or key:super() then return 2 end
  local code = key.keycode
  local bracket = code == 0x5b or code == 0x5d
  local marker = code == 0x2f or code == 0x27 or code == 0x3b
  local raw = ctx.input
  local managed = marked(raw, owner.japanese)
  if not bracket and not managed and not key:ctrl() and not key:shift() and not (owner.japanese and marker) then return 2 end
  if ctx:get_option('ascii_mode') or ctx:get_option('research_english') then return 2 end
  if not key:ctrl() and (code == 0xff09 or code == 0xfe20) and managed then
    if navigate(ctx, owner, key:shift() or code == 0xfe20) then return 1 end
  end
  if (bracket or marker) and not key:ctrl() and not key:shift() then
    if raw == '' then
      if code == 0x2f then return 2 end  -- The Japanese punctuator handles a standalone slash.
      return owner.japanese and 1 or 2
    end
    if not owner.japanese and (raw:match('^cC') or raw:match('^uU') or raw:match('^U')) then return 2 end
    local boundary = ctx.composition:toSegmentation():get_confirmed_position()
    if not raw:match("^[A-Za-z][A-Za-z'/;%[%] ]*$") then return 2 end
    if ctx.caret_pos <= boundary then return 1 end
    if bracket then
      local _, count=raw:gsub('[%[%]]','')
      if count >= 20 then return 1 end
      if not owner.japanese and key:caps() and raw:sub(boundary+1):find('[A-Z]') then
        local original, caret = raw, ctx.caret_pos
        raw = raw:sub(1,boundary) .. raw:sub(boundary+1):lower()
        ctx:clear_non_confirmed_composition()
        ctx.input = raw
        if caret ~= #raw then ctx.caret_pos = caret end
        local candidate = ctx:get_selected_candidate()
        if not candidate or not position(candidate.text, '[') then
          ctx.input = original
          if caret ~= #original then ctx.caret_pos = caret end
          return 1
        end
      end
      if not ctx:has_menu() then return 1 end
    elseif owner.japanese or managed then
      local sign=string.char(code)
      if spelling.duplicate(raw, ctx.caret_pos, boundary, sign) then return 1 end
      local left=raw:sub(boundary+1,ctx.caret_pos):gsub("['/;%[%]]+$",'')
      if not left:match('[A-Za-z]$') or owner.japanese and (left=='q' or left=='v' or left=='qQ' or left=='vV' or left=='xX') then return 1 end
      if sign == "'" and owner.japanese and not managed and ctx.caret_pos == #raw
          and spelling.mixed(raw .. sign) and ctx:has_menu() then
        remember_menu(ctx, owner, ctx.composition:back())
      end
      ctx:clear_non_confirmed_composition()
      ctx:push_input(sign)
      return 1
    end
  end
  if ctx.composition:empty() then return 2 end
  local seg = ctx.composition:back()
  local active = seg:has_tag('stellae_bracket')
  if key:ctrl() ~= key:shift() then
    local n = slot(code, key:shift())
    if n and ctx:has_menu() then
      local size = env.engine.schema.page_size
      local index = (seg.selected_index // size) * size + n - 1
      if n > size or not seg.menu:get_candidate_at(index) then return 2 end
      seg.selected_index = index
      env.engine:process_key(KeyEvent(key:shift() and 'Shift+Return' or 'Control+Return'))
      return 1
    end
    if active and owner.japanese and (code == 0xff0d or code == 0xff8d) then
      local candidate = ctx:get_selected_candidate()
      if not candidate then return 1 end
      local jp = require('jp.jp_v')
      local before = jp.selected_prefix(ctx, seg.start)
      local reading = reading_text(jp, candidate.text, key:shift() and 'on' or 'kun')
      local tail = ctx.input:sub(candidate._end + 1)
      env.engine:commit_text(before .. reading)
      if owner.jp then require('jp.jp_memory').learn(owner.jp, candidate.text) end
      privacy.replace(ctx, tail)
      return 1
    end
    return 2
  end
  if key:ctrl() or key:shift() then return 2 end
  if managed and (code == 0x20 or slot(code,false)) and not ctx:has_menu() then return 1 end
  if not active and not bracket then return 2 end
  if bracket then
    local index = seg.selected_index
    local candidate = ctx:get_selected_candidate()
    if not candidate or not position(candidate.text, '[') then return 1 end
    if not active then
      local raw = ctx.input:sub(seg.start + 1, ctx.caret_pos)
      if not marked(raw .. '[', owner.japanese) or seg:has_tag('tool_unicode')
          or seg:has_tag('tool_calculator') or seg:has_tag('u_lookup') then return 2 end
      local preferred
      if candidate._end < ctx.caret_pos then
        preferred = record(candidate, seg.start, ctx, owner.japanese)
        ctx.caret_pos = candidate._end
        seg = ctx.composition:back()
      end
      index = remember_menu(ctx, owner, seg, preferred, true)
    end
    ctx:clear_non_confirmed_composition()
    ctx:push_input(string.char(code))
    if ctx:has_menu() then
      local current = ctx.composition:back()
      if index > 0 and current.menu:get_candidate_at(index) then current.selected_index = index end
    end
    return 1
  elseif code == 0xff08 and ctx.caret_pos > seg.start then
    ctx:clear_non_confirmed_composition()
    ctx:pop_input(1)
    return 1
  elseif code < 128 and string.char(code):match("[A-Za-z'/;]") then
    local letter = string.char(code)
    if not owner.japanese and key:caps() then letter = letter:lower() end
    if require('shared.draft_limit').allow_context(ctx, env.engine.schema, letter) then
      ctx:clear_non_confirmed_composition()
      ctx:push_input(letter)
    end
    return 1
  end
  return 2
end

return M
