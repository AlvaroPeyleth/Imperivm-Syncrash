// Syncrash, 2026-12-27. Integration test of the DxWnd overlay, GPL-3.0.
// No game or driver substitutes. Draw only into a hidden test window.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <float.h>

static void Check(bool ok, const char *what) {
    if (!ok) {
        fprintf(stderr, "FAIL window: %s (Win32 %lu)\n", what, GetLastError());
        exit(1);
    }
}

#define SYNCRASH_RUNTIME_TEST 1
#define FORCEHALFTONE 1
#define GDIMODE_EMULATED 1
struct dxwCore {
    HDC VirtualHDC;
    HBITMAP VirtualPic;
    RECT VirtualPicRect;
    DWORD dwFlags15;
    int GDIEmulationMode;
    bool fullscreen;
    bool IsRealDesktop(HWND hwnd) { return !hwnd; }
    HWND primary;
    HWND GethWnd() { return primary; }
    bool IsFullScreen() { return fullscreen; }
    void HandleFPS() {}
    int GetScreenWidth() { return 64; }
    int GetScreenHeight() { return 48; }
    void UnmapClient(RECT *) {}
    HDC AcquireEmulatedDC(HWND);
    BOOL ReleaseEmulatedDC(HWND);
    void ResetEmulatedDC();
    BOOL IsVirtual(HDC);
} dxw;

static unsigned copies, resets;
static auto pGDIGetDC = &GetDC;
static auto pGDIReleaseDC = &ReleaseDC;
static auto pGetClientRect = &GetClientRect;
static auto pSelectObject = &SelectObject;
static auto pDeleteObject = &DeleteObject;
static BOOL pGDIStretchBlt(HDC target,int x,int y,int width,int height,
                          HDC source,int sx,int sy,int sw,int sh,DWORD op) {
    ++copies;
    return StretchBlt(target,x,y,width,height,source,sx,sy,sw,sh,op);
}
#include "emulateddc.cpp"

// Compare every original PAINTSTRUCT, including its Windows-owned fields.
// The window procedure only receives private, synchronous test messages.
static unsigned paintDepth, targetDepth, begins, finishes, physicalOnly;
static PAINTSTRUCT expected[12];
static bool invalidate, painting, contend;

// Hold a second thread at the critical interleaving, without adding waits
// or test branches to the drawing code. A foreign reset may signal the
// owner, but must never win the drawing scope while a DC is outstanding.
struct Race {
    HANDLE ready, done, worker;
    bool reset;
};
static DWORD WINAPI RequestReset(void *data) {
    Race &race = *static_cast<Race *>(data);
    if (race.reset) dxw.ResetEmulatedDC();
    FrameScope contender;
    if (!SetEvent(race.ready) || WaitForSingleObject(race.done, 5000) != WAIT_OBJECT_0) return 2;
    return contender.Active() ? 1 : 0;
}
static void StartContention(Race &race, bool reset = true) {
    race.reset = reset;
    race.ready = CreateEventW(NULL,TRUE,FALSE,NULL);
    race.done = CreateEventW(NULL,TRUE,FALSE,NULL);
    Check(race.ready && race.done, "create rendezvous");
    race.worker = CreateThread(NULL,0,RequestReset,&race,0,NULL);
    Check(race.worker && WaitForSingleObject(race.ready,5000) == WAIT_OBJECT_0 &&
        ResetRequested() == reset, "worker reached drawing scope");
}
static BOOL pEndPaint(HWND window, const PAINTSTRUCT *paint) {
    Check(paintDepth && !memcmp(&expected[paintDepth-1],paint,sizeof(*paint)), "original Windows paint data");
    Check(EndPaint(window,paint) != FALSE, "OS EndPaint");
    ++finishes;
    return TRUE;
}
#include "syncrash_paint.h"

static void FinishContention(Race &race) {
    DWORD result = 2;
    Check(SetEvent(race.done) && WaitForSingleObject(race.worker,5000) == WAIT_OBJECT_0 &&
          GetExitCodeThread(race.worker,&result), "worker completed");
    CloseHandle(race.worker);
    CloseHandle(race.ready);
    CloseHandle(race.done);
    Check(result == 0 && !drawing.depth && !paintCount, "owner returned DC during contention");
}

