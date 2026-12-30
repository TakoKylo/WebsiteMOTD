// Runs the browser DLL the way the game does, without the game: a Direct3D device of its own, a
// steady frame loop, and a look at what arrives. See README.md for the options.
#include <windows.h>
#include <d3d11_1.h>
#include <tlhelp32.h>
#include <mmsystem.h>
#include <dwmapi.h>
#include <algorithm>
#include <cstdio>
#include <cstdint>
#include <cstdarg>
#include <map>
#include <set>
#include <string>
#include <vector>

struct Frame { int32_t set, slot, width, height; int64_t number, at; void* view; };
struct MouseInput { int kind, x, y, button, buttons, clicks, modifiers; float wheelX, wheelY; };

static HMODULE g_dll;
template <class F> static F Get(const char* name) { return reinterpret_cast<F>(GetProcAddress(g_dll, name)); }
#define API(result, name, ...) static auto name = Get<result (*)(__VA_ARGS__)>(#name)

static FILE* g_log = stdout;
static void Log(const char* format, ...) {
    va_list a; va_start(a, format); vfprintf(g_log, format, a); va_end(a);
    fputc('\n', g_log); fflush(g_log);
}
static std::string Utf8(const wchar_t* w) {
    int n = WideCharToMultiByte(CP_UTF8, 0, w, -1, nullptr, 0, nullptr, nullptr);
    std::string s(n > 0 ? n - 1 : 0, 0);
    if (n > 1) WideCharToMultiByte(CP_UTF8, 0, w, -1, &s[0], n, nullptr, nullptr);
    return s;
}
static std::wstring Wide(const std::string& s) {
    int n = MultiByteToWideChar(CP_UTF8, 0, s.c_str(), -1, nullptr, 0);
    std::wstring w(n > 0 ? n - 1 : 0, 0);
    if (n > 1) MultiByteToWideChar(CP_UTF8, 0, s.c_str(), -1, &w[0], n);
    return w;
}
static double Now() {
    static LARGE_INTEGER f{}; LARGE_INTEGER c;
    if (!f.QuadPart) QueryPerformanceFrequency(&f);
    QueryPerformanceCounter(&c);
    return c.QuadPart * 1000.0 / f.QuadPart;
}
static uint32_t UnixMs() {
    FILETIME t; GetSystemTimePreciseAsFileTime(&t);
    uint64_t v = ((uint64_t)t.dwHighDateTime << 32 | t.dwLowDateTime) / 10000 - 11644473600000ull;
    return (uint32_t)v;
}

// Processor seconds of this process, and of everything it started.
static std::vector<DWORD> Family() {
    std::vector<DWORD> all{ GetCurrentProcessId() };
    HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    std::vector<std::pair<DWORD, DWORD>> list;
    PROCESSENTRY32W e{ sizeof(e) };
    for (BOOL ok = Process32FirstW(s, &e); ok; ok = Process32NextW(s, &e)) if (!_wcsicmp(e.szExeFile, L"msedgewebview2.exe")) list.push_back({ e.th32ProcessID, e.th32ParentProcessID });
    CloseHandle(s);
    for (size_t i = 0; i < all.size(); i++) for (auto& p : list) if (p.second == all[i] && std::find(all.begin(), all.end(), p.first) == all.end()) all.push_back(p.first);
    return all;
}
// Whether it is one of those that pages live in
static bool Draws(DWORD pid) {
    static auto query = reinterpret_cast<LONG(NTAPI*)(HANDLE, int, void*, ULONG, ULONG*)>(GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "NtQueryInformationProcess"));
    struct Line { USHORT length, room; const wchar_t* text; };
    std::vector<uint8_t> found(70000);
    HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    bool yes = p && query(p, 60, found.data(), (ULONG)found.size() - 2, nullptr) >= 0 && wcsstr(reinterpret_cast<Line*>(found.data())->text, L"--type=renderer");
    if (p) CloseHandle(p);
    return yes;
}
static void End(DWORD pid) { HANDLE p = OpenProcess(PROCESS_TERMINATE, FALSE, pid); if (p) { TerminateProcess(p, 1); CloseHandle(p); } }

