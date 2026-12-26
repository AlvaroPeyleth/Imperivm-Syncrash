// Syncrash, 2026-12-27. Integration with DxWnd 2.06.15 user32.cpp, GPL-3.0.
#pragma once

// A display DC from BeginPaint belongs to Windows until EndPaint. DxWnd
// lends the game a separate memory DC. Keep the complete original structure
// (including Windows' reserved bytes) on the calling thread, even if the
// display mode changes before the game returns its borrowed DC.
struct SyncrashPaint {
    HWND window;
    PAINTSTRUCT original;
    HDC borrowed;
};
static thread_local SyncrashPaint paints[8];
static thread_local unsigned paintCount;

// Called after the real BeginPaint. On failure, leave the original Windows
// fields untouched so the caller can still finish painting normally.
static HDC SyncrashBorrowPaint(HWND window, PAINTSTRUCT *paint, HDC physical) {
    if (!paint || !physical || paint->hdc != physical || paintCount >= _countof(paints)) return physical;
    HDC dc = dxw.AcquireEmulatedDC(window);
    if (!dc) return physical;
    SyncrashPaint &entry = paints[paintCount++];
    entry.window = window;
    entry.original = *paint;
    entry.borrowed = dc;
    paint->hdc = dc;
    return dc;
}

// Called before dispatch by current mode. An unclaimed pair belongs to the
// normal Windows path. Remove the entry before any calls that can reenter.
static bool SyncrashFinishPaint(HWND window, const PAINTSTRUCT *paint, BOOL &result) {
    if (!paint) { result = FALSE; return true; }
    if (!paintCount) return false;
    const bool desktop = dxw.IsRealDesktop(window);
    for (unsigned i = paintCount; i > 0; --i) {
        const SyncrashPaint entry = paints[i-1];
        if ((!desktop && entry.window != window) || entry.borrowed != paint->hdc) continue;
        --paintCount;
        for (unsigned j = i-1; j < paintCount; ++j) paints[j] = paints[j+1];
        if (dxw.IsFullScreen()) dxw.HandleFPS();
        const BOOL drawn = dxw.ReleaseEmulatedDC(entry.window);
        const BOOL finished = (*pEndPaint)(entry.window, &entry.original);
        result = finished && drawn;
        return true;
    }
    return false;
}
