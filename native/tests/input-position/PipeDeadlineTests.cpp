// SPDX-License-Identifier: GPL-3.0-only
#include <windows.h>
#include <PipeChannel.h>
#include <thread>
#include <cstdlib>
#include <cstdio>

static void Check(bool ok, const char* what) {
  if (!ok) { fprintf(stderr, "FAIL %s (%lu)\n", what, GetLastError()); abort(); }
}

int main() {
  const auto name = L"\\\\.\\pipe\\StellaeSmoke-" + std::to_wstring(GetCurrentProcessId());
  auto serve = [&]() {
    HANDLE pipe = CreateNamedPipeW(name.c_str(), PIPE_ACCESS_DUPLEX,
        PIPE_TYPE_MESSAGE | PIPE_READMODE_MESSAGE | PIPE_WAIT, 1, 512, 512, 500, nullptr);
    Check(pipe != INVALID_HANDLE_VALUE, "create test pipe");
    return pipe;
  };
  using Channel = weasel::PipeChannel<DWORD>;
  Channel client{std::wstring(name)};
  HANDLE busy = serve();
  HANDLE held = CreateFileW(name.c_str(), GENERIC_READ | GENERIC_WRITE, 0,
                            nullptr, OPEN_EXISTING, 0, nullptr);
  Check(held != INVALID_HANDLE_VALUE, "occupy pipe");
  client.SetNextTimeout(100);
  ULONGLONG start = GetTickCount64();
  Check(!client.Connect() && GetTickCount64() - start < 1500, "busy connect");
  CloseHandle(held);
  CloseHandle(busy);
  DWORD request = 47;
  for (int mode = 0; mode < 4; ++mode) {
    HANDLE pipe = serve();
    std::thread peer([=]() {
      Check(ConnectNamedPipe(pipe, nullptr) || GetLastError() == ERROR_PIPE_CONNECTED,
            "accept connection");
      DWORD count = 0;
      if (mode == 3) {
        Sleep(600); // server never drains the write
      } else {
        DWORD req = 0;
        Check(ReadFile(pipe, &req, sizeof req, &count, nullptr) &&
              count == sizeof req && req == 47, "single request");
        if (mode == 0) {
          Sleep(600);
        } else {
          const DWORD reply[] = {52, 84};
          const DWORD length = mode == 1 ? sizeof(reply) : sizeof(DWORD);
          Check(WriteFile(pipe, reply, length, &count, nullptr) &&
                count == length, "server reply");
          FlushFileBuffers(pipe);
        }
      }
      DisconnectNamedPipe(pipe);
      CloseHandle(pipe);
    });
    Check(client.Connect(), "reconnect");
    start = GetTickCount64();
    const bool stall = mode == 0 || mode == 3;
    client.SetNextTimeout(stall ? 130 : 1500);
    const std::string body(mode == 3 ? 32000 : 0, 'x');
    const auto outcome = client.TransactOutcome(request, body);
    if (stall) {
      Check(outcome.error == ERROR_TIMEOUT && !client.Connected() &&
            outcome.phase == weasel::TransactionPhase::WriteAttempted &&
            !client.ResponseGeneration() && GetTickCount64() - start < 550,
            mode == 0 ? "bounded reply" : "bounded write");
    } else {
      Check(outcome.Complete() && outcome.reply == 52 &&
            outcome.BodyReceived() == (mode == 1), "reply framing");
      if (mode == 1)
        Check(client.ResponseGeneration() != 0, "body received");
      client.Disconnect();
    }
    peer.join();
  }
  puts("PASS busy pipe, stalled response/write, reconnect, split and header-only replies");
}
