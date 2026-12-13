-- SPDX-License-Identifier: GPL-3.0-only
-- One latch per draft. Persistent switches belong to Rime's switcher.
local M = {processor={}}
local sessions, serial = {}, 0
local property = 'stellae_privacy_owner'
local switches = {privacy_mode=true, forget_mode=true, calculator_mode=true}
local labels = {'匿名 input mode', '忘却 input mode'}
local reader_level, syncing

local function state(ctx)
  return sessions[ctx:get_property(property)]
end

-- Rime renders a radio group as separate rows. Point a single native toggle
-- at the next transition. Only persistent options affect the menu.
local function bind_cycle(config)
  local list = config:get_list('switches')
  for i = 0, list.size - 1 do
    local path = 'switches/@' .. i .. '/'
    local names = config:get_list(path .. 'privacy_cycle')
    if names and names.size == 3 then return path end
  end
end

local function refresh_cycle(owner)
  local path, ctx = owner.cycle, owner.ctx
  if not path then return end
  local config = owner.engine.schema.config
  local names = config:get_list(path .. 'privacy_cycle')
  local forget = ctx:get_option('forget_mode')
  local anonymous = not forget and ctx:get_option('privacy_mode')
  local name = (forget or anonymous) and 'forget_mode' or 'privacy_mode'
  local states = ConfigList()
  states:append(names:get_at(anonymous and 1 or 0))
  states:append(names:get_at(name == 'privacy_mode' and 1 or 2))
  config:set_string(path .. 'name', name)
  config:set_list(path .. 'states', states)
  config:set_list(path .. 'abbrev', states)
end

local function level(ctx, owner)
  -- Rime recomposes before it sends the option notification to Lua.
  if reader_level and ctx:get_option('_stellae_bracket_reader') then return reader_level end
  if ctx:get_option('forget_mode') then return 2 end
  if owner and owner.level > 0 then return owner.level end
  return ctx:get_option('privacy_mode') and 1 or 0
end

function M.protected(ctx) return level(ctx, state(ctx)) > 0 end
function M.forget(ctx) return level(ctx, state(ctx)) == 2 end
function M.calculating(ctx)
  local owner = state(ctx)
  return owner and owner.calculating ~= nil
end

-- The calculator also uses its own message on Enter. Keep the display label
-- separate from that message and compose the auxiliary row only for display.
local function mode_label(owner)
  local label = labels[owner.level]
  if owner.calc_hint then
    return label and label .. '  calculator input mode' or 'calculator input mode'
  end
  return label
end

local function render_hint(ctx, owner)
  local text = owner.hint or ''
  local label = mode_label(owner)
  if label then
    if M.auxiliary then
      text = text == '' and label or label .. '  ' .. text
    elseif not ctx.composition:empty() then
      ctx.composition:back().prompt = ' [' .. label .. ']'
    end
  end
  if ctx:get_property('auxiliary_text') ~= text then
    ctx:set_property('auxiliary_text', text)
  end
end

function M.set_hint(ctx, hint, calculator)
  local owner = state(ctx)
  if not owner then return end
  owner.hint, owner.calc_hint = hint, calculator
  render_hint(ctx, owner)
end

function M.tool_hint(ctx)
  local owner = state(ctx)
  return owner and owner.hint or ''
end

-- The bracket reader is a shared, synchronous Rime session. Its cached
-- input is not valid across the boundary of a protected lookup.
local function clear_readers()
  for _, peer in pairs(sessions) do
    if peer.ctx:get_option('_stellae_bracket_reader') and peer.ctx:is_composing() then
      peer.ctx:clear()
    end
  end
end

function M.read(ctx, lookup, ...)
  if not M.protected(ctx) then return lookup(...) end
  clear_readers()
  reader_level = level(ctx, state(ctx))
  local ok, result = pcall(lookup, ...)
  reader_level = nil
  clear_readers()
  if not ok then error(result) end
  return result
end

