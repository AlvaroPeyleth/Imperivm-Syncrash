// Syncrash, 2026-12-26. Based on the bundled DxWnd 2.06.15 GDI presenter, GPL-3.0.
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
static volatile LONG frameBusy;
static volatile LONG resetPending;
class FrameScope {
    bool entered;
    FrameScope(const FrameScope &) = delete;
    FrameScope &operator=(const FrameScope &) = delete;
public:
    FrameScope() : entered(InterlockedCompareExchange(&frameBusy, 1, 0) == 0) {}
    ~FrameScope() { if (entered) InterlockedExchange(&frameBusy, 0); }
    bool Active() const { return entered; }
};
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

static void DisposeFrame() {
    InterlockedExchange(&resetPending, 0);
    Presenter().Reset();
    RetainedSource().Reset();
    if (!classic.Reset()) InterlockedExchange(&resetPending, 1);
}

HDC dxwCore::AcquireEmulatedDC(HWND hwnd)
{
    FrameScope frame;
    if (!frame.Active() || !OwnsResources()) return NULL;
    if (drawing.depth) {
        if (ResetRequested() || !drawing.Matches(hwnd) || drawing.depth == UINT_MAX) return NULL;
        ++drawing.depth;
        return VirtualHDC;
    }
    if (ResetRequested()) {
        VirtualHDC = NULL;
        VirtualPic = NULL;
        DisposeFrame();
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
    if (--drawing.depth) return TRUE;
    BOOL drawn = PresentFrame(hwnd, VirtualHDC, (HBITMAP)VirtualPic, VirtualPicRect);
    if (drawing.temporary) {
        VirtualHDC = NULL;
        VirtualPic = NULL;
        DisposeFrame();
    }
    return drawn;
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