// From the cycles it used: the times Windows gives miss whatever is done between two of its ticks.
static double Seconds(DWORD pid) {
    static const double perSecond = [] { double t = Now(); uint64_t c = __rdtsc(); Sleep(100); return (__rdtsc() - c) * 1000.0 / (Now() - t); }();
    HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    ULONG64 cycles = 0;
    if (p) { QueryProcessCycleTime(p, &cycles); CloseHandle(p); }
    return cycles / perSecond;
}

// The handles this process holds, by kind.
static std::map<std::string, int> Handles() {
    struct Entry { HANDLE value; ULONG_PTR handles, pointers; ULONG access, type, attributes, reserved; };
    struct Snapshot { ULONG_PTR count, reserved; Entry entries[1]; };
    struct Name { USHORT length, room; wchar_t* text; };
    static auto process = (LONG(NTAPI*)(HANDLE, int, void*, ULONG, ULONG*))GetProcAddress(GetModuleHandleW(L"ntdll"), "NtQueryInformationProcess");
    static auto object = (LONG(NTAPI*)(HANDLE, int, void*, ULONG, ULONG*))GetProcAddress(GetModuleHandleW(L"ntdll"), "NtQueryObject");
    std::vector<uint8_t> buffer(1 << 20); ULONG size = 0; std::map<std::string, int> kinds; std::map<ULONG, std::string> names;
    if (process(GetCurrentProcess(), 51, buffer.data(), (ULONG)buffer.size(), &size) < 0) return kinds;
    auto all = (Snapshot*)buffer.data();
    for (ULONG_PTR i = 0; i < all->count; i++) {
        auto& name = names[all->entries[i].type];
        if (name.empty()) { alignas(8) uint8_t info[2048]; ULONG got; name = object(all->entries[i].value, 2, info, sizeof(info), &got) >= 0 ? Utf8(std::wstring(((Name*)info)->text, ((Name*)info)->length / 2).c_str()) : "?"; }
        kinds[name]++;
    }
    return kinds;
}

struct Options {
    std::string dll, url, shot, page, script, every, profile, extension, arguments; std::vector<std::pair<std::string, std::string>> serve;
    int width = 1920, height = 1080, fps = 144; double seconds = 10, wait = 3, killUntil = 0; bool bytes = false, safe = false, input = false, kill = false, windows = false, loud = false; int opens = 0, crash = 0; double scale = 1; int clickX = -1, clickY = -1; bool hover = false;
};

struct Stats {
    std::vector<double> delays, gaps, work;
    std::set<uint32_t> seen; int pictures = 0, torn = 0; double last = 0;
    uint32_t first = 0, newest = 0; bool any = false;
};

// The test page writes the time and its frame's number into 56 blocks of 8 x 8 pixels at the top left.
static bool Decode(const uint8_t* row, uint32_t& ms, uint32_t& count) {
    uint64_t bits = 0;
    for (int i = 0; i < 56; i++) {
        const uint8_t* p = row + (i * 8 + 4) * 4;
        int v = p[0] + p[1] + p[2];
        if (v > 384) bits |= 1ull << i;
    }
    ms = (uint32_t)bits;
    count = (uint32_t)(bits >> 32) & 0xFFFF;
    uint8_t sum = 0;
    for (int i = 0; i < 6; i++) sum += (uint8_t)(bits >> (8 * i));
    return (uint8_t)(sum ^ 0xA5) == (uint8_t)(bits >> 48);
}
static void Note(Stats& s, const uint8_t* row, double now) {
    uint32_t ms, count;
    s.pictures++;
    if (!Decode(row, ms, count)) { s.torn++; return; }
    if (!s.any) { s.first = count; s.any = true; }
    s.newest = count;
    if (!s.seen.insert(count).second) return;
    s.delays.push_back((double)(int32_t)(UnixMs() - ms));
    if (s.last) s.gaps.push_back(now - s.last);
    s.last = now;
}
static double Share(std::vector<double> v, double p) { if (v.empty()) return -1; std::sort(v.begin(), v.end()); return v[(size_t)((v.size() - 1) * p)]; }
static double Mean(const std::vector<double>& v) { double t = 0; for (double x : v) t += x; return v.empty() ? -1 : t / v.size(); }

