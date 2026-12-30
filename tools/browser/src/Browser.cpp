#include "Browser.h"
#include "Guard.h"
#include <WebView2EnvironmentOptions.h>
#include <DispatcherQueue.h>
#include <shlwapi.h>
#include <wincodec.h>
#include <winrt/Windows.System.h>
#include <winrt/Windows.Foundation.Numerics.h>
#include <algorithm>

using Microsoft::WRL::Callback;
using Microsoft::WRL::Make;
namespace wuc = winrt::Windows::UI::Composition;

std::atomic<unsigned long> g_lastFault{ 0 };

// A handler for one of the browser's events or answers. Whatever goes wrong in it ends there.
template <class Handler, class Work> static auto On(Work work) {
    return Callback<Handler>([work](auto... arguments) -> HRESULT {
        Guard([&] { work(arguments...); });
        return S_OK;
    });
}

// The browser hands out strings that have to be given back.
struct Text {
    LPWSTR text = nullptr;
    ~Text() { if (text) CoTaskMemFree(text); }
    LPWSTR* operator&() { return &text; }
    std::wstring str() const { return text ? std::wstring(text) : std::wstring(); }
};

static std::wstring Format(const wchar_t* format, ...) {
    wchar_t buffer[1024];
    va_list arguments;
    va_start(arguments, format);
    int length = _vsnwprintf_s(buffer, _TRUNCATE, format, arguments);
    va_end(arguments);
    return std::wstring(buffer, length < 0 ? wcslen(buffer) : (size_t)length);
}

static std::wstring Json(const std::wstring& text) {
    std::wstring json = L"\"";
    for (wchar_t c : text) {
        if (c == L'"' || c == L'\\') { json += L'\\'; json += c; }
        else if (c < 0x20 || (c >= 0xD800 && c < 0xE000)) json += Format(L"\\u%04x", c);
        else json += c;
    }
    return json + L"\"";
}

static bool Starts(const std::wstring& text, const wchar_t* with) { return text.compare(0, wcslen(with), with) == 0; }

static std::wstring HostOf(const std::wstring& url) {
    size_t from = url.find(L"://");
    if (from == std::wstring::npos) return L"";
    return url.substr(0, url.find(L'/', from + 3));
}

// ---------------------------------------------------------------------------------------------
//  The browser thread
// ---------------------------------------------------------------------------------------------

// Nothing in here is ever destroyed. When the game ends, Windows ends all of its threads but one and
// then has every DLL tidy up. Letting go of the browser at that point waits for one of those threads,
// and the game's process never ends.
template <class T> static T& Kept() { return *new T(); }

namespace {
    std::mutex& g_lock = Kept<std::mutex>();
    std::deque<std::function<void()>>& g_work = Kept<std::deque<std::function<void()>>>();
    HANDLE g_wake = nullptr;
    bool g_running = false;
    Setup& g_setup = Kept<Setup>();
    winrt::com_ptr<ID3D11Device>& g_game = Kept<winrt::com_ptr<ID3D11Device>>();
    bool g_linear = true;
    std::map<std::wstring, Browser::Served>& g_served = Kept<std::map<std::wstring, Browser::Served>>();
    HANDLE g_ended = nullptr;           // set while no browser process of ours is alive

    // Only the browser thread touches these.
    HWND g_window = nullptr;
    struct Composing { winrt::Windows::System::DispatcherQueueController queue{ nullptr }; wuc::Compositor composer{ nullptr }; };
    Composing& g_composing = Kept<Composing>();
    std::shared_ptr<Card>& g_card = Kept<std::shared_ptr<Card>>();
    std::map<int, std::shared_ptr<Page>>& g_pages = Kept<std::map<int, std::shared_ptr<Page>>>();
    ComPtr<ICoreWebView2Environment>& g_environment = Kept<ComPtr<ICoreWebView2Environment>>();
    ComPtr<ICoreWebView2Environment>& g_leaving = Kept<ComPtr<ICoreWebView2Environment>>();     // tells when its browser has ended, for as long as somebody holds it
    bool g_making = false;
    int g_which = 0;
    std::wstring& g_folder = Kept<std::wstring>();
    uint64_t g_restartAt = 0;
    std::deque<uint64_t>& g_restarts = Kept<std::deque<uint64_t>>();
    int g_extension = 0;                // 0 not asked for yet, 1 underway, 2 settled
    uint64_t g_extensionSince = 0;
}

static void MakeEnvironment();

static void Settle() {
    g_extension = 2;
    for (auto& page : g_pages) page.second->ExtensionSettled();
}

static void Tick() {
    uint64_t now = GetTickCount64();
    if (g_restartAt && now >= g_restartAt) {
        g_restartAt = 0;
        if (!g_pages.empty()) MakeEnvironment();
    }
    // An ad blocker that takes forever must not hold up the page.
    if (g_extension == 1 && now - g_extensionSince > 4000) Settle();
    for (auto& page : g_pages) page.second->Tick();
}

static DWORD WINAPI Run(void*) {
    SetThreadDescription(GetCurrentThread(), L"MOTD browser");
    Guard([] {
        CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
        DispatcherQueueOptions options{ sizeof(options), DQTYPE_THREAD_CURRENT, DQTAT_COM_NONE };
        winrt::check_hresult(CreateDispatcherQueueController(options,
            reinterpret_cast<ABI::Windows::System::IDispatcherQueueController**>(winrt::put_abi(g_composing.queue))));
        g_composing.composer = wuc::Compositor();
    });
    // The browser wants a window to belong to. This one is only an address for messages: it is on
    // no screen, can't become the window in front, and so can't take the keyboard from the game.
    g_window = CreateWindowExW(0, L"STATIC", L"MOTD browser", 0, 0, 0, 0, 0, HWND_MESSAGE, nullptr, nullptr, nullptr);

    uint64_t ticked = 0;
    for (;;) {
        MsgWaitForMultipleObjectsEx(1, &g_wake, 8, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
        for (;;) {
            std::function<void()> work;
            {
                std::lock_guard<std::mutex> hold(g_lock);
                if (g_work.empty()) break;
                work = std::move(g_work.front());
                g_work.pop_front();
            }
            Guard([&] { work(); });
        }
        MSG message;
        while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
            TranslateMessage(&message);
            Guard([&] { DispatchMessageW(&message); });
        }
        if (GetTickCount64() - ticked >= 8) { ticked = GetTickCount64(); Guard([] { Tick(); }); }
    }
}

