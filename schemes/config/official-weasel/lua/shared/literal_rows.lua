-- SPDX-License-Identifier: GPL-3.0-only
-- The generated dictionaries contain one independent Lua table literal per
-- line. Keep their source bytes and materialize only recently used records.
local M = {}

function M.open(name)
  if package.loaded[name] then return package.loaded[name] end
  local relative = 'lua/' .. name:gsub('%.','/') .. '.lua'
  local path = require('shared.scheme_data').path(relative)
  local file = assert(io.open(path, 'rb'))
  local bytes = assert(file:read('*a'))
  file:close()
  local offsets = {}
  local offset = 1
  for line in bytes:gmatch('([^\n]*)\n?') do
    local key, start = line:match('^%s*%["([^"\\]+)"%]%s*=%s*(){')
    if key and line:match('},?%s*$') then
      offsets[key] = offset + start - 1
    elseif not (line:match('^%s*$') or line:match('^%s*%-%-') or
                line:match('^%s*return%s*{%s*$') or line:match('^%s*}%s*$')) then
      -- A local dictionary can still be a general Lua module.
      return require(name)
    end
    offset = offset + #line + 1
  end
  local function read(key)
    local first = offsets[key]
    if not first then return nil end
    local last = bytes:find('\n', first, true) or (#bytes+1)
    local value = bytes:sub(first,last-1):gsub(',?%s*$','')
    return assert(load('return ' .. value, '@' .. path, 't', {}))()
  end
  local cache, slots, next_slot = {}, {}, 1
  local proxy = setmetatable({}, {
    __index=function(_,key)
      local item = cache[key]
      if item then return item end
      item = read(key)
      if item then
        local previous = slots[next_slot]
        if previous then cache[previous] = nil end
        slots[next_slot], cache[key] = key, item
        next_slot = next_slot % 96 + 1
      end
      return item
    end,
    __pairs=function()
      return function(_,previous)
        local key = next(offsets,previous)
        if key then return key,read(key) end
      end,nil,nil
    end,
  })
  package.loaded[name] = proxy
  return proxy
end

return M
