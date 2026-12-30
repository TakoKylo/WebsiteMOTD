using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace WebsiteMOTD
{
    /// <summary>
    /// The browser in the overlay: an element of the game's UI that shows a page, and hands it the mouse and the
    /// keyboard. Usually that is a page of its own. While the player watches the queue it is the one behind the
    /// screens in the world, so that a video isn't played twice.
    /// </summary>
    internal sealed class MOTDWebView : MonoBehaviour
    {
        private VisualElement element;
        private WebPage own;
        private string sent, settled;       // where the page was sent, and what address that turned into
        private int width = 1280, height = 720;
        private float zoom = 1f, volume, shownZoom;
        private bool visible = true, watches, failed, empty;

        /// <summary>The address, the way back, or what is shown has changed.</summary>
        public event Action Changed;

        /// <summary>There is no browser, and there won't be.</summary>
        public event Action Failed;

        /// <summary>Where the page is.</summary>
        public string Address { get; private set; }
        public bool CanGoBack => own.CanGoBack;
        public bool CanGoForward => own.CanGoForward;

        /// <summary>Whether the page is still where it was sent, and nobody has clicked on anything there.</summary>
        public bool IsAt(string url) => sent == url && (settled == null || Address == settled);

        /// <summary>Null if there is no browser.</summary>
        public static MOTDWebView Create(VisualElement host, float zoom, float volume)
        {
            if (!Browser.Load()) return null;
            var go = new GameObject("MOTD_WebView") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            var view = go.AddComponent<MOTDWebView>();
            view.zoom = view.shownZoom = zoom;
            view.volume = volume;
            view.own = WebPage.Open("Overlay", view.width, view.height, zoom, forTheWorld: false);
            view.own.Said += view.Hear;
            view.MakeElement(host);
            return view;
        }

        public void Go(string url)
        {
            sent = Address = url;
            settled = null;
            empty = false;
            own.Go(url);
            Changed?.Invoke();
        }

        public void Back() => own.Back();
        public void Forward() => own.Forward();
        public void Reload()
        {
            if (watches) ScreenPage.Reload();
            else if (empty && Address != null) Go(Address);     // after a crash there is nothing to load again
            else own.Reload();
        }

        public float Volume
        {
            set
            {
                volume = value;
                TellVolume();
            }
        }

        /// <summary>How big the page is drawn, 1 being as big as the game's own UI.</summary>
        public float Zoom
        {
            set
            {
                zoom = value;
                Measure();
            }
        }

        /// <summary>Whether it shows the page behind the screens in the world instead of its own, which is silent then.</summary>
        public bool Watches
        {
            get => watches;
            set
            {
                if (watches == value) return;
                LetGo();
                watches = value;
                ScreenPage.IsAttended = watches && visible;
                ShowOwn();
                TellVolume();
                Changed?.Invoke();
            }
        }

        /// <summary>Out of sight a page goes on running and can be heard.</summary>
        public bool Visible
        {
            get => visible;
            set
            {
                if (!value) LetGo();
                visible = value;
                if (watches) ScreenPage.IsAttended = visible;
                ShowOwn();
            }
        }

        public void Cleanup() => Destroy(gameObject);

        private void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
            if (watches) ScreenPage.IsAttended = false;
            element?.RemoveFromHierarchy();
            own?.Close();
        }

        private WebPage Shown => watches ? ScreenPage.Page : own;

        private void ShowOwn() => own.Asleep = watches || !visible;

        private void TellVolume()
        {
            own.Muted = volume <= 0f || watches;
            own.Run("window.__motd&&__motd.set({world:false,volume:" + volume.ToString("0.###", CultureInfo.InvariantCulture) + ",hush:" + (watches ? "true" : "false") + "})");
        }

        // ---- what the page says ----

        private void Hear(string word, string rest)
        {
            switch (word)
            {
                case "js":
                    if (rest.StartsWith("page:")) TellVolume();
                    break;
                case "start":
                case "url":
                    Address = rest;
                    Changed?.Invoke();
                    break;
                case "loaded":
                    Address = rest;
                    settled ??= rest;
                    Changed?.Invoke();
                    break;
                case "history":
                    Changed?.Invoke();
                    break;
                case "again":
                    if (Address != null) own.Go(Address);
                    break;
                case "crashed":
                    empty = true;
                    break;
                case "failed":
                    failed = true;
                    break;
            }
        }

        private void Update()
        {
            own.Tick();
            if (failed)
            {
                failed = false;
                Failed?.Invoke();
                return;
            }
            Paint();
            SendWheel();
            SendKeys();
        }

        // ---- the picture ----

        private RenderTexture painted;

        private void MakeElement(VisualElement host)
        {
            element = new VisualElement { name = "WebViewDisplay", focusable = true };
            element.style.flexGrow = 1f;
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            element.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            element.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            element.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            element.RegisterCallback<GeometryChangedEvent>(_ => Measure());
            element.RegisterCallback<PointerDownEvent>(OnPointerDown);
            element.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            element.RegisterCallback<PointerUpEvent>(OnPointerUp);
            element.RegisterCallback<PointerCaptureOutEvent>(_ => ReleaseButtons());
            element.RegisterCallback<PointerEnterEvent>(_ => isOver = true);
            element.RegisterCallback<PointerLeaveEvent>(_ => { isOver = false; Send(Native.Leave); });
            element.RegisterCallback<WheelEvent>(e => e.StopPropagation());
            // The characters come from the keyboard itself, see below. The game's own UI must not react to them.
            element.RegisterCallback<KeyDownEvent>(e => e.StopPropagation(), TrickleDown.TrickleDown);
            element.RegisterCallback<KeyUpEvent>(e => e.StopPropagation(), TrickleDown.TrickleDown);
            // Tab and the arrows would go on to the next button of the overlay.
            element.RegisterCallback<NavigationMoveEvent>(Keep, TrickleDown.TrickleDown);
            element.RegisterCallback<NavigationSubmitEvent>(Keep, TrickleDown.TrickleDown);
            element.RegisterCallback<NavigationCancelEvent>(Keep, TrickleDown.TrickleDown);
            // Without this every key would go on to the page while the player is typing in the address bar.
            element.RegisterCallback<FocusInEvent>(_ => hasKeyboard = true);
            element.RegisterCallback<FocusOutEvent>(_ => { hasKeyboard = false; ReleaseKeys(); });
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;
            host.Clear();
            host.Add(element);
        }

        private void Keep(EventBase e)
        {
            e.StopPropagation();
            element.focusController?.IgnoreEvent(e);
        }

        /// <summary>The page gets as many pixels as it covers on the monitor. Then its text is as sharp as the game's.</summary>
        private void Measure()
        {
            if (element.panel == null || !(element.layout.width > 1f && element.layout.height > 1f)) return;
            float pixels = element.scaledPixelsPerPoint;
            int w = Mathf.Clamp(Mathf.RoundToInt(element.layout.width * pixels), 320, 3840), h = Mathf.Clamp(Mathf.RoundToInt(element.layout.height * pixels), 200, 2160);
            float scale = pixels * zoom;
            if (w == width && h == height && Mathf.Approximately(scale, shownZoom)) return;
            width = w;
            height = h;
            shownZoom = scale;
            own.Resize(w, h, scale);
        }

        private void Paint()
        {
            var picture = watches ? ScreenPage.Picture : own.Picture.Texture;
            if (picture == painted) return;
            painted = picture;
            element.style.backgroundImage = picture ? new StyleBackground(Background.FromRenderTexture(picture)) : new StyleBackground(StyleKeyword.None);
            // In the world the pictures have their top row first
            element.style.scale = new Scale(new Vector3(1f, watches ? -1f : 1f, 1f));
            element.style.backgroundColor = watches ? Color.black : Color.clear;
        }

        // ---- the mouse ----

        private bool isOver;
        private int held;                   // the buttons that the page thinks are down: 1 left, 2 right, 4 middle
        private int atX, atY, clicks = 1;

        private void OnPointerDown(PointerDownEvent e)
        {
            element.Focus();
            element.CapturePointer(e.pointerId);
            clicks = Mathf.Max(1, e.clickCount);
            Follow(e.position, e.pressedButtons, e.modifiers);
            e.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent e) => Follow(e.position, e.pressedButtons, e.modifiers);

        private void OnPointerUp(PointerUpEvent e)
        {
            Follow(e.position, e.pressedButtons, e.modifiers);
            if (e.pressedButtons == 0 && element.HasPointerCapture(e.pointerId)) element.ReleasePointer(e.pointerId);
            e.StopPropagation();
        }

        /// <summary>
        /// Goes by which buttons are down now and not by the kind of event: for the second button pressed at the same
        /// time there is none of its own.
        /// </summary>
        private void Follow(Vector2 position, int buttons, EventModifiers modifiers)
        {
            if (!Find(position)) return;
            int keys = ((modifiers & EventModifiers.Alt) != 0 ? Native.Alt : 0) | ((modifiers & EventModifiers.Control) != 0 ? Native.Ctrl : 0) | ((modifiers & EventModifiers.Shift) != 0 ? Native.Shift : 0);
            Send(Native.Move, modifiers: keys);
            for (int button = 0; button < 3; button++)
            {
                int bit = 1 << button;
                if (((buttons ^ held) & bit) == 0) continue;
                held ^= bit;
                Send((buttons & bit) != 0 ? Native.Down : Native.Up, button, keys);
            }
        }

        private void ReleaseButtons()
        {
            for (int button = 0; button < 3; button++)
            {
                if ((held & 1 << button) == 0) continue;
                held &= ~(1 << button);
                Send(Native.Up, button);
            }
        }

        /// <summary>From a place in the UI to one in the picture, which may have bars around it.</summary>
        private bool Find(Vector2 position)
        {
            var bounds = element.worldBound;
            if (!painted || !(bounds.width > 0f && bounds.height > 0f)) return false;
            float scale = Mathf.Min(bounds.width / painted.width, bounds.height / painted.height);
            atX = Mathf.Clamp(Mathf.FloorToInt((position.x - bounds.center.x) / scale + painted.width * 0.5f), 0, painted.width - 1);
            atY = Mathf.Clamp(Mathf.FloorToInt((position.y - bounds.center.y) / scale + painted.height * 0.5f), 0, painted.height - 1);
            return true;
        }

        private void Send(int kind, int button = 0, int modifiers = 0, Vector2 wheel = default)
        {
            Shown?.Mouse(new Native.Mouse { Kind = kind, X = atX, Y = atY, Button = button, Buttons = held, Clicks = clicks, Modifiers = modifiers, WheelX = wheel.x, WheelY = wheel.y });
        }

        private const float Notch = 100f;       // how far a page goes for one of the wheel's, the same as in any browser

        private void SendWheel()
        {
            var mouse = Mouse.current;
            if (mouse == null || !visible || !isOver) return;
            var turned = mouse.scroll.ReadValue();
            if (turned != Vector2.zero)
            {
                // Windows counts 120 to a notch, and the input system may or may not have divided by that already.
                if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange) turned /= 120f;
                Send(Native.Wheel, modifiers: Modifiers(), wheel: new Vector2(turned.x, -turned.y) * Notch);
            }
            if (watches) return;
            if (mouse.backButton.wasPressedThisFrame) Back();
            if (mouse.forwardButton.wasPressedThisFrame) Forward();
        }

        // ---- the keyboard ----

        private const float RepeatAfter = 0.5f, RepeatEvery = 0.033f;
        private const int CharacterFrames = 2;  // so long a character may come after its key

        private struct Press { public Key Key; public int Code, Frame; }

        private bool hasKeyboard;
        private readonly Queue<char> characters = new Queue<char>();
        private readonly Queue<Press> waiting = new Queue<Press>();         // keys that should bring a character
        private readonly Dictionary<Key, int> down = new Dictionary<Key, int>();
        private Key typing, repeating;
        private float repeatAt;

        private void OnText(char c)
        {
            if (hasKeyboard && visible && !char.IsControl(c)) characters.Enqueue(c);
        }

        private static int Modifiers()
        {
            var keyboard = Keyboard.current;
            return keyboard == null ? 0 : (keyboard.altKey.isPressed ? Native.Alt : 0) | (keyboard.ctrlKey.isPressed ? Native.Ctrl : 0) | (keyboard.shiftKey.isPressed ? Native.Shift : 0);
        }

        /// <summary>
        /// A page wants to know both: which key was pressed, and what it wrote. The game gets them separately, so they
        /// are put together again here. Escape is ours, it closes the overlay.
        /// </summary>
        private void SendKeys()
        {
            var keyboard = Keyboard.current;
            var page = Shown;
            if (keyboard == null || page == null || !hasKeyboard || !visible)
            {
                characters.Clear();
                return;
            }
            int modifiers = Modifiers();
            // With Ctrl and Alt together, which is what AltGr is, a key writes something too
            bool writes = (modifiers & Native.Ctrl) != 0 == ((modifiers & Native.Alt) != 0);
            foreach (var key in keyboard.allKeys)
            {
                if (key == null || key.keyCode == Key.Escape) continue;
                if (key.wasPressedThisFrame)
                {
                    int code = CodeOf(key, out bool isText);
                    if (code == 0) continue;
                    down[key.keyCode] = code;
                    if (isText && writes) waiting.Enqueue(new Press { Key = key.keyCode, Code = code, Frame = Time.frameCount });
                    else
                    {
                        page.Key(true, code, modifiers, text: code == Return ? "\r" : "");
                        repeating = IsModifier(code) ? Key.None : key.keyCode;
                        repeatAt = Time.unscaledTime + RepeatAfter;
                    }
                }
            }
            while (characters.Count > 0)
            {
                string text = characters.Dequeue().ToString();
                if (char.IsHighSurrogate(text[0]) && characters.Count > 0) text += characters.Dequeue();
                if (waiting.Count > 0)
                {
                    var press = waiting.Dequeue();
                    page.Key(true, press.Code, modifiers & Native.Shift, text: text);
                    typing = press.Key;
                    repeating = Key.None;
                }
                else if (down.TryGetValue(typing, out int code)) page.Key(true, code, modifiers & Native.Shift, repeat: true, text: text);
                else page.Type(text);
            }
            // Some keys only do something to the next one, as accents do
            while (waiting.Count > 0 && Time.frameCount - waiting.Peek().Frame >= CharacterFrames) page.Key(true, waiting.Dequeue().Code, modifiers);

            if (repeating != Key.None && Time.unscaledTime >= repeatAt && down.TryGetValue(repeating, out int again))
            {
                repeatAt = Time.unscaledTime + RepeatEvery;
                page.Key(true, again, modifiers, repeat: true, text: again == Return ? "\r" : "");
            }
            foreach (var key in keyboard.allKeys)
            {
                if (key == null || !key.wasReleasedThisFrame || !down.TryGetValue(key.keyCode, out int code)) continue;
                down.Remove(key.keyCode);
                if (repeating == key.keyCode) repeating = Key.None;
                page.Key(false, code, modifiers);
            }
        }

        private void ReleaseKeys()
        {
            foreach (int code in down.Values) Shown?.Key(false, code);
            down.Clear();
            waiting.Clear();
            characters.Clear();
            typing = repeating = Key.None;
        }

        /// <summary>For when the page is about to be another one, or none.</summary>
        private void LetGo()
        {
            ReleaseButtons();
            ReleaseKeys();
        }

        private const int Return = 13;
        private static bool IsModifier(int code) => code >= 16 && code <= 18;

        /// <summary>Windows' number for a key, or 0 for one that a page has no use for.</summary>
        private static int CodeOf(KeyControl key, out bool isText)
        {
            isText = false;
            switch (key.keyCode)
            {
                case Key.Backspace: return 8;
                case Key.Tab: return 9;
                case Key.Enter: case Key.NumpadEnter: return Return;
                case Key.LeftShift: case Key.RightShift: return 16;
                case Key.LeftCtrl: case Key.RightCtrl: return 17;
                case Key.LeftAlt: case Key.RightAlt: return 18;
                case Key.PageUp: return 33;
                case Key.PageDown: return 34;
                case Key.End: return 35;
                case Key.Home: return 36;
                case Key.LeftArrow: return 37;
                case Key.UpArrow: return 38;
                case Key.RightArrow: return 39;
                case Key.DownArrow: return 40;
                case Key.Insert: return 45;
                case Key.Delete: return 46;
            }
            if (key.keyCode >= Key.F1 && key.keyCode <= Key.F12) return 0;      // the browser's own, and Ctrl+F2 is ours
            isText = true;
            switch (key.keyCode)
            {
                case Key.Space: return 32;
                case Key.NumpadMultiply: return 106;
                case Key.NumpadPlus: return 107;
                case Key.NumpadMinus: return 109;
                case Key.NumpadPeriod: return 110;
                case Key.NumpadDivide: return 111;
                case Key.Semicolon: return 186;
                case Key.Equals: return 187;
                case Key.Comma: return 188;
                case Key.Minus: return 189;
                case Key.Period: return 190;
                case Key.Slash: return 191;
                case Key.Backquote: return 192;
                case Key.LeftBracket: return 219;
                case Key.Backslash: return 220;
                case Key.RightBracket: return 221;
                case Key.Quote: return 222;
                case Key.OEM1: case Key.OEM2: case Key.OEM3: case Key.OEM4: case Key.OEM5: return 226;
            }
            if (key.keyCode >= Key.Numpad0 && key.keyCode <= Key.Numpad9) return 96 + (key.keyCode - Key.Numpad0);
            // Letters go by what is printed on them: Ctrl+A is somewhere else on a French keyboard.
            string printed = key.displayName;
            if (printed != null && printed.Length == 1)
            {
                char c = char.ToUpperInvariant(printed[0]);
                if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9') return c;
            }
            if (key.keyCode >= Key.A && key.keyCode <= Key.Z) return 'A' + (key.keyCode - Key.A);
            if (key.keyCode >= Key.Digit1 && key.keyCode <= Key.Digit9) return '1' + (key.keyCode - Key.Digit1);
            if (key.keyCode == Key.Digit0) return '0';
            isText = false;
            return 0;
        }
    }
}
