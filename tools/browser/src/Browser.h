#pragma once
#include "Picture.h"
#include <wrl.h>
#include <WebView2.h>
#include <deque>
#include <functional>
#include <map>
#include <string>

using Microsoft::WRL::ComPtr;

// The numbers C# sees (MotdPageState in Native.cs).
enum PageState { PageStarting = 0, PageReady = 1, PageFailed = -1, PageClosed = -2 };

struct MouseInput {
    enum Kind { Move = 0, Down = 1, Up = 2, Wheel = 3, Leave = 4 };
    int kind, x, y;
    int button;         // 0 left, 1 right, 2 middle, 3 back, 4 forward
    int buttons;        // held down: 1 left, 2 right, 4 middle
    int clicks;         // 1, 2 for the second press of a double click, and so on
    int modifiers;      // 1 Alt, 2 Ctrl, 8 Shift
    float wheelX, wheelY;   // in page pixels, down and right positive
};

// One web page, drawn off screen.
//
// The game's thread only ever puts work in a line and takes messages out of one, so nothing the
// browser does can make the game wait. Everything marked "browser thread" runs on that thread.
class Page : public std::enable_shared_from_this<Page> {
public:
    Page(int id, int width, int height, double scale, bool muted, bool safe) : id(id), width_(width), height_(height), scale_(scale), muted_(muted), safe_(safe) {}

    const int id;
    std::atomic<int> state{ PageStarting };
    const std::shared_ptr<Picture> picture = std::make_shared<Picture>();

    // Any thread. Messages for C#: "word" or "word:text", see Say() calls.
    void Say(std::wstring message);
    int NextMessage(wchar_t* buffer, int capacity);

    // Browser thread.
    void Create(ICoreWebView2Environment* environment);
    void WhenReady(std::function<void(Page&)> work);    // at once, or as soon as the page is there
    void Close();
    void Fail(const wchar_t* what, HRESULT why);
    void Lost(std::wstring message);    // it is gone, and waits to be created again
    void Go(std::wstring url);
    void Run(const std::wstring& script);
    void RunOnEveryPage(std::wstring script);
    void Size(int width, int height, double scale);
    void Show(bool visible);
    void Mute(bool muted);
    void History(int step);             // -1 back, 1 forward, 0 reload
    void Mouse(const MouseInput& input);
    void Key(bool down, int key, int modifiers, bool repeat, const std::wstring& text);
    void Type(const std::wstring& text);
    void Tick();
    void TakeSlowRoad();                // for good: Windows has stopped handing out pictures
    void ExtensionSettled();

private:
    template <class Then> void Protocol(const wchar_t* method, const std::wstring& parameters, Then then);
    void Protocol(const wchar_t* method, const std::wstring& parameters);
    void Created(ICoreWebView2CompositionController* made);
    void NotMade(HRESULT why);
    void Crashed();
    void AddScript(const std::wstring& script);
    void Listen();
    void GoNow();
    void SendMove();
    void SlowPicture();
    std::wstring MouseJson(const wchar_t* type, const MouseInput& input);

    std::mutex sayLock_;
    std::deque<std::wstring> said_;

    int width_, height_;
    double scale_;
    bool muted_, visible_ = true;
    bool safe_;                             // safe mode, see Motd_Safe
    int browser_ = 0;                       // which one it lives in, see Browser::Which
    int attempt_ = 0, tries_ = 0;
    uint64_t againAt_ = 0;
    std::vector<std::function<void(Page&)>> later_;
    std::vector<std::wstring> scripts_;     // for every page; put in again after a restart
    std::wstring goal_;                     // where to go once everything that has to come first is in
    bool asked_ = false;                    // sent there, and not yet on the way
    UINT64 newest_ = 0;                     // which trip it is on
    int scriptsUnderway_ = 0;
    bool extensionSettled_ = false;

    ComPtr<ICoreWebView2CompositionController> composition_;
    ComPtr<ICoreWebView2Controller> controller_;
    ComPtr<ICoreWebView2> web_;
    winrt::Windows::UI::Composition::ContainerVisual root_{ nullptr }, holder_{ nullptr };

    MouseInput move_{};
    bool moveUnderway_ = false, moveWaiting_ = false;
    int hangs_ = 0;

    bool capturing_ = false;                // Windows hands us the pictures
    uint64_t shownSince_ = 0;
    bool slow_ = false, stay_ = false, slowUnderway_ = false;
};

struct Setup {
    std::wstring folder;        // the browser's profile: cookies, cache, the ad blocker's lists
    std::wstring arguments;
    std::wstring extension;     // folder of an unpacked browser extension, or empty
};

// The browser: one thread, one environment, all pages.
class Browser {
public:
    static void Prepare(Setup setup);
    static void PrepareCard(ID3D11Device* game, bool linear);
    static void Do(std::function<void()> work);     // runs it on the browser thread, starts that if need be
    static void Open(std::shared_ptr<Page> page);
    static bool Stop(int milliseconds);             // closes everything and waits for the browser to end

    // Browser thread.
    static std::shared_ptr<Card> GraphicsCard();
    static winrt::Windows::UI::Composition::Compositor& Composer();
    static HWND Window();
    static void Forget(int id);
    static int Which();                             // counts up with every browser started
    static void BrowserGone(int which);
    static void Remake(Page& page);
    static void ExtensionToo();                     // has it loaded again with the next page
    static void NoUse(int which);
    static void UseExtension(ICoreWebView2* web);

    // A page of our own at a made-up address, see Motd_Serve.
    struct Served { std::wstring type, headers; std::string body; };
    static void Serve(std::wstring url, Served what);
    static bool FindServed(const std::wstring& url, Served& what);
    static std::vector<std::wstring> ServedHosts();
};
