// Phil's Networks: the window, opened from its toolbar button in map view and the Tracking Station.
//
// From the top: the map switch (your networks, or RemoteTech's own lines), then the list. The list starts with the
// focused ship's two routes, Science (only with DETweaks' routes) and Control: always there, each opening to a line
// on what it is, its colour and its brightness. Then your networks as rows. Click a row to open it: its name, colour,
// brightness and links inside, and its ships (members first, then relays, then the rest), and Delete. "+ New
// network" starts one; Suggestions (from the ships marked Relay) makes one in a click.
//
// Built from plain Unity UI pieces in the look Phil's mods share (see Look and Ui), once when it opens; the list is
// rebuilt only when what it shows changes (a network, a ship, a suggestion), never every frame. That's what keeps it
// still: the old window (in DETweaks) re-measured itself every frame.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KSP.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhilsNetworks
{
    public class NetworksWindow
    {
        const float W = 386, TitleH = 46, HeadH = 50, FootH = 28, RowH = 36, Pad = 6, ScrollW = 10, MaxListH = 560;
        const float RowW = W - 2 - ScrollW - 2 * Pad;
        const float Indent = 14, EdX = Pad + Indent, EdX0 = EdX + 14, EdW = RowW - Indent - 14 - 4;
        const string LockId = "PhilsNetworksWindow", TypingLockId = "PhilsNetworksTyping";
        const string Footer = "Kept in this save  ·  changes only what the map draws";

        // While the mouse is over the window: no clicking the map behind it, and the wheel scrolls the list, not the
        // camera. While typing a name: keys don't reach the ship or the map.
        const ControlTypes WindowLock = ControlTypes.CAMERACONTROLS | ControlTypes.MAP_UI | ControlTypes.TARGETING;
        const ControlTypes TypingLock = ControlTypes.ALLBUTCAMERAS;

        readonly NetworkMap map;
        RectTransform root, listArea, content;
        Text pillText, brightText, footText;
        int pillShown = -1, brightShown = -1;     // what those two say, so they're only rewritten when it changes
        Btn close, mapNetworks, mapRemoteTech;
        Slider slider;                  // the open row's brightness, if a row is open
        CanvasGroup sliderLook;
        Func<int> sliderGet;
        DragMove move;
        InputField nameField;
        Network naming;
        readonly List<Btn> buttons = new List<Btn>();
        readonly List<KeyValuePair<Text, RemoteTechNet.Node>> orbitTexts = new List<KeyValuePair<Text, RemoteTechNet.Node>>();
        readonly List<string> rows = new List<string>();
        string shownKey;
        bool uiHidden, locked, typingLocked, confirmDelete, suggestionsOpen;
        int open = -1;              // the row whose settings are showing: a network's index, or one of the routes
        const int OpenScience = -2, OpenControl = -3;
        float winH, snapAt = -10f;
        List<RemoteTechNet.Node> ships = new List<RemoteTechNet.Node>();
        List<Suggestion> suggestions = new List<Suggestion>();

        // For the in-game check: how many times the list has been built this session.
        public static int Builds;

        public bool IsOpen => root != null;
        public RectTransform Root => root;

        public NetworksWindow(NetworkMap map) { this.map = map; }

        public void SetUiHidden(bool hidden)
        {
            if (hidden == uiHidden) return;
            uiHidden = hidden;
            if (root != null) root.gameObject.SetActive(!hidden);
        }

        // ---- Opening and closing ----------------------------------------------------------

        public void Open()
        {
            if (root != null || UIMasterController.Instance == null || PhilsNetworksScenario.Instance == null) return;
            try
            {
                Build(PhilsNetworksScenario.Instance);
                shownKey = null;
                LateUpdate();
            }
            catch (Exception e)
            {
                Debug.LogError($"[PhilsNetworks] Couldn't open the window: {e}");
                Close();
                map.CloseFromWindow();
            }
        }

        public void Close()
        {
            CommitName();
            SetLock(false);
            SetTypingLock(false);
            if (root != null)
            {
                SavePosition();
                UnityEngine.Object.Destroy(root.gameObject);
            }
            root = null;
            buttons.Clear();
            orbitTexts.Clear();
            rows.Clear();
            nameField = null;
            naming = null;
            slider = null;
            sliderGet = null;
            confirmDelete = false;
            shownKey = null;
        }

        void Build(PhilsNetworksScenario sc)
        {
            Look.Init();
            Canvas canvas = UIMasterController.Instance.dialogCanvas;
            root = Ui.Node(canvas.transform, "PhilsNetworks");
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 1f);     // placed by its top edge: opening a network grows it downwards
            winH = TitleH + HeadH + 200 + FootH;
            root.sizeDelta = new Vector2(W, winH);
            Ui.Box(root, Look.Round(Look.Panel, Look.Line, 10), raycast: true);

            // Title bar: drags the window.
            Ui.Slab(root, "TitleBar", 1, 1, W - 2, TitleH - 1, Look.Panel2, 9, Ui.Corners.Top);
            Ui.Solid(Ui.Node(root, "TitleLine").At(1, TitleH - 1, W - 2, 1), Look.Line);
            RectTransform handle = Ui.Node(root, "Drag").At(0, 0, W, TitleH);
            Ui.Solid(handle, Color.clear, raycast: true);
            move = handle.gameObject.AddComponent<DragMove>();
            move.Target = root;
            Ui.Picture(Ui.Node(root, "Logo").At(13, 11, 24, 24), Look.Logo, Look.Amber);
            Ui.Label(Ui.Node(root, "Title").At(45, 0, 200, TitleH),
                $"<color={Look.Html(Look.Ink3)}>Phil's</color> <b>Networks</b>", Look.Display, 19, Look.Ink);
            RectTransform pill = Ui.Node(root, "Count").At(W - 48 - 104, 11, 104, 24);
            Ui.Box(pill, Look.Round(Look.Panel3, Look.Panel3, 11));
            pillText = Ui.Label(Ui.Node(pill, "Text").Stretch(), "", Look.Display, 14, Look.Ink2, TextAnchor.MiddleCenter);
            pillShown = -1;
            close = Btn.Make(root, "Close", W - 38, 8, 30, 30, () => map.CloseFromWindow())
                .Skin(null, Look.Round(Look.Panel3, Look.Panel3, 6)).Colors(Look.Ink2, Look.Ink, Look.Ink).WithGlyph(Look.Cross, 12);

            // MAP: your networks, or RemoteTech's own lines.
            float y = TitleH + 4;
            Ui.Label(Ui.Node(root, "MapLabel").At(14, y, 44, 40), "MAP", Look.Body, 11, Look.Ink3);
            RectTransform seg = Ui.Node(root, "MapSwitch").At(68, y + 2, W - 14 - 68, 36);
            Ui.Box(seg, Look.Round(Look.Void, Look.Line, 8));
            float bw = (W - 14 - 68 - 8 - 2) / 2;
            mapNetworks = Btn.Make(seg, "YourNetworks", 4, 4, bw, 28, () => SetLook(true))
                .Skin(null, null, Look.Round(Look.Panel3, Look.Line2, 5)).Colors(Look.Ink2, Look.Ink, Look.Ink).WithLabel("Your networks", Look.Body, 13);
            mapRemoteTech = Btn.Make(seg, "RemoteTechLines", 4 + bw + 2, 4, bw, 28, () => SetLook(false))
                .Skin(null, null, Look.Round(Look.Panel3, Look.Line2, 5)).Colors(Look.Ink2, Look.Ink, Look.Ink).WithLabel("RemoteTech's lines", Look.Body, 13);
            Ui.Solid(Ui.Node(root, "HeadLine").At(1, TitleH + HeadH - 1, W - 2, 1), Look.Line);

            BuildList();

            Ui.Solid(Ui.Node(root, "FootLine").At(1, 0, W - 2, 1), Look.Line);
            footText = Ui.Label(Ui.Node(root, "Foot").At(14, 0, W - 28, FootH), Footer, Look.Body, 12, Look.Ink3);

            root.anchoredPosition = Clamped(sc.WindowPosition ?? DefaultPosition());
            root.SetAsLastSibling();
            if (uiHidden) root.gameObject.SetActive(false);
        }

        // A brightness slider in steps of 10 %, from min to max %.
        void BuildSlider(RectTransform area, int min, int max, Func<int> get, Action<int> set)
        {
            Ui.Solid(area, Color.clear, raycast: true);     // a click anywhere on it moves the knob there
            sliderLook = area.gameObject.AddComponent<CanvasGroup>();

            RectTransform track = Ui.Node(area, "Track");
            track.anchorMin = new Vector2(0, 0.5f);
            track.anchorMax = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(0, 4);
            track.anchoredPosition = Vector2.zero;
            Ui.Box(track, Look.Round(Look.Panel3, Look.Panel3, 2));

            // The orange part runs from the track's left end to under the knob.
            RectTransform fillArea = Ui.Node(area, "FillArea");
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.offsetMin = new Vector2(8, -2);
            fillArea.offsetMax = new Vector2(-8, 2);
            RectTransform fill = Ui.Node(fillArea, "Fill");
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.5f, 1);
            fill.sizeDelta = new Vector2(16, 0);
            Ui.Box(fill, Look.Round(Look.Amber, Look.Amber, 2));

            RectTransform handleArea = Ui.Node(area, "HandleArea").Stretch(8, 6, 8, 6);
            RectTransform knob = Ui.Node(handleArea, "Knob");
            knob.sizeDelta = new Vector2(16, 0);
            RawImage ring = Ui.Picture(knob, Look.Disc, Look.Amber);
            ring.raycastTarget = true;
            RectTransform inner = Ui.Node(knob, "Inner");
            inner.anchorMin = inner.anchorMax = inner.pivot = new Vector2(0.5f, 0.5f);
            inner.sizeDelta = new Vector2(10, 10);
            Ui.Picture(inner, Look.Disc, Look.Ink);

            slider = area.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            var nav = slider.navigation;
            nav.mode = Navigation.Mode.None;
            slider.navigation = nav;
            slider.fillRect = fill;
            slider.handleRect = knob;
            slider.targetGraphic = ring;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            slider.minValue = min / 10;
            slider.maxValue = max / 10;
            slider.value = Mathf.Round(get() / 10f);
            slider.onValueChanged.AddListener(v => set(Mathf.RoundToInt(v) * 10));
            sliderGet = get;
        }

        void BuildList()
        {
            listArea = Ui.Node(root, "List").At(1, TitleH + HeadH, W - 2, 100);
            ScrollRect scroll = listArea.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 30;

            RectTransform viewport = Ui.Node(listArea, "Viewport").Stretch(0, 0, ScrollW, 0);
            Ui.Solid(viewport, Color.clear, raycast: true);    // so the wheel scrolls over gaps too
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Ui.Node(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            RectTransform bar = Ui.Node(listArea, "Scrollbar");
            bar.anchorMin = new Vector2(1, 0);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(1, 0.5f);
            bar.offsetMin = new Vector2(-8, 8);
            bar.offsetMax = new Vector2(-2, -8);
            Ui.Box(bar, Look.Round(Look.Panel2, Look.Panel2, 2), raycast: true);
            RectTransform knob = Ui.Node(bar, "Handle");
            knob.offsetMin = knob.offsetMax = Vector2.zero;
            Image knobImg = Ui.Box(knob, Look.Round(Look.Line2, Look.Line2, 2), raycast: true);
            Scrollbar sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.transition = Selectable.Transition.None;
            sb.targetGraphic = knobImg;
            sb.handleRect = knob;
            sb.direction = Scrollbar.Direction.BottomToTop;
            var nav = sb.navigation;
            nav.mode = Navigation.Mode.None;
            sb.navigation = nav;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        // Near the right-hand edge, under the toolbar's top.
        Vector2 DefaultPosition()
        {
            Rect area = ((RectTransform)root.parent).rect;
            return new Vector2(area.width / 2 - W / 2 - 90, area.height / 2 - 80);
        }

        // Keeps the window on screen (its top edge first, if it's taller than the screen).
        Vector2 Clamped(Vector2 p)
        {
            Rect area = ((RectTransform)root.parent).rect;
            float x = Mathf.Max(0, (area.width - W) / 2), top = area.height / 2, bottom = -area.height / 2 + winH;
            return new Vector2(Mathf.Clamp(p.x, -x, x), bottom >= top ? top : Mathf.Clamp(p.y, bottom, top));
        }

        void SavePosition()
        {
            PhilsNetworksScenario sc = PhilsNetworksScenario.Instance;
            if (sc == null || root == null) return;
            Vector2 p = root.anchoredPosition;
            if (sc.WindowPosition == null || (sc.WindowPosition.Value - p).sqrMagnitude > 0.25f) sc.WindowPosition = p;
        }

        void SetLook(bool networks)
        {
            PhilsNetworksScenario sc = PhilsNetworksScenario.Instance;
            if (sc != null) sc.Look = networks;
        }

        // ---- Every frame -------------------------------------------------------------------

        public void LateUpdate()
        {
            if (root == null) { SetLock(false); SetTypingLock(false); return; }
            bool typing = false;
            try
            {
                PhilsNetworksScenario sc = PhilsNetworksScenario.Instance;
                if (sc == null) return;
                float now = Time.realtimeSinceStartup;
                if (shownKey == null || now - snapAt > 1f || now < snapAt)
                {
                    snapAt = now;
                    Snapshot(sc);
                }
                if (open >= sc.Networks.Count || open == OpenScience && !Routes.Available) open = -1;
                typing = nameField != null && nameField.isFocused;
                Key(sc);
                if (!Same(key, shownKey) && !typing && !move.Dragging)
                {
                    Fill(sc);
                    shownKey = key.ToString();
                }

                foreach (Btn b in buttons) b.Refresh();
                close.Refresh();
                mapNetworks.On = sc.Look;
                mapRemoteTech.On = !sc.Look;
                mapNetworks.Refresh();
                mapRemoteTech.Refresh();
                if (slider != null && sliderGet != null)
                {
                    slider.interactable = sc.Look;
                    sliderLook.alpha = sc.Look ? 1f : 0.35f;
                    int percent = sliderGet();
                    float v = Mathf.Round(percent / 10f);
                    if (slider.value != v) slider.SetValueWithoutNotify(v);
                    if (percent != brightShown) { brightShown = percent; Set(brightText, percent + "%"); }
                }
                if (sc.Networks.Count != pillShown)
                {
                    pillShown = sc.Networks.Count;
                    Set(pillText, pillShown + (pillShown == 1 ? " network" : " networks"));
                }
                bool failed = NetworksPatch.GaveUp;
                Set(footText, failed ? "Drawing failed this session: RemoteTech's own lines are back" : Footer);
                footText.color = failed ? Look.Warn : Look.Ink3;
                if (!move.Dragging) SavePosition();
            }
            catch (Exception e)
            {
                Debug.LogError($"[PhilsNetworks] Window update failed, closing it: {e}");
                Close();
                map.CloseFromWindow();
                return;
            }
            SetLock(MouseOver() || move.Dragging);
            SetTypingLock(typing);
        }

        static void Set(Text t, string s)
        {
            if (t.text != s) t.text = s;
        }

        // What the list shows, re-read once a second: the ships RemoteTech knows (not debris, asteroids or flags) and
        // the suggestions. Orbit words are updated in place; anything else that changes rebuilds the list.
        void Snapshot(PhilsNetworksScenario sc)
        {
            RemoteTechNet.Refresh();
            sc.DropGone();
            ships = RemoteTechNet.Nodes.Values
                .Where(n => n.Vessel != null && n.Vessel.vesselType != VesselType.Debris && n.Vessel.vesselType != VesselType.SpaceObject && n.Vessel.vesselType != VesselType.Flag)
                .OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList();
            suggestions = Suggestions.Find();
            foreach (KeyValuePair<Text, RemoteTechNet.Node> t in orbitTexts)
                if (t.Key != null) Set(t.Key, Suggestions.OrbitText(t.Value.Vessel));
        }

        // What the list shows, written into `key` each frame (one builder, kept): the list is rebuilt when it changes.
        readonly StringBuilder key = new StringBuilder();

        void Key(PhilsNetworksScenario sc)
        {
            // Brightness isn't in it: the open row's slider follows it in place, so dragging never rebuilds the list.
            StringBuilder sb = key;
            sb.Length = 0;
            sb.Append(open).Append(confirmDelete ? "!" : "").Append(suggestionsOpen ? "s" : "")
                .Append(Routes.Available ? "S" : "-").Append(sc.Science.Colour).Append('/').Append(sc.Control.Colour);
            foreach (Network m in sc.Networks)
            {
                sb.Append('|').Append(m.Name).Append('/').Append(m.Colour).Append(m.Links ? 'l' : '-');
                foreach (uint id in m.Ships) sb.Append(',').Append(id);
            }
            sb.Append("#");
            foreach (RemoteTechNet.Node n in ships) sb.Append(n.Pid).Append(n.Relay ? 'r' : '-').Append(n.Name).Append(',');
            foreach (Suggestion s in suggestions)
            {
                sb.Append('*').Append(s.Why);
                foreach (RemoteTechNet.Node n in s.Ships) sb.Append(',').Append(n.Pid);
            }
        }

        static bool Same(StringBuilder sb, string s)
        {
            if (s == null || sb.Length != s.Length) return false;
            for (int i = 0; i < s.Length; i++) if (sb[i] != s[i]) return false;
            return true;
        }

        // ---- The list ----------------------------------------------------------------------

        void Fill(PhilsNetworksScenario sc)
        {
            Builds++;
            for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(content.GetChild(i).gameObject);
            buttons.Clear();
            orbitTexts.Clear();
            rows.Clear();
            nameField = null;
            naming = null;
            slider = null;
            sliderGet = null;

            // The focused ship's routes, always there: Science only while DETweaks gives its routes.
            float y = Section("RoutesLabel", Pad, "ROUTES  ·  the ship in focus", false);
            if (Routes.Available) y = RouteRow(sc.Science, OpenScience, "Science route", false, y);
            y = RouteRow(sc.Control, OpenControl, "Control route", true, y);

            y = Section("NetworksLabel", y + 4, "YOUR NETWORKS", true);
            for (int i = 0; i < sc.Networks.Count; i++)
            {
                Network m = sc.Networks[i];
                int index = i;
                bool on = i == open;
                Btn row = Btn.Make(content, "Network" + i, Pad, y, RowW, RowH, () =>
                {
                    CommitName();
                    open = open == index ? -1 : index;
                    confirmDelete = false;
                }).Skin(null, Look.Round(Look.Panel3, Look.Panel3, 7), Look.Round(Look.Panel2, Look.Line2, 7));
                row.On = on;
                buttons.Add(row);
                Ui.Picture(Ui.Node(row.Rt, "Dot").At(10, 12, 12, 12), Look.Disc, NetworkMap.Palette[m.Colour]);
                Plain(Ui.Label(Ui.Node(row.Rt, "Name").At(32, 0, RowW - 32 - 104, RowH), NameOf(m), Look.Display, 16, Look.Ink));
                Ui.Label(Ui.Node(row.Rt, "Count").At(RowW - 30 - 74, 0, 74, RowH), ShipCount(m.Ships.Count), Look.Body, 12, Look.Ink3, TextAnchor.MiddleRight);
                Ui.Picture(Ui.Node(row.Rt, "Chevron").At(RowW - 24, 13, 10, 10), on ? Look.ChevronDown : Look.ChevronRight, Look.Ink2);
                rows.Add($"network {NameOf(m)} ({NetworkMap.PaletteNames[m.Colour]}, {ShipCount(m.Ships.Count)}){(on ? " open" : "")}");
                y += RowH;
                if (on) y = Editor(sc, m, y);
            }
            if (sc.Networks.Count == 0)
            {
                Ui.Label(Ui.Node(content, "NoNetworks").At(Pad + 6, y + 4, RowW - 12, 28), "No networks yet. Start one, or take a suggestion below.", Look.Body, 13, Look.Ink2);
                y += 34;
            }

            Btn add = Ghost(content, "NewNetwork", Pad + 4, y + 6, 144, 30, "New network", () =>
            {
                CommitName();
                sc.Networks.Add(new Network { Name = "New network", Colour = Suggestions.FreeColour(sc) });
                open = sc.Networks.Count - 1;
                confirmDelete = false;
            });
            add.Label.rectTransform.Stretch(22, 0, 0, 0);
            Ui.Picture(Ui.Node(add.Rt, "Plus").At(13, 10, 10, 10), Look.Plus, Look.Amber);
            y += 6 + 30 + 10;

            y = SuggestionList(sc, y);

            float contentH = y + Pad;
            content.sizeDelta = new Vector2(0, contentH);
            float room = ((RectTransform)root.parent).rect.height - TitleH - HeadH - FootH - 40;
            float listH = Mathf.Max(Mathf.Min(contentH, MaxListH, room), 80);
            listArea.At(1, TitleH + HeadH, W - 2, listH);
            winH = TitleH + HeadH + listH + FootH;
            root.sizeDelta = new Vector2(W, winH);
            root.Find("FootLine")?.GetComponent<RectTransform>()?.At(1, winH - FootH, W - 2, 1);
            root.Find("Foot")?.GetComponent<RectTransform>()?.At(14, winH - FootH, W - 28, FootH);
            root.anchoredPosition = Clamped(root.anchoredPosition);
        }

        // A heading in the list, with a line above it unless it's the first.
        float Section(string name, float y, string text, bool line)
        {
            if (line)
            {
                Ui.Solid(Ui.Node(content, name + "Line").At(Pad, y, RowW, 1), Look.Line);
                y += 4;
            }
            Ui.Label(Ui.Node(content, name).At(Pad + 10, y + 2, RowW - 20, 20), text, Look.Body, 11, Look.Ink3);
            return y + 24;
        }

        // One of the focused ship's routes, as a row like a network's: its line (solid or dashed) in its colour.
        float RouteRow(RouteLook look, int id, string title, bool dashed, float y)
        {
            bool on = open == id;
            Btn row = Btn.Make(content, look.Name + "Route", Pad, y, RowW, RowH, () =>
            {
                CommitName();
                open = open == id ? -1 : id;
                confirmDelete = false;
            }).Skin(null, Look.Round(Look.Panel3, Look.Panel3, 7), Look.Round(Look.Panel2, Look.Line2, 7));
            row.On = on;
            buttons.Add(row);
            Color c = NetworkMap.RoutePalette[look.Colour];
            if (dashed)
                for (int d = 0; d < 3; d++) Ui.Solid(Ui.Node(row.Rt, "Dash" + d).At(8 + d * 7, 16, 4, 4), c);
            else Ui.Box(Ui.Node(row.Rt, "Line").At(8, 16, 18, 4), Look.Round(c, c, 2));
            Ui.Label(Ui.Node(row.Rt, "Name").At(32, 0, RowW - 32 - 40, RowH), title, Look.Display, 16, Look.Ink);
            Ui.Picture(Ui.Node(row.Rt, "Chevron").At(RowW - 24, 13, 10, 10), on ? Look.ChevronDown : Look.ChevronRight, Look.Ink2);
            rows.Add($"route {title} ({NetworkMap.RoutePaletteNames[look.Colour]}){(on ? " open" : "")}");
            y += RowH;
            if (!on) return y;

            // Opened: what the line is, its colour and its brightness (20 to 100 %: at 100 % it's already fully solid).
            float top = y + 4;
            y = top;
            string says = dashed ? "Dashed line: the way RemoteTech sends this ship your commands."
                                 : "Solid line: the fastest way home for this ship's science (from DETweaks).";
            Text note = Ui.Label(Ui.Node(content, "RouteNote").At(EdX0, y + 6, EdW, 10), says, Look.Body, 12, Look.Ink2, TextAnchor.UpperLeft);
            y += 6 + Fit(note) + 2;
            Small("ColourLabel", y, "COLOUR");
            y += 26;
            y = Swatches(NetworkMap.RoutePalette, NetworkMap.RoutePaletteNames, look.Colour, pick => look.Colour = pick, y);
            y = BrightnessRow(y, PhilsNetworksScenario.MaxRouteBrightness, () => look.Brightness, v => look.Brightness = v);
            Ui.Solid(Ui.Node(content, "EditLine").At(EdX, top, 2, y - top), Look.Line);
            return y + 12;
        }

        // A row of colour swatches, the chosen one ringed.
        float Swatches(Color[] palette, string[] names, int chosen, Action<int> pick, float y)
        {
            for (int c = 0; c < palette.Length; c++)
            {
                int p = c;
                float x = EdX0 + c * 32;
                if (c == chosen) Ui.Picture(Ui.Node(content, "Chosen").At(x, y, 32, 32), Look.Halo, Look.Ink);
                Btn sw = Btn.Make(content, "Colour" + names[c], x + 4, y + 4, 24, 24, () => { CommitName(); pick(p); })
                    .Skin(null, null);
                Ui.Picture(Ui.Node(sw.Rt, "Swatch").Stretch(), Look.Disc, palette[c]);
                buttons.Add(sw);
            }
            return y + 32 + 6;
        }

        // BRIGHTNESS: the open row's slider, from 20 % to max, and its value.
        float BrightnessRow(float y, int max, Func<int> get, Action<int> set)
        {
            Small("BrightnessLabel", y, "BRIGHTNESS");
            y += 22;
            BuildSlider(Ui.Node(content, "Brightness").At(EdX0, y + 6, EdW - 46 - 10, 28), PhilsNetworksScenario.MinBrightness, max, get, set);
            brightText = Ui.Label(Ui.Node(content, "BrightnessValue").At(EdX0 + EdW - 46, y, 46, 40), get() + "%", Look.Display, 15, Look.Ink2, TextAnchor.MiddleRight);
            brightShown = get();
            return y + 40;
        }

        // Under the open network's row: name, colour, brightness, links inside, its ships, delete.
        float Editor(PhilsNetworksScenario sc, Network m, float y)
        {
            float top = y + 4;
            y = top;

            Small("NameLabel", y, "NAME");
            y += 26;
            BuildNameField(m, y);
            y += 34;

            Small("ColourLabel", y, "COLOUR");
            y += 26;
            y = Swatches(NetworkMap.Palette, NetworkMap.PaletteNames, m.Colour, pick => m.Colour = pick, y);
            y = BrightnessRow(y, PhilsNetworksScenario.MaxBrightness, () => m.Brightness, v => m.Brightness = v);

            Check("LinksInside", EdX0, y, 140, 30, "Links inside", m.Links, on => m.Links = on);
            y += 30;

            Small("ShipsLabel", y, "SHIPS");
            Ui.Label(Ui.Node(content, "ShipsCount").At(EdX0, y + 6, EdW, 16), m.Ships.Count + " of " + ships.Count, Look.Body, 11, Look.Ink3, TextAnchor.MiddleRight);
            y += 26;
            IEnumerable<RemoteTechNet.Node> order = ships.OrderBy(n => m.Ships.Contains(n.Pid) ? 0 : n.Relay ? 1 : 2).ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase);
            foreach (RemoteTechNet.Node n in order)
            {
                bool member = m.Ships.Contains(n.Pid);
                Network other = member ? null : sc.NetworkOf(n.Pid);
                uint pid = n.Pid;
                Check("Ship" + pid, EdX0, y, EdW, 22, n.Name, member, on => sc.SetMember(m, pid, on));
                float tagW = 0;
                if (other != null)
                {
                    RectTransform tag = Ui.Node(content, "In" + pid);
                    Text tt = Plain(Ui.Label(Ui.Node(tag, "Text").Stretch(7, 0, 7, 0), "in " + NameOf(other), Look.Body, 11, Look.Ink2, TextAnchor.MiddleCenter));
                    tt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    tagW = Mathf.Min(Mathf.Ceil(tt.preferredWidth) + 14, EdW / 2);
                    tag.At(EdX0 + EdW - tagW, y + 23, tagW, 16);
                    Ui.Box(tag, Look.Round(Look.Panel3, Look.Panel3, 7));
                    tag.Find("Text").SetAsLastSibling();
                }
                Text orbit = Ui.Label(Ui.Node(content, "Orbit" + pid).At(EdX0 + 24, y + 22, EdW - 24 - tagW - (tagW > 0 ? 6 : 0), 18), Suggestions.OrbitText(n.Vessel), Look.Body, 12, Look.Ink3);
                orbitTexts.Add(new KeyValuePair<Text, RemoteTechNet.Node>(Plain(orbit), n));
                rows.Add($"  {(member ? "[x]" : "[ ]")} {n.Name}{(other != null ? " (in " + NameOf(other) + ")" : "")}");
                y += 22 + 18 + 4;
            }

            y += 8;
            if (confirmDelete)
            {
                Text q = Plain(Ui.Label(Ui.Node(content, "ConfirmText").At(EdX0, y, 160, 30), "Delete " + NameOf(m) + "?", Look.Body, 13, Look.Ink));
                q.horizontalOverflow = HorizontalWrapMode.Overflow;
                float qw = Mathf.Min(Mathf.Ceil(q.preferredWidth), EdW - 160);
                q.horizontalOverflow = HorizontalWrapMode.Wrap;
                q.rectTransform.sizeDelta = new Vector2(qw, 30);
                Amber(content, "DeleteYes", EdX0 + qw + 10, y + 1, 72, 28, "Delete", () =>
                {
                    naming = null;
                    sc.Networks.Remove(m);
                    open = -1;
                    confirmDelete = false;
                });
                Ghost(content, "DeleteNo", EdX0 + qw + 10 + 80, y, 64, 30, "Keep", () => confirmDelete = false);
            }
            else Ghost(content, "Delete", EdX0, y, 132, 30, "Delete network", () => { CommitName(); confirmDelete = true; });
            y += 30 + 12;

            Ui.Solid(Ui.Node(content, "EditLine").At(EdX, top, 2, y - 12 - top), Look.Line);
            return y;
        }

        void BuildNameField(Network m, float y)
        {
            RectTransform box = Ui.Node(content, "Name").At(EdX0, y, EdW, 34);
            box.gameObject.SetActive(false);    // so the field finds its text when it wakes
            Image boxBg = Ui.Box(box, Look.Round(Look.Void, Look.Line2, 8), raycast: true);
            Text text = Plain(Ui.Label(Ui.Node(box, "Text").Stretch(10, 0, 10, 0), "", Look.Body, 15, Look.Ink));
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Text placeholder = Ui.Label(Ui.Node(box, "Placeholder").Stretch(10, 0, 10, 0), "Network name", Look.Body, 15, Look.Ink3);
            nameField = box.gameObject.AddComponent<InputField>();
            nameField.textComponent = text;
            nameField.placeholder = placeholder;
            nameField.targetGraphic = boxBg;
            nameField.transition = Selectable.Transition.None;
            nameField.lineType = InputField.LineType.SingleLine;
            nameField.characterLimit = 40;
            nameField.customCaretColor = true;
            nameField.caretColor = Look.Amber;
            nameField.selectionColor = new Color(1f, 0.65f, 0.17f, 0.35f);
            var nav = nameField.navigation;
            nav.mode = Navigation.Mode.None;
            nameField.navigation = nav;
            nameField.text = m.Name;
            naming = m;
            nameField.onEndEdit.AddListener(_ => CommitName());
            box.gameObject.SetActive(true);
        }

        void CommitName()
        {
            if (nameField == null || naming == null) return;
            string name = PhilsNetworksScenario.Clean(nameField.text);
            if (name != naming.Name) naming.Name = name;
        }

        // Suggestions from the ships marked Relay, under a line; folded once the save has networks.
        float SuggestionList(PhilsNetworksScenario sc, float y)
        {
            Ui.Solid(Ui.Node(content, "SuggestionsLine").At(Pad, y, RowW, 1), Look.Line);
            y += 4;
            bool unfolded = suggestionsOpen || sc.Networks.Count == 0;
            Btn head = Btn.Make(content, "Suggestions", Pad, y, RowW, 32, () => suggestionsOpen = !(suggestionsOpen || sc.Networks.Count == 0))
                .Skin(null, null).Colors(Look.Ink2, Look.Ink, Look.Ink)
                .WithLabel($"Suggestions from your relays ({suggestions.Count})", Look.Body, 12, align: TextAnchor.MiddleLeft);
            head.Label.rectTransform.Stretch(24, 0, 0, 0);
            Ui.Picture(Ui.Node(head.Rt, "Chevron").At(8, 12, 9, 9), unfolded ? Look.ChevronDown : Look.ChevronRight, Look.Ink2);
            buttons.Add(head);
            y += 32 + 2;
            if (!unfolded) return y;
            if (suggestions.Count == 0)
            {
                Ui.Label(Ui.Node(content, "NoSuggestions").At(Pad + 6, y, RowW - 12, 28), "None right now: suggestions come from ships marked Relay.", Look.Body, 12, Look.Ink3);
                return y + 32;
            }

            float cw = RowW - 8, tw = cw - 20;
            for (int j = 0; j < suggestions.Count; j++)
            {
                Suggestion s = suggestions[j];
                Network already = Suggestions.Already(sc, s);
                RectTransform card = Ui.Node(content, "Suggestion" + j);
                Ui.Box(card, Look.Round(Look.Hero, Look.Line, 7));
                float cy = 8;
                Text why = Plain(Ui.Label(Ui.Node(card, "Why").At(10, cy, tw, 10), s.Why, Look.Body, 13, Look.Ink, TextAnchor.UpperLeft));
                cy += Fit(why) + 2;
                Text names = Plain(Ui.Label(Ui.Node(card, "Ships").At(10, cy, tw, 10), string.Join(", ", s.Ships.Select(n => n.Name).ToArray()), Look.Body, 12, Look.Ink3, TextAnchor.UpperLeft));
                cy += Fit(names) + 6;
                if (already != null)
                {
                    Text note = Plain(Ui.Label(Ui.Node(card, "Already").At(10, cy, tw, 10), "Already your network \"" + NameOf(already) + "\"", Look.Body, 12, Look.Ink3, TextAnchor.UpperLeft));
                    cy += Fit(note) + 8;
                }
                else
                {
                    Suggestion take = s;
                    Amber(card, "Make" + j, 10, cy, 120, 28, "Make network", () =>
                    {
                        CommitName();
                        Suggestions.Make(sc, take);
                        open = sc.Networks.Count - 1;
                        confirmDelete = false;
                    });
                    cy += 28 + 10;
                }
                card.At(Pad + 4, y, cw, cy);
                rows.Add($"suggestion {s.Why}: {string.Join(", ", s.Ships.Select(n => n.Name).ToArray())}{(already != null ? " (already " + NameOf(already) + ")" : "")}");
                y += cy + 6;
            }
            return y;
        }

        // ---- Pieces ---------------------------------------------------------------------------

        void Small(string name, float y, string text) =>
            Ui.Label(Ui.Node(content, name).At(EdX0, y + 6, EdW, 16), text, Look.Body, 11, Look.Ink3);

        // A tick box and its words, all one button.
        void Check(string name, float x, float y, float w, float h, string text, bool on, Action<bool> set)
        {
            Btn b = Btn.Make(content, name, x, y, w, h, () => { CommitName(); set(!on); }).Skin(null, null);
            float by = (h - 16) / 2;
            Ui.Box(Ui.Node(b.Rt, "Box").At(0, by, 16, 16), on ? Look.Round(Look.Amber, Look.Amber, 4) : Look.Round(Look.Void, Look.Line2, 4));
            if (on) Ui.Picture(Ui.Node(b.Rt, "Tick").At(2, by + 2, 12, 12), Look.Tick, Look.AmberInk);
            Plain(Ui.Label(Ui.Node(b.Rt, "Text").At(24, 0, w - 24, h), text, Look.Body, 13, Look.Ink));
            buttons.Add(b);
        }

        Btn Ghost(RectTransform parent, string name, float x, float y, float w, float h, string text, Action click)
        {
            Btn b = Btn.Make(parent, name, x, y, w, h, click)
                .Skin(Look.Round(Look.Panel2, Look.Line2, 7), Look.Round(Look.Panel2, Look.AmberLine, 7))
                .Colors(Look.Ink2, Look.Ink, Look.Ink).WithLabel(text, Look.Body, 13);
            buttons.Add(b);
            return b;
        }

        Btn Amber(RectTransform parent, string name, float x, float y, float w, float h, string text, Action click)
        {
            Btn b = Btn.Make(parent, name, x, y, w, h, click)
                .Skin(Look.Round(Look.Amber, Look.Amber, 7), Look.Round(Look.AmberHover, Look.AmberHover, 7))
                .Colors(Look.AmberInk, Look.AmberInk, Look.AmberInk).WithLabel(text, Look.Body, 13, FontStyle.Bold);
            buttons.Add(b);
            return b;
        }

        // Names typed by the player are shown as typed, never read as formatting.
        static Text Plain(Text t)
        {
            t.supportRichText = false;
            return t;
        }

        // Sets a wrapped label's height to its text's; returns it.
        static float Fit(Text t)
        {
            t.verticalOverflow = VerticalWrapMode.Overflow;
            float h = Mathf.Ceil(t.preferredHeight);
            t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, h);
            return h;
        }

        static string NameOf(Network m) => string.IsNullOrEmpty(m.Name) ? "New network" : m.Name;
        static string ShipCount(int n) => n + (n == 1 ? " ship" : " ships");

        // ---- Input ----------------------------------------------------------------------------

        Camera UiCamera()
        {
            Canvas canvas = root != null ? root.GetComponentInParent<Canvas>() : null;
            return canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        }

        public bool MouseOver() =>
            root != null && root.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(root, Input.mousePosition, UiCamera());

        void SetLock(bool want)
        {
            if (want == locked) return;
            if (want) InputLockManager.SetControlLock(WindowLock, LockId);
            else InputLockManager.RemoveControlLock(LockId);
            locked = want;
        }

        void SetTypingLock(bool want)
        {
            if (want == typingLocked) return;
            if (want) InputLockManager.SetControlLock(TypingLock, TypingLockId);
            else InputLockManager.RemoveControlLock(TypingLockId);
            typingLocked = want;
        }

        // ---- For the in-game check ------------------------------------------------------------

        // The list as shown: each network (name, colour, ships, open), the open one's ships, the suggestions.
        public List<string> ShownRows() => new List<string>(rows);

        // Whether the window shows a button of that name, without pressing it.
        public bool Has(string name) => root != null && root.GetComponentsInChildren<Button>(true).Any(b => b.name == name);

        // Whether the open row shows a brightness slider.
        public bool HasSlider => slider != null;

        // Clicks a button in the window by its name, as a player would. False if there's none.
        public bool Click(string name)
        {
            if (root == null) return false;
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
                if (b.name == name && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
        }

        // Drags the brightness slider to a value in %, as a player would.
        public void SlideBrightness(int percent)
        {
            if (slider != null) slider.value = Mathf.Round(percent / 10f);
        }

        // Types a name into the open network's name field and presses Enter.
        public bool TypeName(string name)
        {
            if (nameField == null) return false;
            nameField.text = name;
            nameField.onEndEdit.Invoke(name);
            return true;
        }
    }
}
