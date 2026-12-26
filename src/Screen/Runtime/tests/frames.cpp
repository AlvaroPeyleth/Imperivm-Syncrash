// Syncrash, 2026-12-26. Native runtime regression tests under the DxWnd GPL-3.0.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d9.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <limits.h>

static void Check(bool ok, const char *what) {
    if (!ok) {
        fprintf(stderr, "FAIL frame: %s\n", what);
        exit(1);
    }
}

enum Failure {
    Healthy, ApiUnavailable, DeviceLost, TextureLost, SetupError, CooperativeError,
    LockError, NoPixels, NegativePitch, ShortPitch, HugePitch, UnlockError,
    BindError, BeginError, DrawError, EndError, PresentError
};
enum Callback { None, InCreate, InLock, InPresent, OnTexture, OnDevice, OnApi };
static Failure failure;
static Callback callback;
static bool callbackRan, wrongWindowThread, stretchFails, releaseFails;
static DWORD now = 100, mainThread;
static unsigned created[3], retired[3], lockCount, unlockCount, scenes, ends, presents, fallbacks, acquired, released;
static HWND window = reinterpret_cast<HWND>(1);
static HWND primary = window;
static int clientWidth = 6, clientHeight = 4;
static BYTE upload[128];
static void Reenter(Callback point);
static DWORD Tick() { return now; }
static DWORD WindowThread(HWND, LPDWORD) { return mainThread + (wrongWindowThread ? 1 : 0); }
static void Retire(int slot, Callback point) {
    Check(GetCurrentThreadId() == mainThread, "final release ran outside owner thread");
    ++retired[slot];
    Reenter(point);
}

// No driver or GPU needed. The real presenter calls these deterministic
// substitutes, including the reentrant callback from each final Release.
struct Texture {
    HRESULT LockRect(UINT, D3DLOCKED_RECT *rect, const RECT *, DWORD) {
        if (failure == LockError) return D3DERR_DEVICELOST;
        ++lockCount;
        rect->pBits = failure == NoPixels ? NULL : upload;
        rect->Pitch = failure == NegativePitch ? -16 : failure == ShortPitch ? 7 :
            failure == HugePitch ? INT_MAX : 16;
        Reenter(InLock);
        return S_OK;
    }
    HRESULT UnlockRect(UINT) { ++unlockCount; return failure == UnlockError ? E_FAIL : S_OK; }
    void Release() { Retire(0, OnTexture); }
} textureObject;

struct Device {
    HRESULT TestCooperativeLevel() { return failure == CooperativeError ? D3DERR_DEVICELOST : S_OK; }
    HRESULT CreateTexture(UINT,UINT,UINT,DWORD,D3DFORMAT,D3DPOOL,Texture **out,HANDLE *) {
        if (failure == TextureLost) return E_OUTOFMEMORY;
        ++created[0]; *out = &textureObject; return S_OK;
    }
    HRESULT SetRenderState(...) { return failure == SetupError ? E_FAIL : S_OK; }
    HRESULT SetSamplerState(...) { return S_OK; }
    HRESULT SetTextureStageState(...) { return S_OK; }
    HRESULT SetFVF(...) { return S_OK; }
    HRESULT SetTexture(...) { return failure == BindError ? E_FAIL : S_OK; }
    HRESULT BeginScene() { if (failure == BeginError) return E_FAIL; ++scenes; return S_OK; }
    HRESULT DrawPrimitiveUP(...) { return failure == DrawError ? E_FAIL : S_OK; }
    HRESULT EndScene() { ++ends; return failure == EndError ? E_FAIL : S_OK; }
    HRESULT Present(...) {
        ++presents;
        Reenter(InPresent);
        return failure == PresentError ? D3DERR_DEVICELOST : S_OK;
    }
    HRESULT GetBackBuffer(...) { return E_NOTIMPL; }
    HRESULT CreateOffscreenPlainSurface(...) { return E_NOTIMPL; }
    HRESULT GetRenderTargetData(...) { return E_NOTIMPL; }
    void Release() { Retire(1, OnDevice); }
} deviceObject;

