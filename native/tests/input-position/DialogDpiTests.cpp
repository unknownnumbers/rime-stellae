// SPDX-License-Identifier: GPL-3.0-only
#include "stdafx.h"
#include <CDialogDpiAware.h>
#include <cstdio>

CAppModule _Module;
class TestDialog : public CDialogDpiAware<TestDialog> {
 public:
  using CDialogDpiAware<TestDialog>::InitCtrlRects;
};

int main() {
  SetProcessDpiAwareness(PROCESS_PER_MONITOR_DPI_AWARE);
  _Module.Init(nullptr, GetModuleHandleW(nullptr));
  HWND parent = CreateWindowExW(0, L"STATIC", L"Fixture", WS_POPUP,
                                0, 0, 460, 200, nullptr, nullptr, nullptr, nullptr);
  HWND button = CreateWindowExW(0, L"BUTTON", L"OK", WS_CHILD,
                                12, 39, 84, 21, parent, nullptr, nullptr, nullptr);
  HWND combo = CreateWindowExW(0, L"COMBOBOX", nullptr, WS_CHILD | CBS_DROPDOWNLIST,
                               100, 8, 240, 150, parent, nullptr, nullptr, nullptr);
  if (!parent || !button || !combo) return 1;
  TestDialog dlg;
  dlg.m_hWnd = parent;
  auto font = reinterpret_cast<WPARAM>(GetStockObject(DEFAULT_GUI_FONT));
  SendMessageW(parent, WM_SETFONT, font, 0);
  SendMessageW(combo, WM_SETFONT, font, 0);
  UINT base = 96, dy = 96;
  GetDpiForMonitor(MonitorFromWindow(parent, MONITOR_DEFAULTTONEAREST),
                   MDT_EFFECTIVE_DPI, &base, &dy);
  dlg.InitCtrlRects();
  for (UINT dpi : {base * 3 / 2, base * 2, base, base * 5 / 4, base}) {
    auto scale = [&](int x) { return MulDiv(x, dpi, base); };
    RECT suggested{0, 0, scale(460), scale(200)};
    LRESULT result = 0;
    if (!dlg.ProcessWindowMessage(parent, WM_DPICHANGED, MAKELONG(dpi, dpi),
                                  reinterpret_cast<LPARAM>(&suggested), result))
      return 2;
    RECT rect{};
    GetWindowRect(button, &rect);
    if (rect.left != scale(12) || rect.top != scale(39) ||
        rect.right != scale(96) || rect.bottom != scale(60)) return 3;
    SendMessageW(combo, CB_GETDROPPEDCONTROLRECT, 0, reinterpret_cast<LPARAM>(&rect));
    if (rect.bottom - rect.top < scale(90)) return 4;
  }
  DestroyWindow(parent);
  dlg.m_hWnd = nullptr;
  _Module.Term();
  puts("Dialog DPI round trip and combo-box drop height passed.");
  return 0;
}