static void SaveBmp(const std::string& path, const uint8_t* bgra, int w, int h, int stride) {
    FILE* f = nullptr; fopen_s(&f, path.c_str(), "wb"); if (!f) return;
    BITMAPFILEHEADER fh{}; BITMAPINFOHEADER ih{};
    ih.biSize = sizeof(ih); ih.biWidth = w; ih.biHeight = -h; ih.biPlanes = 1; ih.biBitCount = 32;
    fh.bfType = 0x4D42; fh.bfOffBits = sizeof(fh) + sizeof(ih); fh.bfSize = fh.bfOffBits + w * h * 4;
    fwrite(&fh, sizeof(fh), 1, f); fwrite(&ih, sizeof(ih), 1, f);
    for (int y = 0; y < h; y++) fwrite(bgra + (size_t)stride * y, w * 4, 1, f);
    fclose(f);
}

static ID3D11Device* g_device; static ID3D11DeviceContext* g_context;

static bool Fetch(ID3D11Resource* from, int w, int h, std::vector<uint8_t>& out) {
    D3D11_TEXTURE2D_DESC d{}; static_cast<ID3D11Texture2D*>(from)->GetDesc(&d);
    d.Width = w; d.Height = h; d.MipLevels = 1; d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.MiscFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
    ID3D11Texture2D* s = nullptr;
    if (FAILED(g_device->CreateTexture2D(&d, nullptr, &s))) return false;
    D3D11_BOX box{ 0, 0, 0, (UINT)w, (UINT)h, 1 };
    g_context->CopySubresourceRegion(s, 0, 0, 0, 0, from, 0, &box);
    D3D11_MAPPED_SUBRESOURCE m{};
    bool ok = SUCCEEDED(g_context->Map(s, 0, D3D11_MAP_READ, 0, &m));
    if (ok) { out.resize((size_t)w * h * 4); for (int y = 0; y < h; y++) memcpy(&out[(size_t)w * 4 * y], (uint8_t*)m.pData + (size_t)m.RowPitch * y, w * 4); g_context->Unmap(s, 0); }
    s->Release();
    return ok;
}

static void Pace(double& next, double step) {
    static HANDLE timer = CreateWaitableTimerExW(nullptr, nullptr, 2, TIMER_ALL_ACCESS);
    next += step;
    double left = next - Now();
    if (left <= 0) { next = Now(); return; }
    LARGE_INTEGER due; due.QuadPart = -(LONGLONG)(left * 10000);
    SetWaitableTimer(timer, &due, 0, nullptr, nullptr, FALSE);
    WaitForSingleObject(timer, 100);
}

static void Report(const char* name, Stats& s, double seconds, const std::map<DWORD, double>& before) {
    double mine = 0, browser = 0;
    for (DWORD pid : Family()) {
        auto was = before.find(pid);
        double used = Seconds(pid) - (was == before.end() ? 0 : was->second);
        (pid == GetCurrentProcessId() ? mine : browser) += used;
    }
    Log("%-10s %5.1f new pictures/s of %d drawn | delay ms: mean %.1f, half under %.0f, 95%% under %.0f, worst %.0f | gap ms: 95%% under %.1f, worst %.1f | unreadable %d | frame work ms: mean %.3f, 99%% under %.2f | processor: here %.1f%%, browser %.1f%% of one core",
        name, s.seen.size() / seconds, (int)((s.newest - s.first) & 0xFFFF) + 1, Mean(s.delays), Share(s.delays, .5), Share(s.delays, .95), Share(s.delays, 1), Share(s.gaps, .95), Share(s.gaps, 1), s.torn,
        Mean(s.work), Share(s.work, .99), mine / seconds * 100, browser / seconds * 100);
}
static std::map<DWORD, double> Times() { std::map<DWORD, double> t; for (DWORD pid : Family()) t[pid] = Seconds(pid); return t; }