struct Api {
    HRESULT CreateDevice(UINT, D3DDEVTYPE, HWND, DWORD flags, D3DPRESENT_PARAMETERS *pp, Device **out) {
        Check(pp->Windowed && (flags & D3DCREATE_FPU_PRESERVE), "windowed / floating point flags");
        if (failure == DeviceLost) return D3DERR_DEVICELOST;
        ++created[1]; *out = &deviceObject;
        Reenter(InCreate);
        return S_OK;
    }
    void Release() { Retire(2, OnApi); }
} apiObject;
static Api *WINAPI NewApi(UINT) {
    if (failure == ApiUnavailable) return NULL;
    ++created[2]; return &apiObject;
}
static HMODULE FakeModule(LPCWSTR) { return GetModuleHandleW(NULL); }
static FARPROC FakeProc(HMODULE, LPCSTR) { return reinterpret_cast<FARPROC>(NewApi); }

#define IDirect3D9 Api
#define IDirect3DDevice9 Device
#define IDirect3DTexture9 Texture
#define LoadLibraryW FakeModule
#define GetProcAddress FakeProc
#define GetTickCount Tick
#define GetWindowThreadProcessId WindowThread
#include "syncrash_presenter.h"
#undef GetWindowThreadProcessId
#undef GetTickCount
#undef GetProcAddress
#undef LoadLibraryW
#undef IDirect3DTexture9
#undef IDirect3DDevice9
#undef IDirect3D9

// The same emulateddc.cpp is compiled into DxWnd. Only its external services
// are substituted. The retained bitmap, SaveDC/RestoreDC and GDI are real.
#define SYNCRASH_RUNTIME_TEST 1
#define ApiName(x)
#define OutDebugDW(...)
#define OutTraceE(...) ((void)0)
#define _if if
#define FORCEHALFTONE 1
#define GDIMODE_EMULATED 1
struct dxwCore {
    HDC VirtualHDC;
    HBITMAP VirtualPic;
    RECT VirtualPicRect;
    DWORD dwFlags15;
    int GDIEmulationMode;
    bool IsRealDesktop(HWND hwnd) { return !hwnd; }
    HWND GethWnd() { return primary; }
    int GetScreenWidth() { return 2; }
    int GetScreenHeight() { return 2; }
    void UnmapClient(RECT *) {}
    HDC AcquireEmulatedDC(HWND);
    BOOL ReleaseEmulatedDC(HWND);
    void ResetEmulatedDC();
    BOOL IsVirtual(HDC);
} dxw;
static HDC pGDIGetDC(HWND) { ++acquired; return GetDC(NULL); }
static int pGDIReleaseDC(HWND, HDC dc) { ++released; return ReleaseDC(NULL, dc) && !releaseFails; }
static BOOL pGetClientRect(HWND, RECT *rect) { *rect = RECT{0,0,clientWidth,clientHeight}; return TRUE; }
static bool UseRetainedForTest = true;
static BOOL pGDIStretchBlt(HDC,int,int,int,int,HDC src,int,int,int w,int h,DWORD) {
    ++fallbacks;
    Check(src && ((w == 2 && h == 2) || (!UseRetainedForTest && w == clientWidth && h == clientHeight)),
          "fallback source dimensions");
    return !stretchFails;
}
static auto pSelectObject = &SelectObject;
static auto pDeleteObject = &DeleteObject;
#ifdef SYNCRASH_PREVIOUS
static auto pSleep = &Sleep;
#undef _CRT_SECURE_NO_WARNINGS
#endif
static HDC lastDeleted;
static BOOL TrackDeleteDC(HDC dc) {
    if (!DeleteDC(dc)) return FALSE;
    lastDeleted = dc;
    return TRUE;
}
#define DeleteDC TrackDeleteDC
#define GetWindowThreadProcessId WindowThread
#include "emulateddc.cpp"
#undef DeleteDC
#undef GetWindowThreadProcessId

static void Reenter(Callback point) {
    if (point != callback || callbackRan) return;
    callbackRan = true;
    if (point >= OnTexture) {
        Presenter().Reset();
        return;
    }
#ifndef SYNCRASH_PREVIOUS
    const unsigned before = retired[0] + retired[1] + retired[2];
    dxw.ResetEmulatedDC();
    Check(!dxw.AcquireEmulatedDC(window) && !dxw.ReleaseEmulatedDC(window), "nested frame must be declined");
    Check(before == retired[0] + retired[1] + retired[2], "no resource released inside frame");
#endif
}

