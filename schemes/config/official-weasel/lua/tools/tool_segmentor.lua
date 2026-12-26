local privacy = require('shared.privacy')
local M = {}

function M.func(segmentation, env)
  local ctx = env.engine.context
  if ctx:get_option('research_english') or ctx:get_option('ascii_mode') then return true end
  local start = segmentation:get_current_start_position()
  if start ~= 0 then return true end
  local input = segmentation.input:sub(start + 1)
  -- Evaluate the entire formula even when the caret is in the middle.
  local formula = privacy.calculating(ctx)
  local tags
  if formula or ctx.input:sub(1, 2) == 'cC' then
    segmentation.input = ctx.input
    tags = formula and {'tool_calculator', 'raw_preedit'}
        or {'tool_calculator', 'raw_preedit', 'calculator_prefix'}
  elseif input:match('^U%x*$') then
    tags = {'tool_unicode'}
  elseif ctx.input:match("^uU[a-z]*U?'?$") then
    -- The trailing U controls the whole lookup, even to the right of the caret.
    segmentation.input = ctx.input
    tags = {'abc', 'reverse_lookup', 'raw_preedit'}
  else return true end
  local seg = Segment(start, #segmentation.input)
  seg.tags = Set(tags)
  segmentation:add_segment(seg)
  return false
end

return M
