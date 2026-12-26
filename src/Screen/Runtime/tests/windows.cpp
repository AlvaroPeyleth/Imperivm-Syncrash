// Syncrash, 2026-12-26. Integration test of the DxWnd overlay, GPL-3.0.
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
    HWND GethWnd() { return NULL; }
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
static bool invalidate, painting;
static BOOL pEndPaint(HWND window, const PAINTSTRUCT *paint) {
    Check(paintDepth && !memcmp(&expected[paintDepth-1],paint,sizeof(*paint)), "original Windows paint data");
    Check(EndPaint(window,paint) != FALSE, "OS EndPaint");
    ++finishes;
    return TRUE;
}
#include "syncrash_paint.h"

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
        ps.rcPaint.left = 2345; // The game can modify its copy.
        Check(SetPixel(dc,1,1,RGB(14,32,55)) != CLR_INVALID, "paint into borrowed context");
    }
    if (invalidate && paintDepth == 1) dxw.ResetEmulatedDC();
    if (paintDepth < targetDepth) SendMessageW(window,WM_PAINT,0,0);
    if (borrowed) Check(GetPixel(dc,1,1) == RGB(14,32,55), "live paint after nesting");
    BOOL result = FALSE;
    if (invalidate && paintDepth == 1) dxw.fullscreen = false;
    bool handled = SyncrashFinishPaint(window,&ps,result);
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
    for (unsigned i=0; i<102; ++i) {
        targetDepth = (i == 100) ? 10 : (i == 101) ? 2 : 1;
        invalidate = i == 101;
        Check(InvalidateRect(window,NULL,FALSE) != 0, "test paint request");
        SendMessageW(window,WM_PAINT,0,0);
        Check(!paintDepth && !paintCount && !drawing.depth && begins == finishes, "balanced paint");
    }
    painting = invalidate = false;
    Check(begins == 112 && physicalOnly == 3, "all paint branches exercised");
    printf("PASS %u Win32 BeginPaint/EndPaint pairs, nested depth 10, reset during paint, original HDC restored\n",finishes);
}

static LRESULT CALLBACK TestWindow(HWND hwnd, UINT message, WPARAM w, LPARAM l) {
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
        if (pass == 1) PaintTrials(window);
        dxw.ResetEmulatedDC();
        Check(!dxw.VirtualHDC && !dxw.VirtualPic, "release resources before window destruction");
        Check(DestroyWindow(window) != 0, "window destruction");
    }
    Check(UnregisterClassW(wc.lpszClassName,wc.hInstance) && resets == 16, "window teardown");
    _controlfp_s(&final,0,0);
    Check(initial == final, "game floating point state");
    printf("PASS %s, 2 hidden Win32 windows, 16 callback resets, 32 frames, FPU preserved\n",
           expectDevice ? "Direct3D 9" : (smooth ? "Direct3D unavailable / GDI fallback" : "native GDI"));
    return 0;
}