void Browser::Do(std::function<void()> work) {
    std::lock_guard<std::mutex> hold(g_lock);
    if (!g_running) {
        if (!g_wake) g_wake = CreateEventW(nullptr, FALSE, FALSE, nullptr);
        if (!g_ended) g_ended = CreateEventW(nullptr, TRUE, TRUE, nullptr);
        HANDLE thread = CreateThread(nullptr, 0, Run, nullptr, 0, nullptr);
        if (!thread) return;
        CloseHandle(thread);
        g_running = true;
    }
    g_work.push_back(std::move(work));
    SetEvent(g_wake);
}

void Browser::Prepare(Setup setup) {
    std::lock_guard<std::mutex> hold(g_lock);
    g_setup = std::move(setup);
}

void Browser::PrepareCard(ID3D11Device* game, bool linear) {
    std::lock_guard<std::mutex> hold(g_lock);
    g_game.copy_from(game);
    g_linear = linear;
}

std::shared_ptr<Card> Browser::GraphicsCard() {
    if (g_card && !g_card->Lost()) return g_card;
    winrt::com_ptr<ID3D11Device> game;
    bool linear;
    {
        std::lock_guard<std::mutex> hold(g_lock);
        game = g_game;
        linear = g_linear;
    }
    return g_card = Card::Make(game.get(), linear);
}

wuc::Compositor& Browser::Composer() { return g_composing.composer; }
HWND Browser::Window() { return g_window; }

void Browser::Serve(std::wstring url, Served what) {
    std::lock_guard<std::mutex> hold(g_lock);
    g_served[std::move(url)] = std::move(what);
}

bool Browser::FindServed(const std::wstring& url, Served& what) {
    std::lock_guard<std::mutex> hold(g_lock);
    auto found = g_served.find(url.substr(0, url.find_first_of(L"?#")));
    if (found == g_served.end()) return false;
    what = found->second;
    return true;
}

std::vector<std::wstring> Browser::ServedHosts() {
    std::lock_guard<std::mutex> hold(g_lock);
    std::vector<std::wstring> hosts;
    for (auto& served : g_served) {
        std::wstring host = HostOf(served.first);
        if (std::find(hosts.begin(), hosts.end(), host) == hosts.end()) hosts.push_back(host);
    }
    return hosts;
}

static void Environment(HRESULT result, ICoreWebView2Environment* made) {
    g_making = false;
    if (FAILED(result) || !made) {
        // Someone else has this profile open with other settings, such as another version of the mod
        // in a second game. Take the one next to it.
        if (result == HRESULT_FROM_WIN32(ERROR_INVALID_STATE) && !Starts(g_folder.substr(g_folder.size() - 2), L"-2")) {
            g_folder += L"-2";
            MakeEnvironment();
            return;
        }
        for (auto& page : g_pages) page.second->Fail(L"environment", FAILED(result) ? result : E_FAIL);
        return;
    }
    g_environment = made;
    int which = ++g_which;
    ComPtr<ICoreWebView2Environment5> five;
    if (SUCCEEDED(made->QueryInterface(IID_PPV_ARGS(&five)))) {
        ResetEvent(g_ended);
        five->add_BrowserProcessExited(On<ICoreWebView2BrowserProcessExitedEventHandler>([which](ICoreWebView2Environment*, ICoreWebView2BrowserProcessExitedEventArgs* e) {
            if (which == g_which) SetEvent(g_ended);
            // Pages tell of a crash too, and sooner. But there may be none yet.
            COREWEBVIEW2_BROWSER_PROCESS_EXIT_KIND kind = COREWEBVIEW2_BROWSER_PROCESS_EXIT_KIND_NORMAL;
            e->get_BrowserProcessExitKind(&kind);
            if (kind == COREWEBVIEW2_BROWSER_PROCESS_EXIT_KIND_FAILED) Browser::Do([which] { Browser::BrowserGone(which); });
        }).Get(), nullptr);
    }
    g_extension = 0;
    auto pages = g_pages;
    for (auto& page : pages) page.second->Create(made);
}

static void MakeEnvironment() {
    if (g_making || g_environment) return;
    g_making = true;
    Setup setup;
    {
        std::lock_guard<std::mutex> hold(g_lock);
        setup = g_setup;
    }
    if (g_folder.empty()) g_folder = setup.folder;
    auto options = Make<CoreWebView2EnvironmentOptions>();
    options->put_AdditionalBrowserArguments(setup.arguments.c_str());
    options->put_AllowSingleSignOnUsingOSPrimaryAccount(FALSE);
    ComPtr<ICoreWebView2EnvironmentOptions6> extensions;
    if (SUCCEEDED(options.As(&extensions))) extensions->put_AreBrowserExtensionsEnabled(TRUE);
    HRESULT asked = CreateCoreWebView2EnvironmentWithOptions(nullptr, g_folder.empty() ? nullptr : g_folder.c_str(), options.Get(),
        On<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler>([](HRESULT result, ICoreWebView2Environment* made) { Environment(result, made); }).Get());
    if (FAILED(asked)) Environment(asked, nullptr);     // then the handler never gets called
}

void Browser::Open(std::shared_ptr<Page> page) {
    Do([page] {
        g_pages[page->id] = page;
        if (g_environment) page->Create(g_environment.Get());
        else if (!g_restartAt) MakeEnvironment();
    });
}