-- A direct commit may leave a suffix in the same draft.
function M.replace(ctx, tail)
  local owner = state(ctx)
  local keep = owner and owner.level or 0
  local prefix = owner and owner.prefix
  ctx:clear()
  if tail and tail ~= '' then
    if owner then owner.level, owner.started, owner.prefix = keep, true, prefix end
    ctx:push_input(tail)
  end
end

-- Rime undoes a recent native transaction on unhandled BackSpace. Finish
-- the last normal commit once when entering protection, even if cancelled.
local function finish_previous(owner)
  if not owner.pending then return end
  owner.pending = false
  local engine = owner.engine
  if engine.schema.schema_id ~= 'cn_stellae' then return end
  for _, name in ipairs({'translator', 'english_native'}) do
    local memory = Memory(engine, engine.schema, name)
    memory:finish_session()
    memory:disconnect()
  end
end

local function update(ctx, owner)
  if not ctx:is_composing() then
    if owner.level > 0 then ctx.commit_history:clear() end
    owner.level, owner.marker, owner.started, owner.prefix = 0, false, false, nil
    owner.hint, owner.calc_hint, owner.calculating = nil, nil, nil
    render_hint(ctx, owner)
    return
  end
  owner.level = level(ctx, owner)
  if owner.level > 0 and not ctx.composition:empty() then
    finish_previous(owner)
    render_hint(ctx, owner)
  end
end

function M.processor.init(env)
  local ctx = env.engine.context
  serial = serial + 1
  local owner = {id=tostring(serial), engine=env.engine, ctx=ctx, level=0}
  owner.chinese = env.engine.schema.schema_id == 'cn_stellae'
  env.owner = owner
  sessions[owner.id] = owner
  ctx:set_property(property, owner.id)
  for _, peer in pairs(sessions) do
    if peer ~= owner then
      for name in pairs(switches) do
        local value = peer.ctx:get_option(name)
        if ctx:get_option(name) ~= value then ctx:set_option(name, value) end
      end
      break
    end
  end
  owner.cycle = bind_cycle(env.engine.schema.config)
  refresh_cycle(owner)
  owner.option = ctx.option_update_notifier:connect(function(_, name)
    if not switches[name] then return end
    update(ctx, owner)
    local value = ctx:get_option(name)
    if name ~= 'calculator_mode' then
      if value then finish_previous(owner) end
      refresh_cycle(owner)
    end
    if syncing then return end
    syncing = true
    for _, peer in pairs(sessions) do
      if peer.ctx:get_option(name) ~= value then peer.ctx:set_option(name, value) end
    end
    syncing = false
    -- Set forget in every session before retiring anonymous. Rime saves the
    -- selected option itself. Clear its predecessor in the same user config.
    if owner.cycle and name == 'forget_mode' and ctx:get_option('privacy_mode') then
      ctx:set_option('privacy_mode', false)
      local switcher = Switcher(owner.engine)
      if switcher:is_auto_save('privacy_mode') then
        switcher.user_config:set_bool('var/option/privacy_mode', false)
      end
    end
  end)
  owner.update = ctx.update_notifier:connect(function() update(ctx, owner) end)
  -- Selecting a partial word may compose the next segment without an update.
  owner.select = ctx.select_notifier:connect(function() update(ctx, owner) end)
  -- Engine::OnCommit has sent the text. Drop the segments before the
  -- translators' Memory::OnCommit callbacks, including earlier selections.
  -- Until this point native Phrases retain their spans and editing behavior.
  owner.commit = ctx.commit_notifier:connect(function()
    if level(ctx, owner) == 0 then owner.pending = true; return end
    ctx.commit_history:clear()
    local comp = ctx.composition
    while not comp:empty() do comp:pop_back() end
  end)
  owner.delete = ctx.delete_notifier:connect(function()
    -- External candidate deletion bypasses keyboard processors.
    if level(ctx, owner) > 0 then ctx:clear() end
  end)
  owner.unhandled = ctx.unhandled_key_notifier:connect(function()
    if level(ctx, owner) > 0 then ctx.commit_history:clear() end
  end)
