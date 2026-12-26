// Syncrash, 2026-12-27. DxWnd proxy regression tests, GPL-3.0.
// Exercise the same event handlers as the worker, without touching any desktop.
#include "black_borders.cpp"
#include <stdlib.h>

static void Check(bool ok, const char *what) {
    if (!ok) {
        fprintf(stderr, "FAIL focus: %s\n", what);
        exit(1);
    }
}
enum Event { Quiet, RepaintOnce, LoseFocus, DestroyGame, Continuous, LateFocus, LateMinimize, LateReuse };
static Event event;
static HWND front;
static DWORD pid, tid;
static RECT area;
static bool minimized, onScreen[4];
static unsigned depth, maximum, placed, quits;

static HWND WINAPI Foreground() { return front; }
static DWORD WINAPI Identity(HWND window, DWORD *owner) {
    if (!window) return 0;
    *owner = window == gameWindow ? pid : GetCurrentProcessId();
    return tid;
}
static BOOL WINAPI Valid(HWND window) { return window != NULL; }
static BOOL WINAPI Minimized(HWND) { return minimized; }
static BOOL WINAPI Position(HWND, RECT *rect) { *rect = area; return TRUE; }
static void WINAPI Quit(int) { ++quits; }
static int Index(HWND hwnd) {
    for (int i=0; i<4; ++i) if (hwnd == borders[i]) return i;
    Check(false,"only operate on the worker's own margins");
    return 0;
}
static BOOL WINAPI Hide(HWND window, int show) {
    Check(show == SW_HIDE, "only hide a margin");
    onScreen[Index(window)] = false;
    return TRUE;
}
static void Notify(DWORD code) {
    WindowEvent(NULL,code,gameWindow,OBJID_WINDOW,CHILDID_SELF,0,0);
}
static BOOL WINAPI Place(HWND window, HWND after, int, int, int w, int h, UINT flags) {
    Check(after == HWND_TOP && w > 0 && h > 0 && (flags & SWP_NOACTIVATE), "non-activating margin");
    onScreen[Index(window)] = true;
    ++placed;
    ++depth;
    if (depth > maximum) maximum = depth;
    Check(depth <= 12, "unbounded callback recursion");
    Event current = event;
    if (current != Continuous) event = Quiet;
    if (current == LateFocus || current == LateMinimize || current == LateReuse) {
        // Force one change in the first pass. The fifth placement only
        // happens in the second pass, when the usual retry is exhausted.
        if (placed <= 4) {
            event = current;
            if (placed == 1) { ++area.left; Notify(EVENT_OBJECT_LOCATIONCHANGE); }
        } else {
            if (current == LateFocus) front = NULL;
            if (current == LateMinimize) minimized = true;
            if (current == LateReuse) ++tid;
            Notify(current == LateFocus ? EVENT_SYSTEM_FOREGROUND : EVENT_OBJECT_LOCATIONCHANGE);
        }
    } else if (current == LoseFocus) {
        front = NULL;
        Notify(EVENT_SYSTEM_FOREGROUND);
    } else if (current == RepaintOnce || current == Continuous) {
        if (current == Continuous) area.left = area.left == 101 ? 100 : 101;
        Notify(EVENT_OBJECT_LOCATIONCHANGE);
    } else if (current == DestroyGame) {
        Notify(EVENT_OBJECT_DESTROY);
    }
    --depth;
    return TRUE;
}
static void Fixture(Event duringPosition) {
    gameWindow = front = reinterpret_cast<HWND>(1);
    pid = GetCurrentProcessId();
    tid = GetCurrentThreadId();
    primary = RECT{0,0,1200,900};
    area = RECT{100,100,1100,800};
    minimized = false;
    depth = maximum = placed = quits = 0;
    event = duringPosition;
    for (int i=0; i<4; ++i) {
        borders[i] = reinterpret_cast<HWND>(static_cast<UINT_PTR>(10+i));
        shown[i] = onScreen[i] = false;
        previous[i] = RECT{};
    }
    realGetForegroundWindow = Foreground;
    realGetWindowThreadProcessId = Identity;
    realGetWindowRect = Position;
    realIsWindowVisible = Valid;
    realIsIconic = Minimized;
    realSetWindowPos = Place;
    realShowWindow = Hide;
    realPostQuitMessage = Quit;
#ifdef SYNCRASH_PREVIOUS
    realIsWindow = Valid;
#else
    closing = updating = refreshPending = false;
    gameThread = tid;
#endif
}
static unsigned Visible() {
    unsigned result = 0;
    for (int i=0; i<4; ++i) {
        Check(shown[i] == onScreen[i],"margin visibility tracking");
        if (shown[i]) ++result;
    }
    return result;
}
int main() {
    Fixture(RepaintOnce);
    UpdateBorders();
#ifdef SYNCRASH_PREVIOUS
    Check(maximum == 2, "original reentered while positioning");
    Fixture(LoseFocus);
    UpdateBorders();
    Check(Visible() == 4, "original showed margins after focus left");
    puts("BASELINE nested positioning depth 2, 4 margins still visible after simulated focus loss");
#else
    Check(maximum == 1 && Visible() == 4, "no reentry on nested geometry notification");
    Fixture(LoseFocus);
    UpdateBorders();
    Check(maximum == 1 && Visible() == 0, "nested loss of focus hides late margins");
    for (int i=LateFocus; i<=LateReuse; ++i) {
        Fixture(static_cast<Event>(i));
        UpdateBorders();
        Check(maximum == 1 && placed > 4 && placed <= 8 && Visible() == 0 &&
              quits == (i == LateReuse ? 1u : 0u), "visibility changed during the second pass");
    }
    puts("PASS focus loss, minimize and handle replacement during the final placement pass");
    Fixture(Continuous);
    UpdateBorders();
    Check(maximum == 1 && placed <= 8 && !updating, "bounded handling of continuous events");
    event = Quiet;
    UpdateBorders();
    Check(Visible() == 4, "refresh after continuous events");
    Fixture(DestroyGame);
    UpdateBorders();
    Notify(EVENT_OBJECT_DESTROY);
    UpdateBorders();
    Check(Visible() == 0 && quits == 1 && placed == 1, "close during positioning");
    for (int i=0; i<2; ++i) {
        Fixture(Quiet);
        UpdateBorders();
        if (i) ++tid; else ++pid;
        UpdateBorders();
        Check(quits == 1 && !Visible(), "recycled handle rejected");
    }
    Fixture(Quiet);
    for (int i=0; i<1000; ++i) {
        front = gameWindow;
        minimized = false;
        Notify(EVENT_SYSTEM_FOREGROUND);
        Check(Visible() == 4, "returned to game");
        if (i%2) minimized = true;
        else front = reinterpret_cast<HWND>(7);
        Notify(EVENT_SYSTEM_FOREGROUND);
        Check(Visible() == 0 && !quits, "hide on minimize or other foreground window");
    }
    puts("PASS 1000 simulated focus changes, nested notifications, reused handles and close during positioning");
#endif
    return 0;
}