static bool g_quiet = false;
static std::string g_lastJs;
static bool g_crashed = false;
static void Messages(int page) {
    API(int, Motd_Next, int, wchar_t*, int);
    static std::vector<wchar_t> buffer(4096);
    for (;;) {
        int n = Motd_Next(page, buffer.data(), (int)buffer.size());
        if (n < 0) { buffer.resize(-n); continue; }
        if (n == 0) return;
        std::string text = Utf8(buffer.data());
        if (text.rfind("js:", 0) == 0) g_lastJs = text.substr(3);
        if (text == "crashed") g_crashed = true;
        if (!g_quiet) Log("  [%7.0f] %d %s", Now(), page, text.substr(0, 300).c_str());
    }
}

// Windows of the browser's that can be seen: menus, tooltips and the like, which would lie on top of the game.
static void LookForWindows() {
    static std::vector<DWORD> family; static double looked = 0; static std::set<HWND> known;
    if (Now() - looked < 250) return;
    looked = Now(); family = Family();
    EnumWindows([](HWND w, LPARAM) -> BOOL {
        DWORD pid = 0; GetWindowThreadProcessId(w, &pid);
        if (pid == GetCurrentProcessId() || !IsWindowVisible(w) || std::find(family.begin(), family.end(), pid) == family.end() || !known.insert(w).second) return TRUE;
        wchar_t name[100] = L""; GetClassNameW(w, name, 100); wchar_t title[100] = L""; GetWindowTextW(w, title, 100); RECT r{}; GetWindowRect(w, &r);
        DWORD cloaked = 0; DwmGetWindowAttribute(w, DWMWA_CLOAKED, &cloaked, sizeof(cloaked));
        POINT middle{ (r.left + r.right) / 2, (r.top + r.bottom) / 2 };
        Log("  A WINDOW ON THE DESKTOP: %s \"%s\" at %ld,%ld, %ld x %ld, style %08lX, ex %08lX, cloaked %lu, owner %p, a click in its middle %s it", Utf8(name).c_str(), Utf8(title).c_str(), r.left, r.top, r.right - r.left, r.bottom - r.top,
            GetWindowLongW(w, GWL_STYLE), GetWindowLongW(w, GWL_EXSTYLE), cloaked, GetWindow(w, GW_OWNER), WindowFromPoint(middle) == w ? "HITS" : "misses");
        return TRUE;
    }, 0);
}

static std::string Load(const std::string& path) {
    FILE* f = nullptr; fopen_s(&f, path.c_str(), "rb"); std::string body; char b[4096]; size_t n;
    while (f && (n = fread(b, 1, sizeof(b), f)) > 0) body.append(b, n);
    if (f) fclose(f); else Log("can't read %s", path.c_str());
    return body;
}

