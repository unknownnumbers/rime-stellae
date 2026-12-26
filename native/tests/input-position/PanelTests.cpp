// SPDX-License-Identifier: GPL-3.0-only
#define NOMINMAX
#include <windows.h>
#include <algorithm>
#include <iostream>
#include <limits>
#include <list>
#include <memory>
#include <set>
#include <sstream>
#include <stdexcept>
#include <string>
#include <vector>
#include "PanelGeometry.h"

void Check(bool ok, const char* name) {
  if (!ok) throw std::runtime_error(name);
}

namespace candidates {
#include "candidate-data.inc"

void Compare() {
  Context a;
  auto& page = a.cinfo;
  for (int i = 0; i < 6; ++i) {
    page.candies.emplace_back(L"candidate");
    page.candies.back().attributes.emplace_back(1, 3, BRACKET_MUTED);
    page.comments.emplace_back(L"comment");
    page.labels.emplace_back(std::to_wstring(i + 1));
  }
  Text::copies = 0;
  Context b = a;
  Check(Text::copies == 20, "copy counter");
  Text::copies = 0;
  for (int i = 0; i < 1000; ++i)
    Check(a == b && !(a != b), "equal candidate page");
  Check(!Text::copies, "comparison copied Text");
  auto different = [&]() {
    Check(a != b && !(a == b), "change not detected");
    b = a;
  };
  b.cinfo.candies[1].attributes[0].range.end = 4;
  different();
  b.cinfo.candies[2].str.clear();
  different();
  b.cinfo.comments[3].str += L"!";
  different();
  b.cinfo.labels.pop_back();
  different();
  ++b.cinfo.highlighted;
  different();
  ++b.cinfo.currentPage;
  different();
  ++b.cinfo.totalPages;
  different();
  b.cinfo.is_last_page = true;
  different();
  b.clear();
  Check(b.cinfo.comments.empty() && b.empty() && !b, "clear retained a comment");
  std::cout << "PASS 2000 page comparisons with zero Text copies and change detection\n";
}

// Isolate the response block from librime and the wire archive. The archive
// must receive the exact page used to format the highlighted preview.
struct UIStyle {
  enum Mode { PREVIEW, COMPOSITION, PREVIEW_ALL } preedit_type = COMPOSITION;
  int bracket_inactive_text_color = 100, label_font_point = 10, comment_font_point = 9;
  std::wstring label_text_format = L"%s", mark_text = L"+";
};
struct RimeContext {
  struct { int num_candidates = 2, highlighted_candidate_index = 1; } menu;
  struct { const char* preedit = "ni"; int sel_start = 0, sel_end = 2, cursor_pos = 2; } composition;
  const char* commit_text_preview = "first";
};
struct Engine {
  int count = 2, freed = 0;
  bool get_context(int, RimeContext* ctx) {
    ctx->menu.num_candidates = count;
    return true;
  }
  void free_context(RimeContext*) { ++freed; }
};
#define RIME_STRUCT(type, name) type name{}
int gathered = 0, archived = 0;
const CandidateInfo* collected = nullptr;
void _GetCandidateInfo(CandidateInfo& info, RimeContext& ctx, int muted) {
  Check(muted == 100, "bracket appearance");
  ++gathered;
  collected = &info;
  for (int i = 0; i < ctx.menu.num_candidates; ++i) {
    info.candies.emplace_back(i == 0 ? L"one" : L"two");
    info.comments.emplace_back(L"note");
    info.labels.emplace_back(std::to_wstring(i + 1));
  }
}
namespace boost { namespace archive {
struct text_woarchive {
  std::wstringstream& stream;
  explicit text_woarchive(std::wstringstream& s) : stream(s) {}
  void operator<<(const CandidateInfo& info) {
    Check(&info == collected && info.candies.size() == 2, "wrong archived page");
    ++archived;
    stream << L"page";
  }
};
}}
template<class T> std::basic_string<T> escape_string(const std::basic_string<T>& s) {
  return s;
}
std::string wtou8(const std::wstring& s) { return {s.begin(), s.end()}; }
std::string _GetLabelText(const std::vector<Text>& labels, int i, const wchar_t*) {
  return wtou8(labels.at(i).str);
}
std::string AuxiliaryText(int) { return ""; }
int utf8towcslen(const char*, int n) { return n; }

void Respond(UIStyle::Mode mode, bool is_composing, int count) {
  struct { UIStyle style; } session_status;
  session_status.style.preedit_type = mode;
  int session_id = 7;
  Engine engine{count};
  Engine* rime_api = &engine;
  gathered = archived = 0;
  collected = nullptr;
  std::set<std::string> actions;
  std::list<std::string> messages;
#include "response.inc"
  Check(gathered == (count ? 1 : 0) && gathered == archived && engine.freed == 1,
        "candidate gathering per context");
  auto has = [&](const char* s) {
    return std::find(messages.begin(), messages.end(), s) != messages.end();
  };
  Check(has("ctx.cand=page\n") == (count > 0), "wire page");
  Check(has("ctx.preedit=ni  [ 1one note +2two note ]\n") ==
        (is_composing && mode == UIStyle::PREVIEW_ALL && count == 2), "inline preview");
  Check(has("ctx.preedit=first\n") == (is_composing && mode == UIStyle::PREVIEW),
        "commit preview");
}
#undef RIME_STRUCT
}  // namespace candidates