void Browser::Forget(int id) { g_pages.erase(id); }

int Browser::Which() { return g_which; }

void Browser::Remake(Page& page) { if (g_environment) page.Create(g_environment.Get()); }

void Browser::ExtensionToo() { if (g_extension == 2) g_extension = 0; }

// It can't make a page. The next one that is asked for gets a new browser, if nobody lives in this one.
void Browser::NoUse(int which) {
    if (!g_environment || which != g_which) return;
    for (auto& page : g_pages) if (page.second->state == PageReady || page.second->state == PageStarting) return;
    g_environment = nullptr;
    SetEvent(g_ended);
}

// Every page of it tells, and the browser itself. Only the first time counts.
void Browser::BrowserGone(int which) {
    if (!g_environment || which != g_which) return;
    g_environment = nullptr;
    SetEvent(g_ended);
    uint64_t now = GetTickCount64();
    while (!g_restarts.empty() && now - g_restarts.front() > 10 * 60 * 1000) g_restarts.pop_front();
    g_restarts.push_back(now);
    auto pages = g_pages;
    if (g_restarts.size() > 4) {
        for (auto& page : pages) page.second->Fail(L"browser keeps ending", E_FAIL);
        return;
    }
    for (auto& page : pages) page.second->Lost(L"lost:browser");
    g_restartAt = now + 1000;
}

void Browser::UseExtension(ICoreWebView2* web) {
    if (g_extension == 2) { Settle(); return; }
    if (g_extension == 1) return;
    g_extension = 1;
    g_extensionSince = GetTickCount64();
    std::wstring folder;
    {
        std::lock_guard<std::mutex> hold(g_lock);
        folder = g_setup.extension;
    }
    ComPtr<ICoreWebView2_13> thirteen;
    ComPtr<ICoreWebView2Profile> profile;
    ComPtr<ICoreWebView2Profile7> seven;
    if (folder.empty() || FAILED(web->QueryInterface(IID_PPV_ARGS(&thirteen))) || FAILED(thirteen->get_Profile(&profile)) || FAILED(profile.As(&seven))) {
        Settle();
        return;
    }
    HRESULT asked = seven->AddBrowserExtension(folder.c_str(), On<ICoreWebView2ProfileAddBrowserExtensionCompletedHandler>([](HRESULT result, ICoreWebView2BrowserExtension* extension) {
        Text id;
        if (extension) extension->get_Id(&id);
        for (auto& page : g_pages) page.second->Say(FAILED(result) ? Format(L"extension:0x%08X", (unsigned)result) : L"extension:" + id.str());
        Settle();
    }).Get());
    if (FAILED(asked)) Settle();
}

bool Browser::Stop(int milliseconds) {
    {
        std::lock_guard<std::mutex> hold(g_lock);
        if (!g_running) return true;
    }
    HANDLE closed = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    Do([closed] {
        auto pages = g_pages;
        for (auto& page : pages) page.second->Close();
        g_pages.clear();
        g_leaving = g_environment;
        g_environment = nullptr;
        g_restartAt = 0;
        SetEvent(closed);
    });
    uint64_t from = GetTickCount64();
    bool done = WaitForSingleObject(closed, milliseconds) == WAIT_OBJECT_0;
    // "closed" stays open on purpose if that took too long: the thread may still set it.
    if (done) CloseHandle(closed);
    uint64_t gone = GetTickCount64() - from;
    return done && WaitForSingleObject(g_ended, gone < (uint64_t)milliseconds ? (DWORD)(milliseconds - gone) : 0) == WAIT_OBJECT_0;
}

// ---------------------------------------------------------------------------------------------
//  A page
// ---------------------------------------------------------------------------------------------

// "slow" for tests on a PC whose display is off: Windows then puts together 4 pictures a second.
static bool AlwaysSlow() {
    static const bool slow = [] {
        wchar_t value[8] = L"";
        return GetEnvironmentVariableW(L"MOTD_PICTURES", value, ARRAYSIZE(value)) > 0 && !_wcsicmp(value, L"slow");
    }();
    return slow;
}

void Page::Say(std::wstring message) {
    std::lock_guard<std::mutex> hold(sayLock_);
    if (said_.size() >= 2000) said_.pop_front();    // nobody is listening
    said_.push_back(std::move(message));
}

int Page::NextMessage(wchar_t* buffer, int capacity) {
    std::lock_guard<std::mutex> hold(sayLock_);
    if (said_.empty()) return 0;
    const std::wstring& next = said_.front();
    int needed = (int)next.size() + 1;
    if (!buffer || capacity < needed) return -needed;
    memcpy(buffer, next.c_str(), needed * sizeof(wchar_t));
    said_.pop_front();
    return needed;
}

void Page::Fail(const wchar_t* what, HRESULT why) {
    if (state == PageClosed) return;
    state = PageFailed;
    Say(Format(L"failed:%s 0x%08X", what, (unsigned)why));
}

void Page::Lost(std::wstring message) {
    if (state == PageClosed || state == PageFailed) return;
    state = PageStarting;
    picture->Stop();
    if (controller_) controller_->Close();
    composition_ = nullptr;
    controller_ = nullptr;
    web_ = nullptr;
    root_ = nullptr;
    holder_ = nullptr;
    goal_.clear();
    scriptsUnderway_ = 0;
    extensionSettled_ = false;
    moveUnderway_ = moveWaiting_ = slowUnderway_ = false;
    Say(std::move(message));
}