static int Run(const Options& o) {
    API(void, Motd_Setup, const wchar_t*, const wchar_t*, const wchar_t*, IUnknown*, int);
    API(int, Motd_Runtime, wchar_t*, int);
    API(void, Motd_Serve, const wchar_t*, const wchar_t*, const wchar_t*, const void*, int);
    API(void, Motd_Safe, int);
    API(int, Motd_Open, int, int, float, int);
    API(void, Motd_Close, int);
    API(void, Motd_Go, int, const wchar_t*);
    API(void, Motd_Run, int, const wchar_t*);
    API(void, Motd_RunOnEveryPage, int, const wchar_t*);
    API(int, Motd_Take, int, Frame*);
    API(int, Motd_AsBytes, int);
    API(int, Motd_Read, int, void*, int, long long, int*, int*, long long*);
    API(long long, Motd_Arrived, int);
    API(int, Motd_Stop, int);
    API(unsigned long, Motd_LastFault);
    API(void, Motd_Mouse, int, const MouseInput*);
    API(void, Motd_Key, int, int, int, int, int, const wchar_t*);
    API(void, Motd_Type, int, const wchar_t*);
    API(void, Motd_Size, int, int, int, float);

    wchar_t version[64]; Motd_Runtime(version, 64); Log("WebView2 %s", Utf8(version).c_str());
    D3D11_TEXTURE2D_DESC d{}; d.Width = d.Height = 4; d.MipLevels = d.ArraySize = d.SampleDesc.Count = 1; d.Format = DXGI_FORMAT_R8G8B8A8_UNORM; d.BindFlags = D3D11_BIND_SHADER_RESOURCE;
    ID3D11Texture2D* any = nullptr; g_device->CreateTexture2D(&d, nullptr, &any);
    Motd_Setup(Wide(o.profile).c_str(), Wide(o.arguments).c_str(), Wide(o.extension).c_str(), o.bytes ? nullptr : any, 0);
    if (!o.page.empty()) {
        std::string body = Load(o.page);
        Motd_Serve(L"https://bench.example/page", L"text/html; charset=utf-8", L"", body.data(), (int)body.size());
    }
    for (auto& one : o.serve) {
        std::string body = Load(one.second);
        bool js = one.second.size() > 3 && one.second.substr(one.second.size() - 3) == ".js";
        Motd_Serve(Wide(one.first).c_str(), js ? L"text/javascript; charset=utf-8" : L"text/html; charset=utf-8", L"", body.data(), (int)body.size());
    }
    if (o.safe) Motd_Safe(1);
    double t = Now();
    int page = Motd_Open(o.width, o.height, (float)o.scale, o.loud ? 0 : 1);
    if (!o.every.empty()) Motd_RunOnEveryPage(page, Wide(Load(o.every)).c_str());
    Motd_Go(page, Wide(o.url).c_str());
    Log("opening held the game up for %.2f ms", Now() - t);

    Stats s; double next = Now(), start = Now(), firstPicture = 0; bool measuring = false; std::map<DWORD, double> before;
    std::vector<uint8_t> buffer; Frame frame{}; long long number = 0; int w = 0, h = 0; long long arrived = 0;
    int step = 0; double stepAt = 0; HWND front = GetForegroundWindow(); int stolen = 0; DWORD killed = 0; long long arrivedThen = 0, arrivedThere = 0; int second = 0;
    while (Now() - start < (o.wait + o.seconds) * 1000) {
        double at = Now() - start;
        if (!measuring && at > o.wait * 1000) { measuring = true; s = Stats(); before = Times(); arrived = Motd_Arrived(page); if (!o.script.empty()) Motd_Run(page, Wide(o.script).c_str()); }
        double from = Now(); bool got = false;
        ID3D11Resource* resource = nullptr;
        if (Motd_AsBytes(page)) {
            int nw = 0, nh = 0, need = Motd_Read(page, buffer.data(), (int)buffer.size(), number, &nw, &nh, &number);
            if (need > 0 && need != (int)buffer.size()) { buffer.resize(need); need = Motd_Read(page, buffer.data(), need, number, &nw, &nh, &number); }
            got = need > 0;
            if (got) { w = nw; h = nh; }
        } else if (Motd_Take(page, &frame)) { static_cast<ID3D11ShaderResourceView*>(frame.view)->GetResource(&resource); w = frame.width; h = frame.height; }
        if (measuring) s.work.push_back(Now() - from);
        if (resource) { std::vector<uint8_t> strip; if (Fetch(resource, std::min(448, w), std::min(5, h), strip)) Note(s, strip.data() + (size_t)4 * std::min(448, w) * 4, Now()); }
        else if (got) Note(s, buffer.data() + (size_t)4 * w * 4, Now());
        if (!firstPicture && s.any) { firstPicture = Now() - start; Log("first readable picture after %.0f ms", firstPicture); }
        if (resource) resource->Release();
        Messages(page);
        if (GetForegroundWindow() != front) { front = GetForegroundWindow(); stolen++; }
        if (o.windows) LookForWindows();
        if (o.input && measuring && at - stepAt > 60) {
            // Clicks into the text field at (200, 200), types, selects all, goes to the end and types more; then the button at (200, 300).
            // Nothing with the clipboard: that is the one of whoever runs this.
            auto mouse = [&](int kind, int x, int y, int buttons, int clicks) { MouseInput m{ kind, x, y, 0, buttons, clicks, 0, 0, 0 }; Motd_Mouse(page, &m); };
            auto key = [&](int vk, int mod, const wchar_t* text) { Motd_Key(page, 1, vk, mod, 0, text); Motd_Key(page, 0, vk, mod, 0, L""); };
            stepAt = at;
            switch (step++) {
            case 0: mouse(0, 200, 200, 0, 0); break;
            case 1: mouse(1, 200, 200, 1, 1); break;
            case 2: mouse(2, 200, 200, 0, 1); break;
            case 3: key('H', 8, L"H"); key('I', 0, L"i"); break;
            case 4: Motd_Type(page, L" \u00e9\u4f60\U0001F600"); break;
            case 5: key(VK_LEFT, 0, L""); key(VK_BACK, 0, L""); break;
            case 6: key('A', 2, L""); break;
            case 7: key(VK_END, 0, L""); break;
            case 8: Motd_Type(page, L" more"); break;
            case 9: break;
            case 10: mouse(0, 200, 300, 0, 0); break;
            case 11: mouse(1, 200, 300, 1, 1); break;
            case 12: mouse(2, 200, 300, 0, 1); break;
            case 13: { MouseInput m{ 3, 200, 600, 0, 0, 0, 0, 0, 240 }; Motd_Mouse(page, &m); m.wheelY = -140; Motd_Mouse(page, &m); m.wheelY = -100; Motd_Mouse(page, &m); break; }
            case 14: mouse(0, 200, 400, 0, 0); mouse(1, 200, 400, 1, 1); break;      // drags the slider at (100..500, 400)
            case 15: mouse(0, 300, 400, 1, 0); break;
            case 16: mouse(0, 400, 400, 1, 0); break;
            case 17: mouse(2, 400, 400, 0, 1); break;
            case 18: mouse(0, 200, 460, 0, 0); mouse(1, 200, 460, 1, 1); break;      // drags a link away: Windows must not take over
            case 19: mouse(0, 260, 520, 1, 0); break;
            case 20: mouse(0, 300, 560, 1, 0); break;
            case 21: mouse(2, 300, 560, 0, 1); break;
            case 22: mouse(0, 200, 300, 0, 0); mouse(1, 200, 300, 1, 1); break;
            case 23: mouse(2, 200, 300, 0, 1); break;
            case 24: Motd_Run(page, L"report()"); break;
            }
        }
        if (o.clickX >= 0 && measuring && step == 0) {
            step = 1;
            for (int kind = 0; kind < (o.hover ? 1 : 3); kind++) { MouseInput m{ kind, o.clickX, o.clickY, 0, kind == 1 ? 1 : 0, kind ? 1 : 0, 0, 0, 0 }; Motd_Mouse(page, &m); }
        }
        if (at < o.killUntil) {     // so there is no browser yet, or none any more, when it is asked for a page
            auto family = Family();
            if (family.size() > 1 && family[1] != killed) { killed = family[1]; End(killed); Log("ended the browser process %lu after %.0f ms", killed, at); }
        }
        if (o.kill && measuring && step == 0) {
            step = 1;
            auto family = Family();
            if (family.size() > 1) { End(family[1]); Log("ended the browser process %lu", family[1]); }
        }
        if (o.crash && measuring && step == 0) {        // again and again, 3 seconds apart
            step = 1; stepAt = at;
            if (!second) { second = Motd_Open(o.width, o.height, 1, 1); Motd_Go(second, Wide(o.url).c_str()); step = 2; }
            else {
                auto pages = Family(); pages.erase(std::remove_if(pages.begin(), pages.end(), [](DWORD pid) { return !Draws(pid); }), pages.end());
                arrivedThen = Motd_Arrived(page); arrivedThere = Motd_Arrived(second);
                for (DWORD pid : pages) {       // one after the other, so that a page may be moving into the next one
                    End(pid);
                    for (double t0 = Now(); Now() - t0 < o.crash; Sleep(1)) { Messages(page); if (g_crashed) { g_crashed = false; Motd_Go(page, Wide(o.url).c_str()); } Messages(second); if (g_crashed) { g_crashed = false; Motd_Go(second, Wide(o.url).c_str()); } }
                }
                Log("ended %zu page processes", pages.size()); step = 3;
            }
        }
        if (second && step >= 2) {
            if (g_crashed) { g_crashed = false; Motd_Go(page, Wide(o.url).c_str()); }
            Messages(second);
            if (g_crashed) { g_crashed = false; Motd_Go(second, Wide(o.url).c_str()); }
            if (at - stepAt > 3000) { if (step == 3) Log("%lld and %lld pictures since", Motd_Arrived(page) - arrivedThen, Motd_Arrived(second) - arrivedThere); step = 0; }
        }
        if (o.kill && step == 1) { API(int, Motd_State, int); static bool down = false; if (Motd_State(page) != 1) down = true; else if (down) { step = 2; Motd_Go(page, Wide(o.url).c_str()); Log("back, loading the page again"); } }
        Pace(next, 1000.0 / o.fps);
    }
    Report(Motd_AsBytes(page) ? "bytes" : "card", s, o.seconds, before);
    if (!o.shot.empty() && Motd_AsBytes(page) && !buffer.empty()) SaveBmp(o.shot, buffer.data(), w, h, w * 4);
    else if (!o.shot.empty() && frame.view) {
        ID3D11Resource* resource = nullptr; std::vector<uint8_t> all;
        static_cast<ID3D11ShaderResourceView*>(frame.view)->GetResource(&resource);
        if (Fetch(resource, w, h, all)) SaveBmp(o.shot, all.data(), w, h, w * 4);
        resource->Release();
    }
    Log("Windows delivered %.1f pictures/s; the window in front changed %d times; last fault 0x%lX", (Motd_Arrived(page) - arrived) / o.seconds, stolen, Motd_LastFault());
    std::map<std::string, int> first;
    for (int i = 0; i < o.opens; i++) {
        if (i == o.opens / 4) first = Handles();
        t = Now(); int more = Motd_Open(o.width, o.height, 1, 1); Motd_Go(more, Wide(o.url).c_str());
        Frame f{}; double limit = Now() + 15000; int pw, ph; long long pn;
        while (Now() < limit && !Motd_Take(more, &f) && !(Motd_AsBytes(more) && Motd_Read(more, nullptr, 0, 0, &pw, &ph, &pn) > 0)) { Messages(more); Sleep(2); }
        double shown = Now() - t; Motd_Close(more);
        PROCESSENTRY32W e{}; (void)e; DWORD handles = 0; GetProcessHandleCount(GetCurrentProcess(), &handles);
        Log("page %d: first picture after %.0f ms, %zu processes, %lu handles here", i + 2, shown, Family().size(), handles);
    }
    if (o.opens) {
        std::string more;
        for (auto& kind : Handles()) if (kind.second != first[kind.first]) more += " " + kind.first + " " + std::to_string(first[kind.first]) + " -> " + std::to_string(kind.second) + ",";
        Log("handles by kind, over the last %d pages:%s", o.opens - o.opens / 4, more.c_str());
    }
    if (o.killUntil > 0) {      // whether another page works after one that didn't
        int more = Motd_Open(o.width, o.height, 1, 1); Motd_Go(more, Wide(o.url).c_str());
        for (t = Now(); Now() - t < 4000; Sleep(5)) Messages(more);
        Log("another page: %lld pictures", Motd_Arrived(more)); Motd_Close(more);
    }
    t = Now(); Motd_Close(page); Log("closing held the game up for %.2f ms", Now() - t);
    t = Now(); int ended = Motd_Stop(8000); Log("browser ended by itself: %s, %.0f ms", ended ? "yes" : "NO", Now() - t);
    return 0;
}