static void PaintWindow(HWND window) {
    Check(paintDepth < _countof(expected), "bounded nesting");
    PAINTSTRUCT ps = {};
    HDC physical = BeginPaint(window,&ps);
    Check(physical && ps.hdc == physical, "OS BeginPaint");
    expected[paintDepth++] = ps;
    ++begins;
    HDC dc = SyncrashBorrowPaint(window,&ps,physical);
    const bool borrowed = dc != physical;
    const bool overflow = paintDepth > _countof(paints);
    const bool interrupted = invalidate && paintDepth > 1;
    Check(dc && dc == ps.hdc && borrowed == (!overflow && !interrupted), "safe paint fallback");
    if (borrowed) {
        if (paintDepth == 1 && begins > 1)
            Check(GetPixel(dc,1,1) == RGB(14,32,55), "partial paint keeps pixels across reset");
        ps.rcPaint.left = 2345; // The game can modify its copy.
        Check(SetPixel(dc,1,1,RGB(14,32,55)) != CLR_INVALID, "paint into borrowed context");
    }
    Race race = {};
    if (invalidate && paintDepth == 1) {
        if (contend) StartContention(race);
        else dxw.ResetEmulatedDC();
    }
    if (paintDepth < targetDepth) SendMessageW(window,WM_PAINT,0,0);
    if (borrowed) Check(GetPixel(dc,1,1) == RGB(14,32,55), "live paint after nesting");
    BOOL result = FALSE;
    if (invalidate && paintDepth == 1) dxw.fullscreen = false;
    bool handled = SyncrashFinishPaint(window,&ps,result);
    if (race.worker) FinishContention(race);
    Check(handled == borrowed, "only finish a tracked paint");
    if (!handled) {
        ++physicalOnly;
        result = pEndPaint(window,&ps);
    }
    Check((result != FALSE) == !(invalidate && paintDepth == 1), "draw outcome kept across EndPaint");
    dxw.fullscreen = true;
    --paintDepth;
}

static void PaintTrials(HWND window) {
    painting = true;
    for (unsigned i=0; i<104; ++i) {
        contend = i == 102;
        invalidate = (i == 101 || contend);
        targetDepth = (i == 100) ? 10 : invalidate ? 2 : 1;
        Check(InvalidateRect(window,NULL,FALSE) != 0, "test paint request");
        SendMessageW(window,WM_PAINT,0,0);
        Check(!paintDepth && !paintCount && !drawing.depth && begins == finishes, "balanced paint");
    }
    painting = invalidate = false;
    Check(begins == 115 && physicalOnly == 4, "all paint branches exercised");
    printf("PASS %u Win32 BeginPaint/EndPaint pairs, nested depth 10, same-thread and concurrent reset, original HDC restored\n",finishes);
}

static LRESULT CALLBACK TestWindow(HWND hwnd, UINT message, WPARAM w, LPARAM l) {
    if (message == WM_PAINT && hwnd != dxw.primary) {
        PAINTSTRUCT ps = {};
        HDC hdc = BeginPaint(hwnd,&ps);
        Check(hdc && SyncrashBorrowPaint(hwnd,&ps,hdc) == hdc, "physical DC for secondary window");
        BOOL result = FALSE;
        Check(!SyncrashFinishPaint(hwnd,&ps,result) && EndPaint(hwnd,&ps), "secondary paint completed");
        return 17;
    }
    if (message == WM_PAINT && painting) { PaintWindow(hwnd); return 0; }
    if (message == WM_APP + 1) {
        ++resets;
        dxw.ResetEmulatedDC();
        return 0;
    }
    return DefWindowProcW(hwnd,message,w,l);
}

static void Draw(HWND window, bool expectDevice) {
    HDC hdc = dxw.AcquireEmulatedDC(window);
    Check(hdc && dxw.IsVirtual(hdc), "acquire DC");
    Check(SetPixel(hdc,1,1,RGB(12,65,123)) != CLR_INVALID &&
          SetPixel(hdc,63,47,RGB(33,6,103)) != CLR_INVALID, "write opposite corners");
    unsigned before = copies;
    Check(dxw.ReleaseEmulatedDC(window) != 0, "present to hidden window");
    Check(copies == before + (expectDevice ? 0 : 1), "expected rendering path");
    Check(GetPixel(hdc,63,47) == RGB(33,6,103), "source survives presentation");
}

