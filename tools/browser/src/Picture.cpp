#include "Picture.h"
#include "Guard.h"
#include <dxgi1_2.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <winrt/Windows.Foundation.Metadata.h>
#include <algorithm>
#include <chrono>
#include <cstring>

namespace wgc = winrt::Windows::Graphics::Capture;
namespace wgd = winrt::Windows::Graphics::DirectX;
using ::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess;

static constexpr int PoolSize = 3;      // one may be waiting for a free slot while Windows fills another

std::shared_ptr<Card> Card::Make(ID3D11Device* game, bool linear) {
    auto card = std::make_shared<Card>();
    card->linear = linear;
    winrt::com_ptr<IDXGIAdapter> adapter;
    if (game) {
        card->game.copy_from(game);
        if (auto dxgi = card->game.try_as<IDXGIDevice>()) dxgi->GetAdapter(adapter.put());
    }
    const D3D_FEATURE_LEVEL levels[] = { D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_1, D3D_FEATURE_LEVEL_10_0 };
    auto make = [&](IDXGIAdapter* on, D3D_DRIVER_TYPE type) {
        return D3D11CreateDevice(on, type, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT, levels, ARRAYSIZE(levels), D3D11_SDK_VERSION,
            card->device.put(), nullptr, card->context.put());
    };
    HRESULT made = adapter ? make(adapter.get(), D3D_DRIVER_TYPE_UNKNOWN) : make(nullptr, D3D_DRIVER_TYPE_HARDWARE);
    if (FAILED(made) && !adapter) made = make(nullptr, D3D_DRIVER_TYPE_WARP);
    if (FAILED(made)) return nullptr;

    // Windows, the frame threads of all pages and the game's thread use the context side by side.
    if (auto threads = card->device.try_as<ID3D11Multithread>()) threads->SetMultithreadProtected(TRUE);
    winrt::com_ptr<::IInspectable> wrapped;
    if (FAILED(CreateDirect3D11DeviceFromDXGIDevice(card->device.as<IDXGIDevice>().get(), wrapped.put()))) return nullptr;
    card->forCapture = wrapped.as<wgd::Direct3D11::IDirect3DDevice>();
    return card;
}

bool Picture::Start(std::shared_ptr<Card> card, winrt::Windows::UI::Composition::Visual const& page, int width, int height) {
    Stop();
    if (!card || !wgc::GraphicsCaptureSession::IsSupported()) return false;
    auto item = wgc::GraphicsCaptureItem::CreateFromVisual(page);
    auto pool = wgc::Direct3D11CaptureFramePool::CreateFreeThreaded(card->forCapture, wgd::DirectXPixelFormat::B8G8R8A8UIntNormalized, PoolSize, { width, height });
    auto session = pool.CreateCaptureSession(item);
    // Neither shows in the picture of a page that is on no screen, and older versions of Windows don't know them.
    try { session.IsCursorCaptureEnabled(false); } catch (...) {}
    try { session.IsBorderRequired(false); } catch (...) {}
    // By itself Windows leaves at least a 60th of a second between two pictures, and waits for the
    // display's next one: 48 a second at 144 Hz. This makes it 60 to 100, whatever the display.
    try { session.MinUpdateInterval(std::chrono::microseconds(9500)); } catch (...) {}
    {
        std::lock_guard<std::mutex> hold(lock_);
        if (card != card_ || asBytes_ != !card->game) Empty();
        bytes_.clear();
        card_ = card;
        asBytes_ = !card->game;
        item_ = item;
        pool_ = pool;
        session_ = session;
    }
    onArrived_ = pool.FrameArrived(winrt::auto_revoke, [weak = weak_from_this()](wgc::Direct3D11CaptureFramePool const& from, auto const&) {
        Guard([&] { if (auto self = weak.lock()) self->Arrived(from); });
    });
    session.StartCapture();
    return true;
}

void Picture::Resize(int width, int height) {
    std::lock_guard<std::mutex> hold(lock_);
    if (pool_) pool_.Recreate(card_->forCapture, wgd::DirectXPixelFormat::B8G8R8A8UIntNormalized, PoolSize, { width, height });
}