static LONG WINAPI Crashed(EXCEPTION_POINTERS* e) {
    HMODULE m = nullptr; wchar_t name[MAX_PATH] = L"?";
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)e->ExceptionRecord->ExceptionAddress, &m);
    if (m) GetModuleFileNameW(m, name, MAX_PATH);
    Log("CRASH 0x%lX in %s + 0x%llX, thread %lu, touching 0x%llX", e->ExceptionRecord->ExceptionCode, Utf8(name).c_str(), (uint64_t)e->ExceptionRecord->ExceptionAddress - (uint64_t)m, GetCurrentThreadId(),
        e->ExceptionRecord->NumberParameters > 1 ? (uint64_t)e->ExceptionRecord->ExceptionInformation[1] : 0);
    void* stack[24]; CONTEXT c = *e->ContextRecord; int n = 0;
    while (n < 24 && c.Rip) {
        stack[n++] = (void*)c.Rip;
        DWORD64 base; PRUNTIME_FUNCTION f = RtlLookupFunctionEntry(c.Rip, &base, nullptr);
        if (!f) { c.Rip = *(DWORD64*)c.Rsp; c.Rsp += 8; continue; }
        void* handler; DWORD64 frame; RtlVirtualUnwind(0, base, c.Rip, f, &c, &handler, &frame, nullptr);
    }
    for (int i = 0; i < n; i++) {
        m = nullptr; name[0] = 0;
        GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)stack[i], &m);
        if (m) GetModuleFileNameW(m, name, MAX_PATH);
        std::string s = Utf8(name); size_t cut = s.find_last_of('\\');
        Log("   %s + 0x%llX", s.substr(cut == std::string::npos ? 0 : cut + 1).c_str(), (uint64_t)stack[i] - (uint64_t)m);
    }
    return EXCEPTION_EXECUTE_HANDLER;
}