// The page's own process has ended. It could be loaded again where it is, but when the ad blocker's has ended at the
// same time, as it does when the memory runs out, it may never draw anything after that. A new page always does. The
// ad blocker doesn't come back by itself.
void Page::Crashed() {
    // Not from inside one of its own events. And there is one for every process it had.
    Browser::Do([weak = weak_from_this(), attempt = attempt_] {
        auto self = weak.lock();
        if (!self || self->state != PageReady || self->attempt_ != attempt) return;
        self->Lost(L"crashed");
        Browser::ExtensionToo();
        Browser::Remake(*self);
    });
}

void Page::Close() {
    if (state == PageClosed) return;
    state = PageClosed;
    picture->Stop();
    if (web_) web_->Stop();
    if (controller_) controller_->Close();
    composition_ = nullptr;
    controller_ = nullptr;
    web_ = nullptr;
    root_ = nullptr;
    holder_ = nullptr;
    Browser::Forget(id);
}

void Page::WhenReady(std::function<void(Page&)> work) {
    if (state == PageReady) work(*this);
    else if (state == PageStarting) later_.push_back(std::move(work));
}

void Page::Create(ICoreWebView2Environment* environment) {
    if (state != PageStarting || controller_) return;
    browser_ = Browser::Which();
    againAt_ = 0;
    int attempt = ++attempt_;
    ComPtr<ICoreWebView2Environment3> three;
    HRESULT asked = environment->QueryInterface(IID_PPV_ARGS(&three));
    if (SUCCEEDED(asked)) asked = three->CreateCoreWebView2CompositionController(Browser::Window(),
        On<ICoreWebView2CreateCoreWebView2CompositionControllerCompletedHandler>([weak = weak_from_this(), attempt](HRESULT result, ICoreWebView2CompositionController* made) {
            auto self = weak.lock();
            bool wanted = self && self->state == PageStarting && self->attempt_ == attempt;
            if (wanted && SUCCEEDED(result) && made) {
                self->Created(made);
                return;
            }
            ComPtr<ICoreWebView2Controller> nobodys;
            if (made && SUCCEEDED(made->QueryInterface(IID_PPV_ARGS(&nobodys)))) nobodys->Close();
            if (wanted) self->NotMade(FAILED(result) ? result : E_FAIL);
        }).Get());
    if (FAILED(asked)) NotMade(asked);
}

// The browser may have ended this very moment. Then there is a new one soon.
void Page::NotMade(HRESULT why) {
    if (++tries_ < 5) {
        againAt_ = GetTickCount64() + 1000;
        return;
    }
    Fail(L"page", why);
    Browser::NoUse(browser_);
}

void Page::Created(ICoreWebView2CompositionController* made) {
    composition_ = made;
    if (FAILED(composition_.As(&controller_)) || FAILED(controller_->get_CoreWebView2(&web_)) || !web_) { Fail(L"page", E_NOINTERFACE); return; }

    ComPtr<ICoreWebView2Settings> settings;
    if (SUCCEEDED(web_->get_Settings(&settings))) {
        // Nothing here has a place on the screen for a window of its own.
        settings->put_AreDefaultScriptDialogsEnabled(FALSE);
        settings->put_AreDefaultContextMenusEnabled(FALSE);
        settings->put_IsStatusBarEnabled(FALSE);
        settings->put_AreDevToolsEnabled(FALSE);
        settings->put_IsZoomControlEnabled(FALSE);
        settings->put_AreHostObjectsAllowed(FALSE);
        ComPtr<ICoreWebView2Settings3> three;
        if (SUCCEEDED(settings.As(&three))) three->put_AreBrowserAcceleratorKeysEnabled(FALSE);
        ComPtr<ICoreWebView2Settings4> four;
        if (SUCCEEDED(settings.As(&four))) { four->put_IsGeneralAutofillEnabled(FALSE); four->put_IsPasswordAutosaveEnabled(FALSE); }
        ComPtr<ICoreWebView2Settings5> five;
        if (SUCCEEDED(settings.As(&five))) five->put_IsPinchZoomEnabled(FALSE);
        ComPtr<ICoreWebView2Settings6> six;
        if (SUCCEEDED(settings.As(&six))) six->put_IsSwipeNavigationEnabled(FALSE);
    }
    ComPtr<ICoreWebView2Controller2> two;
    if (SUCCEEDED(controller_.As(&two))) two->put_DefaultBackgroundColor({ 255, 0, 0, 0 });

    root_ = Browser::Composer().CreateContainerVisual();
    root_.Size({ (float)width_, (float)height_ });
    holder_ = Browser::Composer().CreateContainerVisual();
    holder_.RelativeSizeAdjustment({ 1, 1 });
    root_.Children().InsertAtTop(holder_);
    winrt::check_hresult(composition_->put_RootVisualTarget(holder_.as<::IUnknown>().get()));
    Size(width_, height_, scale_);
    Show(visible_);
    Mute(muted_);
    Listen();

    // The page believes it has the keyboard, whatever window is in front; choosing a file and
    // dragging something out of the page would open windows of Windows'.
    Protocol(L"Emulation.setFocusEmulationEnabled", L"{\"enabled\":true}");
    Protocol(L"Page.enable", L"{}");
    Protocol(L"Page.setInterceptFileChooserDialog", L"{\"enabled\":true}");

    AddScript(L"window.Unity={call:function(m){try{window.chrome.webview.postMessage(String(m))}catch(e){}}};window.print=function(){};");
    for (auto& script : scripts_) AddScript(script);

    capturing_ = false;
    if (AlwaysSlow()) stay_ = true;
    if (!stay_) Guard([&] { capturing_ = picture->Start(Browser::GraphicsCard(), root_, width_, height_); });
    shownSince_ = GetTickCount64();
    slow_ = !capturing_;
    Say(capturing_ ? L"picture:capture" : L"picture:slow");

    state = PageReady;
    tries_ = 0;
    Say(L"ready");
    std::vector<std::function<void(Page&)>> later;
    later.swap(later_);
    for (auto& work : later) Guard([&] { work(*this); });
    Browser::UseExtension(web_.Get());
}

