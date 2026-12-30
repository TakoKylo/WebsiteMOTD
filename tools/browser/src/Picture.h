#pragma once
#include <windows.h>
#include <d3d11_4.h>
#include <atomic>
#include <cstdint>
#include <memory>
#include <mutex>
#include <vector>
#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <winrt/Windows.UI.Composition.h>

// What the game gets to know about the picture (MotdFrame in Native.cs, keep them the same).
struct Frame {
    int32_t set;        // counts up when the textures were made anew: wrappers for an older set are void
    int32_t slot;       // which texture of the set holds the picture
    int32_t width;
    int32_t height;
    int64_t number;     // counts up with every new picture
    int64_t at;         // when Windows put it together, in 100 ns of QueryPerformanceCounter
    void* view;         // ID3D11ShaderResourceView* on the game's device
};

// The graphics card the pictures are copied on: a device of our own, on the card the game draws with.
class Card {
public:
    // "game" may be null (the game doesn't use Direct3D 11): pictures then come as bytes.
    static std::shared_ptr<Card> Make(ID3D11Device* game, bool linear);

    winrt::com_ptr<ID3D11Device> device;
    winrt::com_ptr<ID3D11DeviceContext> context;
    winrt::Windows::Graphics::DirectX::Direct3D11::IDirect3DDevice forCapture{ nullptr };
    winrt::com_ptr<ID3D11Device> game;
    bool linear = true;                 // the game calculates light in linear space and wants sRGB read as such
    bool Lost() const { return !device || FAILED(device->GetDeviceRemovedReason()); }
};

// The page's picture on its way into the game. Windows puts the page together off screen, hands
// each new picture to Arrived() on a thread of its own, and there it is copied, on the graphics
// card, into one of a few textures the game's device can read as well. The processor never
// touches a pixel. Without Direct3D 11 in the game the picture is fetched into memory instead.
class Picture : public std::enable_shared_from_this<Picture> {
public:
    // Browser thread.
    bool Start(std::shared_ptr<Card> card, winrt::Windows::UI::Composition::Visual const& page, int width, int height);
    void Resize(int width, int height);
    void Stop();
    // A picture that came some other way (the slow road), 32 bits per pixel, blue first, top row first.
    void Put(const uint8_t* pixels, int width, int height, int stride);

    // The game's thread. Take: true when there is a newer picture than last time.
    bool Take(Frame& out);
    // Fetches the newest picture as bytes, blue first, top row first. 0: nothing newer than "after";
    // otherwise the bytes there are, and only a buffer of just that size gets them.
    int Read(void* buffer, int capacity, int64_t after, int& width, int& height, int64_t& number);
    bool AsBytes() const { return asBytes_; }

    // While nobody looks, new pictures are let go without copying. The newest one still comes afterwards.
    std::atomic<bool> asleep{ false };
    std::atomic<int64_t> arrived{ 0 };          // pictures Windows delivered
    std::atomic<uint64_t> lastArrival{ 0 };     // GetTickCount64 of the newest

private:
    enum class Is { Free, Copying, Ready, Shown, Leaving };
    struct Slot {
        winrt::com_ptr<ID3D11Texture2D> mine;
        winrt::com_ptr<ID3D11Texture2D> theirs;
        winrt::com_ptr<ID3D11ShaderResourceView> view;
        winrt::com_ptr<ID3D11Query> done;
        Is is = Is::Free;
        int64_t number = 0, at = 0;
        uint64_t left = 0;                      // the call to Take() at which the game stopped showing it
    };
    // One shown, two the graphics card may still be drawing from, one being filled, one to spare.
    static constexpr int Slots = 5;

    void Arrived(winrt::Windows::Graphics::Capture::Direct3D11CaptureFramePool const& pool);
    void Empty();
    void Copy();
    bool MakeSlot(Slot& slot);
    int Newest();

    std::mutex lock_;
    std::shared_ptr<Card> card_;
    winrt::Windows::Graphics::Capture::GraphicsCaptureItem item_{ nullptr };
    winrt::Windows::Graphics::Capture::Direct3D11CaptureFramePool pool_{ nullptr };
    winrt::Windows::Graphics::Capture::GraphicsCaptureSession session_{ nullptr };
    winrt::Windows::Graphics::Capture::Direct3D11CaptureFramePool::FrameArrived_revoker onArrived_;
    winrt::Windows::Graphics::Capture::Direct3D11CaptureFrame waiting_{ nullptr };   // found no free slot yet

    Slot slots_[Slots];
    std::vector<std::pair<uint64_t, winrt::com_ptr<ID3D11ShaderResourceView>>> buried_;
    int set_ = 0, width_ = 0, height_ = 0, shown_ = -1;
    int64_t number_ = 0;
    uint64_t takes_ = 0;

    std::atomic<bool> asBytes_{ false };
    std::vector<uint8_t> bytes_;                // only on the slow road
    int bytesWidth_ = 0, bytesHeight_ = 0;
    int64_t bytesNumber_ = 0;
};
