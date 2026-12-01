-- SPDX-License-Identifier: GPL-3.0-only
-- Explicit complete-syllable constraints. All positions are original raw bytes.
local M = {}

function M.parse(input)
  if not input:find(';', 1, true) then return nil end
  local plan = {input=input, locks={}, closing={}, prefix_markers={}, whole=false, invalid=false}
  local first, position = 1, 1
  while position <= #input do
    local character = input:sub(position, position)
    if character == ';' and input:sub(position + 1, position + 1) == ';' then
      if not input:sub(position-1, position-1):match('[a-z]') then plan.invalid = true end
      plan.prefix_markers[position], plan.prefix_markers[position+1] = true, true
      position = position+1
      plan.exact_end = position
      first = position+1
    elseif character == ';' then
      local lock = {first=first, last=position-1, closing=position}
      plan.locks[#plan.locks+1] = lock
      plan.closing[position] = lock
      first = position+1
    elseif character == "'" or character == ' ' then
      first = position+1
    end
    position = position+1
  end
  plan.whole = plan.exact_end == #input
  return plan
end

-- Prefix-free atoms have exactly as many bytes as spelling plus its semicolon.
-- Only the generated kind-0 aliases exist in the native spelling prism.
function M.atom(spelling)
  return '@' .. spelling:sub(1, -2):upper() .. spelling:sub(-1)
end

local function encode_atoms(input, free)
  local result, position = {}, 1
  while true do
    local first, last, spelling = input:find('([a-z]+);', position)
    if not first then
      result[#result+1] = free(input:sub(position))
      break
    end
    result[#result+1] = free(input:sub(position, first-1))
    result[#result+1] = M.atom(spelling)
    position = last+1
  end
  return table.concat(result)
end

function M.encode(input, free, confirmed, plan)
  free = free or function(value) return value end
  confirmed = confirmed or free
  plan = plan or M.parse(input)
  -- Native delimiters retain one byte for each key in the pending prefix.
  -- The full plan also identifies the first semicolon when the caret splits a pair.
  input = (input:gsub(';;', "''"))
  if plan and plan.prefix_markers[#input] and input:sub(-1) == ';' then
    input = input:sub(1, -2) .. "'"
  end
  local ending = math.min(plan and plan.exact_end or 0, #input)
  return encode_atoms(input:sub(1, ending), confirmed)
      .. encode_atoms(input:sub(ending+1), free)
end

function M.unmarked(plan, first, last)
  if not plan then return true end
  if plan.invalid or (plan.exact_end and first <= plan.exact_end) then return false end
  for _, lock in ipairs(plan.locks) do
    if first <= lock.closing and last >= lock.first then return false end
  end
  return true
end

-- A matching syllable may touch a locked block only by consuming that entire
-- block with an existing normal full spelling. Its marker belongs to the edge.
function M.advance(plan, first, length, kind)
  if plan.invalid or (plan.exact_end and first <= plan.exact_end and kind ~= 0) then return nil end
  local last = first+length-1
  for closing in pairs(plan.prefix_markers) do
    if first <= closing and last >= closing then return nil end
  end
  for _, lock in ipairs(plan.locks) do
    if first <= lock.closing and last >= lock.first then
      if first ~= lock.first or last ~= lock.last or kind ~= 0 then return nil end
    end
  end
  local following = last+1
  while true do
    local character = plan.input:sub(following, following)
    if plan.prefix_markers[following] then
      if kind ~= 0 then return nil end
    elseif character == ';' then
      local lock = plan.closing[following]
      if not lock or first ~= lock.first or last ~= lock.last or kind ~= 0 then return nil end
    elseif character ~= "'" and character ~= ' ' then
      break
    end
    following = following+1
  end
  return following
end

return M
