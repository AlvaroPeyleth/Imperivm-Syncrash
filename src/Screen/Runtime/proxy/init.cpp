// Syncrash, 2026-12-26. Based on the bundled DxWnd 2.06.15 proxy, GPL-3.0.
// Optional display setup must never end the game when the display is unavailable.
#include <windows.h>
#include <string.h>
#include "dxwnd.h"

typedef int (*StartHook_)();
typedef int (*EndHook_)();
typedef void (*HookInit_)(TARGETMAP *, HWND);
typedef int (*SetTarget_)(DXWNDSTATUS *, TARGETMAP *);

static const char DxWndIniPath[] = ".\\dxwnd.dxw";
static TARGETMAP target;
static DXWNDSTATUS status;
static EndHook_ onShutdown;

static int GetIntEntry(const char *tag, int fallback)
{
    return GetPrivateProfileIntA("target", tag, fallback, DxWndIniPath);
}

void StartPresentationTrial(HMODULE);
bool ConfigureAdaptiveScreen(TARGETMAP *);
bool EnableAdaptiveDpi();

static bool MatchesGame(const char *path, const char *filter)
{
    if (!*path || !*filter) return false;
    if (*filter != '*') return !_stricmp(path, filter);
    const size_t pathLength = strlen(path), suffixLength = strlen(filter + 1);
    return suffixLength && suffixLength <= pathLength &&
        !_stricmp(path + (pathLength - suffixLength), filter + 1);
}

static bool DisplayLibraryPath(const char *directory, char (&path)[MAX_PATH])
{
    // Do not feed the output buffer back to sprintf_s. A long profile value
    // must not invoke the CRT invalid parameter handler inside the game.
    const char name[] = "dxwnd.dll";
    const size_t length = strlen(directory);
    if (!length || length >= MAX_PATH) return false;
    const bool separator = directory[length-1] != '\\' && directory[length-1] != '/';
    if (length + separator + sizeof(name) > sizeof(path)) return false;
    memcpy(path, directory, length);
    if (separator) path[length] = '\\';
    memcpy(path + length + separator, name, sizeof(name));
    return true;
}

static void ReadOptions(const TARGETMAP *adaptive)
{
    target.index = -1;

    target.flags = GetIntEntry("flag0", MODIFYMOUSE|USERGB565);
    target.flags2 = GetIntEntry("flagg0", WINDOWIZE|SETCOMPATIBILITY);
    target.flags3 = GetIntEntry("flagh0", HOOKDLLS|HOOKENABLED);
    target.flags4 = GetIntEntry("flagi0", SUPPORTSVGA);
    target.flags5 = GetIntEntry("flagj0", AEROBOOST|CENTERTOWIN);
    target.flags6 = GetIntEntry("flagk0", 0);
    target.flags7 = GetIntEntry("flagl0", 0);
    target.flags8 = GetIntEntry("flagm0", 0);
    target.flags9 = GetIntEntry("flagn0", 0);
    target.flags10 = GetIntEntry("flago0", 0);
    target.flags11 = GetIntEntry("flagp0", 0);
    target.flags12 = GetIntEntry("flagq0", 0);
    target.flags13 = GetIntEntry("flagr0", 0);
    target.flags14 = GetIntEntry("flags0", 0);
    target.flags15 = GetIntEntry("flagt0", 0);
    target.flags16 = GetIntEntry("flagu0", 0);
    target.flags17 = GetIntEntry("flagv0", 0);
    target.flags18 = GetIntEntry("flagw0", 0);
    target.flags19 = GetIntEntry("flagx0", 0);
    target.flags20 = GetIntEntry("flagy0", 0);
    target.tflags = GetIntEntry("tflag0", 0);
    target.tflags2 = GetIntEntry("tflagb0", 0);
    target.dflags = GetIntEntry("dflag0", 0);
    target.dflags2 = GetIntEntry("dflagb0", 0);
    target.posx = GetIntEntry("posx0", 0);
    target.posy = GetIntEntry("posy0", 0);
    target.sizx = GetIntEntry("sizx0", 800);
    target.sizy = GetIntEntry("sizy0", 600);
    target.coordinates = GetIntEntry("coord0", 1); // centered to desktop
    target.MaxFPS = GetIntEntry("maxfps0", 0);
    target.dxversion = GetIntEntry("ver0", 0);
    if (target.dxversion > 1) target.dxversion += 5;
    target.FakeVersionId = GetIntEntry("winver0", 0);
    target.SwapEffect = GetIntEntry("swapeffect0", 0);
    target.InitTS = GetIntEntry("initts0", 0);
    target.monitorid = GetIntEntry("monitorid0", -1);
    target.resw = GetIntEntry("initresw0", 800);
    target.resh = GetIntEntry("initresh0", 600);
    target.MaxDdrawInterface = GetIntEntry("maxddinterface0", 7);
    target.ScanLine = GetIntEntry("scanline0", 0);
    target.SlowRatio = GetIntEntry("slowratio0", 2);
    target.FilterId = GetIntEntry("filterid0", 0);
    target.RendererId = GetIntEntry("renderer0", 3);
    char sBuf[60+1];
    GetPrivateProfileStringA("target", "fakehddrive0", "C:", sBuf, 10, DxWndIniPath);
    target.FakeHDDrive = sBuf[0];
    GetPrivateProfileStringA("target", "fakecddrive0", "C:", sBuf, 10, DxWndIniPath);
    target.FakeCDDrive = sBuf[0];
    target.CDAVolume = GetIntEntry("cdvol0", 100);
    target.WaveVolume = GetIntEntry("wavevol0", 100);
    target.MidiVolume = GetIntEntry("midivol0", 100);
    GetPrivateProfileStringA("target", "module0", "", sBuf, 60, DxWndIniPath);
    strncpy_s(target.module, sBuf, 60);
    GetPrivateProfileStringA("target", "opengllib0", "", sBuf, 20, DxWndIniPath);
    strncpy_s(target.OpenGLLib, sBuf, 20);
    target.Country = GetIntEntry("country0", 0);
    target.CodePage = GetIntEntry("codepage0", 0);
    if (adaptive) {
        target.coordinates = adaptive->coordinates;
        target.posx = adaptive->posx;
        target.posy = adaptive->posy;
        target.sizx = adaptive->sizx;
        target.sizy = adaptive->sizy;
        target.resw = adaptive->resw;
        target.resh = adaptive->resh;
    }

    ZeroMemory(&status, sizeof(status));
    status.Status = DXW_RUNNING;
    status.TimeShift = target.InitTS;
    if (target.flags6 & VIRTUALJOYSTICK) {
        status.VJoyStatus = GetPrivateProfileIntA("joystick", "status", VJOYPRESENT|VJOYENABLED|CROSSENABLED, DxWndIniPath);
        status.VJoyDeadZone = GetPrivateProfileIntA("joystick", "deadzone", 0, DxWndIniPath);
        status.VJoySensivity = GetPrivateProfileIntA("joystick", "sensitivity", 100, DxWndIniPath);
        status.VJoySaturation = GetPrivateProfileIntA("joystick", "saturation", 0, DxWndIniPath);
    }
}