void Page::Listen() {
    auto weak = weak_from_this();
    web_->add_WebMessageReceived(On<ICoreWebView2WebMessageReceivedEventHandler>([weak](ICoreWebView2*, ICoreWebView2WebMessageReceivedEventArgs* e) {
        Text text;
        auto self = weak.lock();
        if (self && SUCCEEDED(e->TryGetWebMessageAsString(&text))) self->Say(L"js:" + text.str());
    }).Get(), nullptr);

    web_->add_NavigationStarting(On<ICoreWebView2NavigationStartingEventHandler>([weak](ICoreWebView2*, ICoreWebView2NavigationStartingEventArgs* e) {
        Text uri;
        e->get_Uri(&uri);
        std::wstring to = uri.str();
        if (!Starts(to, L"https://") && !Starts(to, L"http://") && !Starts(to, L"about:")) { e->put_Cancel(TRUE); return; }
        auto self = weak.lock();
        if (!self) return;
        e->get_NavigationId(&self->newest_);
        self->asked_ = false;
        self->Say(L"start:" + to);
    }).Get(), nullptr);

    web_->add_NavigationCompleted(On<ICoreWebView2NavigationCompletedEventHandler>([weak](ICoreWebView2* web, ICoreWebView2NavigationCompletedEventArgs* e) {
        auto self = weak.lock();
        if (!self) return;
        // How it went with a page that another one has been asked for since is of no interest.
        UINT64 id = 0;
        e->get_NavigationId(&id);
        if (self->asked_ || id != self->newest_) return;
        BOOL good = FALSE;
        COREWEBVIEW2_WEB_ERROR_STATUS status = COREWEBVIEW2_WEB_ERROR_STATUS_UNKNOWN;
        int http = 0;
        e->get_IsSuccess(&good);
        e->get_WebErrorStatus(&status);
        ComPtr<ICoreWebView2NavigationCompletedEventArgs2> two;
        if (SUCCEEDED(e->QueryInterface(IID_PPV_ARGS(&two)))) two->get_HttpStatusCode(&http);
        Text source;
        web->get_Source(&source);
        if (good) self->Say(L"loaded:" + source.str());
        else if (status != COREWEBVIEW2_WEB_ERROR_STATUS_OPERATION_CANCELED) self->Say(Format(L"broken:%d:%d:", (int)status, http) + source.str());
    }).Get(), nullptr);

    web_->add_SourceChanged(On<ICoreWebView2SourceChangedEventHandler>([weak](ICoreWebView2* web, ICoreWebView2SourceChangedEventArgs*) {
        Text source;
        web->get_Source(&source);
        if (auto self = weak.lock()) self->Say(L"url:" + source.str());
    }).Get(), nullptr);

    web_->add_HistoryChanged(On<ICoreWebView2HistoryChangedEventHandler>([weak](ICoreWebView2* web, ::IUnknown*) {
        BOOL back = FALSE, forward = FALSE;
        web->get_CanGoBack(&back);
        web->get_CanGoForward(&forward);
        if (auto self = weak.lock()) self->Say(Format(L"history:%d%d", back ? 1 : 0, forward ? 1 : 0));
    }).Get(), nullptr);

    web_->add_DocumentTitleChanged(On<ICoreWebView2DocumentTitleChangedEventHandler>([weak](ICoreWebView2* web, ::IUnknown*) {
        Text title;
        web->get_DocumentTitle(&title);
        if (auto self = weak.lock()) self->Say(L"title:" + title.str());
    }).Get(), nullptr);

    // A link that wants a window of its own opens in this one, if a click asked for it. What scripts
    // open by themselves is advertising.
    web_->add_NewWindowRequested(On<ICoreWebView2NewWindowRequestedEventHandler>([](ICoreWebView2* web, ICoreWebView2NewWindowRequestedEventArgs* e) {
        e->put_Handled(TRUE);
        BOOL clicked = FALSE;
        Text uri;
        e->get_IsUserInitiated(&clicked);
        e->get_Uri(&uri);
        if (clicked && (Starts(uri.str(), L"https://") || Starts(uri.str(), L"http://"))) web->Navigate(uri.text);
    }).Get(), nullptr);

    web_->add_PermissionRequested(On<ICoreWebView2PermissionRequestedEventHandler>([](ICoreWebView2*, ICoreWebView2PermissionRequestedEventArgs* e) {
        // Moving through a video or starting it with sound is what the pages are here for.
        COREWEBVIEW2_PERMISSION_KIND kind = COREWEBVIEW2_PERMISSION_KIND_UNKNOWN_PERMISSION;
        e->get_PermissionKind(&kind);
        e->put_State(kind == COREWEBVIEW2_PERMISSION_KIND_AUTOPLAY ? COREWEBVIEW2_PERMISSION_STATE_ALLOW : COREWEBVIEW2_PERMISSION_STATE_DENY);
    }).Get(), nullptr);

    // "Leave this page?" Yes. Every other question a script asks gets no answer.
    web_->add_ScriptDialogOpening(On<ICoreWebView2ScriptDialogOpeningEventHandler>([](ICoreWebView2*, ICoreWebView2ScriptDialogOpeningEventArgs* e) {
        COREWEBVIEW2_SCRIPT_DIALOG_KIND kind = COREWEBVIEW2_SCRIPT_DIALOG_KIND_ALERT;
        e->get_Kind(&kind);
        if (kind == COREWEBVIEW2_SCRIPT_DIALOG_KIND_BEFOREUNLOAD) e->Accept();
    }).Get(), nullptr);

    web_->add_ProcessFailed(On<ICoreWebView2ProcessFailedEventHandler>([weak](ICoreWebView2*, ICoreWebView2ProcessFailedEventArgs* e) {
        auto self = weak.lock();
        if (!self) return;
        COREWEBVIEW2_PROCESS_FAILED_KIND kind = COREWEBVIEW2_PROCESS_FAILED_KIND_BROWSER_PROCESS_EXITED;
        e->get_ProcessFailedKind(&kind);
        self->Say(Format(L"process:%d", (int)kind));
        switch (kind) {
        case COREWEBVIEW2_PROCESS_FAILED_KIND_BROWSER_PROCESS_EXITED:
            // Not from inside one of its own events: that takes the page down.
            Browser::Do([which = self->browser_] { Browser::BrowserGone(which); });
            break;
        case COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_EXITED:
        case COREWEBVIEW2_PROCESS_FAILED_KIND_FRAME_RENDER_PROCESS_EXITED:
            self->Crashed();
            break;
        case COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_UNRESPONSIVE:
            if (++self->hangs_ == 3) self->Crashed();       // told every few seconds for as long as it hangs
            break;
        default: break;                 // the browser starts the others anew by itself
        }
    }).Get(), nullptr);

    ComPtr<ICoreWebView2_2> two;
    if (SUCCEEDED(web_.As(&two))) two->add_WebResourceRequested(On<ICoreWebView2WebResourceRequestedEventHandler>([](ICoreWebView2* web, ICoreWebView2WebResourceRequestedEventArgs* e) {
        ComPtr<ICoreWebView2WebResourceRequest> request;
        ComPtr<ICoreWebView2_2> two;
        ComPtr<ICoreWebView2Environment> environment;
        ComPtr<ICoreWebView2WebResourceResponse> response;
        Text uri;
        if (FAILED(e->get_Request(&request)) || FAILED(request->get_Uri(&uri)) || FAILED(web->QueryInterface(IID_PPV_ARGS(&two))) || FAILED(two->get_Environment(&environment))) return;
        Browser::Served what;
        bool found = Browser::FindServed(uri.str(), what);
        ComPtr<IStream> body;
        body.Attach(SHCreateMemStream((const BYTE*)what.body.data(), (UINT)what.body.size()));
        std::wstring headers = found ? L"Content-Type: " + what.type + L"\r\n" + what.headers : L"";
        if (SUCCEEDED(environment->CreateWebResourceResponse(body.Get(), found ? 200 : 404, found ? L"OK" : L"Not Found", headers.c_str(), &response))) e->put_Response(response.Get());
    }).Get(), nullptr);
    for (auto& host : Browser::ServedHosts()) web_->AddWebResourceRequestedFilter((host + L"/*").c_str(), COREWEBVIEW2_WEB_RESOURCE_CONTEXT_ALL);

    ComPtr<ICoreWebView2_4> four;
    if (SUCCEEDED(web_.As(&four))) four->add_DownloadStarting(On<ICoreWebView2DownloadStartingEventHandler>([](ICoreWebView2*, ICoreWebView2DownloadStartingEventArgs* e) {
        e->put_Cancel(TRUE);
    }).Get(), nullptr);
    ComPtr<ICoreWebView2_5> five;
    if (SUCCEEDED(web_.As(&five))) five->add_ClientCertificateRequested(On<ICoreWebView2ClientCertificateRequestedEventHandler>([](ICoreWebView2*, ICoreWebView2ClientCertificateRequestedEventArgs* e) {
        e->put_Cancel(TRUE);
    }).Get(), nullptr);
    ComPtr<ICoreWebView2_10> ten;
    if (SUCCEEDED(web_.As(&ten))) ten->add_BasicAuthenticationRequested(On<ICoreWebView2BasicAuthenticationRequestedEventHandler>([](ICoreWebView2*, ICoreWebView2BasicAuthenticationRequestedEventArgs* e) {
        e->put_Cancel(TRUE);
    }).Get(), nullptr);
    // steam:, mailto:, ms-store: and their like would ask in a window, or start a program.
    ComPtr<ICoreWebView2_18> eighteen;
    if (SUCCEEDED(web_.As(&eighteen))) eighteen->add_LaunchingExternalUriScheme(On<ICoreWebView2LaunchingExternalUriSchemeEventHandler>([](ICoreWebView2*, ICoreWebView2LaunchingExternalUriSchemeEventArgs* e) {
        e->put_Cancel(TRUE);
    }).Get(), nullptr);
    ComPtr<ICoreWebView2_27> twentySeven;
    if (SUCCEEDED(web_.As(&twentySeven))) twentySeven->add_ScreenCaptureStarting(On<ICoreWebView2ScreenCaptureStartingEventHandler>([](ICoreWebView2*, ICoreWebView2ScreenCaptureStartingEventArgs* e) {
        e->put_Cancel(TRUE);
    }).Get(), nullptr);

    composition_->add_CursorChanged(On<ICoreWebView2CursorChangedEventHandler>([weak](ICoreWebView2CompositionController* from, ::IUnknown*) {
        UINT32 which = 0;
        from->get_SystemCursorId(&which);
        if (auto self = weak.lock()) self->Say(Format(L"cursor:%u", which));
    }).Get(), nullptr);
}

