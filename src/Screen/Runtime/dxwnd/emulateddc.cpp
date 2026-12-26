// Syncrash, 2026-12-27. Based on the bundled DxWnd 2.06.15 GDI presenter, GPL-3.0.
#ifndef SYNCRASH_RUNTIME_TEST
#define _CRT_SECURE_NO_WARNINGS
#define _COMPONENT "dxwCore"

#include <stdio.h>
#include "dxwnd.h"
#include "dxwcore.hpp"
#include "syslibs.h"
#include "dxhelper.h"
#include "resource.h"
#endif
#include "syncrash_surface.h"
#include "syncrash_presenter.h"

static SyncrashSurface &RetainedSource() { static SyncrashSurface surface; return surface; }
static SyncrashPresenter &Presenter() { static SyncrashPresenter presenter; return presenter; }
static bool UseRetainedSource() {
    static int enabled = GetPrivateProfileIntA("syncrash", "retainedsource", 0, ".\\dxwnd.dxw");
    return enabled != 0;
}
static int RetainedFilterMode() {
    static int enabled = GetPrivateProfileIntA("syncrash", "retainedfilter", 0, ".\\dxwnd.dxw");
    return enabled >= 0 && enabled <= 2 ? enabled : 0;
}

// DxWnd uses one retained bitmap for the whole process. Direct3D can send
// window messages while creating, presenting or releasing a device. Never
// block inside such a callback, and never dispose the bitmap under a copy.
static volatile LONG resetPending;
static bool ResetRequested() {
    return InterlockedCompareExchange(&resetPending, 0, 0) != 0;
}
static bool OwnsResources() {
    return RetainedSource().OnOwnerThread() && Presenter().OnOwnerThread();
}

// The game can keep drawing between GetDC/BeginPaint and ReleaseDC/EndPaint.
// FrameScope protects individual calls, while these fields cover that interval.
struct DrawingUse {
    HWND window;
    DWORD thread;
    unsigned depth;
    bool temporary;

    bool Matches(HWND target) const {
        return depth && window == target && thread == GetCurrentThreadId();
    }
    void Begin(HWND target) {
        window = target;
        thread = GetCurrentThreadId();
        depth = 1;
        // A worker can render the first GDI frame without claiming the
        // process-wide DC or a Direct3D device after the worker exits.
        temporary = GetWindowThreadProcessId(target, NULL) != thread;
    }
};
static DrawingUse drawing;

// An individual call can be reentered by a driver. A returned DC can also
// be borrowed across calls. Keep the owner reserved until its last return,
// so a competing reset cannot make the owner lose that return. Foreign
// threads only set resetPending and never wait for the owner.
static volatile LONG frameOwner;
static thread_local bool inFrameCall;
class FrameScope {
    bool entered;
    FrameScope(const FrameScope &) = delete;
    FrameScope &operator=(const FrameScope &) = delete;
public:
    FrameScope() : entered(false) {
        if (inFrameCall) return;
        const LONG self = static_cast<LONG>(GetCurrentThreadId());
        const LONG previous = InterlockedCompareExchange(&frameOwner, self, 0);
        if (previous && previous != self) return;
        inFrameCall = entered = true;
    }
    ~FrameScope() {
        if (!entered) return;
        if (!drawing.depth) InterlockedExchange(&frameOwner, 0);
        inFrameCall = false;
    }
    bool Active() const { return entered; }
};

// The classic profile owns a memory DC and a bitmap, separate from the DIB.
// Delete the DC before its selected bitmap. Keep failed deletes for a later
// attempt, without spinning or overwriting a still-owned handle.
struct ClassicSource {
    HDC dc;
    HBITMAP bitmap;
    bool Reset() {
        if (dc && !DeleteDC(dc)) return false;
        dc = NULL;
        if (bitmap && !(*pDeleteObject)(bitmap)) return false;
        bitmap = NULL;
        return true;
    }
    bool Create(HDC wdc, int width, int height) {
        if (!Reset() || width <= 0 || height <= 0 || width > 4096 || height > 4096) return false;
        dc = CreateCompatibleDC(wdc);
        bitmap = dc ? CreateCompatibleBitmap(wdc, width, height) : NULL;
        HGDIOBJ previous = bitmap ? (*pSelectObject)(dc, bitmap) : NULL;
        if (!previous || previous == HGDI_ERROR) {
            Reset();
            return false;
        }
        return true;
    }
};
static ClassicSource classic;

