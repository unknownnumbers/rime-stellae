// SPDX-License-Identifier: GPL-3.0-only
// Read ordinary candidate menus through the same Rime engine and dictionaries as the IME.
#include <rime_api.h>
extern "C" {
#include <lua.h>
#include <lauxlib.h>
}
#include <cstring>

namespace {
constexpr char reader_option[] = "_stellae_bracket_reader";
// Each IPC client has a worker thread. Rime serializes their calls to the
// engine, and its Lua coroutines share this registry for the engine lifetime.
// Keep a reader per schema there, so disconnecting a worker cannot lose it.
constexpr char reader_keys[] = {'c', 'j'};

int ReadRows(lua_State* L) {
  const char* schema = luaL_checkstring(L, 1);
  const char* input = luaL_checkstring(L, 2);
  int first = static_cast<int>(luaL_checkinteger(L, 3));
  int count = static_cast<int>(luaL_checkinteger(L, 4));
  if (first < 0 || count < 1 || count > 64)
    return luaL_error(L, "invalid candidate range");
  bool japanese = std::strcmp(schema, "jp_stellae") == 0;
  if (!japanese && std::strcmp(schema, "cn_stellae") != 0)
    return luaL_error(L, "unsupported bracket lookup schema");
  auto api = rime_get_api();
  const void* key = &reader_keys[japanese ? 1 : 0];
  lua_rawgetp(L, LUA_REGISTRYINDEX, key);
  auto reader = static_cast<RimeSessionId>(lua_tointeger(L, -1));
  lua_pop(L, 1);
  // Rime expires inactive sessions, and can reuse their IDs after redeployment.
  char active_schema[64]{};
  if (!reader || !api->get_option(reader, reader_option) ||
      !api->get_current_schema(reader, active_schema, sizeof(active_schema)) ||
      std::strcmp(schema, active_schema) != 0) {
    reader = api->create_session();
    if (!reader)
      return luaL_error(L, "could not open the ordinary candidate dictionary");
    if (!api->get_current_schema(reader, active_schema, sizeof(active_schema))) {
      api->destroy_session(reader);
      return luaL_error(L, "could not read the ordinary candidate schema");
    }
    if (std::strcmp(schema, active_schema) != 0) {
      // This internal reader must not change the user's last selected schema.
      api->set_option(reader, "_transient_schema", True);
      if (!api->select_schema(reader, schema)) {
        api->destroy_session(reader);
        return luaL_error(L, "could not select the ordinary candidate dictionary");
      }
    }
    api->set_option(reader, reader_option, True);
    api->set_option(reader, "ascii_mode", False);
    api->set_option(reader, "research_english", False);
    lua_pushinteger(L, static_cast<lua_Integer>(reader));
    lua_rawsetp(L, LUA_REGISTRYINDEX, key);
  }
  const bool simplified = lua_toboolean(L, 5) != 0;
  if (!!api->get_option(reader, "simplification") != simplified)
    api->set_option(reader, "simplification", simplified);
  auto previous = api->get_input(reader);
  if (!previous || std::strcmp(previous, input) != 0)
    api->set_input(reader, input);
  lua_createtable(L, count, 0);
  RimeCandidateListIterator it{};
  if (api->candidate_list_from_index(reader, &it, first)) {
    for (int n = 1; n <= count && api->candidate_list_next(&it); ++n) {
      lua_createtable(L, 2, 0);
      lua_pushstring(L, it.candidate.text);
      lua_rawseti(L, -2, 1);
      lua_pushstring(L, it.candidate.comment ? it.candidate.comment : "");
      lua_rawseti(L, -2, 2);
      lua_rawseti(L, -2, n);
    }
    api->candidate_list_end(&it);
  }
  return 1;
}
}  // namespace

extern "C" __declspec(dllexport) int luaopen_stellae_bracket_lookup(lua_State* L) {
  lua_pushcfunction(L, ReadRows);
  return 1;
}
