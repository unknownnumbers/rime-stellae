-- SPDX-License-Identifier: GPL-3.0-only
-- Slash locks a syllable. Semicolon confirms the pending prefix.
local M = {}

function M.func(key, env)
  local code = key.keycode
  if (code ~= 0x27 and code ~= 0x2f and code ~= 0x3b and code ~= 0xffff) or key:release() or key:ctrl()
      or key:alt() or key:super() or key:shift()
      or env.engine.schema.schema_id ~= 'cn_stellae' then return 2 end
  local ctx = env.engine.context
  if ctx:get_option('ascii_mode') or ctx:get_option('research_english')
      or ctx.input == '' or ctx.composition:empty() then return 2 end
  local seg = ctx.composition:back()
  if not seg:has_tag('abc') or seg:has_tag('reverse_lookup')
      or seg:has_tag('u_lookup') or seg:has_tag('tool_calculator')
      or seg:has_tag('tool_unicode') then return 2 end

  local confirmed = ctx.composition:toSegmentation():get_confirmed_position()
  local caret = ctx.caret_pos
  local pending = ctx.input:sub(confirmed + 1)
  -- Caps Lock can capitalize ordinary Pinyin. Fold it when applying a
  -- Chinese spelling marker, after excluding English and tool segments.
  local spelling = code ~= 0xffff and key:caps() and pending:lower() or pending
  if not spelling:match('^[a-z\'/; ]+$') then return 2 end
  if code == 0xffff then
    if caret < confirmed or caret >= #ctx.input
        or not pending:find('[/;]') then return 2 end
    -- A forward edit can change the lock beyond a middle caret while leaving
    -- its active input prefix unchanged. Discard its cached menu before the
    -- normal delete notification recomposes the new draft once.
    ctx:clear_non_confirmed_composition()
    ctx:delete_input(1)
    return 1
  end
  if caret <= confirmed then return 1 end
  local offset = caret - confirmed
  local left = spelling:sub(1, offset)
  -- An unknown spelling may still be closed and edited. Only the ordinary
  -- Chinese draft shape and a nonempty block immediately to the left matter.
  local marker = string.char(code)
  local before = left:match("['/;]*$")
  local after = spelling:sub(offset+1):match("^['/;]*")
  if (before .. after):find(marker, 1, true) then return 1 end
  if not left:sub(1, #left - #before):match('[a-z]$') then return 1 end
  if require('shared.draft_limit').allow_context(ctx, env.engine.schema, marker) then
    if spelling == pending then
      ctx:push_input(marker)
    else
      ctx:clear_non_confirmed_composition()
      ctx.input = ctx.input:sub(1, confirmed) .. left .. marker .. spelling:sub(offset + 1)
      if caret + 1 < #ctx.input then ctx.caret_pos = caret + 1 end
    end
  end
  return 1
end

M.segmentor = {}

function M.segmentor.func(segmentation, env)
  local ctx = env.engine.context
  if env.engine.schema.schema_id ~= 'cn_stellae'
      or ctx:get_option('ascii_mode') or ctx:get_option('research_english') then return true end
  local start = segmentation:get_current_start_position()
  local input = segmentation.input:sub(start + 1)
  -- Use only the supplied segmentation input, which may stop at a middle
  -- caret. Unmarked spelling and other input tools retain their segmentors.
  local word = input:match('^[a-z\'/; ]+')
  local marker = word and word:find('[/;]')
  if not marker or not word:sub(1, marker - 1):match("[a-z]'*$") then return true end
  local segment = Segment(start, start + #word)
  segment.tags = Set({'abc'})
  segmentation:add_segment(segment)
  return false
end

return M