static DWORD WINAPI SecondaryWindow(void *) {
    HWND other = CreateWindowExW(WS_EX_TOOLWINDOW,L"SyncrashOffscreenTest",L"",WS_POPUP,
        0,0,40,30,NULL,NULL,GetModuleHandleW(NULL),NULL);
    Check(other && !dxw.AcquireEmulatedDC(other), "secondary window cannot claim retained DC");
    Check(InvalidateRect(other,NULL,FALSE) && SendMessageW(other,WM_PAINT,0,0) == 17,
          "secondary WM_PAINT");
    Check(DestroyWindow(other) != FALSE, "destroy secondary window");
    return 0;
}
static void TestSecondary(HWND window, bool expectDevice) {
    HANDLE other = CreateThread(NULL,0,SecondaryWindow,NULL,0,NULL);
    DWORD code = 1;
    Check(other && WaitForSingleObject(other,5000) == WAIT_OBJECT_0 && GetExitCodeThread(other,&code) &&
        code == 0, "secondary thread drew first");
    CloseHandle(other);
    Draw(window,expectDevice);
    HBITMAP image = dxw.VirtualPic;
    SecondaryWindow(NULL);
    HDC dc = dxw.AcquireEmulatedDC(window);
    Check(dc && dxw.VirtualPic == image && GetPixel(dc,63,47) == RGB(33,6,103),
          "main image retained after second window");
    Race race = {};
    StartContention(race,false);
    Check(dxw.ReleaseEmulatedDC(window), "unrelated contention cannot suppress a frame");
    FinishContention(race);
    puts("PASS secondary window first, main/secondary/main partial drawing and competing acquire");
}

static DWORD WINAPI NativeWorker(void *data) {
    HWND window = static_cast<HWND>(data);
    HDC dc = SyncrashGetWindowDC(window);
    if (!dc || GetObjectType(dc) != OBJ_DC || WindowFromDC(dc) != window) return 1;
    BOOL released = FALSE;
    if (!SyncrashFinishDC(window,dc,released) || !released) return 2;
    return SyncrashFinishDC(window,dc,released) ? 3 : 0;
}

static void NativeFallback(HWND window, bool expectDevice) {
    Check(!SyncrashGetWindowDC(NULL), "never draw on desktop without a game window");
    HDC source = SyncrashGetWindowDC(window);
    Check(source && dxw.IsVirtual(source) && SetPixel(source,2,2,RGB(31,45,87)) != CLR_INVALID,
          "retained image before native fallback");
    HANDLE worker = CreateThread(NULL,0,NativeWorker,window,0,NULL);
    DWORD code = 1;
    Check(worker && WaitForSingleObject(worker,5000) == WAIT_OBJECT_0 && GetExitCodeThread(worker,&code) &&
        code == 0, "native window DC returned by a competing thread");
    CloseHandle(worker);

    dxw.ResetEmulatedDC();
    Check(!dxw.AcquireEmulatedDC(window), "cannot lend the interrupted memory DC");
    HDC actual[_countof(nativeLoans)] = {};
    for (unsigned i=0; i<_countof(actual); ++i) {
        actual[i] = SyncrashGetWindowDC(window);
        Check(actual[i] && WindowFromDC(actual[i]) == window && GetObjectType(actual[i]) == OBJ_DC,
              "native fallback belongs to the game window");
    }
    Check(!SyncrashGetWindowDC(window) && drawing.depth == 1, "do not overwrite an outstanding loan");
    dxw.primary = NULL;
    dxw.GDIEmulationMode = 0;
    for (HDC dc : actual) {
        BOOL released = FALSE;
        Check(SyncrashFinishDC(NULL,dc,released) && released, "release on original window after remap");
        Check(!SyncrashFinishDC(NULL,dc,released), "no duplicate fallback release");
    }
    Check(drawing.depth == 1 && GetPixel(source,2,2) == RGB(31,45,87), "fallback preserved original draw");
    BOOL result = TRUE;
    Check(SyncrashFinishDC(window,source,result) && !result && !drawing.depth, "return interrupted image");
    dxw.primary = window;
    dxw.GDIEmulationMode = GDIMODE_EMULATED;
    Draw(window,expectDevice);
    Check(GetPixel(dxw.VirtualHDC,2,2) == RGB(31,45,87), "next partial drawing preserved the image");
    for (const NativeLoan &entry : nativeLoans) Check(!entry.dc && !entry.window, "all fallbacks returned");
    puts("PASS native GetDC fallback during competing draw and reset, 8 nested DCs, remap and recovery");
}

