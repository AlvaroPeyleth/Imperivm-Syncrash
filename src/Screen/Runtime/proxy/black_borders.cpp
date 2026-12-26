// Syncrash, 2026-12-27. Based on the bundled DxWnd 2.06.15 proxy, GPL-3.0.
// The margin thread owns these windows. It never changes the display mode.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include "border_geometry.h"

// Capture physical, unhooked entry points before DxWnd rewrites imports.
#define REAL_API(name) static decltype(&name) real##name;
REAL_API(RegisterClassExW)
REAL_API(UnregisterClassW)
REAL_API(CreateWindowExW)
REAL_API(DestroyWindow)
REAL_API(DefWindowProcW)
REAL_API(SetWindowPos)
REAL_API(ShowWindow)
REAL_API(GetWindowRect)
REAL_API(GetForegroundWindow)
REAL_API(GetWindowThreadProcessId)
REAL_API(IsWindowVisible)
REAL_API(IsIconic)
REAL_API(SetWinEventHook)
REAL_API(UnhookWinEvent)
REAL_API(SetTimer)
REAL_API(KillTimer)
REAL_API(GetMessageW)
REAL_API(DispatchMessageW)
REAL_API(PostQuitMessage)
#undef REAL_API

static RECT primary;
static HWND gameWindow;
static DWORD gameThread;
static bool closing, updating, refreshPending;
static HWND borders[4];
static RECT previous[4];
static bool shown[4];
static bool ready;
static HBRUSH blackBrush;
static const wchar_t className[] = L"SyncrashLocalBlackMargins";

void PrepareBlackBorders(const RECT &monitor)
{
    primary = monitor;
    HMODULE user32 = GetModuleHandleW(L"user32.dll");
    ready = true;
#define LOAD_API(name) real##name = reinterpret_cast<decltype(&name)>(GetProcAddress(user32, #name)); ready = ready && real##name != NULL;
    LOAD_API(RegisterClassExW) LOAD_API(UnregisterClassW)
    LOAD_API(CreateWindowExW) LOAD_API(DestroyWindow) LOAD_API(DefWindowProcW)
    LOAD_API(SetWindowPos) LOAD_API(ShowWindow) LOAD_API(GetWindowRect)
    LOAD_API(GetForegroundWindow) LOAD_API(GetWindowThreadProcessId)
    LOAD_API(IsWindowVisible) LOAD_API(IsIconic)
    LOAD_API(SetWinEventHook) LOAD_API(UnhookWinEvent)
    LOAD_API(SetTimer) LOAD_API(KillTimer) LOAD_API(GetMessageW)
    LOAD_API(DispatchMessageW) LOAD_API(PostQuitMessage)
#undef LOAD_API
    blackBrush = static_cast<HBRUSH>(GetStockObject(BLACK_BRUSH));
    ready = ready && blackBrush != NULL;
}

static void HideBorder(int i)
{
    if (!shown[i]) return;
    shown[i] = false;
    realShowWindow(borders[i], SW_HIDE);
}

static void HideBorders()
{
    for (int i = 0; i < 4; ++i) HideBorder(i);
}

static void StopBorders()
{
    if (closing) return;
    closing = true;
    HideBorders();
    // This is the helper's message queue, never the game's.
    realPostQuitMessage(0);
}

static void RefreshBorders(bool allowPlacement = true)
{
    // A recycled handle can pass IsWindow. Check the original window's
    // process and thread before reading its position or showing any cover.
    DWORD owner = 0;
    DWORD thread = realGetWindowThreadProcessId(gameWindow, &owner);
    if (!thread || thread != gameThread || owner != GetCurrentProcessId()) {
        StopBorders();
        return;
    }
    RECT game = {};
    if (realGetForegroundWindow() != gameWindow || !realIsWindowVisible(gameWindow) ||
        realIsIconic(gameWindow) || !realGetWindowRect(gameWindow, &game)) {
        HideBorders();
        return;
    }
    if (!allowPlacement || closing) return;
    RECT strips[4] = {};
    int count = BorderRectangles(primary, game, strips);
    for (int i = 0; i < 4 && !closing; ++i) {
        if (i >= count) {
            HideBorder(i);
        } else if (!shown[i] || !EqualRect(&previous[i], &strips[i])) {
            const RECT &r = strips[i];
            if (realSetWindowPos(borders[i], HWND_TOP, r.left, r.top,
                                 r.right-r.left, r.bottom-r.top, SWP_NOACTIVATE | SWP_SHOWWINDOW)) {
                previous[i] = r;
                shown[i] = true;
                // The game can close inside SetWindowPos, before shown was set.
                if (closing) HideBorder(i);
            }
        }
    }
}

