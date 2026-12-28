// GameGlass.cs - what the game's own windows are made of, for the browser overlay.
//
// The game's windows are glass: whatever is behind them blurred, under a dark see-through tint, with
// square corners. Nothing in here draws that itself. It puts the game's own classes on an element and
// hangs the layers they style inside it, so an update that restyles the game's windows restyles ours
// with them. The dark rink behind an open window is borrowed the same way.
//
// The mod can do without either. If an update takes one away, the windows are a flat dark tint or
// bring their own dark backdrop, and work as before.
//
// The colours, sizes and widgets are in PanelTheme.cs.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace WebsiteMOTD
{
    /// <summary>The game's glass, for an element of our own.</summary>
    internal static class GameGlass
    {
        /// <summary>
        /// Whether the game is darkening the rink for us (<see cref="OverlayDimView"/> is in place).
        /// Otherwise the overlay does so itself. It is asked for here rather than on the view: with an
        /// update that breaks the view, whatever mentions that class would break too.
        /// </summary>
        public static bool DimsScene { get; set; }

        /// <summary>The tint with no blur behind it: heavier than the game's, so text stays readable.</summary>
        private static readonly Color PlainTint = new Color32(40, 40, 40, 235);

        /// <summary>
        /// Turn <paramref name="element"/> into a pane of the game's glass: its classes, and the two
        /// layers they style (UI.Panel and UI.Window in the game build theirs the same way).
        /// </summary>
        public static void Make(VisualElement element)
        {
            element.AddToClassList("panel");
            element.AddToClassList("backdropBlur");

            VisualElement blur = MakeLayer("Blur");
            VisualElement tint = MakeLayer("Backdrop");
            tint.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                // The stylesheet has had its say by now. No colour from it means the classes are gone.
                if (tint.resolvedStyle.backgroundColor.a <= 0f && tint.style.backgroundColor.keyword == StyleKeyword.Null)
                    tint.style.backgroundColor = PlainTint;
            });

            // As the game does: the layers are only there while there is something to cover. A blur
            // over an element with no area costs a pass and draws nothing.
            element.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (e.target != element) return;
                if (e.newRect.width > 0f && e.newRect.height > 0f)
                {
                    if (blur.hierarchy.parent != element) element.hierarchy.Insert(0, blur);
                    if (tint.hierarchy.parent != element) element.hierarchy.Insert(1, tint);
                }
                else
                {
                    blur.RemoveFromHierarchy();
                    tint.RemoveFromHierarchy();
                }
            });
        }

        private static VisualElement MakeLayer(string name)
        {
            var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            PanelTheme.Cover(layer);
            return layer;
        }
    }

    /// <summary>
    /// How a button looks: its own fill at rest, white with black text under the pointer, and the
    /// accent while it is chosen (a switch that is on, the open settings).
    ///
    /// The game's stylesheet does this for its own buttons. A colour set on an element, as every fill
    /// in the overlay is, beats the stylesheet's, so it has to be done here.
    /// </summary>
    internal sealed class ButtonFace
    {
        private static readonly ConditionalWeakTable<VisualElement, ButtonFace> Faces =
            new ConditionalWeakTable<VisualElement, ButtonFace>();

        private sealed class Ink
        {
            public Label Label;
            public Color Rest, Dark;
        }

        private readonly VisualElement _element;
        private readonly List<Ink> _inks = new List<Ink>();
        private Color _rest = PanelTheme.Film;
        private Color? _litFill;
        private bool _chosen, _under;

        private ButtonFace(VisualElement element)
        {
            _element = element;
            element.RegisterCallback<PointerEnterEvent>(_ => { _under = true; Paint(); });
            element.RegisterCallback<PointerLeaveEvent>(_ => { _under = false; Paint(); });
            Paint();
        }

        /// <summary>The face of <paramref name="element"/>. The first call gives it one.</summary>
        public static ButtonFace Of(VisualElement element) => Faces.GetValue(element, e => new ButtonFace(e));

        /// <summary>The fill when nothing is going on.</summary>
        public Color Rest { set { _rest = value; Paint(); } }

        /// <summary>It stays lit in the accent, under the pointer too.</summary>
        public bool Chosen { set { _chosen = value; Paint(); } }

        /// <summary>The fill while chosen and under the pointer, for a button that a second click switches off.</summary>
        public Color LitFill { set { _litFill = value; Paint(); } }

        /// <summary>
        /// A label on it, with its colour at rest and on white. The button's own text needs none of
        /// this. Calling it again for the same label changes the colours.
        /// </summary>
        public void SetInk(Label label, Color rest, Color dark)
        {
            _inks.RemoveAll(ink => ink.Label == label);
            _inks.Add(new Ink { Label = label, Rest = rest, Dark = dark });
            Paint();
        }

        /// <summary>
        /// Forget the pointer, for a button that was hidden with the pointer still on it: no event
        /// says that it has left.
        /// </summary>
        public static void Reset(VisualElement element)
        {
            if (!Faces.TryGetValue(element, out ButtonFace face)) return;
            face._under = false;
            face.Paint();
        }

        private void Paint()
        {
            bool under = _under && _element.enabledInHierarchy;
            bool dark = under && !_chosen;

            Color fill = _rest;
            if (_chosen) fill = under && _litFill.HasValue ? _litFill.Value : PanelTheme.AccentDim;
            else if (under) fill = PanelTheme.Lit;

            _element.style.backgroundColor = fill;
            _element.style.color = dark ? PanelTheme.InkOnLit : PanelTheme.TextPrimary;
            foreach (Ink ink in _inks) ink.Label.style.color = dark ? ink.Dark : ink.Rest;
        }
    }

    /// <summary>
    /// Has the game treat the overlay as it does its own windows: the rink dark behind it, the mouse
    /// free, the player's controls off, and Esc kept from the pause menu.
    ///
    /// UIManager works all of that out every frame from the views it knows. So this is one: it draws
    /// nothing and is visible for as long as the browser or its dialog is on screen. Without it the
    /// game would take the mouse back each frame and the mod would claim it again. The RefreshUIState
    /// patch in Plugin.cs still does so, for a build in which this view cannot be added.
    /// </summary>
    internal sealed class OverlayDimView : UIView
    {
        private VisualElement _host;

        public override void Awake()
        {
            base.Awake();
            InputCapture = UIInputCapture.WhileVisible;
            UIManager.RegisterView(this);
        }

        public override void OnDestroy()
        {
            GameGlass.DimsScene = false;
            UIManager.UnregisterView(this);   // takes the host element out with it
            _host = null;
            base.OnDestroy();
        }

        protected override bool ShouldBeVisible => MOTDUI.IsAnyOverlayVisible;

        public override bool DimsScene => MOTDUI.IsAnyOverlayVisible;

        /// <summary>Esc closes the overlay, which reads the key itself. Unclaimed it would open the pause menu as well.</summary>
        protected override bool HandleCancel() => MOTDUI.OwnsEscape;

        /// <summary>
        /// Called on attach, and again whenever the game reloads its UI. A view has to have an
        /// element, so it gets an empty one.
        /// </summary>
        protected override VisualElement ResolveView(VisualElement root)
        {
            _host?.RemoveFromHierarchy();
            _host = new VisualElement { name = "MOTD_DimView", pickingMode = PickingMode.Ignore };
            _host.style.position = Position.Absolute;
            _host.style.width = 0;
            _host.style.height = 0;
            root.Add(_host);
            GameGlass.DimsScene = true;
            return _host;
        }
    }
}