static void ReleaseTest(Callback point) {
    Check(Presenter().Ensure(window,2,2,6,4), "create for reentrancy test");
    callback = point; callbackRan = false;
    Presenter().Reset();
    Check(callbackRan, "nested reset was exercised");
    callback = None;
}

static void Classic(int cycles) {
    UseRetainedForTest = false;
    Check(WritePrivateProfileStringA("syncrash", "retainedsource", "0", ".\\dxwnd.dxw") != 0, "classic fixture");
    Check(!UseRetainedSource(), "classic mode selected");
    for (int i = 0; i < cycles; ++i) {
        HDC hdc = dxw.AcquireEmulatedDC(window);
        Check(hdc && GetObjectType(hdc) == OBJ_MEMDC, "classic DC created");
        Check(SetPixel(hdc,1,1,RGB(34,56,78)) != CLR_INVALID, "classic bitmap drawing");
        Check(dxw.ReleaseEmulatedDC(window) != 0, "classic draw");
        dxw.ResetEmulatedDC();
        Check(!dxw.VirtualHDC && !dxw.VirtualPic, "classic aliases cleared");
    }
    GdiFlush();
}
static DWORD Objects() { return GetGuiResources(GetCurrentProcess(), GR_GDIOBJECTS); }

#ifdef SYNCRASH_PREVIOUS
int main(int argc, char **) {
    mainThread = GetCurrentThreadId();
    if (argc > 1) {
        Classic(1);
        const DWORD before = Objects();
        Classic(32);
        const DWORD after = Objects();
        printf("BASELINE classic reset: %lu extra GDI objects after 32 cycles\n", after - before);
        Check(after >= before + 32, "original reset leaked at least one GDI object per cycle");
        return 0;
    }
    HDC pending = dxw.AcquireEmulatedDC(window);
    Check(pending && GetObjectType(pending) == OBJ_MEMDC, "baseline valid original handle");
    dxw.ResetEmulatedDC();
    Check(lastDeleted == pending && !RetainedSource().GetDC() && !dxw.VirtualHDC, "original reset deleted the borrowed DC");
    puts("BASELINE display reset invalidates the borrowed HDC before release");
    ReleaseTest(OnDevice);
    Check(retired[0] == 2 && retired[1] == 2 && retired[2] == 1, "expected original duplicate release");
    puts("BASELINE nested device callback: texture=2 device=2 API=1 (mock resources)");
    return 0;
}
#else
static void Balanced() {
    for (int i=0; i<3; ++i) Check(created[i] == retired[i], "resource leak or duplicate release");
    Check(lockCount == unlockCount && scenes == ends, "unbalanced lock or scene");
    Check(acquired == released, "output DC leak");
}
static void Acquire() {
    HDC dc = dxw.AcquireEmulatedDC(window);
    Check(dc && dxw.IsVirtual(dc), "retained context");
    Check(SetPixel(dc,0,0,RGB(90,50,20)) != CLR_INVALID &&
          SetPixel(dc,1,0,RGB(21,51,91)) != CLR_INVALID &&
          SetPixel(dc,0,1,RGB(22,52,92)) != CLR_INVALID &&
          SetPixel(dc,1,1,RGB(23,53,93)) != CLR_INVALID, "GDI source");
}
static BOOL Frame() { Acquire(); return dxw.ReleaseEmulatedDC(window); }
static void Clean() {
    callback = None; failure = Healthy; wrongWindowThread = stretchFails = releaseFails = false;
    dxw.ResetEmulatedDC();
    Check(!dxw.VirtualHDC && !dxw.VirtualPic && !dxw.IsVirtual(NULL), "reset aliases");
    Balanced();
    now += 1100;
}
static void Recover(Failure fault) {
    Clean();
    const unsigned startFallback = fallbacks;
    if (fault == CooperativeError) Check(Frame(), "first healthy frame");
    failure = fault;
    memset(upload, 0x5a, sizeof(upload));
    Check(Frame() && fallbacks == startFallback+1, "failed GPU frame must fall back once");
    Check(FAILED(Presenter().lastResult), "keep the failing HRESULT");
    if (fault >= NoPixels && fault <= HugePitch) {
        for (BYTE pixel : upload) Check(pixel == 0x5a, "rejected layout must not be written");
    }
    Balanced();
    failure = Healthy;
    const unsigned attempts = created[2];
    now += 999;
    Check(Frame() && fallbacks == startFallback+2 && created[2] == attempts, "bounded retry");
    ++now;
    Check(Frame() && fallbacks == startFallback+2 && created[2] == attempts+1, "recover after delay");
    const BYTE bgr[4][3] = {{20,50,90},{91,51,21},{92,52,22},{93,53,23}};
    for (int i=0; i<4; ++i)
        Check(!memcmp(upload + (i/2)*16 + (i%2)*4, bgr[i], 3), "two rows copied in BGR order");
    for (int i=0; i<sizeof(upload); ++i) {
        if (i%16 >= 8 || i >= 32) Check(upload[i] == 0x5a, "row padding and tail unchanged");
    }
}
static DWORD WINAPI OtherThread(void *) {
    dxw.ResetEmulatedDC();
    return dxw.AcquireEmulatedDC(window) || dxw.ReleaseEmulatedDC(window) ? 1 : 0;
}
static void CrossThread() {
    Clean();
    Check(Frame(), "frame before thread handoff");
    unsigned before = retired[0];
    HANDLE other = CreateThread(NULL,0,OtherThread,NULL,0,NULL);
    Check(other && WaitForSingleObject(other, 5000) == WAIT_OBJECT_0, "nonblocking foreign reset");
    DWORD result = 1;
    Check(GetExitCodeThread(other,&result) && result == 0, "foreign thread declined");
    CloseHandle(other);
    Check(retired[0] == before && ResetRequested(), "reset deferred to owner");
    Check(Frame() && retired[0] == before+1, "owner completed deferred reset");
    Clean();
    wrongWindowThread = true;
    unsigned previous = fallbacks;
    Check(Frame() && fallbacks == previous+1, "no Direct3D creation outside window thread");
    Clean();
}
static void Interrupt(Callback point) {
    Clean();
    callback = point; callbackRan = false;
    Check(!Frame() && callbackRan && ResetRequested(), "nested reset cancels obsolete frame");
    callback = None;
    const unsigned before = retired[0];
    Check(Frame() && retired[0] == before+1 && !ResetRequested(), "rebuild after nested reset");
    Clean();
}
static DWORD WINAPI FirstWorker(void *) {
    HDC dc = dxw.AcquireEmulatedDC(window);
    if (!dc || SetPixel(dc,1,1,RGB(2,7,9)) == CLR_INVALID) return 1;
    return dxw.ReleaseEmulatedDC(window) ? 0 : 2;
}
static void FirstFrameOffThread() {
    Clean();
    const unsigned before = created[1], gdi = fallbacks;
    HANDLE worker = CreateThread(NULL,0,FirstWorker,NULL,0,NULL);
    DWORD result = 1;
    Check(worker && WaitForSingleObject(worker,5000) == WAIT_OBJECT_0 &&
        GetExitCodeThread(worker,&result) && result == 0, "first worker returned GDI frame");
    CloseHandle(worker);
    Check(fallbacks == gdi+1 && created[1] == before, "worker avoided Direct3D");
    dxw.ResetEmulatedDC();
    Check(Frame() && created[1] == before+1, "window thread owns next frame");
    Clean();
}
static void BorrowedDC() {
    Clean();
    const HWND second = reinterpret_cast<HWND>(2);
    HDC dc = dxw.AcquireEmulatedDC(window);
    lastDeleted = NULL;
    Check(dc && MoveToEx(dc,7,9,NULL), "outer acquisition");
    Check(dxw.AcquireEmulatedDC(window) == dc, "nested acquisition shares the DC");
    POINT point = {};
    Check(GetCurrentPositionEx(dc,&point) && point.x == 7 && point.y == 9, "no premature restore");
    Check(!dxw.AcquireEmulatedDC(second) && !dxw.ReleaseEmulatedDC(second), "foreign window cannot consume DC");
    Check(dxw.ReleaseEmulatedDC(window), "inner release");
    dxw.ResetEmulatedDC();
    dxw.ResetEmulatedDC();
    Check(ResetRequested() && !dxw.AcquireEmulatedDC(window), "pending reset blocks new acquisitions");
    Check(lastDeleted == NULL && GetObjectType(dc) == OBJ_MEMDC && dxw.IsVirtual(dc) &&
        SetPixel(dc,1,0,RGB(8,19,23)) != CLR_INVALID, "borrowed DC survives reset");
    Check(!dxw.ReleaseEmulatedDC(window), "discard invalidated frame on final release");
    Check(!dxw.ReleaseEmulatedDC(window), "duplicate release rejected");
    primary = second;
    Check(dxw.AcquireEmulatedDC(second) && dxw.ReleaseEmulatedDC(second), "rebuild for new window");
    Check(!ResetRequested(), "reset drained");
    primary = window;
    Check(Frame(), "return to first window");
    Clean();
}
static void RepeatedInvalidation() {
    Clean();
    const unsigned devices = created[1], gdi = fallbacks, submissions = presents;
    callback = InCreate;
    for (unsigned i=0; i<100; ++i) {
        callbackRan = false;
        const BOOL drawn = Frame();
        if (i==0) Check(!drawn && callbackRan, "first creation invalidated");
        else Check(drawn && !callbackRan, "GDI makes progress during repeated invalidation");
        now += 10;
    }
    Check(fallbacks == gdi+99 && created[1] == devices+1 && presents == submissions, "bounded recreation");
    callback = None;
    Check(Frame() && created[1] == devices+2 && presents == submissions+1, "GPU recovery after invalidation");
    Clean();
}
static void TestGdiFailures() {
    Clean();
    failure = PresentError;
    stretchFails = true;
    Check(!Frame(), "ReleaseDC must not hide failed StretchBlt");
    stretchFails = false;
    releaseFails = true;
    Check(!Frame(), "output release failure");
    Clean();
    clientHeight = 0;
    Check(!dxw.AcquireEmulatedDC(window) && !dxw.ReleaseEmulatedDC(window), "minimized");
    clientHeight = 4;
    Check(Frame(), "restore from minimized");
    Check(!Presenter().Ensure(window, 0,2,6,4) && !Presenter().Ensure(window,2,2,8193,4), "invalid size");
    Clean();
}
int main(int argc, char **) {
    mainThread = GetCurrentThreadId();
    dxw.GDIEmulationMode = GDIMODE_EMULATED;
    if (argc > 1) {
        Classic(1);
        DWORD before = Objects();
        Classic(500);
        DWORD after = Objects();
        Check(before == after, "no GDI object growth across 500 classic resets");
        Balanced();
        printf("PASS 500 classic resets, GDI count before=%lu after=%lu\n",before,after);
        return 0;
    }
    Check(UseRetainedSource() && RetainedFilterMode()==2, "GPU test profile");
    for (int i=OnTexture; i<=OnApi; ++i) {
        ReleaseTest(static_cast<Callback>(i));
        Balanced();
    }
    puts("PASS nested releases: 1 texture, 1 device and 1 API per teardown at all three callback points");
    for (int i=ApiUnavailable; i<=PresentError; ++i) Recover(static_cast<Failure>(i));
    now = 0xfffffe00u - 1100u;
    Recover(PresentError);
    puts("PASS 16 GPU failures, fallback, bounded retry and return to rendering");
    Interrupt(InCreate);
    Interrupt(InLock);
    Interrupt(InPresent);
    CrossThread();
    FirstFrameOffThread();
    BorrowedDC();
    RepeatedInvalidation();
    puts("PASS worker first frame, nested DC lifetime, two windows, 99 GDI frames during GPU backoff");
    TestGdiFailures();
    puts("PASS create/lock/present reentry, cross-thread reset, minimize/restore and GDI failures");
    for (int i=0; i<500; ++i) {
        clientWidth = (i%2) ? 8 : 6;
        Check(Frame(), "resize loop");
        if (i%7 == 0) dxw.ResetEmulatedDC();
    }
    Clean();
    puts("PASS 500 resizes, no outstanding mock resources, scene pairs, locks or output DCs");
    return 0;
}
#endif