void Picture::Stop() {
    onArrived_.revoke();
    std::lock_guard<std::mutex> hold(lock_);
    if (waiting_) waiting_.Close();
    if (session_) session_.Close();
    if (pool_) pool_.Close();
    waiting_ = nullptr;
    session_ = nullptr;
    pool_ = nullptr;
    item_ = nullptr;
}

void Picture::Arrived(wgc::Direct3D11CaptureFramePool const& pool) {
    auto newest = pool.TryGetNextFrame();
    if (!newest) return;
    int64_t count = 1;
    while (auto next = pool.TryGetNextFrame()) { newest.Close(); newest = next; count++; }
    arrived += count;
    lastArrival = GetTickCount64();

    std::lock_guard<std::mutex> hold(lock_);
    if (!pool_) { newest.Close(); return; }
    if (waiting_) waiting_.Close();
    waiting_ = newest;
    if (!asleep) Copy();
}

// With lock_ held, as are the next ones. The game may still draw with these textures, or be about to
// wrap one: it holds on to what it uses, but only once it got to it. So they are put aside for a while.
void Picture::Empty() {
    for (Slot& slot : slots_) {
        if (slot.view) buried_.push_back({ GetTickCount64(), slot.view });
        slot = Slot();
    }
    shown_ = -1;
    set_++;
}

// Whatever finds no free slot stays in waiting_, and Take() and Read() try again: the last picture
// before a page comes to rest must not get lost.
void Picture::Copy() {
    auto surface = waiting_.Surface().as<IDirect3DDxgiInterfaceAccess>();
    winrt::com_ptr<ID3D11Texture2D> source;
    if (FAILED(surface->GetInterface(IID_PPV_ARGS(source.put())))) return;
    D3D11_TEXTURE2D_DESC from{};
    source->GetDesc(&from);
    auto content = waiting_.ContentSize();
    int width = std::min<int>(content.Width, (int)from.Width), height = std::min<int>(content.Height, (int)from.Height);
    int64_t at = waiting_.SystemRelativeTime().count();
    if (width <= 0 || height <= 0) return;
    if (width != width_ || height != height_) {
        Empty();
        width_ = width;
        height_ = height;
    }

    Slot* to = nullptr;
    for (Slot& slot : slots_) if (slot.is == Is::Free && (!to || (slot.mine && !to->mine))) to = &slot;
    if (!to) for (Slot& slot : slots_) if (slot.is == Is::Ready && (!to || slot.number < to->number)) to = &slot;
    if (!to) return;
    if (!to->mine && !MakeSlot(*to)) {
        if (asBytes_) return;
        // The game's card can't read what ours makes: go through memory from now on.
        asBytes_ = true;
        Empty();
        to = &slots_[0];
        if (!MakeSlot(*to)) return;
    }

    D3D11_BOX box{ 0, 0, 0, (UINT)width, (UINT)height, 1 };
    card_->context->CopySubresourceRegion(to->mine.get(), 0, 0, 0, 0, source.get(), 0, &box);
    card_->context->End(to->done.get());
    card_->context->Flush();
    to->is = Is::Copying;
    to->number = ++number_;
    to->at = at;
    waiting_.Close();
    waiting_ = nullptr;
}

bool Picture::MakeSlot(Slot& slot) {
    D3D11_TEXTURE2D_DESC desc{};
    desc.Width = width_;
    desc.Height = height_;
    desc.MipLevels = desc.ArraySize = desc.SampleDesc.Count = 1;
    if (asBytes_) {
        desc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.Usage = D3D11_USAGE_STAGING;
        desc.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
    } else {
        desc.Format = card_->linear ? DXGI_FORMAT_B8G8R8A8_UNORM_SRGB : DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
        desc.MiscFlags = D3D11_RESOURCE_MISC_SHARED;
    }
    Slot made;
    HANDLE handle = nullptr;
    D3D11_QUERY_DESC finished{ D3D11_QUERY_EVENT, 0 };
    if (FAILED(card_->device->CreateTexture2D(&desc, nullptr, made.mine.put()))
        || FAILED(card_->device->CreateQuery(&finished, made.done.put()))) return false;
    if (!asBytes_
        && (FAILED(made.mine.as<IDXGIResource>()->GetSharedHandle(&handle))
            || FAILED(card_->game->OpenSharedResource(handle, IID_PPV_ARGS(made.theirs.put())))
            || FAILED(card_->game->CreateShaderResourceView(made.theirs.get(), nullptr, made.view.put())))) return false;
    slot = made;
    return true;
}