void InitDxWnd(char *)
{
    if (onShutdown) return;
    char filter[MAX_PATH] = {}, directory[MAX_PATH] = {}, library[MAX_PATH] = {};
    const DWORD pathLength = GetModuleFileNameA(NULL, target.path, _countof(target.path));
    if (!pathLength || pathLength >= _countof(target.path)) return;
    const DWORD filterLength = GetPrivateProfileStringA("target", "path0", "", filter, _countof(filter), DxWndIniPath);
    if (filterLength >= _countof(filter)-1 || !MatchesGame(target.path, filter)) return;
    const DWORD dirLength = GetPrivateProfileStringA("system", "dxwndpath", ".", directory, _countof(directory), DxWndIniPath);
    if (dirLength >= _countof(directory)-1 || !DisplayLibraryPath(directory, library)) return;

    TARGETMAP adaptive = {};
    const bool useAdaptive = GetPrivateProfileIntA("syncrash", "adaptive1080", 1, DxWndIniPath) != 0;
    if (useAdaptive && !ConfigureAdaptiveScreen(&adaptive)) return;

    // One instance per game directory. Windows releases the delete-on-close
    // handle on exit. Give up the claim immediately if setup cannot proceed.
    HANDLE claim = CreateFileA(".\\dxwnd.lockfile.tmp", GENERIC_WRITE, 0, NULL, CREATE_NEW,
        FILE_ATTRIBUTE_HIDDEN | FILE_FLAG_DELETE_ON_CLOSE, NULL);
    if (!claim || claim == INVALID_HANDLE_VALUE) return;

    HMODULE module = LoadLibraryA(library);
    if (!module) {
        CloseHandle(claim);
        return;
    }
    StartHook_ start = reinterpret_cast<StartHook_>(GetProcAddress(module, "StartHook"));
    SetTarget_ configure = reinterpret_cast<SetTarget_>(GetProcAddress(module, "SetTarget"));
    HookInit_ init = reinterpret_cast<HookInit_>(GetProcAddress(module, "HookInit"));
    EndHook_ stop = reinterpret_cast<EndHook_>(GetProcAddress(module, "EndHook"));
    if (!start || !configure || !init || !stop) {
        // This runs during DLL initialization. Avoid unloading another module here.
        CloseHandle(claim);
        return;
    }
    if (useAdaptive && !EnableAdaptiveDpi()) {
        CloseHandle(claim);
        return;
    }
    ReadOptions(useAdaptive ? &adaptive : NULL);
    configure(&status, &target);
    start();
    init(&target, NULL);
    onShutdown = stop;
    StartPresentationTrial(module);
}

void DxWndEndHook()
{
    EndHook_ stop = onShutdown;
    onShutdown = NULL;
    if (stop) stop();
}
