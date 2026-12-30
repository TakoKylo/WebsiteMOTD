// What the mod calls (Native.cs). Pages are numbers: a call about one that is gone does nothing.
#include "Browser.h"
#include "Guard.h"

#define EXPORT extern "C" __declspec(dllexport)

// Never destroyed, see Browser.cpp.
static std::mutex& g_pagesLock = *new std::mutex();
static std::map<int, std::shared_ptr<Page>>& g_open = *new std::map<int, std::shared_ptr<Page>>();
static int g_next = 1;

static std::shared_ptr<Page> Find(int id) {
    std::lock_guard<std::mutex> hold(g_pagesLock);
    auto found = g_open.find(id);
    return found == g_open.end() ? nullptr : found->second;
}

static std::wstring Str(const wchar_t* text) { return text ? std::wstring(text) : std::wstring(); }

// Hands the work to the browser thread. A page that isn't there yet gets it later, in order: the
// browser thread creates pages and does its work one after the other, but creating one takes a while.
template <class Work> static void With(int id, Work work) {
    Guard([&] { if (auto page = Find(id)) Browser::Do([page, work] { page->WhenReady(work); }); });
}

EXPORT int Motd_Version() { return 2; }

// The version of Microsoft's WebView2 on this PC. 0: there is none.
EXPORT int Motd_Runtime(wchar_t* version, int capacity) {
    int length = 0;
    Guard([&] {
        LPWSTR found = nullptr;
        if (FAILED(GetAvailableCoreWebView2BrowserVersionString(nullptr, &found)) || !found) return;
        length = (int)wcslen(found);
        if (version && capacity > 0) wcsncpy_s(version, capacity, found, _TRUNCATE);
        CoTaskMemFree(found);
    });
    return length;
}

// Before the first page. "gameTexture" is any texture of the game's (GetNativeTexturePtr) if it
// draws with Direct3D 11, else null.
EXPORT void Motd_Setup(const wchar_t* folder, const wchar_t* arguments, const wchar_t* extension, IUnknown* gameTexture, int linear) {
    Guard([&] {
        Browser::Prepare({ Str(folder), Str(arguments), Str(extension) });
        winrt::com_ptr<ID3D11DeviceChild> texture;
        winrt::com_ptr<ID3D11Device> device;
        if (gameTexture && SUCCEEDED(gameTexture->QueryInterface(IID_PPV_ARGS(texture.put())))) texture->GetDevice(device.put());
        Browser::PrepareCard(device.get(), linear != 0);
    });
}

// A page of the mod's own at an address that doesn't exist, such as https://screen.example/player.
// Call it before opening pages.
EXPORT void Motd_Serve(const wchar_t* url, const wchar_t* type, const wchar_t* headers, const void* body, int length) {
    Guard([&] { Browser::Serve(Str(url), { Str(type), Str(headers), std::string((const char*)body, (size_t)length) }); });
}

// Safe mode, for a PC where the game has crashed without it. Pages opened from now on have nothing in the game but the
// browser itself: no capture by Windows, no graphics device of their own, no texture shared with the game's. Their
// pictures come by the slow road. MOTD_PICTURES=slow in the environment does the same.
static std::atomic<bool> g_safe{ false };
EXPORT void Motd_Safe(int safe) { g_safe = safe != 0; }

static bool IsSafe() {
    static const bool always = [] {
        wchar_t value[8] = L"";
        return GetEnvironmentVariableW(L"MOTD_PICTURES", value, ARRAYSIZE(value)) > 0 && !_wcsicmp(value, L"slow");
    }();
    return always || g_safe;
}

EXPORT int Motd_Open(int width, int height, float scale, int muted) {
    int id = 0;
    Guard([&] {
        std::shared_ptr<Page> page;
        {
            std::lock_guard<std::mutex> hold(g_pagesLock);
            page = std::make_shared<Page>(g_next++, width, height, scale > 0 ? scale : 1.0, muted != 0, IsSafe());
            g_open[page->id] = page;
        }
        Browser::Open(page);
        id = page->id;
    });
    return id;
}

