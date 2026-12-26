// SPDX-License-Identifier: GPL-3.0-only
// Draw into an owned, hidden popup. Read the swap surface before Present
// so the test does not depend on the host's monitor contents.
#define NOMINMAX
#include "CompositionPresenter.h"
#include <cstdint>
#include <iostream>
#include <stdexcept>
#include <vector>

namespace {
void Require(HRESULT result, const char* action) {
  if (SUCCEEDED(result)) return;
  std::cerr << action << " failed, HRESULT 0x" << std::hex << result << '\n';
  throw std::runtime_error(action);
}

void CheckPixels(ID2D1DeviceContext* dc, UINT w, UINT h) {
  using Microsoft::WRL::ComPtr;
  ComPtr<ID2D1Image> image;
  dc->GetTarget(&image);
  ComPtr<ID2D1Bitmap1> bitmap;
  Require(image.As(&bitmap), "read frame target");
  D2D1_BITMAP_PROPERTIES1 props = {};
  props.bitmapOptions = D2D1_BITMAP_OPTIONS_CPU_READ | D2D1_BITMAP_OPTIONS_CANNOT_DRAW;
  props.pixelFormat = bitmap->GetPixelFormat();
  props.dpiX = props.dpiY = 96;
  ComPtr<ID2D1Bitmap1> copy;
  Require(dc->CreateBitmap(D2D1::SizeU(w, h), nullptr, 0, &props, &copy), "readback bitmap");
  Require(copy->CopyFromBitmap(nullptr, bitmap.Get(), nullptr), "copy pixels");
  D2D1_MAPPED_RECT mapped = {};
  Require(copy->Map(D2D1_MAP_OPTIONS_READ, &mapped), "map frame");
  auto pixel = [&](UINT x, UINT y) {
    return reinterpret_cast<const std::uint32_t*>(mapped.bits + y * mapped.pitch)[x];
  };
  bool correct = pixel(0, 0) == 0 && pixel(w - 1, h - 1) == 0x85402010u &&
                 pixel(12, 12) == 0xff1268ccu;
  Require(copy->Unmap(), "release frame");
  if (!correct) throw std::runtime_error("composition changed BGRA or opacity");
}

struct Popup {
  HWND hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOREDIRECTIONBITMAP |
      WS_EX_NOACTIVATE, L"STATIC", L"Stellae presenter test",
      WS_POPUP | WS_DISABLED, -32000, -32000, 528, 96,
      nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
  ~Popup() { if (hwnd) DestroyWindow(hwnd); }
};
}  // namespace

void TestCompositionPresenter() {
  Require(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED), "initialize test apartment");
  for (int pass = 0; pass < 2; ++pass) {
    Popup window;
    if (!window.hwnd) throw std::runtime_error("hidden test window");
    weasel::CompositionPresenter presenter;
    Require(presenter.Initialize(window.hwnd), "composition target");
    auto dc = presenter.Context();
    Microsoft::WRL::ComPtr<ID2D1SolidColorBrush> brush;
    Require(dc->CreateSolidColorBrush(D2D1::ColorF(0x1268cc), &brush), "draw brush");
    for (UINT width : {528u, 528u, 180u, 250u, 600u, 270u}) {
      const UINT height = width > 300 ? 96 : 207;
      std::vector<std::uint32_t> panel(width * height, 0x85402010u);
      panel.front() = 0;
      Require(presenter.BeginFrame(width, height, panel.data()), "upload or resize");
      dc->BeginDraw();
      dc->FillRectangle(D2D1::RectF(8, 8, 28, 28), brush.Get());
      Require(dc->EndDraw(), "render foreground");
      CheckPixels(dc, width, height);
      Require(presenter.Present(), "present");
    }
    if (IsWindowVisible(window.hwnd)) throw std::runtime_error("test popup was shown");
  }
  CoUninitialize();
  std::cout << "PASS DirectComposition foreground, opacity, resize and window recreation\n";
}
