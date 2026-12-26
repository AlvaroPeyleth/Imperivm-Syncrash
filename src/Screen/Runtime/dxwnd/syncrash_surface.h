// Syncrash, 2026-12-26. Based on the bundled DxWnd 2.06.15 surface, GPL-3.0.
#pragma once
#include <windows.h>

// Retain only the game image, never read back scaled output.
class SyncrashSurface {
    HDC dc;
    HBITMAP bitmap;
    HGDIOBJ previousBitmap;
    HWND owner;
    DWORD thread;
    int width, height, saved;
public:
    SyncrashSurface() : dc(NULL), bitmap(NULL), previousBitmap(NULL), owner(NULL), thread(0), width(0), height(0), saved(0) {}
    HDC GetDC() const { return dc; }
    HBITMAP GetBitmap() const { return bitmap; }
    bool OnOwnerThread() const { return !thread || thread == GetCurrentThreadId(); }
    void Reset() {
        if (!OnOwnerThread()) return;
        HDC oldDC = dc;
        HBITMAP oldBitmap = bitmap;
        HGDIOBJ oldSelection = previousBitmap;
        const int oldSaved = saved;
        dc = NULL; bitmap = NULL; previousBitmap = NULL; owner = NULL; thread = 0;
        width = height = saved = 0;
        if (oldDC && oldSaved) RestoreDC(oldDC, oldSaved);
        if (oldDC && oldSelection) SelectObject(oldDC, oldSelection);
        if (oldDC) DeleteDC(oldDC);
        if (oldBitmap) DeleteObject(oldBitmap);
    }
    bool Ensure(HWND window, HDC device, int w, int h) {
        if (!OnOwnerThread() || w <= 0 || h <= 0 || w > 4096 || h > 4096) return false;
        if (dc && owner == window && width == w && height == h) return true;
        Reset();
        BITMAPINFO info = {};
        info.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = w;
        info.bmiHeader.biHeight = -h;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = BI_RGB;
        void *pixels = NULL;
        dc = CreateCompatibleDC(device);
        if (!dc) return false;
        bitmap = CreateDIBSection(device, &info, DIB_RGB_COLORS, &pixels, NULL, 0);
        if (!bitmap || !pixels) { Reset(); return false; }
        previousBitmap = SelectObject(dc, bitmap);
        if (!previousBitmap || previousBitmap == HGDI_ERROR) { previousBitmap = NULL; Reset(); return false; }
        ZeroMemory(pixels, static_cast<SIZE_T>(w) * h * 4);
        owner = window; thread = GetCurrentThreadId(); width = w; height = h;
        return true;
    }
    HDC Acquire() {
        if (!dc || !OnOwnerThread()) return NULL;
        // Restore default DC attributes without discarding the retained pixels.
        if (saved && !RestoreDC(dc, saved)) { saved = 0; Reset(); return NULL; }
        saved = SaveDC(dc);
        if (!saved) { Reset(); return NULL; }
        return dc;
    }
};