namespace response_owner { struct Packet {}; }
struct WeaselTSF {
  using Packet = std::shared_ptr<response_owner::Packet>;
  struct Panel {
    std::string& trace;
    bool positioned = false, replace = false;
    bool HasInputPosition(const Packet&) { return positioned; }
    HRESULT UpdateInputPosition(const Packet&, const RECT&) {
      trace += replace ? "RX" : "R";
      return S_OK;
    }
  };
  struct Client {
    std::string& trace;
    bool replace = false;
    void UpdateInputPosition(const RECT&) { trace += replace ? "IX" : "I"; }
  };
  std::string trace;
  Panel local{trace};
  Panel* _cand = &local;
  Client m_client{trace};
  BOOL _fCUASWorkaroundTested = FALSE, _fCUASWorkaroundEnabled = FALSE;
  bool _IsPresentedResponse(const Packet& p) {
    return p && trace.find('X') == std::string::npos;
  }
  HRESULT _SetCompositionPosition(const Packet&, const RECT&, bool);
};
#include "present.inc"

void TestPresentation() {
  auto packet = std::make_shared<response_owner::Packet>();
  RECT caret{120, 30, 121, 50};
  WeaselTSF t;
  Check(t._SetCompositionPosition(packet, caret, false) == S_OK && t.trace == "RI",
        "local panel must move before server request");
  t.trace.clear();
  t.local.positioned = true;
  Check(t._SetCompositionPosition(packet, caret, true) == S_FALSE && t.trace.empty(),
        "fallback displaced real caret");
  t.local.replace = true;
  Check(t._SetCompositionPosition(packet, caret, false) == S_FALSE && t.trace == "RX",
        "displaced owner sent stale caret");
  t.trace.clear();
  t.local.replace = false;
  t.m_client.replace = true;
  Check(t._SetCompositionPosition(packet, caret, false) == S_FALSE && t.trace == "RIX",
        "stale reply accepted");
  std::cout << "PASS caret before IPC, fallback and reentrant owner replacement\n";
}

