// Syncrash, 2026-12-26. Based on the bundled DxWnd 2.06.15 presenter, GPL-3.0.
#pragma once
#include <windows.h>
#include <d3d9.h>
#include <string.h>
#include <limits.h>

// Private trial: upload the retained 32bpp source, filter only on presentation.
// Windowed device, no display-mode changes, no changes to the game's FPU mode.
class SyncrashPresenter {
    IDirect3D9 *api;
    IDirect3DDevice9 *device;
    IDirect3DTexture9 *texture;
    HWND owner;
    DWORD thread;
    int sw, sh, dw, dh;
    HMODULE module;
    DWORD failedAt;
    bool retry, resetting;
    struct Vertex { float x,y,z,rhw,u,v; };

    static bool ValidRows(const void *bits, int pitch, int width, int height) {
        // Bounds on width/height come from Ensure. Keep the final row within
        // the signed offset range on the 32-bit build, including row padding.
        return bits && pitch >= width * 4 && pitch <= INT_MAX / height;
    }
    bool FailedFrame(HRESULT hr) {
        lastResult = hr;
        PauseRetry();
        Reset();
        return false;
    }
public:
    HRESULT lastResult;
    SyncrashPresenter() : api(NULL),device(NULL),texture(NULL),owner(NULL),thread(0),
        sw(0),sh(0),dw(0),dh(0),module(NULL),failedAt(0),retry(false),resetting(false),lastResult(S_OK) {}

    bool OnOwnerThread() const { return !thread || thread == GetCurrentThreadId(); }

    void PauseRetry() {
        failedAt = GetTickCount();
        retry = true;
    }

    void Reset() {
        if (resetting || !OnOwnerThread()) return;
        resetting = true;
        IDirect3DTexture9 *oldTexture = texture;
        IDirect3DDevice9 *oldDevice = device;
        IDirect3D9 *oldApi = api;
        // Final Release can dispatch window messages. Disarm all three
        // references before the first callback, including on partial creation.
        texture = NULL; device = NULL; api = NULL; owner = NULL; thread = 0;
        sw = sh = dw = dh = 0;
        if (oldTexture) oldTexture->Release();
        if (oldDevice) oldDevice->Release();
        if (oldApi) oldApi->Release();
        resetting = false;
        // Keep the system module loaded for the process lifetime.
    }

    bool Ensure(HWND window,int sourceWidth,int sourceHeight,int width,int height) {
        if (resetting || !OnOwnerThread() || !window ||
            GetWindowThreadProcessId(window, NULL) != GetCurrentThreadId() ||
            sourceWidth <= 0 || sourceHeight <= 0 || width <= 0 || height <= 0 ||
            sourceWidth > 4096 || sourceHeight > 4096 || width > 8192 || height > 8192)
            return false;
        if (device && owner == window && sw == sourceWidth && sh == sourceHeight && dw == width && dh == height) {
            HRESULT hr = device->TestCooperativeLevel();
            return SUCCEEDED(hr) || FailedFrame(hr);
        }
        // Elapsed unsigned time also works when GetTickCount wraps.
        if (retry && GetTickCount() - failedAt < 1000u) return false;
        Reset();
        if(!module) {
            WCHAR path[MAX_PATH];
            UINT length=GetSystemDirectoryW(path,MAX_PATH);
            if(!length || length+11>=MAX_PATH) return FailedFrame(E_FAIL);
            wcscat_s(path,L"\\d3d9.dll");
            module=LoadLibraryW(path);
        }
        typedef IDirect3D9 *(WINAPI *Create)(UINT);
        Create create=module ? reinterpret_cast<Create>(GetProcAddress(module,"Direct3DCreate9")) : NULL;
        if (!create || !(api = create(D3D_SDK_VERSION))) return FailedFrame(E_NOINTERFACE);
        thread = GetCurrentThreadId();
        D3DPRESENT_PARAMETERS pp={};
        pp.Windowed=TRUE;pp.SwapEffect=D3DSWAPEFFECT_DISCARD;pp.hDeviceWindow=window;
        pp.BackBufferWidth=width;pp.BackBufferHeight=height;pp.BackBufferFormat=D3DFMT_X8R8G8B8;
        pp.BackBufferCount=1;pp.PresentationInterval=D3DPRESENT_INTERVAL_IMMEDIATE;
        DWORD flags=D3DCREATE_SOFTWARE_VERTEXPROCESSING|D3DCREATE_MULTITHREADED|
            D3DCREATE_FPU_PRESERVE|D3DCREATE_NOWINDOWCHANGES;
        HRESULT hr=api->CreateDevice(D3DADAPTER_DEFAULT,D3DDEVTYPE_HAL,window,flags,&pp,&device);
        if (FAILED(hr) || !device) return FailedFrame(FAILED(hr) ? hr : E_POINTER);
        hr = device->CreateTexture(sourceWidth,sourceHeight,1,D3DUSAGE_DYNAMIC,
            D3DFMT_X8R8G8B8,D3DPOOL_DEFAULT,&texture,NULL);
        if (FAILED(hr) || !texture) return FailedFrame(FAILED(hr) ? hr : E_POINTER);
        if (SUCCEEDED(hr)) hr = device->SetRenderState(D3DRS_ZENABLE,FALSE);
        if (SUCCEEDED(hr)) hr = device->SetRenderState(D3DRS_LIGHTING,FALSE);
        if (SUCCEEDED(hr)) hr = device->SetRenderState(D3DRS_CULLMODE,D3DCULL_NONE);
        if (SUCCEEDED(hr)) hr = device->SetRenderState(D3DRS_ALPHABLENDENABLE,FALSE);
        if (SUCCEEDED(hr)) hr = device->SetSamplerState(0,D3DSAMP_MINFILTER,D3DTEXF_LINEAR);
        if (SUCCEEDED(hr)) hr = device->SetSamplerState(0,D3DSAMP_MAGFILTER,D3DTEXF_LINEAR);
        if (SUCCEEDED(hr)) hr = device->SetSamplerState(0,D3DSAMP_MIPFILTER,D3DTEXF_NONE);
        if (SUCCEEDED(hr)) hr = device->SetSamplerState(0,D3DSAMP_ADDRESSU,D3DTADDRESS_CLAMP);
        if (SUCCEEDED(hr)) hr = device->SetSamplerState(0,D3DSAMP_ADDRESSV,D3DTADDRESS_CLAMP);
        if (SUCCEEDED(hr)) hr = device->SetTextureStageState(0,D3DTSS_COLOROP,D3DTOP_SELECTARG1);
        if (SUCCEEDED(hr)) hr = device->SetTextureStageState(0,D3DTSS_COLORARG1,D3DTA_TEXTURE);
        if (SUCCEEDED(hr)) hr = device->SetTextureStageState(0,D3DTSS_ALPHAOP,D3DTOP_DISABLE);
        if (SUCCEEDED(hr)) hr = device->SetFVF(D3DFVF_XYZRHW|D3DFVF_TEX1);
        if (FAILED(hr)) return FailedFrame(hr);
        owner = window; sw = sourceWidth; sh = sourceHeight; dw = width; dh = height;
        lastResult = S_OK;
        retry = false;
        return true;
    }

