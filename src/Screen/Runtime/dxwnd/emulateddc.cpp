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
static void DisposeFrame() {
    InterlockedExchange(&resetPending, 0);
    Presenter().Reset();
    RetainedSource().Reset();
}

// SAVELASTDC: optimized mode, if the last window handle and size didn't change,
// it is not necessary to create a new VirtualHDC and attached bitmap, you can reuse
// the last one, with the further advantage of avoiding multiple scaling to and from
// the virtual image with quality loss (see "BattleZone 1998").
// Unfortunately something is wrong with Imperialism II, so better not activate ....
#ifdef DXWND_SAVELASTDC
static HWND gLasthWnd = NULL;
static RECT gLastRect = {0,0,0,0};
#endif

HDC dxwCore::AcquireEmulatedDC(HWND hwnd)
{
	ApiName("AcquireEmulatedDC");
	HDC wdc;
	RECT WinRect = {0, 0, 0, 0};
	HGDIOBJ PrevSelection;
	BOOL ret;
    FrameScope frame;
    if (!frame.Active()) return NULL;
    if (!OwnsResources()) return NULL;
    if (ResetRequested()) {
        VirtualHDC = NULL;
        VirtualPic = NULL;
        DisposeFrame();
    }

	if(!(wdc=(*pGDIGetDC)(hwnd))){ // potential DC leakage
		OutTraceE("%s: GetDC ERROR hwnd=%#x err=%d at=%d\n", ApiRef, hwnd, GetLastError(), __LINE__);
		return NULL;
	}

	if (!(*pGetClientRect)(hwnd, &WinRect) || WinRect.right <= 0 || WinRect.bottom <= 0) {
        (*pGDIReleaseDC)(hwnd, wdc);
        return NULL;
    }
	VirtualPicRect = WinRect;
	dxw.UnmapClient(&VirtualPicRect);

    if (UseRetainedSource()) {
        const int width = dxw.GetScreenWidth(), height = dxw.GetScreenHeight();
        VirtualPicRect.left = VirtualPicRect.top = 0;
        VirtualPicRect.right = width;
        VirtualPicRect.bottom = height;
        SyncrashSurface &source = RetainedSource();
        VirtualHDC = NULL;
        VirtualPic = NULL;
        if (source.Ensure(hwnd, wdc, width, height)) {
            VirtualHDC = source.Acquire();
            if (VirtualHDC) VirtualPic = source.GetBitmap();
        }
        (*pGDIReleaseDC)(hwnd, wdc);
        return VirtualHDC;
    }

#ifdef DXWND_SAVELASTDC
	if((hwnd == gLasthWnd) && (WinRect.right == gLastRect.right) && (WinRect.bottom == gLastRect.bottom)) {
		if(!(*pGDIStretchBlt)(VirtualHDC, VirtualPicRect.left, VirtualPicRect.top, VirtualPicRect.right, VirtualPicRect.bottom, wdc, 0, 0, WinRect.right, WinRect.bottom, SRCCOPY))
			OutTraceE("%s: StretchBlt ERROR err=%d at=%d\n", ApiRef, GetLastError(), __LINE__);
		if(!(pGDIReleaseDC)(hwnd, wdc))
			OutTraceE("%s: ReleaseDC ERROR hdc=%#x err=%d at=%d\n", ApiRef, wdc, GetLastError(), __LINE__);
		return VirtualHDC;
	}
	gLasthWnd = hwnd;
	gLastRect = WinRect;
#endif

	//OutTrace("WINDOW picrect=(%d,%d)-(%d,%d)\n",
	//	VirtualPicRect.left, VirtualPicRect.top, VirtualPicRect.right, VirtualPicRect.bottom);

	OutDebugDW("%s: hwnd=%#x Desktop=%#x WinRect=(%d,%d)(%d,%d) VirtRect=(%d,%d)(%d,%d)\n",
			ApiRef, hwnd, dxw.IsDesktop(hwnd),
			WinRect.left, WinRect.top, WinRect.right, WinRect.bottom,
			VirtualPicRect.left, VirtualPicRect.top, VirtualPicRect.right, VirtualPicRect.bottom);

    // Legacy profiles use a memory DC rather than the retained DIB. A failed
    // deletion must not turn a resize into an unbounded wait in the game loop.
    if (VirtualHDC) {
        if (!DeleteDC(VirtualHDC)) {
            (*pGDIReleaseDC)(hwnd, wdc);
            return NULL;
        }
        VirtualHDC = NULL;
    }
    if (VirtualPic) {
        if (!(*pDeleteObject)(VirtualPic)) {
            (*pGDIReleaseDC)(hwnd, wdc);
            return NULL;
        }
        VirtualPic = NULL;
    }
    VirtualHDC = CreateCompatibleDC(wdc);
    VirtualPic = VirtualHDC ? CreateCompatibleBitmap(wdc, dxw.GetScreenWidth(), dxw.GetScreenHeight()) : NULL;
    PrevSelection = VirtualPic ? (*pSelectObject)(VirtualHDC, VirtualPic) : NULL;
    if (!PrevSelection || PrevSelection == HGDI_ERROR) {
        if (VirtualHDC) DeleteDC(VirtualHDC);
        if (VirtualPic) (*pDeleteObject)(VirtualPic);
        VirtualHDC = NULL;
        VirtualPic = NULL;
        (*pGDIReleaseDC)(hwnd, wdc);
        return NULL;
    }

	//OutTrace("RENEW_IMAGE hdc=%#x pic=%#x\n", VirtualHDC, VirtualPic);

	ret = (*pGDIStretchBlt)(VirtualHDC, VirtualPicRect.left, VirtualPicRect.top, VirtualPicRect.right, VirtualPicRect.bottom, wdc, 0, 0, WinRect.right, WinRect.bottom, SRCCOPY);
	_if(!ret) OutTraceE("%s: StretchBlt ERROR err=%d at=%d\n", ApiRef, GetLastError(), __LINE__);

	ret = (*pGDIReleaseDC)(hwnd, wdc);
	_if(!ret) OutTraceE("%s: ReleaseDC ERROR hdc=%#x err=%d at=%d\n", ApiRef, wdc, GetLastError(), __LINE__);

	return VirtualHDC;
}