void Page::AddScript(const std::wstring& script) {
    if (!web_) return;
    scriptsUnderway_++;
    HRESULT asked = web_->AddScriptToExecuteOnDocumentCreated(script.c_str(), On<ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler>([weak = weak_from_this()](HRESULT, LPCWSTR) {
        auto self = weak.lock();
        if (self && self->scriptsUnderway_ > 0 && --self->scriptsUnderway_ == 0) self->GoNow();
    }).Get());
    if (FAILED(asked)) scriptsUnderway_--;
}

void Page::RunOnEveryPage(std::wstring script) {
    AddScript(script);
    scripts_.push_back(std::move(script));
}

void Page::Go(std::wstring url) {
    goal_ = std::move(url);
    hangs_ = 0;
    GoNow();
}

// Not before the scripts for every page are in, and the ad blocker: they'd miss this one.
void Page::GoNow() {
    if (goal_.empty() || !web_ || state != PageReady || scriptsUnderway_ > 0 || !extensionSettled_) return;
    std::wstring url;
    url.swap(goal_);
    asked_ = true;
    if (SUCCEEDED(web_->Navigate(url.c_str()))) return;
    asked_ = false;
    Say(L"broken:0:0:" + url);
}

void Page::ExtensionSettled() {
    extensionSettled_ = true;
    GoNow();
}

