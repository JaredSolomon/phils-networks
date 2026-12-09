// Phil's Networks: draws the map as networks (see NetworksPatch.cs), in map view and the Tracking Station, and puts
// the window's toolbar button there.
//
// Lines are drawn after the map camera (PlanetariumCamera) renders the planets and orbits, and before KSP's own icons
// and buttons, in screen pixels: their width doesn't change as you zoom. Each line is cut into short pieces and a
// piece is left out where a planet or moon stands between it and the camera. Zoomed far out, a network smaller than a
// thumbnail on screen draws nothing, so the solar system view keeps only the long links.
//
// Each network's lines are drawn at its own brightness; the line between two networks shades from one network's
// colour and brightness to the other's. The focused ship's two routes have their own colour and brightness. Nothing is
// drawn round ships or along orbits: KSP's own icons and orbit lines do that.

using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhilsNetworks
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class NetworkMapFlight : NetworkMap { }

    [KSPAddon(KSPAddon.Startup.TrackingStation, false)]
    public class NetworkMapTracking : NetworkMap { }

    public class NetworkMap : MonoBehaviour
    {
        // Network colours: Gold, Silver, Violet, Green, Rose, Orange, Blue.
        public static readonly Color[] Palette =
        {
            C(255, 196, 92), C(222, 230, 244), C(185, 156, 255), C(120, 220, 150), C(255, 128, 176), C(255, 160, 80), C(130, 180, 255)
        };
        public static readonly string[] PaletteNames = { "Gold", "Silver", "Violet", "Green", "Rose", "Orange", "Blue" };
        // Route colours: Cyan (the science route's own), Coral (the control route's own), then the network colours.
        public static readonly Color[] RoutePalette =
        {
            C(79, 208, 255), C(255, 138, 107),
            C(255, 196, 92), C(222, 230, 244), C(185, 156, 255), C(120, 220, 150), C(255, 128, 176), C(255, 160, 80), C(130, 180, 255)
        };
        public static readonly string[] RoutePaletteNames = { "Cyan", "Coral", "Gold", "Silver", "Violet", "Green", "Rose", "Orange", "Blue" };
        static readonly Color HomeColour = C(240, 244, 250);
        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

        public static NetworkMap Instance;
        static bool toldStoodAside;

        // What the last frame drew, for the in-game check. InsideAlpha: per network, the alpha of its own links drawn,
        // added up. BetweenDrawn: each line drawn between two networks (or a network and the ground stations), with
        // the alpha at each end. ScienceAlpha/ControlAlpha and the colours: how the routes were drawn.
        public static int Frames, ShownInside, ShownBetween, ShownScience, ShownControl, PairsInside, PairsBetween, BigNetworks;
        public static float[] InsideAlpha = new float[0];
        public struct BetweenLine { public int GroupA, GroupB; public float AlphaA, AlphaB; }
        public static readonly List<BetweenLine> BetweenDrawn = new List<BetweenLine>();
        public static float ScienceAlpha, ControlAlpha;
        public static Color ScienceColour, ControlColour;

        static Material material;
        NetworksWindow window;
        ApplicationLauncherButton button;
        bool uiHidden;

        protected virtual void Start()
        {
            if (!NetworksPatch.Patched)
            {
                if (NetworksPatch.StoodAside != null && !toldStoodAside)
                {
                    toldStoodAside = true;
                    ScreenMessages.PostScreenMessage("Phil's Networks is off: " + NetworksPatch.StoodAside + ". Two mods drawing the map would fight.", 12f, ScreenMessageStyle.UPPER_CENTER);
                }
                Destroy(this);
                return;
            }
            Instance = this;
            Look.Init();
            if (material == null) material = MakeMaterial();
            window = new NetworksWindow(this);
            Camera.onPostRender += AfterRender;
            GameEvents.onHideUI.Add(HideUI);
            GameEvents.onShowUI.Add(ShowUI);
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            if (ApplicationLauncher.Ready) AddButton();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            NetworksPatch.Drawing = false;
            Camera.onPostRender -= AfterRender;
            GameEvents.onHideUI.Remove(HideUI);
            GameEvents.onShowUI.Remove(ShowUI);
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            if (button != null && ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(button);
            button = null;
            window?.Close();
        }

        void HideUI() => uiHidden = true;
        void ShowUI() => uiHidden = false;

        public static bool MapOpen => HighLogic.LoadedScene == GameScenes.TRACKSTATION || MapView.MapIsEnabled;

        // ---- Toolbar button and window ----

        // The window stays open across scenes, as the button shows.
        public static bool WindowWanted;

        void AddButton()
        {
            if (button != null || ApplicationLauncher.Instance == null) return;
            var scenes = HighLogic.LoadedScene == GameScenes.TRACKSTATION ? ApplicationLauncher.AppScenes.TRACKSTATION : ApplicationLauncher.AppScenes.MAPVIEW;
            button = ApplicationLauncher.Instance.AddModApplication(() => WindowWanted = true, () => WindowWanted = false,
                null, null, null, null, scenes, Look.ToolbarIcon);
            if (WindowWanted) button.SetTrue(false);
        }

        // The window's close button: as if the toolbar button were clicked off.
        public void CloseFromWindow()
        {
            WindowWanted = false;
            button?.SetFalse(false);
        }

        // For the in-game check: the button and the window, as a player would use them.
        public ApplicationLauncherButton Button => button;
        public NetworksWindow Window => window;

        // ---- Each frame ----

        // Before the map camera's OnPreCull (where RemoteTech decides its lines): this frame, does this mod draw?
        void LateUpdate()
        {
            if (window == null) return;     // not patched: this is on its way out
            PhilsNetworksScenario sc = PhilsNetworksScenario.Instance;
            NetworksPatch.Drawing = MapOpen && sc != null && sc.Look && !NetworksPatch.Holding && PlanetariumCamera.Camera != null;

            bool show = WindowWanted && MapOpen && sc != null;
            if (show && !window.IsOpen) window.Open();
            else if (!show && window.IsOpen) window.Close();
            window.SetUiHidden(uiHidden);
            window.LateUpdate();
        }

        // ---- Drawing ----

        Camera cam;
        Vector3d camPos;
        float px;                       // line width scale: a mockup pixel on this screen
        readonly List<CelestialBody> bodies = new List<CelestialBody>();
        bool glOpen;

        void AfterRender(Camera c)
        {
            if (!NetworksPatch.Drawing || c == null || c != PlanetariumCamera.Camera) return;
            try { Draw(c); }
            catch (Exception e)
            {
                NetworksPatch.Failed("drawing the map", e);
            }
            finally
            {
                if (glOpen) { GL.End(); GL.PopMatrix(); glOpen = false; }
            }
        }

        // A line's alpha at a brightness in % (at most fully solid).
        static float Lit(float alpha, int percent) => Mathf.Min(1f, alpha * percent / 100f);

        // Kept from frame to frame, so drawing makes no garbage.
        readonly Dictionary<uint, int> netOf = new Dictionary<uint, int>();
        bool[] big = new bool[0];
        readonly List<KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>> science = new List<KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>>();
        readonly List<KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>> control = new List<KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>>();
        readonly HashSet<RemoteTechNet.Link> onRoute = new HashSet<RemoteTechNet.Link>();
        readonly List<RemoteTechNet.Link> inside = new List<RemoteTechNet.Link>();
        readonly Dictionary<long, RemoteTechNet.Link> between = new Dictionary<long, RemoteTechNet.Link>();
        // The focused ship's two routes, asked of DETweaks and RemoteTech once per read of the network (or when the
        // focus changes), not every frame.
        Guid pathsFor;
        int pathsRead = -1;
        Guid[] sciencePath, controlPath;

        void Draw(Camera c)
        {
            PhilsNetworksScenario sc = PhilsNetworksScenario.Instance;
            if (sc == null) return;
            RemoteTechNet.Refresh();
            Perf.Mark frame = Perf.Start();
            cam = c;
            camPos = ScaledSpace.ScaledToLocalSpace(cam.transform.position);
            px = Mathf.Max(1f, Screen.height / 720f);
            bodies.Clear();
            if (FlightGlobals.Bodies != null) bodies.AddRange(FlightGlobals.Bodies);

            // Which network each ship is in. A ship whose place can't be read this frame is left out of it.
            netOf.Clear();
            for (int i = 0; i < sc.Networks.Count; i++)
                foreach (uint id in sc.Networks[i].Ships) netOf[id] = i;
            foreach (RemoteTechNet.Node n in RemoteTechNet.Nodes.Values)
            {
                n.Broken = !RemoteTechNet.Where(n, out n.Pos);
                if (n.Broken)
                {
                    n.Screen = new Vector3(0f, 0f, -1f);
                    n.Shown = false;
                    n.Group = RemoteTechNet.None;
                    continue;
                }
                n.Screen = Project(n.Pos);
                n.Shown = n.Visible && n.Screen.z > 0f && !Hidden(n.Pos);
                n.Group = n.Ground ? RemoteTechNet.Home : n.Vessel != null && netOf.TryGetValue(n.Pid, out int g) ? g : RemoteTechNet.None;
            }

            // How big each network is on screen: too small (zoomed far out) and it draws nothing.
            if (big.Length != sc.Networks.Count) big = new bool[sc.Networks.Count];
            for (int i = 0; i < sc.Networks.Count; i++) big[i] = Extent(i) >= 14f * px;

            // The ship in focus and its two routes.
            Vessel focus = PlanetariumCamera.fetch != null && PlanetariumCamera.fetch.target != null ? PlanetariumCamera.fetch.target.vessel : null;
            if (focus == null && HighLogic.LoadedSceneIsFlight) focus = FlightGlobals.ActiveVessel;
            science.Clear();
            control.Clear();
            onRoute.Clear();
            if (focus != null)
            {
                if (focus.id != pathsFor || RemoteTechNet.Reads != pathsRead)
                {
                    Perf.Mark m = Perf.Start();
                    pathsFor = focus.id;
                    pathsRead = RemoteTechNet.Reads;
                    sciencePath = Routes.SciencePath(focus.id);
                    controlPath = RemoteTechNet.ControlPath(focus.id);
                    Perf.Stop(Perf.Paths, m);
                }
                if (RemoteTechNet.Nodes.TryGetValue(focus.id, out RemoteTechNet.Node start) && !start.Broken)
                {
                    Hops(start, sciencePath, science);
                    Hops(start, controlPath, control);
                }
            }
            foreach (RemoteTechNet.Link k in RemoteTechNet.Links)
                if (OnHops(k, science) || OnHops(k, control)) onRoute.Add(k);

            // Each network's own links; between networks, one link per pair (the fastest, then the shortest).
            inside.Clear();
            between.Clear();
            foreach (RemoteTechNet.Link k in RemoteTechNet.Links)
            {
                if (!k.A.Visible || !k.B.Visible || k.A.Broken || k.B.Broken) continue;
                int ga = k.A.Group, gb = k.B.Group;
                if (ga == RemoteTechNet.None || gb == RemoteTechNet.None) continue;
                if (ga == gb)
                {
                    if (ga >= 0 && sc.Networks[ga].Links && big[ga]) inside.Add(k);
                    continue;
                }
                long key = Math.Min(ga, gb) * 100000L + Math.Max(ga, gb);
                if (!between.TryGetValue(key, out RemoteTechNet.Link had) || Better(k, had)) between[key] = k;
            }

            Frames++;
            ShownInside = ShownBetween = ShownScience = ShownControl = 0;
            if (InsideAlpha.Length != sc.Networks.Count) InsideAlpha = new float[sc.Networks.Count];
            for (int i = 0; i < InsideAlpha.Length; i++) InsideAlpha[i] = 0f;
            BetweenDrawn.Clear();
            PairsInside = inside.Count;
            PairsBetween = between.Count;
            BigNetworks = 0;
            foreach (bool b in big) if (b) BigNetworks++;

            GL.PushMatrix();
            material.SetPass(0);
            GL.LoadPixelMatrix();
            GL.Begin(GL.QUADS);
            glOpen = true;

            // Each network's own links, at its brightness.
            foreach (RemoteTechNet.Link k in inside)
            {
                if (onRoute.Contains(k)) continue;
                Network m = sc.Networks[k.A.Group];
                float t = (float)k.Weight, a = Lit(0.5f + 0.45f * t, m.Brightness);
                Color col = Palette[m.Colour];
                if (Line(k.A.Pos, k.B.Pos, col, col, a, a, 0.9f + 1.3f * t, 0.3f, 3.2f)) { ShownInside++; InsideAlpha[k.A.Group] += a; }
            }
            // Between two networks: each end at its own network's colour and brightness. Ground stations have neither
            // setting, so a line to them takes its network's brightness all the way.
            foreach (RemoteTechNet.Link k in between.Values)
            {
                if (onRoute.Contains(k)) continue;
                if (k.A.Screen.z > 0f && k.B.Screen.z > 0f && ((Vector2)k.A.Screen - (Vector2)k.B.Screen).magnitude < 4f * px) continue;
                int ga = k.A.Group, gb = k.B.Group;
                int ba = ga >= 0 ? sc.Networks[ga].Brightness : sc.Networks[gb].Brightness;
                int bb = gb >= 0 ? sc.Networks[gb].Brightness : ba;
                float t = (float)k.Weight, a = 0.3f + 0.6f * t, aa = Lit(a, ba), ab = Lit(a, bb);
                if (Line(k.A.Pos, k.B.Pos, GroupColour(sc, ga), GroupColour(sc, gb), aa, ab, 1.1f + 1.5f * t, 0.25f, 3f))
                {
                    ShownBetween++;
                    BetweenDrawn.Add(new BetweenLine { GroupA = ga, GroupB = gb, AlphaA = aa, AlphaB = ab });
                }
            }
            // The focused ship's routes: control dashed, science solid with a glow, each in its own colour and brightness.
            ControlColour = RoutePalette[sc.Control.Colour];
            ControlAlpha = Lit(0.95f, sc.Control.Brightness);
            foreach (KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node> h in control)
                if (Line(h.Key.Pos, h.Value.Pos, ControlColour, ControlColour, ControlAlpha, ControlAlpha, 2f, 0f, 0f, 7f, 6f)) ShownControl++;
            ScienceColour = RoutePalette[sc.Science.Colour];
            ScienceAlpha = Lit(1f, sc.Science.Brightness);
            foreach (KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node> h in science)
                if (Line(h.Key.Pos, h.Value.Pos, ScienceColour, ScienceColour, ScienceAlpha, ScienceAlpha, 2.8f, 0.22f, 3f)) ShownScience++;

            GL.End();
            GL.PopMatrix();
            glOpen = false;
            Perf.Stop(Perf.Draw, frame);
        }

        // A route's stops after the ship, as hops from the ship onwards; stops this frame doesn't have end it.
        static void Hops(RemoteTechNet.Node start, Guid[] path, List<KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>> into)
        {
            if (path == null) return;
            RemoteTechNet.Node at = start;
            foreach (Guid g in path)
            {
                if (!RemoteTechNet.Nodes.TryGetValue(g, out RemoteTechNet.Node next) || next.Broken) break;
                if (next != at) into.Add(new KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>(at, next));
                at = next;
            }
        }

        static bool OnHops(RemoteTechNet.Link k, List<KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node>> hops)
        {
            foreach (KeyValuePair<RemoteTechNet.Node, RemoteTechNet.Node> h in hops)
                if (h.Key == k.A && h.Value == k.B || h.Key == k.B && h.Value == k.A) return true;
            return false;
        }

        static bool Better(RemoteTechNet.Link k, RemoteTechNet.Link had)
        {
            double a = k.Speed >= 0.0 ? k.Speed : k.Weight, b = had.Speed >= 0.0 ? had.Speed : had.Weight;
            return a > b || a == b && k.Distance < had.Distance;
        }

        static Color GroupColour(PhilsNetworksScenario sc, int g) => g >= 0 ? Palette[sc.Networks[g].Colour] : HomeColour;

        // A network's size on screen: how far apart its ships are.
        static float Extent(int i)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (RemoteTechNet.Node n in RemoteTechNet.Nodes.Values)
            {
                if (n.Group != i || n.Vessel == null || n.Screen.z <= 0f) continue;
                x0 = Mathf.Min(x0, n.Screen.x); x1 = Mathf.Max(x1, n.Screen.x); y0 = Mathf.Min(y0, n.Screen.y); y1 = Mathf.Max(y1, n.Screen.y);
            }
            return x1 < x0 ? 0f : Mathf.Max(x1 - x0, y1 - y0);
        }

        // ---- Geometry ----

        Vector3 Project(Vector3d world) => cam.WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(world));

        // Behind a planet or moon, seen from the camera.
        bool Hidden(Vector3d p)
        {
            Vector3d d = p - camPos;
            double len = d.magnitude;
            if (len < 1.0) return false;
            d /= len;
            foreach (CelestialBody b in bodies)
            {
                if (b == null) continue;
                Vector3d oc = b.position - camPos;
                double along = Vector3d.Dot(oc, d);
                if (along <= 0.0) continue;
                double r = b.Radius * 0.999, miss2 = oc.sqrMagnitude - along * along;
                if (miss2 >= r * r) continue;
                if (along - Math.Sqrt(r * r - miss2) < len) return true;
            }
            return false;
        }

        readonly List<Vector3> cut = new List<Vector3>();
        readonly List<Vector2> run = new List<Vector2>();
        readonly List<float> runT = new List<float>();

        // A straight link from world point a to b, cut where a planet hides it. Colour and alpha shade from ca at
        // alphaA to cb at alphaB. w: width in mockup pixels; glow: its alpha (0 for none) and width (times w).
        // dash/gap in mockup pixels.
        bool Line(Vector3d a, Vector3d b, Color ca, Color cb, float alphaA, float alphaB, float w, float glow, float glowWidth, float dash = 0f, float gap = 0f)
        {
            if (alphaA <= 0f && alphaB <= 0f) return false;
            ca.a = alphaA;
            cb.a = alphaB;
            Vector3 sa = Project(a), sb = Project(b);
            int pieces = 48;
            if (sa.z > 0f && sb.z > 0f)
            {
                float len = ((Vector2)sa - (Vector2)sb).magnitude;
                if (len < 1.5f) return false;
                if (len < 1e6f) pieces = Mathf.Clamp(Mathf.CeilToInt(len / (16f * px)), 1, 48);   // not when endless
            }
            cut.Clear();
            for (int i = 0; i <= pieces; i++) cut.Add(i == 0 ? sa : i == pieces ? sb : Project(Vector3d.Lerp(a, b, (double)i / pieces)));
            bool any = false;
            run.Clear(); runT.Clear();
            for (int i = 0; i < pieces; i++)
            {
                bool vis = cut[i].z > 0f && cut[i + 1].z > 0f && !Hidden(Vector3d.Lerp(a, b, (i + 0.5) / pieces));
                if (vis)
                {
                    if (run.Count == 0) { run.Add(cut[i]); runT.Add((float)i / pieces); }
                    run.Add(cut[i + 1]); runT.Add((float)(i + 1) / pieces);
                }
                else if (run.Count > 0) { any |= Flush(ca, cb, w, glow, glowWidth, dash, gap); run.Clear(); runT.Clear(); }
            }
            if (run.Count > 0) { any |= Flush(ca, cb, w, glow, glowWidth, dash, gap); run.Clear(); runT.Clear(); }
            return any;
        }

        // A visible stretch of a straight line: its first and last points are enough (it stays straight on screen).
        // Only its part on screen (plus a margin) is drawn, and a stretch with an end that isn't a finite number is left
        // out (ScreenClip: a point just in front of the camera lands millions of pixels away or at infinity). Dashes
        // are counted out, at most ScreenClip.MaxDashes, and keep their places however the stretch is cut.
        bool Flush(Color ca, Color cb, float w, float glow, float glowWidth, float dash, float gap)
        {
            Vector2 p = run[0], q = run[run.Count - 1];
            float tp = runT[0], tq = runT[runT.Count - 1];
            switch (ScreenClip.Stretch(p.x, p.y, q.x, q.y, Screen.width, Screen.height, out double dx, out double dy, out double len, out double u0, out double u1))
            {
                case ScreenClip.Cut.Skip: return false;
                case ScreenClip.Cut.OffScreen: return true;     // in view, just not on screen
            }
            Color cp = Color.Lerp(ca, cb, tp), cq = Color.Lerp(ca, cb, tq);
            if (dash <= 0f)
            {
                Vector2 a = At(p, dx, dy, u0), b = At(p, dx, dy, u1);
                Color c0 = Color.Lerp(cp, cq, (float)u0), c1 = Color.Lerp(cp, cq, (float)u1);
                if (glow > 0f) Glow(a, b, c0, c1, w * glowWidth * px / 2f, glow);
                Band(a, b, c0, c1, w * px);
                return true;
            }
            double on = dash * px, step = (dash + gap) * px, from = u0 * len, to = u1 * len;
            int count = ScreenClip.Dashes(from, to, step, out double first);
            for (int i = 0; i < count; i++)
                if (ScreenClip.Dash(i, first, step, on, from, to, out double s, out double e))
                    Band(At(p, dx, dy, s / len), At(p, dx, dy, e / len), Color.Lerp(cp, cq, (float)(s / len)), Color.Lerp(cp, cq, (float)(e / len)), w * px);
            return true;
        }

        static Vector2 At(Vector2 p, double dx, double dy, double u) => new Vector2((float)(p.x + dx * u), (float)(p.y + dy * u));

        // ---- For the in-game check: a line worked out but not drawn, counting the corners it would send ----

        static bool dry;
        public static int DryCorners;

        // A stretch from p to q on screen, drawn as a route's line (dashed when dash > 0) or as a network's.
        public bool TryStretch(Vector2 p, Vector2 q, float dash, float gap)
        {
            run.Clear(); runT.Clear();
            run.Add(p); runT.Add(0f);
            run.Add(q); runT.Add(1f);
            dry = true;
            try { return Flush(Color.white, Color.white, 2f, dash > 0f ? 0f : 0.22f, 3f, dash, gap); }
            finally { dry = false; run.Clear(); runT.Clear(); }
        }

        // A line between two world points, cut where planets hide it, as the last frame's camera sees it.
        public bool TryLine(Vector3d a, Vector3d b, float dash, float gap)
        {
            if (cam == null) return false;
            dry = true;
            try { return Line(a, b, Color.white, Color.white, 1f, 1f, 2f, dash > 0f ? 0f : 0.22f, 3f, dash, gap); }
            finally { dry = false; }
        }

        // The last frame's camera, and where it was in the world.
        public Camera LastCamera => cam;
        public Vector3d CameraAt => camPos;

        // ---- Pixels: GL quads in screen space ----

        static void V(Vector2 p, Color c)
        {
            if (dry) { DryCorners++; return; }
            GL.Color(c);
            GL.Vertex3(p.x, p.y, 0f);
        }

        // A solid band from p to q, w px wide, with a one-pixel soft edge on each side.
        static void Band(Vector2 p, Vector2 q, Color cp, Color cq, float w)
        {
            Vector2 d = q - p;
            if (d.sqrMagnitude < 1e-6f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized;
            float core = Mathf.Max(0f, w / 2f - 0.5f);
            if (w < 1f) { cp.a *= w; cq.a *= w; }
            Color tp = cp, tq = cq;
            tp.a = 0f; tq.a = 0f;
            V(p + n * core, cp); V(q + n * core, cq); V(q - n * core, cq); V(p - n * core, cp);
            V(p + n * core, cp); V(p + n * (core + 1f), tp); V(q + n * (core + 1f), tq); V(q + n * core, cq);
            V(p - n * core, cp); V(q - n * core, cq); V(q - n * (core + 1f), tq); V(p - n * (core + 1f), tp);
        }

        // A soft glow along p to q: `strength` of the colour's alpha on the line, fading to nothing `half` px away.
        static void Glow(Vector2 p, Vector2 q, Color cp, Color cq, float half, float strength)
        {
            Vector2 d = q - p;
            if (d.sqrMagnitude < 1e-6f || half < 0.5f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized;
            Color gp = cp, gq = cq, ep = cp, eq = cq;
            gp.a *= strength; gq.a *= strength; ep.a = 0f; eq.a = 0f;
            V(p, gp); V(q, gq); V(q + n * half, eq); V(p + n * half, ep);
            V(p, gp); V(p - n * half, ep); V(q - n * half, eq); V(q, gq);
        }

        // ---- Material ----

        static Material MakeMaterial()
        {
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader != null)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.SetInt("_ZWrite", 0);
                m.SetInt("_ZTest", (int)CompareFunction.Always);
                return m;
            }
            shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            Debug.Log("[PhilsNetworks] Drawing with the " + (shader == null ? "default" : shader.name) + " shader.");
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
    }
}