    bool Draw(HBITMAP bitmap) {
        if (!device || !texture || !OnOwnerThread()) return false;
        DIBSECTION dib = {};
        if (GetObject(bitmap, sizeof(dib), &dib) != sizeof(dib) ||
            dib.dsBm.bmBitsPixel != 32 || dib.dsBm.bmWidth != sw || dib.dsBm.bmHeight != sh ||
            !ValidRows(dib.dsBm.bmBits, dib.dsBm.bmWidthBytes, sw, sh)) {
            lastResult = E_INVALIDARG;
            return false;
        }
        if (!GdiFlush()) { lastResult = E_FAIL; return false; }
        D3DLOCKED_RECT locked = {};
        HRESULT hr = texture->LockRect(0, &locked, NULL, D3DLOCK_DISCARD);
        if (FAILED(hr)) return FailedFrame(hr);
        const bool valid = ValidRows(locked.pBits, locked.Pitch, sw, sh);
        if (valid) {
            for (int y = 0; y < sh; ++y)
                memcpy(static_cast<BYTE *>(locked.pBits) + y * locked.Pitch,
                    static_cast<const BYTE *>(dib.dsBm.bmBits) + y * dib.dsBm.bmWidthBytes, sw * 4);
        }
        hr = texture->UnlockRect(0);
        if (FAILED(hr) || !valid) return FailedFrame(FAILED(hr) ? hr : E_INVALIDARG);
        Vertex vertices[4]={{-0.5f,-0.5f,0,1,0,0},{dw-0.5f,-0.5f,0,1,1,0},
            {-0.5f,dh-0.5f,0,1,0,1},{dw-0.5f,dh-0.5f,0,1,1,1}};
        hr = device->SetTexture(0, texture);
        if (SUCCEEDED(hr)) hr = device->BeginScene();
        if (FAILED(hr)) return FailedFrame(hr);
        hr = device->DrawPrimitiveUP(D3DPT_TRIANGLESTRIP, 2, vertices, sizeof(Vertex));
        HRESULT end = device->EndScene();
        if (FAILED(hr) || FAILED(end)) return FailedFrame(FAILED(hr) ? hr : end);
        lastResult = S_OK;
        return true;
    }
    bool Present() {
        if (!device || !OnOwnerThread()) return false;
        HRESULT hr = device->Present(NULL, NULL, NULL, NULL);
        return SUCCEEDED(hr) || FailedFrame(hr);
    }
    // Readback is for tests only; the game never copies output into the source.
    bool Readback(DWORD *pixels,int count) {
        if(!device || !OnOwnerThread() || !pixels || count<dw*dh) return false;
        IDirect3DSurface9 *back=NULL,*read=NULL;
        HRESULT hr=device->GetBackBuffer(0,0,D3DBACKBUFFER_TYPE_MONO,&back);
        if(SUCCEEDED(hr)) hr=device->CreateOffscreenPlainSurface(dw,dh,D3DFMT_X8R8G8B8,D3DPOOL_SYSTEMMEM,&read,NULL);
        if(SUCCEEDED(hr)) hr=device->GetRenderTargetData(back,read);
        D3DLOCKED_RECT locked={};
        if(SUCCEEDED(hr)) {
            hr=read->LockRect(&locked,NULL,D3DLOCK_READONLY);
            if(SUCCEEDED(hr)) {
                if (!ValidRows(locked.pBits, locked.Pitch, dw, dh)) hr = E_INVALIDARG;
                else for(int y=0;y<dh;y++) memcpy(pixels+y*dw,static_cast<BYTE *>(locked.pBits)+y*locked.Pitch,dw*4);
                read->UnlockRect();
            }
        }
        if(read)read->Release();if(back)back->Release();
        return SUCCEEDED(hr);
    }
};