void Page::Run(const std::wstring& script) { if (web_) web_->ExecuteScript(script.c_str(), nullptr); }

void Page::Size(int width, int height, double scale) {
    bool same = width == width_ && height == height_;
    width_ = width;
    height_ = height;
    scale_ = scale;
    if (!controller_) return;
    ComPtr<ICoreWebView2Controller3> three;
    if (SUCCEEDED(controller_.As(&three))) {
        three->put_BoundsMode(COREWEBVIEW2_BOUNDS_MODE_USE_RAW_PIXELS);
        three->put_ShouldDetectMonitorScaleChanges(FALSE);
        three->put_RasterizationScale(scale);
    }
    controller_->put_Bounds({ 0, 0, width, height });
    if (root_) root_.Size({ (float)width, (float)height });
    if (!same) picture->Resize(width, height);
}

void Page::Show(bool visible) {
    visible_ = visible;
    if (visible) shownSince_ = GetTickCount64();
    if (controller_) controller_->put_IsVisible(visible);
    ComPtr<ICoreWebView2_19> nineteen;
    if (web_ && SUCCEEDED(web_.As(&nineteen))) nineteen->put_MemoryUsageTargetLevel(visible ? COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_NORMAL : COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_LOW);
}

void Page::Mute(bool muted) {
    muted_ = muted;
    ComPtr<ICoreWebView2_8> eight;
    if (web_ && SUCCEEDED(web_.As(&eight))) eight->put_IsMuted(muted);
}

void Page::History(int step) {
    if (!web_) return;
    if (step < 0) web_->GoBack();
    else if (step > 0) web_->GoForward();
    else web_->Reload();
}

// ---------------------------------------------------------------------------------------------
//  Mouse and keyboard
// ---------------------------------------------------------------------------------------------
// They go in as Chrome's DevTools would do it. The usual way (SendMouseInput, window messages)
// makes the browser take the keyboard focus at every click, away from the game.

template <class Then> void Page::Protocol(const wchar_t* method, const std::wstring& parameters, Then then) {
    if (web_) web_->CallDevToolsProtocolMethod(method, parameters.c_str(), On<ICoreWebView2CallDevToolsProtocolMethodCompletedHandler>(then).Get());
}

void Page::Protocol(const wchar_t* method, const std::wstring& parameters) {
    if (web_) web_->CallDevToolsProtocolMethod(method, parameters.c_str(), nullptr);
}

std::wstring Page::MouseJson(const wchar_t* type, const MouseInput& input) {
    static const wchar_t* const names[] = { L"left", L"right", L"middle", L"back", L"forward" };
    bool pressing = input.kind == MouseInput::Down || input.kind == MouseInput::Up;
    const wchar_t* button = pressing ? names[std::clamp(input.button, 0, 4)] : (input.buttons & 1) ? L"left" : (input.buttons & 2) ? L"right" : (input.buttons & 4) ? L"middle" : L"none";
    std::wstring json = Format(L"{\"type\":\"%s\",\"x\":%.2f,\"y\":%.2f,\"modifiers\":%d,\"button\":\"%s\",\"buttons\":%d,\"clickCount\":%d,\"pointerType\":\"mouse\"",
        type, input.x / scale_, input.y / scale_, input.modifiers, button, input.buttons, pressing ? std::max(1, input.clicks) : 0);
    if (input.kind == MouseInput::Wheel) json += Format(L",\"deltaX\":%.2f,\"deltaY\":%.2f", input.wheelX, input.wheelY);
    return json + L"}";
}

void Page::Mouse(const MouseInput& input) {
    if (!web_) return;
    switch (input.kind) {
    case MouseInput::Move:
        // One at a time: a busy page would get further and further behind the hand.
        move_ = input;
        moveWaiting_ = true;
        if (!moveUnderway_) SendMove();
        break;
    case MouseInput::Down: moveWaiting_ = false; Protocol(L"Input.dispatchMouseEvent", MouseJson(L"mousePressed", input)); break;
    case MouseInput::Up: moveWaiting_ = false; Protocol(L"Input.dispatchMouseEvent", MouseJson(L"mouseReleased", input)); break;
    case MouseInput::Wheel: Protocol(L"Input.dispatchMouseEvent", MouseJson(L"mouseWheel", input)); break;
    case MouseInput::Leave:
        if (composition_) composition_->SendMouseInput(COREWEBVIEW2_MOUSE_EVENT_KIND_LEAVE, COREWEBVIEW2_MOUSE_EVENT_VIRTUAL_KEYS_NONE, 0, { 0, 0 });
        break;
    }
}

void Page::SendMove() {
    moveWaiting_ = false;
    // Only this way does the browser tell what the cursor should look like. It takes no focus for a
    // move, but a move with a button held has to come the same way as the press.
    if (move_.buttons == 0 && composition_) {
        composition_->SendMouseInput(COREWEBVIEW2_MOUSE_EVENT_KIND_MOVE, COREWEBVIEW2_MOUSE_EVENT_VIRTUAL_KEYS_NONE, 0, { move_.x, move_.y });
        return;
    }
    moveUnderway_ = true;
    Protocol(L"Input.dispatchMouseEvent", MouseJson(L"mouseMoved", move_), [weak = weak_from_this()](HRESULT, LPCWSTR) {
        auto self = weak.lock();
        if (!self) return;
        self->moveUnderway_ = false;
        if (self->moveWaiting_) self->SendMove();
    });
}