static void DisposeFrame(bool keepPixels = false) {
    InterlockedExchange(&resetPending, 0);
    Presenter().Reset();
    if (!keepPixels) RetainedSource().Reset();
    if (!classic.Reset()) InterlockedExchange(&resetPending, 1);
}

HDC dxwCore::AcquireEmulatedDC(HWND hwnd)
{
    FrameScope frame;
    if (!frame.Active() || !hwnd || hwnd != dxw.GethWnd() || !OwnsResources()) return NULL;
    if (drawing.depth) {
        if (ResetRequested() || !drawing.Matches(hwnd) || drawing.depth == UINT_MAX) return NULL;
        ++drawing.depth;
        return VirtualHDC;
    }
    if (ResetRequested()) {
        VirtualHDC = NULL;
        VirtualPic = NULL;
        // The next partial update still needs undamaged pixels. Ensure will
        // discard the DIB if the primary window or source dimensions changed.
        DisposeFrame(true);
        if (ResetRequested()) return NULL;
    }

    RECT client = {};
    if (!(*pGetClientRect)(hwnd, &client) || client.right <= 0 || client.bottom <= 0) return NULL;
    HDC wdc = (*pGDIGetDC)(hwnd);
    if (!wdc) return NULL;
    const int width = dxw.GetScreenWidth(), height = dxw.GetScreenHeight();
    VirtualHDC = NULL;
    VirtualPic = NULL;
    if (UseRetainedSource()) {
        VirtualPicRect.left = VirtualPicRect.top = 0;
        VirtualPicRect.right = width;
        VirtualPicRect.bottom = height;
        SyncrashSurface &source = RetainedSource();
        if (source.Ensure(hwnd, wdc, width, height)) {
            VirtualHDC = source.Acquire();
            if (VirtualHDC) VirtualPic = source.GetBitmap();
        }
    } else {
        VirtualPicRect = client;
        dxw.UnmapClient(&VirtualPicRect);
        if (classic.Create(wdc, width, height)) {
            if ((*pGDIStretchBlt)(classic.dc, VirtualPicRect.left, VirtualPicRect.top,
                VirtualPicRect.right, VirtualPicRect.bottom, wdc, 0, 0, client.right, client.bottom, SRCCOPY)) {
                VirtualHDC = classic.dc;
                VirtualPic = classic.bitmap;
            } else {
                classic.Reset();
            }
        }
    }
    (*pGDIReleaseDC)(hwnd, wdc);
    if (VirtualHDC) drawing.Begin(hwnd);
    return VirtualHDC;
}

static BOOL PresentFrame(HWND hwnd, HDC source, HBITMAP image, const RECT &rect)
{
    RECT client = {};
    if (ResetRequested() || !source || !image || !(*pGetClientRect)(hwnd, &client) ||
        client.right <= 0 || client.bottom <= 0) return FALSE;
    const bool retained = UseRetainedSource();
    if (retained && RetainedFilterMode() == 2 && !drawing.temporary) {
        SyncrashPresenter &presenter = Presenter();
        const bool drawn = presenter.Ensure(hwnd, dxw.GetScreenWidth(), dxw.GetScreenHeight(),
            client.right, client.bottom) && !ResetRequested() && presenter.Draw(image) &&
            !ResetRequested() && presenter.Present();
        // Some drivers deliver a display change on every CreateDevice. Drain
        // the reset on the next acquisition and allow GDI to make progress.
        if (ResetRequested()) {
            presenter.PauseRetry();
            return FALSE;
        }
        if (drawn) return TRUE;
    }
    HDC wdc = (*pGDIGetDC)(hwnd);
    if (!wdc) return FALSE;
    int previousMode = 0;
    POINT previousOrigin = {};
    BOOL originSaved = FALSE;
    if (retained || (dxw.dwFlags15 & FORCEHALFTONE)) {
        const bool smooth = !retained || RetainedFilterMode() == 1;
        previousMode = SetStretchBltMode(wdc, smooth ? HALFTONE : COLORONCOLOR);
        if (smooth) originSaved = SetBrushOrgEx(wdc, 0, 0, &previousOrigin);
    }
    BOOL drawn = (*pGDIStretchBlt)(wdc, 0, 0, client.right, client.bottom, source,
        0, 0, rect.right, rect.bottom, SRCCOPY);
    if (previousMode) SetStretchBltMode(wdc, previousMode);
    if (originSaved) SetBrushOrgEx(wdc, previousOrigin.x, previousOrigin.y, NULL);
    BOOL released = (*pGDIReleaseDC)(hwnd, wdc);
    return drawn && released && !ResetRequested();
}