EXPORT void Motd_Close(int id) {
    Guard([&] {
        auto page = Find(id);
        if (!page) return;
        {
            std::lock_guard<std::mutex> hold(g_pagesLock);
            g_open.erase(id);
        }
        Browser::Do([page] { page->Close(); });
    });
}

EXPORT int Motd_State(int id) { auto page = Find(id); return page ? page->state.load() : PageClosed; }

// The next message, or 0. Negative: it needs a buffer of that many characters.
EXPORT int Motd_Next(int id, wchar_t* buffer, int capacity) {
    int length = 0;
    Guard([&] { if (auto page = Find(id)) length = page->NextMessage(buffer, capacity); });
    return length;
}

EXPORT void Motd_Go(int id, const wchar_t* url) { With(id, [url = Str(url)](Page& page) { page.Go(url); }); }
EXPORT void Motd_Run(int id, const wchar_t* script) { With(id, [script = Str(script)](Page& page) { page.Run(script); }); }
EXPORT void Motd_RunOnEveryPage(int id, const wchar_t* script) { With(id, [script = Str(script)](Page& page) { page.RunOnEveryPage(script); }); }
EXPORT void Motd_Size(int id, int width, int height, float scale) { With(id, [=](Page& page) { page.Size(width, height, scale > 0 ? scale : 1.0); }); }
EXPORT void Motd_Show(int id, int visible) { With(id, [=](Page& page) { page.Show(visible != 0); }); }
EXPORT void Motd_Mute(int id, int muted) { With(id, [=](Page& page) { page.Mute(muted != 0); }); }
EXPORT void Motd_History(int id, int step) { With(id, [=](Page& page) { page.History(step); }); }
EXPORT void Motd_Type(int id, const wchar_t* text) { With(id, [text = Str(text)](Page& page) { page.Type(text); }); }
EXPORT void Motd_Key(int id, int down, int key, int modifiers, int repeat, const wchar_t* text) {
    With(id, [=, text = Str(text)](Page& page) { page.Key(down != 0, key, modifiers, repeat != 0, text); });
}
EXPORT void Motd_Mouse(int id, const MouseInput* input) {
    if (input) With(id, [input = *input](Page& page) { page.Mouse(input); });
}

// For when a video plays and Windows still doesn't deliver pictures of it.
EXPORT void Motd_TakeSlowRoad(int id) { With(id, [](Page& page) { page.TakeSlowRoad(); }); }

// While nobody looks at the page its pictures aren't copied. Sound and scripts go on.
EXPORT void Motd_Sleep(int id, int asleep) { if (auto page = Find(id)) page->picture->asleep = asleep != 0; }

EXPORT int Motd_Take(int id, Frame* frame) {
    int newer = 0;
    Guard([&] { auto page = Find(id); if (page && frame && page->picture->Take(*frame)) newer = 1; });
    return newer;
}

EXPORT int Motd_AsBytes(int id) { auto page = Find(id); return page && page->picture->AsBytes() ? 1 : 0; }

EXPORT int Motd_Read(int id, void* buffer, int capacity, long long after, int* width, int* height, long long* number) {
    int bytes = 0;
    Guard([&] {
        int w = 0, h = 0;
        int64_t n = after;
        if (auto page = Find(id)) bytes = page->picture->Read(buffer, capacity, after, w, h, n);
        if (width) *width = w;
        if (height) *height = h;
        if (number) *number = n;
    });
    return bytes;
}

// Pictures Windows has delivered so far.
EXPORT long long Motd_Arrived(int id) { auto page = Find(id); return page ? page->picture->arrived.load() : 0; }

EXPORT unsigned long Motd_LastFault() { return g_lastFault; }

// At the end of the game: closes all pages and gives the browser time to end by itself. One that is
// cut off leaves a damaged profile behind.
EXPORT int Motd_Stop(int milliseconds) {
    bool ended = false;
    Guard([&] {
        {
            std::lock_guard<std::mutex> hold(g_pagesLock);
            g_open.clear();
        }
        ended = Browser::Stop(milliseconds);
    });
    return ended ? 1 : 0;
}