int main(int argc, char** argv) {
    SetUnhandledExceptionFilter(Crashed);
    Options o; o.fps = 144;
    for (int i = 1; i < argc; i++) {
        std::string a = argv[i]; auto v = [&] { return std::string(i + 1 < argc ? argv[++i] : ""); };
        if (a == "--dll") o.dll = v(); else if (a == "--url") o.url = v(); else if (a == "--page") o.page = v(); else if (a == "--shot") o.shot = v();
        else if (a == "--size") sscanf_s(v().c_str(), "%dx%d", &o.width, &o.height); else if (a == "--seconds") o.seconds = atof(v().c_str()); else if (a == "--wait") o.wait = atof(v().c_str());
        else if (a == "--fps") o.fps = atoi(v().c_str()); else if (a == "--bytes") o.bytes = true; else if (a == "--safe") o.safe = true; else if (a == "--input") o.input = true; else if (a == "--kill") o.kill = true; else if (a == "--crash") o.crash = atoi(v().c_str()); else if (a == "--kill-until") o.killUntil = atof(v().c_str());
        else if (a == "--opens") o.opens = atoi(v().c_str()); else if (a == "--script") o.script = v(); else if (a == "--profile") o.profile = v(); else if (a == "--extension") o.extension = v(); else if (a == "--arguments") o.arguments = v();
        else if (a == "--serve") { auto s = v(); size_t cut = s.find('='); o.serve.push_back({ s.substr(0, cut), s.substr(cut + 1) }); }     // <address>=<file>
        else if (a == "--every") o.every = v();         // a script for every page and frame, from a file
        else if (a == "--windows") o.windows = true; else if (a == "--loud") o.loud = true;
        else if (a == "--click" || a == "--hover") { sscanf_s(v().c_str(), "%d,%d", &o.clickX, &o.clickY); o.hover = a == "--hover"; }
        else if (a == "--scale") o.scale = atof(v().c_str()); else if (a == "--log") fopen_s(&g_log, v().c_str(), "w"); else if (a == "--quiet") g_quiet = true;
        else { Log("unknown option %s", a.c_str()); return 2; }
    }
    if (o.url.empty()) o.url = "https://bench.example/page";
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);     // like the game
    timeBeginPeriod(1);
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    SetEnvironmentVariableW(L"WEBVIEW2_USER_DATA_FOLDER", Wide(o.profile).c_str());
    if (FAILED(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, nullptr, 0, D3D11_SDK_VERSION, &g_device, nullptr, &g_context))) { Log("no Direct3D 11"); return 1; }
    g_dll = LoadLibraryW(Wide(o.dll).c_str());
    if (!g_dll) { Log("can't load %s: %lu", o.dll.c_str(), GetLastError()); return 1; }
    int result = Run(o);
    Log("done");
    return result;
}