// What JavaScript calls a key, and where it sits on the keyboard.
static void KeyNames(int key, const std::wstring& text, std::wstring& name, std::wstring& code) {
    struct Known { int key; const wchar_t* name; const wchar_t* code; };
    static const Known known[] = {
        { VK_BACK, L"Backspace", L"Backspace" }, { VK_TAB, L"Tab", L"Tab" }, { VK_RETURN, L"Enter", L"Enter" }, { VK_ESCAPE, L"Escape", L"Escape" },
        { VK_SPACE, L" ", L"Space" }, { VK_PRIOR, L"PageUp", L"PageUp" }, { VK_NEXT, L"PageDown", L"PageDown" }, { VK_END, L"End", L"End" }, { VK_HOME, L"Home", L"Home" },
        { VK_LEFT, L"ArrowLeft", L"ArrowLeft" }, { VK_UP, L"ArrowUp", L"ArrowUp" }, { VK_RIGHT, L"ArrowRight", L"ArrowRight" }, { VK_DOWN, L"ArrowDown", L"ArrowDown" },
        { VK_INSERT, L"Insert", L"Insert" }, { VK_DELETE, L"Delete", L"Delete" },
        { VK_SHIFT, L"Shift", L"ShiftLeft" }, { VK_CONTROL, L"Control", L"ControlLeft" }, { VK_MENU, L"Alt", L"AltLeft" },
    };
    for (auto& k : known) if (k.key == key) { name = k.name; code = k.code; return; }
    if (key >= 'A' && key <= 'Z') { code = Format(L"Key%c", key); name = text.empty() ? Format(L"%c", key + 32) : text; }
    else if (key >= '0' && key <= '9') { code = Format(L"Digit%c", key); name = text.empty() ? Format(L"%c", key) : text; }
    else if (key >= VK_F1 && key <= VK_F24) name = code = Format(L"F%d", key - VK_F1 + 1);
    else name = text;
}

void Page::Key(bool down, int key, int modifiers, bool repeat, const std::wstring& text) {
    if (!web_) return;
    std::wstring name, code;
    KeyNames(key, text, name, code);
    std::wstring json = Format(L"{\"type\":\"%s\",\"modifiers\":%d,\"windowsVirtualKeyCode\":%d,\"nativeVirtualKeyCode\":%d,\"autoRepeat\":%s,\"key\":",
        !down ? L"keyUp" : text.empty() ? L"rawKeyDown" : L"keyDown", modifiers, key, key, repeat ? L"true" : L"false") + Json(name) + L",\"code\":" + Json(code);
    if (down && !text.empty()) json += L",\"text\":" + Json(text) + L",\"unmodifiedText\":" + Json(text);
    Protocol(L"Input.dispatchKeyEvent", json + L"}");
}

void Page::Type(const std::wstring& text) { Protocol(L"Input.insertText", L"{\"text\":" + Json(text) + L"}"); }

// ---------------------------------------------------------------------------------------------
//  The slow road
// ---------------------------------------------------------------------------------------------
// Where Windows won't hand out pictures, the browser can still be asked for one: it packs it as a
// JPEG, and that has to be unpacked again. It works everywhere, and it is what the mod did for
// every picture before.

void Page::TakeSlowRoad() {
    if (slow_) return;
    slow_ = stay_ = true;
    Say(L"picture:slow");
}

void Page::Tick() {
    if (againAt_ && GetTickCount64() >= againAt_) {
        againAt_ = 0;
        Browser::Remake(*this);
    }
    if (state != PageReady || !web_ || !visible_ || picture->asleep) return;
    if (!slow_ && capturing_ && picture->arrived == 0 && GetTickCount64() - shownSince_ > 4000) {
        slow_ = true;
        Say(L"picture:slow");
    }
    if (slow_ && !stay_ && capturing_ && picture->arrived > 0) {
        slow_ = false;
        Say(L"picture:capture");
    }
    if (slow_ && !slowUnderway_) SlowPicture();
}

void Page::SlowPicture() {
    ComPtr<IStream> packed;
    packed.Attach(SHCreateMemStream(nullptr, 0));
    if (!packed) return;
    slowUnderway_ = true;
    HRESULT asked = web_->CapturePreview(COREWEBVIEW2_CAPTURE_PREVIEW_IMAGE_FORMAT_JPEG, packed.Get(), On<ICoreWebView2CapturePreviewCompletedHandler>([weak = weak_from_this(), packed](HRESULT result) {
        auto self = weak.lock();
        if (!self) return;
        self->slowUnderway_ = false;
        if (FAILED(result) || self->state != PageReady) return;
        packed->Seek({}, STREAM_SEEK_SET, nullptr);
        static ComPtr<IWICImagingFactory>& factory = Kept<ComPtr<IWICImagingFactory>>();    // browser thread only
        ComPtr<IWICBitmapDecoder> decoder;
        ComPtr<IWICBitmapFrameDecode> frame;
        ComPtr<IWICFormatConverter> converter;
        UINT width = 0, height = 0;
        if (!factory) CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&factory));
        if (!factory || FAILED(factory->CreateDecoderFromStream(packed.Get(), nullptr, WICDecodeMetadataCacheOnLoad, &decoder)) || FAILED(decoder->GetFrame(0, &frame))
            || FAILED(frame->GetSize(&width, &height)) || FAILED(factory->CreateFormatConverter(&converter))
            || FAILED(converter->Initialize(frame.Get(), GUID_WICPixelFormat32bppBGRA, WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom))) return;
        std::vector<uint8_t> pixels((size_t)width * height * 4);
        if (SUCCEEDED(converter->CopyPixels(nullptr, width * 4, (UINT)pixels.size(), pixels.data()))) self->picture->Put(pixels.data(), width, height, width * 4);
    }).Get());
    if (FAILED(asked)) slowUnderway_ = false;
}