static void ModeChange(HWND window, bool expectDevice) {
    for (int i=0; i<3; ++i) {
        HDC hdc = dxw.AcquireEmulatedDC(window);
        Check(hdc && dxw.AcquireEmulatedDC(window) == hdc, "two loans before mode switch");
        BOOL result = FALSE;
        Check(!SyncrashFinishDC(window,NULL,result) && drawing.depth == 2, "ignore unrelated release");
        Race race = {};
        if (i == 0) StartContention(race);
        if (i == 1) dxw.GDIEmulationMode = 0;
        if (i == 2) dxw.primary = NULL;
        HWND returned = i == 2 ? NULL : window;
        Check(SyncrashFinishDC(returned,hdc,result) && result && drawing.depth == 1, "return inner loan");
        Check(SyncrashFinishDC(returned,hdc,result) && !result && !drawing.depth, "return invalidated outer loan");
        if (race.worker) FinishContention(race);
        dxw.primary = window;
        dxw.GDIEmulationMode = GDIMODE_EMULATED;
        Check(ResetRequested() && !SyncrashFinishDC(window,hdc,result), "no duplicate after switch");
        Draw(window,expectDevice);
        Check(!ResetRequested(), "rendering recovered after mode switch");
    }
    puts("PASS owner release during competing reset, changed rendering mode and remapped desktop");
}

int main(int argc, char **) {
    const bool expectDevice = argc > 1;
    const bool smooth = RetainedFilterMode() == 2;
    Check(UseRetainedSource() && (!expectDevice || smooth), "expected profile");
    dxw.GDIEmulationMode = GDIMODE_EMULATED;
    dxw.fullscreen = true;
    unsigned int initial, final;
    _controlfp_s(&initial,0,0);
    WNDCLASSW wc = {};
    wc.lpfnWndProc = TestWindow;
    wc.hInstance = GetModuleHandleW(NULL);
    wc.lpszClassName = L"SyncrashOffscreenTest";
    Check(RegisterClassW(&wc) != 0, "test class");
    for (int pass=0; pass<2; ++pass) {
        HWND window = CreateWindowExW(WS_EX_TOOLWINDOW,wc.lpszClassName,L"",WS_POPUP,
            0,0,128,96,NULL,NULL,wc.hInstance,NULL);
        Check(window && !IsWindowVisible(window), "hidden window");
        dxw.primary = window;
        if (!pass) TestSecondary(window,expectDevice);
        for (int i=0; i<8; ++i) {
            Check(SetWindowPos(window,NULL,0,0,128+i,96+i,SWP_NOACTIVATE|SWP_NOZORDER) != 0, "resize");
            Draw(window,expectDevice);
            HDC dc = dxw.AcquireEmulatedDC(window);
            Check(dc && GetPixel(dc,1,1) == RGB(12,65,123), "previous partial drawing retained");
            SendMessageW(window,WM_APP+1,0,0);
            Check(ResetRequested() && SetPixel(dc,1,1,RGB(9,8,7)) != CLR_INVALID,
                  "window callback does not dispose borrowed DC");
            Check(!dxw.ReleaseEmulatedDC(window), "discard invalidated frame");
            Draw(window,expectDevice);
        }
        if (pass == 1) {
            PaintTrials(window);
            ModeChange(window,expectDevice);
            NativeFallback(window,expectDevice);
        }
        dxw.ResetEmulatedDC();
        Check(!dxw.VirtualHDC && !dxw.VirtualPic, "release resources before window destruction");
        Check(DestroyWindow(window) != 0, "window destruction");
        dxw.primary = NULL;
    }
    Check(UnregisterClassW(wc.lpszClassName,wc.hInstance) && resets == 16, "window teardown");
    _controlfp_s(&final,0,0);
    Check(initial == final, "game floating point state");
    printf("PASS %s, 2 hidden Win32 windows, 16 callback resets, 32 resize frames, FPU preserved\n",
           expectDevice ? "Direct3D 9" : (smooth ? "Direct3D unavailable / GDI fallback" : "native GDI"));
    return 0;
}
