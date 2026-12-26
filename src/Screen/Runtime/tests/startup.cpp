// Syncrash, 2026-12-26. Based on the bundled DxWnd 2.06.15 proxy, GPL-3.0.
// Exercise the real startup implementation. No game, display change or actual hook.
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void Check(bool ok, const char *what) {
    if (!ok) {
        fprintf(stderr, "FAIL startup: %s\n", what);
        exit(1);
    }
}

static bool monitorReady, libraryReady, exportsReady;
static unsigned probes, loads, starts, stops, configurations, inits, trials;
static DWORD FakeExe(HMODULE, char *out, DWORD capacity) {
    const char name[] = "X:\\Game\\gbr.exe";
    Check(capacity >= sizeof(name), "name buffer");
    memcpy(out, name, sizeof(name));
    return sizeof(name)-1;
}
static HMODULE FakeLoad(const char *name) {
    ++loads;
    Check(strcmp(name, ".\\dxwnd.dll") == 0, "library name and directory");
    return libraryReady ? GetModuleHandleW(NULL) : NULL;
}
static FARPROC FakeProc(HMODULE, const char *);
#define GetModuleFileNameA FakeExe
#define LoadLibraryA FakeLoad
#define GetProcAddress FakeProc
#include "init.cpp"
#undef GetProcAddress
#undef LoadLibraryA
#undef GetModuleFileNameA

bool ConfigureAdaptiveScreen(TARGETMAP *map) {
    ++probes;
    map->resw = 1920;
    map->resh = 1080;
    map->sizx = 2560;
    map->sizy = 1440;
    return monitorReady;
}
void StartPresentationTrial(HMODULE) { ++trials; }
static int Start() { ++starts; return 0; }
static int Stop() { ++stops; DxWndEndHook(); return 0; }
static int Configure(DXWNDSTATUS *state, TARGETMAP *map) {
    ++configurations;
    Check(state->Status == DXW_RUNNING && map->index == -1, "target metadata");
    Check(map->resw == 1920 && map->resh == 1080 && map->sizx == 2560 && map->sizy == 1440,
        "internal and output dimensions");
    Check(map->RendererId == 5 && map->flags == 679608356, "game profile preserved");
    return 0;
}
static void Init(TARGETMAP *, HWND) { ++inits; }
static FARPROC FakeProc(HMODULE, const char *name) {
    if (!strcmp(name, "SetTarget")) return reinterpret_cast<FARPROC>(Configure);
    if (!strcmp(name, "StartHook")) return reinterpret_cast<FARPROC>(Start);
    if (!strcmp(name, "EndHook")) return reinterpret_cast<FARPROC>(Stop);
    if (exportsReady && !strcmp(name, "HookInit")) return reinterpret_cast<FARPROC>(Init);
    return NULL;
}
static void NoHooks() {
    DxWndEndHook();
    Check(!starts && !stops && !inits && !configurations && !trials, "no partial initialization");
    Check(GetFileAttributesA(".\\dxwnd.lockfile.tmp") == INVALID_FILE_ATTRIBUTES, "claim released");
}
int main() {
    char name[] = "WinMM", path[MAX_PATH] = {}, dir[MAX_PATH] = {};
    Check(MatchesGame("C:\\A\\GBR.EXE", "*\\gbr.exe"), "case-independent suffix");
    Check(MatchesGame("gbr.exe", "GBR.EXE"), "exact executable");
    Check(!MatchesGame("x", "*\\gbr.exe") && !MatchesGame("gbr.exe", "*") &&
          !MatchesGame("other.exe", "*\\gbr.exe") && !MatchesGame("gbr.exe",""), "foreign targets");
    memset(dir, 'a', MAX_PATH-11);
    Check(DisplayLibraryPath(dir, path) && strlen(path) == MAX_PATH-1, "largest fitting path");
    dir[MAX_PATH-11] = 'a';
    Check(!DisplayLibraryPath(dir, path), "oversize path rejected without CRT termination");
    Check(DisplayLibraryPath("X:\\Game\\", path) && !strcmp(path, "X:\\Game\\dxwnd.dll"), "separator");
    Check(!DisplayLibraryPath("", path), "empty directory");

    // A failed monitor probe used to call ExitProcess(ERROR_NOT_SUPPORTED).
    InitDxWnd(name);
    Check(probes == 1 && loads == 0, "monitor failure returned to the game");
    NoHooks();
    monitorReady = true;
    InitDxWnd(name);
    Check(loads == 1, "missing optional module");
    NoHooks();
    libraryReady = true;
    InitDxWnd(name);
    Check(loads == 2, "partial optional module");
    NoHooks();
    exportsReady = true;
    InitDxWnd(name);
    InitDxWnd(name);
    Check(loads == 3 && starts == 1 && inits == 1 && configurations == 1 && trials == 1, "single startup");
    DxWndEndHook();
    DxWndEndHook();
    Check(stops == 1, "single shutdown including nested and repeated requests");
    puts("PASS runtime startup: unavailable monitor, missing/incomplete graphics, valid profile, single shutdown, path limits");
    return 0;
}