BOOL dxwCore::ReleaseEmulatedDC(HWND hwnd)
{
	HDC wdc;
	RECT WinRect = {0, 0, 0, 0};
	BOOL ret;
	ApiName("ReleaseEmulatedDC");
	//OutTrace("RELEASE hwnd=%#x\n", hwnd);
    FrameScope frame;
    if (!frame.Active()) return FALSE;
    const bool retained = UseRetainedSource();
    if (retained && (!OwnsResources() || !VirtualHDC || !VirtualPic || ResetRequested())) return FALSE;
	if (!(*pGetClientRect)(hwnd, &WinRect) || WinRect.right <= 0 || WinRect.bottom <= 0) return FALSE;
    if (retained && RetainedFilterMode() == 2) {
        SyncrashPresenter &presenter = Presenter();
        bool drawn = presenter.Ensure(hwnd, dxw.GetScreenWidth(), dxw.GetScreenHeight(), WinRect.right, WinRect.bottom)
            && !ResetRequested() && presenter.Draw((HBITMAP)VirtualPic)
            && !ResetRequested() && presenter.Present();
        // An event may invalidate the frame during any call above. The next
        // acquisition on the owner thread rebuilds it after the callback exits.
        if (ResetRequested()) return FALSE;
        if (drawn) return TRUE;
    }

	OutDebugDW("%s: hwnd=%#x Desktop=%#x WinRect=(%d,%d)(%d,%d) VirtRect=(%d,%d)(%d,%d)\n",
		ApiRef, hwnd, dxw.IsDesktop(hwnd),
		WinRect.left, WinRect.top, WinRect.right, WinRect.bottom,
		VirtualPicRect.left, VirtualPicRect.top, VirtualPicRect.right, VirtualPicRect.bottom);

	if(!(wdc=(*pGDIGetDC)(hwnd))) { // potential DC leakage
		OutTraceE("%s: GetDC ERROR err=%d at=%d\n", ApiRef, GetLastError(), __LINE__);
		return FALSE;
	}
	if(dxw.dwFlags15 & FORCEHALFTONE) {
		ret=SetStretchBltMode(wdc, HALFTONE);
		_if((!ret) || (ret==ERROR_INVALID_PARAMETER))
			OutTraceE("%s: SetStretchBltMode ERROR err=%d\n", ApiRef, GetLastError());
	}

    int previousMode = 0;
    POINT previousOrigin = {0, 0};
    BOOL originSaved = FALSE;
    if (retained) {
        // Filtering affects presentation only; never copy the scaled output back.
        previousMode = SetStretchBltMode(wdc, RetainedFilterMode() == 1 ? HALFTONE : COLORONCOLOR);
        if (RetainedFilterMode() == 1) originSaved = SetBrushOrgEx(wdc, 0, 0, &previousOrigin);
    }

	ret = (*pGDIStretchBlt)(wdc, 0, 0, WinRect.right, WinRect.bottom, VirtualHDC, 0, 0, VirtualPicRect.right, VirtualPicRect.bottom, SRCCOPY);
	_if(!ret) OutTraceE("%s: StretchBlt ERROR err=%d at=%d\n", ApiRef, GetLastError(), __LINE__);
    if (previousMode) SetStretchBltMode(wdc, previousMode);
    if (originSaved) SetBrushOrgEx(wdc, previousOrigin.x, previousOrigin.y, NULL);

    BOOL released = (*pGDIReleaseDC)(hwnd, wdc);
    _if(!released) OutTraceE("%s: ReleaseDC ERROR hdc=%#x err=%d\n", ApiRef, wdc, GetLastError());
    return ret && released && !ResetRequested();
}

void dxwCore::ResetEmulatedDC()
{
    InterlockedExchange(&resetPending, 1);
    FrameScope frame;
    if (!frame.Active() || !OwnsResources()) return;
    VirtualHDC = NULL;
    VirtualPic = NULL;
    DisposeFrame();
}

BOOL dxwCore::IsVirtual(HDC hdc)
{
    return hdc && (hdc == VirtualHDC) && (GDIEmulationMode == GDIMODE_EMULATED);
}