static void UpdateBorders()
{
    if (closing) return;
    if (updating) {
        refreshPending = true;
        return;
    }
    // A foreground or geometry event can arrive during SetWindowPos or
    // ShowWindow. Recheck once after the outer update. The existing timer
    // handles any continuing event stream without recursion or a busy loop.
    updating = true;
    for (int pass = 0; pass < 2; ++pass) {
        refreshPending = false;
        RefreshBorders();
        if (closing || !refreshPending) break;
    }
    // A final notification during the second pass can hide the game.
    // Check its owner and visibility without placing any more windows.
    if (!closing && refreshPending) RefreshBorders(false);
    updating = false;
}

static LRESULT CALLBACK BorderProc(HWND window, UINT message, WPARAM wparam, LPARAM lparam)
{
    if (message == WM_MOUSEACTIVATE) return MA_NOACTIVATE;
    if (message == WM_CLOSE) return 0;
    return realDefWindowProcW(window, message, wparam, lparam);
}

static void CALLBACK WindowEvent(HWINEVENTHOOK, DWORD event, HWND window, LONG object, LONG child, DWORD, DWORD)
{
    if (closing) return;
    const bool gameEvent = window == gameWindow && object == OBJID_WINDOW && child == CHILDID_SELF;
    if (gameEvent && event == EVENT_OBJECT_DESTROY) {
        StopBorders();
        return;
    }
    if (event == EVENT_SYSTEM_FOREGROUND || gameEvent) UpdateBorders();
}

void RunBlackBorders(HWND game)
{
    if (!ready || !game) return;
    DWORD owner = 0;
    gameThread = realGetWindowThreadProcessId(game, &owner);
    if (!gameThread || owner != GetCurrentProcessId()) return;
    closing = updating = refreshPending = false;
    gameWindow = game;
    HINSTANCE instance = GetModuleHandleW(NULL);
    WNDCLASSEXW wc = {};
    wc.cbSize = sizeof(wc);
    wc.lpfnWndProc = BorderProc;
    wc.hInstance = instance;
    wc.hbrBackground = blackBrush;
    wc.lpszClassName = className;
    if (!realRegisterClassExW(&wc)) return;
    bool created = true;
    for (int i = 0; i < 4; ++i) {
        borders[i] = realCreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            className, L"", WS_POPUP, 0, 0, 0, 0, NULL, NULL, instance, NULL);
        created = created && borders[i] != NULL;
    }
    HWINEVENTHOOK focus = NULL, geometry = NULL;
    UINT_PTR timer = 0;
    if (created) {
        focus = realSetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
            NULL, WindowEvent, 0, 0, WINEVENT_OUTOFCONTEXT);
        geometry = realSetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_LOCATIONCHANGE,
            NULL, WindowEvent, GetCurrentProcessId(), 0, WINEVENT_OUTOFCONTEXT);
        // Also recover if an event is missed; no rendering or mouse polling.
        timer = realSetTimer(NULL, 0, 1000, NULL);
    }
    FILE *report = NULL;
    if (fopen_s(&report, "syncrash-screen-trial.log", "a") == 0 && report) {
        fprintf(report, "Black margins: pid=%lu ready=%d monitor=%ld,%ld,%ld,%ld\n",
            GetCurrentProcessId(), created && focus && geometry && timer,
            primary.left, primary.top, primary.right, primary.bottom);
        fclose(report);
    }
    // Without focus events, fail open rather than leaving covers over the desktop.
    if (created && focus && geometry && timer) {
        UpdateBorders();
        MSG message = {};
        while (realGetMessageW(&message, NULL, 0, 0) > 0) {
            if (message.message == WM_TIMER && !message.hwnd && message.wParam == timer)
                UpdateBorders();
            else realDispatchMessageW(&message);
        }
    }
    closing = true;
    if (focus) realUnhookWinEvent(focus);
    if (geometry) realUnhookWinEvent(geometry);
    if (timer) realKillTimer(NULL, timer);
    HideBorders();
    for (int i = 0; i < 4; ++i) {
        if (borders[i]) realDestroyWindow(borders[i]);
        borders[i] = NULL;
    }
    gameWindow = NULL;
    gameThread = 0;
    realUnregisterClassW(className, instance);
}