void TestGeometry() {
  using namespace weasel::panel;
  RECT main{0, 0, 1920, 1040}, left{-2560, -400, 0, 1000};
  RECT caret{1890, 990, 1892, 1010};
  auto bottom = Place(caret, main, 300, 200, 6, 0, 0, 0, false);
  Check(bottom.above && bottom.x == 1620 && bottom.y == 784, "bottom edge");
  auto shorter = Place(caret, main, 300, 20, 6, 0, 0, 0, bottom.above);
  Check(shorter.above && shorter.y == 964 && caret.bottom == 1010, "page shrink");
  Check(!Place(caret, main, 300, 20, 6, 0, 0, 0, false).above, "new composition");
  RECT top{-2550, -393, -2549, -368};
  auto moved = Place(top, left, 420, 260, 9, -20, 3, 2, true);
  Check(!moved.above && moved.x == -2560 && moved.y == -362, "negative monitor");
  Check(MovedAway(caret, top, 144) && !MovedAway(top, top, 144), "sticky reset");
  Check(IsJitter(top, RECT{-2550,-391,-2549,-366}, 144), "inline jitter");
  Check(!IsJitter(top, RECT{-2549,-391,-2548,-366}, 144), "horizontal move");
  Check(!IsJitter(top, RECT{-2550,-361,-2549,-336}, 144), "vertical move");
  Check(VisibleCount(257) == 100 && VisibleCount(0) == 0 &&
        Highlight(-1, 8) == 0 && Highlight(100, 100) == 0 &&
        Highlight(99, 100) == 99, "candidate array bounds");
  Cursor mouse;
  Check(!mouse.Moved({-80,100}) && !mouse.Moved({-80,100}) &&
        mouse.Moved({-81,100}) && !mouse.Moved({-81,100}), "stationary pointer");
  int samples = 0;
  for (unsigned dpi : {96u, 120u, 144u, 192u, 96u}) {
    int width = Scale(320, dpi), height = Scale(160, dpi), gap = Scale(6, dpi);
    Check(gap == int(6 * dpi / 96) && height == int(160 * dpi / 96), "single scaling");
    for (const RECT work : {main, left}) {
      for (long x = work.left - 40; x < work.right + 40; x += 97) {
        for (long y = work.top - 30; y < work.bottom + 30; y += 51) {
          RECT anchor{x, y, x + 1, y + 20};
          auto p = Place(anchor, work, width, height, gap, -8, 5, 4, false);
          Check(p.x >= work.left && p.x + width <= work.right &&
                p.y >= work.top && p.y + height <= work.bottom, "work area");
          if (p.above) Check(p.y + height <= y - gap + 4, "covers caret above");
          else Check(p.y >= y + 20 + gap - 5, "covers caret below");
          ++samples;
        }
      }
    }
  }
  auto huge = Place(caret, main, 2400, 1500, 6, 0, 0, 0, false);
  Check(huge.x == 0 && huge.y == 0, "oversize panel origin");
  std::cout << "PASS " << samples << " work area / DPI cases, page reversal and hover\n";
}

// Real GDI memory DC and synthetic pixels. Do not read the screen or clipboard.
struct CRect : RECT {
  int Width() const { return right - left; }
  int Height() const { return bottom - top; }
};
#include "bitmap.inc"

void TestGdi() {
  HDC source = ::CreateCompatibleDC(NULL);
  Check(source != NULL, "memory DC");
  PanelBitmap drawn(source, 12, 10);
  Check(drawn.GetDC() != NULL && !PanelBitmap(source, 0, 10).GetDC() &&
        !PanelBitmap(NULL, 12, 10).GetDC(), "invalid surface");
  Check(::PatBlt(drawn.GetDC(), 0, 0, 12, 10, WHITENESS), "synthetic pixels");
  CRect area{{2, 2, 10, 9}};
  const DWORD before = GetGuiResources(GetCurrentProcess(), GR_GDIOBJECTS);
  for (int i = 0; i < 1000; ++i) {
    PanelBitmap target(source, 20, 20);
    HBITMAP copy = CopyDCToBitmap(drawn.GetDC(), area);
    Check(target.GetDC() && copy, "bitmap allocation");
    BITMAP desc{};
    Check(::GetObjectW(copy, sizeof(desc), &desc) && desc.bmWidth == 8 &&
          desc.bmHeight == 7, "detached bitmap was deleted");
    Check(::DeleteObject(copy), "detached bitmap still selected");
  }
  const DWORD after = GetGuiResources(GetCurrentProcess(), GR_GDIOBJECTS);
  Check(before > 0 && after == before, "GDI count changed");
  ::DeleteDC(source);
  std::cout << "PASS 1000 GDI cycles, handles " << before << " -> " << after << "\n";
}

void TestCompositionPresenter();

int main() {
  try {
    candidates::Compare();
    for (auto mode : {candidates::UIStyle::PREVIEW, candidates::UIStyle::COMPOSITION,
                      candidates::UIStyle::PREVIEW_ALL})
      for (bool composing : {true, false})
        for (int count : {0, 2}) candidates::Respond(mode, composing, count);
    std::cout << "PASS 12 preview / archive paths, at most one candidate pass\n";
    TestPresentation();
    TestGeometry();
    TestGdi();
    TestCompositionPresenter();
    return 0;
  } catch (const std::exception& error) {
    std::cerr << "FAIL " << error.what() << "\n";
    return 1;
  }
}