end

function M.processor.fini(env)
  local owner = env.owner
  for _, name in ipairs({'option', 'update', 'select', 'commit', 'delete', 'unhandled'}) do
    owner[name]:disconnect()
  end
  sessions[owner.id] = nil
  env.owner = nil
end

-- Restore only a prefix the user typed. Keep the outer protection active
-- while stepping back from a formula to cC and then to tT or fF.
local function restore_prefix(ctx, owner)
  local input = ctx.input
  if ctx.caret_pos ~= #input then return false end
  if #input == 1 and owner.calculating == 'cC' then
    owner.calculating = nil
    ctx.input = 'cC'
    return true
  end
  if owner.prefix and (#input == 1 or (input == 'cC' and not ctx.composition:empty()
      and ctx.composition:back():has_tag('calculator_prefix'))) then
    owner.marker, owner.calculating = true, nil
    ctx.input = owner.prefix
    return true
  end
  return false
end

function M.processor.func(key, env)
  if key:release() then return 2 end
  local owner = env.owner
  local ctx, code = owner.ctx, key.keycode
  if ctx:get_option('ascii_mode') then return 2 end
  if code == 0xff08 and (owner.prefix or owner.calculating == 'cC')
      and not key:ctrl() and not key:shift() and not key:alt() and not key:super()
      and restore_prefix(ctx, owner) then return 1 end
  if code == 0xffff and (key:ctrl() or key:shift()) and ctx:is_composing()
      and level(ctx, owner) > 0 then return 1 end
  if owner.calculating then return 2 end
  -- Replace a bare cC with the first formula character. Auto-start applies
  -- only to a fresh Chinese draft, never to an existing candidate selection.
  if owner.chinese and code >= 0x21 and code <= 0x7e
      and (owner.marker or not ctx:is_composing() or ctx.input == 'cC')
      and not key:ctrl() and not key:alt() and not key:super() and not ctx:get_option('research_english') then
    local first = string.char(code)
    local automatic = (owner.marker or not ctx:is_composing()) and ctx:get_option('calculator_mode')
        and first:match('^[%d.+*/^%%(%-]$')
    if automatic or (ctx.input == 'cC' and not ctx.composition:empty()
        and ctx.composition:back():has_tag('calculator_prefix')) then
      owner.marker, owner.calculating = false, automatic and 'auto' or 'cC'
      ctx.input = first
      return 1
    end
  end
  if owner.marker then
    if code == 0xff1b or code == 0xff08 or code == 0xffff or (code == 0x20 and not key:ctrl())
        or code == 0xff0d or code == 0xff8d then
      ctx:clear()
      return 1
    end
    if key:ctrl() or key:alt() or key:super() or code >= 0xffe1 then return 2 end
    if code < 128 and string.char(code):match('[A-Za-z]') then
      owner.marker = false
      ctx.input = string.char(code)
    end
    return 1
  end
  if (code ~= 84 and code ~= 70) or key:ctrl() or key:alt() or key:super()
      or ctx.caret_pos ~= 1 or owner.started then return 2 end
  local prefix = code == 84 and 't' or 'f'
  if ctx.input ~= prefix then return 2 end
  owner.level = math.max(level(ctx, owner), code == 84 and 1 or 2)
  owner.marker, owner.started = true, true
  owner.prefix = prefix .. string.char(code)
  ctx.input = owner.prefix
  return 1
end

-- Keep a bare marker visible and cancellable, without translating its letters.
function M.segmentor(segmentation, env)
  local owner = state(env.engine.context)
  if not owner or not owner.marker then return true end
  local seg = Segment(0, #segmentation.input)
  seg.tags = Set({'privacy_marker'})
  segmentation:add_segment(seg)
  return false
end

function M.marker(input, seg)
  if seg:has_tag('privacy_marker') then
    yield(Candidate('privacy_marker', seg.start, seg._end, '', ''))
  end
end

return M