// The newest one the graphics card is done with, or -1. It never waits for the card.
int Picture::Newest() {
    int newest = -1;
    for (int i = 0; i < Slots; i++) {
        Slot& slot = slots_[i];
        if (slot.is == Is::Leaving && takes_ - slot.left >= 2) slot.is = Is::Free;
        if (slot.is == Is::Copying && card_->context->GetData(slot.done.get(), nullptr, 0, D3D11_ASYNC_GETDATA_DONOTFLUSH) == S_OK) slot.is = Is::Ready;
        if (slot.is == Is::Ready && (newest < 0 || slot.number > slots_[newest].number)) newest = i;
    }
    for (int i = 0; i < Slots; i++) if (i != newest && slots_[i].is == Is::Ready) slots_[i].is = Is::Free;
    return newest;
}

void Picture::Put(const uint8_t* pixels, int width, int height, int stride) {
    std::lock_guard<std::mutex> hold(lock_);
    size_t row = (size_t)width * 4;
    bool same = asBytes_ && bytesWidth_ == width && bytesHeight_ == height && bytes_.size() == row * height;
    for (int y = 0; same && y < height; y++) same = memcmp(bytes_.data() + row * y, pixels + (size_t)stride * y, row) == 0;
    if (same) return;
    asBytes_ = true;
    bytes_.resize(row * height);
    for (int y = 0; y < height; y++) memcpy(bytes_.data() + row * y, pixels + (size_t)stride * y, row);
    bytesWidth_ = width;
    bytesHeight_ = height;
    bytesNumber_ = ++number_;
}

bool Picture::Take(Frame& out) {
    std::lock_guard<std::mutex> hold(lock_);
    takes_++;
    while (!buried_.empty() && GetTickCount64() - buried_.front().first > 3000) buried_.erase(buried_.begin());
    if (!card_ || asBytes_) return false;

    int newest = Newest();
    if (newest >= 0) {
        if (shown_ >= 0) { slots_[shown_].is = Is::Leaving; slots_[shown_].left = takes_; }
        slots_[newest].is = Is::Shown;
        shown_ = newest;
    }
    if (waiting_ && !asleep) Copy();
    if (shown_ < 0) return false;

    const Slot& slot = slots_[shown_];
    out = { set_, shown_, width_, height_, slot.number, slot.at, slot.view.get() };
    return newest >= 0;
}

int Picture::Read(void* buffer, int capacity, int64_t after, int& width, int& height, int64_t& number) {
    std::lock_guard<std::mutex> hold(lock_);
    if (!asBytes_) return 0;
    if (!bytes_.empty()) {      // the slow road
        if (bytesNumber_ <= after) return 0;
        width = bytesWidth_;
        height = bytesHeight_;
        int needed = (int)bytes_.size();
        if (buffer && capacity == needed) {
            memcpy(buffer, bytes_.data(), needed);
            number = bytesNumber_;
        }
        return needed;
    }

    if (!card_) return 0;
    int newest = Newest();
    if (waiting_ && !asleep) Copy();
    if (newest < 0 || !slots_[newest].mine) return 0;
    Slot& slot = slots_[newest];
    width = width_;
    height = height_;
    int row = width * 4, needed = row * height;
    if (buffer && capacity == needed) {
        D3D11_MAPPED_SUBRESOURCE map{};
        if (FAILED(card_->context->Map(slot.mine.get(), 0, D3D11_MAP_READ, D3D11_MAP_FLAG_DO_NOT_WAIT, &map))) return 0;
        for (int y = 0; y < height; y++) memcpy((uint8_t*)buffer + (size_t)row * y, (const uint8_t*)map.pData + (size_t)map.RowPitch * y, row);
        card_->context->Unmap(slot.mine.get(), 0);
        number = slot.number;
        slot.is = Is::Free;
    }
    return needed;
}
