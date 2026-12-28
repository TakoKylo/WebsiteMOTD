// PanelTheme.cs - how the overlay looks: like the game's own windows, with blue for what is on.
//
// Two things to know before building anything with this:
//
//   The overlay hangs under the game's own UI root, so the game's stylesheet reaches it. The font,
//   the white text and the button sounds come from there. Nothing here sets a font, and that font
//   has no arrows, gears, ticks or emoji, so buttons are labelled with words.
//
//   A colour set in code beats the stylesheet's, its hover rule included. That is what ButtonFace
//   (GameGlass.cs) is for: every button made here has one, and a button's colours are changed
//   through it and never on the style directly.

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace WebsiteMOTD
{
    /// <summary>Colours, sizes and widgets for the browser overlay.</summary>
    internal static class PanelTheme
    {
        // ─── Colours ────────────────────────────────────────────────

        /// <summary>A step into the glass: a window's header, a section.</summary>
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.2f);

        /// <summary>Two steps in: a text field, a slider's track, a button on a row.</summary>
        public static readonly Color Well = new Color(0f, 0f, 0f, 0.4f);

        /// <summary>
        /// A step out of the glass: a row, a button that is not on a row. The game paints these
        /// rgb(64, 64, 64); this lands on that colour while letting the blur show through.
        /// </summary>
        public static readonly Color Film = new Color(1f, 1f, 1f, 0.09f);

        /// <summary>A row with the pointer on it: enough to follow it across to its controls.</summary>
        public static readonly Color FilmLifted = new Color(1f, 1f, 1f, 0.14f);

        /// <summary>A button under the pointer, and the text on it.</summary>
        public static readonly Color Lit = Color.white, InkOnLit = Color.black;

        public static readonly Color TextPrimary = Color.white;
        public static readonly Color TextMuted = new Color(1f, 1f, 1f, 0.6f);

        /// <summary>The accent, to write with: a window's title.</summary>
        public static readonly Color Accent = new Color32(74, 158, 255, 255);

        /// <summary>The accent a little darker, so that white text can be read on it: every fill.</summary>
        public static readonly Color AccentDim = new Color32(48, 116, 200, 255);

        /// <summary>Accent glass: the filled part of a slider.</summary>
        public static readonly Color AccentFilm = new Color32(48, 116, 200, 153);

        /// <summary>A warning at a row's size, where a full red is too dark for the glass.</summary>
        public static readonly Color DangerFaded = new Color32(255, 148, 148, 255);

        /// <summary>Behind a window while the game is not darkening the rink for it (OverlayDimView).</summary>
        public static readonly Color Backdrop = new Color(0f, 0f, 0f, 0.6f);

        /// <summary>Behind a window that lies over another one: glass on glass cannot be told apart without it.</summary>
        public static readonly Color ModalBackdrop = new Color(0f, 0f, 0f, 0.5f);

        // ─── Sizes ──────────────────────────────────────────────────

        /// <summary>The game's window spacing: 16 inside an edge, 8 between things.</summary>
        public const float PAD = 16f, GAP = 8f;

        /// <summary>The game's text sizes.</summary>
        public const float TEXT_SMALL = 16f, TEXT_BODY = 24f, TEXT_HEADING = 32f;

        /// <summary>A footer button.</summary>
        public const float BTN_H = 48f;

        /// <summary>A button, field or slider on a row, and the least width of such a button.</summary>
        public const float ROW_BTN_H = 32f, ROW_BTN_W = 80f;

        /// <summary>A slider, the block it is dragged by, and the number after it.</summary>
        public const float SLIDER_W = 280f, SLIDER_THUMB = 16f, VALUE_W = 72f;

        /// <summary>How much of something that is switched off shows.</summary>
        public const float OFF_OPACITY = 0.5f;

        // ─── Windows ────────────────────────────────────────────────

        /// <summary>Covers the screen and centres its one child, so nothing behind it can be clicked.</summary>
        public static VisualElement MakeOverlay(string name)
        {
            var overlay = new VisualElement { name = name };
            Cover(overlay);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            return overlay;
        }

        /// <summary>A glass window.</summary>
        public static VisualElement MakeWindow()
        {
            var window = new VisualElement();
            GameGlass.Make(window);
            window.style.maxWidth = Length.Percent(92f);
            return window;
        }

        /// <summary>A window's title.</summary>
        public static Label MakeTitle(string text)
        {
            Label title = MakeLabel((text ?? "").ToUpperInvariant(), TEXT_HEADING, Accent);
            title.style.whiteSpace = WhiteSpace.Normal;
            return title;
        }

        /// <summary>A window's top, a step into the glass, with its title.</summary>
        public static VisualElement MakeHeader(string title)
        {
            var header = new VisualElement();
            header.style.flexShrink = 0f;
            header.style.backgroundColor = Shade;
            SetPadding(header, PAD, PAD);
            header.Add(MakeTitle(title));
            return header;
        }

        /// <summary>The strip under a window's body, with its buttons at the right end. MakeSpacer pushes what is before it to the left.</summary>
        public static VisualElement MakeFooter()
        {
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.flexShrink = 0f;
            SetPadding(footer, PAD, PAD);
            return footer;
        }

        public static VisualElement MakeSpacer()
        {
            var space = new VisualElement { pickingMode = PickingMode.Ignore };
            space.style.flexGrow = 1f;
            return space;
        }

        /// <summary>
        /// A list that scrolls when it has to. minHeight 0 lets it be smaller than what is in it;
        /// without that a long list pushes everything after it out of the window.
        /// </summary>
        public static ScrollView MakeScrollView()
        {
            var sv = new ScrollView(ScrollViewMode.Vertical)
            {
                verticalScrollerVisibility = ScrollerVisibility.Auto,
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            sv.style.flexGrow = 1f;
            sv.style.flexShrink = 1f;
            sv.style.minHeight = 0f;
            sv.style.width = StyleKeyword.Auto;

            // The bar as the game's chat has it, which sits on glass too.
            Scroller bar = sv.verticalScroller;
            bar.style.backgroundColor = Shade;
            VisualElement track = bar.Q(className: Slider.trackerUssClassName);
            if (track != null) track.style.backgroundColor = Color.clear;
            VisualElement block = bar.Q(className: Slider.draggerUssClassName);
            if (block != null) block.style.backgroundColor = AccentDim;
            return sv;
        }

        // ─── Sections and rows ──────────────────────────────────────

        /// <summary>A titled box of rows, added to <paramref name="parent"/>.</summary>
        public static VisualElement MakeSection(VisualElement parent, string title)
        {
            var box = new VisualElement();
            box.style.marginBottom = PAD;
            box.style.backgroundColor = Shade;
            SetPadding(box, PAD, 12f);
            box.style.paddingBottom = GAP;   // the last thing in it leaves a gap of its own

            Label name = MakeLabel(title.ToUpperInvariant(), TEXT_BODY, TextPrimary);
            name.style.marginBottom = GAP;
            box.Add(name);

            parent.Add(box);
            return box;
        }

        /// <summary>One setting. It has no fixed height, so it grows with a wrapped description.</summary>
        public static VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 48;
            row.style.marginBottom = GAP;
            row.style.backgroundColor = Film;
            SetPadding(row, PAD, GAP);
            row.style.paddingRight = GAP;
            row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = FilmLifted);
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = Film);
            return row;
        }

        /// <summary>The words that open a row: its name, and a line on what it does. Takes the width that is left.</summary>
        public static VisualElement MakeRowText(string title, string description)
        {
            var words = new VisualElement();
            TakeShare(words, 1f);
            words.style.marginRight = GAP;
            Label name = MakeLabel((title ?? "").ToUpperInvariant(), TEXT_SMALL, TextPrimary);
            name.style.whiteSpace = WhiteSpace.Normal;
            words.Add(name);
            if (!string.IsNullOrEmpty(description)) words.Add(MakeText(description, TextMuted));
            return words;
        }

        /// <summary>Text of a row's size that goes on to a second line when it has to.</summary>
        public static Label MakeText(string text, Color color)
        {
            Label l = MakeLabel(text, TEXT_SMALL, color);
            l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        /// <summary>A label with nothing round it, on one line.</summary>
        public static Label MakeLabel(string text, float fontSize, Color color)
        {
            var l = new Label(text ?? "") { pickingMode = PickingMode.Ignore };
            SetPadding(l, 0f, 0f);
            SetMargin(l, 0f);
            l.style.fontSize = fontSize;
            l.style.color = color;
            return l;
        }

        // ─── Buttons ────────────────────────────────────────────────

        /// <summary>A button in a window's footer. The one the window is there for is <paramref name="primary"/>.</summary>
        public static Button MakeFooterButton(string text, Action onClick, bool primary = false)
        {
            Button b = MakeSmallButton(text, onClick, primary ? AccentDim : Film);
            b.style.height = BTN_H;
            b.style.minWidth = 128;
            b.style.paddingLeft = b.style.paddingRight = PAD;
            b.style.fontSize = TEXT_BODY;
            return b;
        }

        /// <summary>
        /// A small button that is not on a row. Lighter than the glass, where one on a row is darker
        /// than the row, as the game has them.
        /// </summary>
        public static Button MakeButton(string text, Action onClick) => MakeSmallButton(text, onClick, Film);

        /// <summary>A button on a row. Wider than the others only when its words need it.</summary>
        public static Button MakeRowButton(string text, Action onClick) => MakeSmallButton(text, onClick, Well);

        private static Button MakeSmallButton(string text, Action onClick, Color rest)
        {
            var b = new Button(onClick) { text = (text ?? "").ToUpperInvariant() };
            Flatten(b);
            b.style.height = ROW_BTN_H;
            b.style.minWidth = ROW_BTN_W;
            b.style.flexShrink = 0f;
            b.style.marginLeft = GAP;
            b.style.paddingLeft = b.style.paddingRight = 12f;
            b.style.fontSize = TEXT_SMALL;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.focusable = false;
            ButtonFace.Of(b).Rest = rest;
            return b;
        }

        /// <summary>
        /// An ON/OFF button. Its fill IS its value, so both go through the one refresh, which is the
        /// only way the two cannot disagree. A click calls <paramref name="toggle"/> and refreshes;
        /// <paramref name="refresh"/> is for when something else moved the value.
        /// </summary>
        public static Button MakeSwitch(Func<bool> getter, Action toggle, out Action refresh)
        {
            // The word is a label on the button rather than its own text, so it can be muted for OFF.
            Button button = MakeRowButton("", null);
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            Label word = MakeLabel("", TEXT_SMALL, TextMuted);
            button.Add(word);

            ButtonFace face = ButtonFace.Of(button);
            face.LitFill = Accent;

            void Refresh()
            {
                bool on = getter();
                word.text = on ? "ON" : "OFF";
                face.SetInk(word, on ? TextPrimary : TextMuted, InkOnLit);
                face.Chosen = on;
            }
            Refresh();
            refresh = Refresh;

            button.clicked += () => { toggle(); Refresh(); };
            return button;
        }

        /// <summary>Paint a button as the chosen one: the settings that are open, sound that is muted.</summary>
        public static void SetChosen(Button b, bool chosen)
        {
            if (b != null) ButtonFace.Of(b).Chosen = chosen;
        }

        /// <summary>
        /// Forget the pointer on every button in a window. For when it comes back: the last click hid
        /// the window with the pointer still on the button.
        /// </summary>
        public static void ResetButtons(VisualElement window) =>
            window?.Query<Button>().ForEach(ButtonFace.Reset);

        /// <summary>Switch a control on, or off and dimmed.</summary>
        public static void SetOn(VisualElement e, bool on)
        {
            e.SetEnabled(on);
            e.style.opacity = on ? 1f : OFF_OPACITY;
        }

        // ─── Sliders and fields ─────────────────────────────────────

        /// <summary>The block of a slider: the accent, and white while the pointer is on the slider.</summary>
        public static void LightUnderPointer(VisualElement slider, VisualElement block)
        {
            block.style.backgroundColor = AccentDim;
            slider.RegisterCallback<PointerEnterEvent>(_ => block.style.backgroundColor = Lit);
            slider.RegisterCallback<PointerLeaveEvent>(_ => block.style.backgroundColor = AccentDim);
        }

        /// <summary>
        /// A text field that reads as one box. Its parts carry backgrounds, padding and borders of
        /// their own, so all three are flattened. The caller sets the width.
        /// </summary>
        public static TextField MakeTextField(string value)
        {
            var tf = new TextField { value = value ?? "" };
            Flatten(tf);
            tf.style.height = ROW_BTN_H;
            tf.style.backgroundColor = Well;
#pragma warning disable CS0618 // replaced by USS properties, and there is no stylesheet of ours to put them in
            tf.textSelection.cursorColor = TextPrimary;
            tf.textSelection.selectionColor = AccentDim;
#pragma warning restore CS0618

            VisualElement input = tf.Q(className: TextField.inputUssClassName)
                               ?? tf.Q(className: "unity-base-text-field__input");
            if (input != null)
            {
                Flatten(input);
                input.style.paddingLeft = input.style.paddingRight = GAP;
                input.style.backgroundColor = Color.clear;
                input.style.justifyContent = Justify.Center;
                input.style.overflow = Overflow.Hidden;
            }

            // The element that draws the typed text. Left alone it renders at the game's base size,
            // taller than the box.
            var text = tf.Q<TextElement>();
            if (text != null)
            {
                Flatten(text);
                text.style.color = TextPrimary;
                text.style.backgroundColor = Color.clear;
                text.style.fontSize = TEXT_SMALL;
                text.style.unityTextAlign = TextAnchor.MiddleLeft;
                text.style.whiteSpace = WhiteSpace.NoWrap;
                text.style.overflow = Overflow.Hidden;
                text.style.flexGrow = 1f;
            }
            return tf;
        }

        // ─── Boxes ──────────────────────────────────────────────────

        /// <summary>Stretch an element over the whole of what it is in.</summary>
        public static void Cover(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
        }

        /// <summary>Square corners, no border, and nothing round or inside it but what is put there.</summary>
        public static void Flatten(VisualElement e)
        {
            SetMargin(e, 0f);
            SetPadding(e, 0f, 0f);
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 0f;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = 0f;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = 0f;
        }

        /// <summary>Its share of a row's width, whatever is in it.</summary>
        public static void TakeShare(VisualElement e, float share)
        {
            e.style.flexGrow = share;
            e.style.flexShrink = 1f;
            e.style.flexBasis = 0f;
            e.style.minWidth = 0f;
        }

        public static void SetMargin(VisualElement e, float margin) =>
            e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = margin;

        public static void SetPadding(VisualElement e, float sides, float ends)
        {
            e.style.paddingLeft = e.style.paddingRight = sides;
            e.style.paddingTop = e.style.paddingBottom = ends;
        }
    }
}