BOOL dxwCore::ReleaseEmulatedDC(HWND hwnd)
{
    FrameScope frame;
    if (!frame.Active() || !drawing.Matches(hwnd) || !OwnsResources()) return FALSE;
    if (hwnd != dxw.GethWnd() || dxw.GDIEmulationMode != GDIMODE_EMULATED)
        InterlockedExchange(&resetPending, 1);
    if (--drawing.depth) return TRUE;
    BOOL drawn = PresentFrame(hwnd, VirtualHDC, (HBITMAP)VirtualPic, VirtualPicRect);
    if (drawing.temporary) {
        VirtualHDC = NULL;
        VirtualPic = NULL;
        DisposeFrame();
    }
    return drawn;
}

// An interrupted or competing GetDC must not be handed a memory DC already
// in use. Try the window's native DC instead. Keep fallback loans separate
// from the retained image, even across a remap of the desktop. ReleaseDC
// must run on the calling thread. Never substitute the desktop for a lost HWND.
struct NativeLoan {
    HWND window;
    HDC dc;
};
static thread_local NativeLoan nativeLoans[8];

HDC SyncrashGetWindowDC(HWND window) {
    if (!window) return NULL;
    if (window != dxw.GethWnd()) return (*pGDIGetDC)(window);
    HDC surface = dxw.AcquireEmulatedDC(window);
    if (surface) return surface;
    for (NativeLoan &entry : nativeLoans) {
        if (entry.window) continue;
        entry.window = window;
        entry.dc = (*pGDIGetDC)(window);
        if (!entry.dc) entry.window = NULL;
        return entry.dc;
    }
    return NULL;
}

// Route a DC by its outstanding loan before consulting the current rendering
// mode. A mode change or remapped desktop must not strand the old window's DC.
bool SyncrashFinishDC(HWND window, HDC dc, BOOL &result) {
    if (!dc) return false;
    for (NativeLoan &entry : nativeLoans) {
        if (entry.dc != dc || (entry.window != window && !dxw.IsRealDesktop(window))) continue;
        const HWND original = entry.window;
        entry = NativeLoan{};
        result = (*pGDIReleaseDC)(original, dc);
        return true;
    }
    if (inFrameCall || InterlockedCompareExchange(&frameOwner, 0, 0) !=
        static_cast<LONG>(GetCurrentThreadId()) || !drawing.depth || dc != dxw.VirtualHDC) return false;
    if (window != drawing.window && !dxw.IsRealDesktop(window)) return false;
    result = dxw.ReleaseEmulatedDC(drawing.window);
    return true;
}

void dxwCore::ResetEmulatedDC()
{
    InterlockedExchange(&resetPending, 1);
    FrameScope frame;
    if (!frame.Active() || drawing.depth || !OwnsResources()) return;
    VirtualHDC = NULL;
    VirtualPic = NULL;
    DisposeFrame();
}

BOOL dxwCore::IsVirtual(HDC hdc)
{
    return hdc && (hdc == VirtualHDC) && (GDIEmulationMode == GDIMODE_EMULATED);
}
