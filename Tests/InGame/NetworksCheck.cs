// NetworksCheck: throwaway in-game check of Phil's Networks. Not a mod; installed only for a D: test run, with the test
// parts in NetworksTest.cfg. Does nothing unless <KSP>/NetworksCheck/run.flag exists. One launch, sandbox save
// "zz_PhilsNet", RemoteTech as Phil plays it (Root, multiplier 0.5, relay rule off). DETweaks 1.6 is installed with the
// pack's AdditiveAntennas.cfg and FastestRoute.cfg (no MapLines.cfg), so its RoutesApi gives the link speeds and the
// science route. This file adds only a stand-in for DETweaks 1.5's map class (at the bottom), for the stand-aside rule.
// Ships laid out like Phil's network (all marked Relay unless said):
//   zz Signal I-IV          keostationary ring, each dish aimed at both ring neighbours; Signal I also at KSC, and the
//                           one facing Duna at Duna (the planet)
//   zz Mun Signal I-III     Mun, 500 km equatorial, 120 degrees apart, dishes aimed at each other
//   zz Kerbin-Mun Link I/II Kerbin polar at keostationary height (over the poles); dishes at both Mun-Kerbin links,
//                           and one at a Signal (one way)
//   zz Mun-Kerbin Link I/II Mun polar, 1,000 km up (over the poles); dishes at both Kerbin-Mun links, and one at a Mun
//                           Signal (one way)
//   zz Duna Relay           Duna, its dish aimed at the Signal facing it (one way)
//   zz Cosmographer         probe, Kerbin polar 300 km, omni; zz Mun Probe: probe, Mun polar 300 km, omni
// Checks: patched, and when it would stand aside (DETweaks' own map on, another mod's patch); a save made with
// DETweaks' Networks map (a DENetworks record) carried over, that record left untouched; the window built once (no
// rebuild, no move, no resize while nothing changes); no network names, ship rings or orbit lines on the map (0.1.1,
// 0.2); the two route rows at the top of the list; a network's brightness changes its own lines only, the line between
// two networks shading from one's to the other's, without rebuilding the window; the map switch; delete with its
// confirm; networks made from suggestions, renamed, recoloured, a ship ticked, all through the window's own buttons;
// one line per pair of networks and each network's own links (worked out here from RemoteTech's links); the focused
// ship's routes with and without DETweaks' routes, their colour and brightness from their rows; zoomed out; an error
// puts RemoteTech's lines back; a ship RemoteTech can't read for a moment (no signal processor) left out, not an error;
// saved and loaded (version 2); a version 1 record (0.1) loaded as it looked; a network about Phil's size (Minmus
// added), timed against RemoteTech's own lines in the Tracking Station and flight map view, and through the debug
// menu's Set Orbit (Phil's stutter in 0.1.1); flight map view. Screenshots of each look.
// Output: <KSP>/NetworksCheck/results.log and *.png. Ends with [NETWORKS-CHECK-DONE] and quits KSP.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using PhilsNetworks;
using UnityEngine;
using RTApi = RemoteTech.API.API;

[KSPAddon(KSPAddon.Startup.MainMenu, true)]
public class NetworksCheck : MonoBehaviour
{
    const string SaveName = "zz_PhilsNet";
    static string Root => Path.Combine(KSPUtil.ApplicationRootPath, "NetworksCheck");
    StreamWriter log;
    int pass, fail;
    readonly List<string> errors = new List<string>();
    readonly List<string> ours = new List<string>();
    int brokeFrom = -1, brokeTo = -1;       // the errors logged while a ship had no signal processor (test only)

    void Start()
    {
        if (!File.Exists(Path.Combine(Root, "run.flag"))) { Destroy(this); return; }
        DontDestroyOnLoad(gameObject);
        log = new StreamWriter(Path.Combine(Root, "results.log"), false) { AutoFlush = true };
        Application.logMessageReceived += OnLog;
        StartCoroutine(Guarded(Run()));
    }

    void OnLog(string cond, string stack, LogType type)
    {
        if (cond != null && cond.StartsWith("[PhilsNetworks]")) ours.Add(cond);
        if (type != LogType.Exception && type != LogType.Error) return;
        string first = string.IsNullOrEmpty(stack) ? "" : "  @ " + string.Join(" | ", stack.Split('\n').Take(3).Select(l => l.Trim()).ToArray());
        errors.Add("[" + HighLogic.LoadedScene + "] " + type + ": " + cond + first);
    }

    void W(string s) => log.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + s);
    void Check(bool ok, string what) { if (ok) pass++; else fail++; W((ok ? "PASS " : "FAIL ") + what); }

    IEnumerator Guarded(IEnumerator inner)
    {
        while (true)
        {
            object cur;
            try { if (!inner.MoveNext()) break; cur = inner.Current; }
            catch (Exception ex) { W("FATAL CHECK EXCEPTION: " + ex); fail++; break; }
            yield return cur;
        }
        W("Phil's Networks lines in the log: " + string.Join(" / ", ours.Select(l => l.Length > 400 ? l.Substring(0, 400) + "..." : l).ToArray()));
        // While zz Mun Signal II had no signal processor, RemoteTech and other mods threw for it, as in Phil's game: those
        // are listed apart (none may be Phil's Networks').
        int to = brokeTo >= 0 ? brokeTo : errors.Count;
        List<string> unreadableErrors = brokeFrom >= 0 ? errors.Skip(brokeFrom).Take(to - brokeFrom).ToList() : new List<string>();
        List<string> rest = brokeFrom >= 0 ? errors.Take(brokeFrom).Concat(errors.Skip(to)).ToList() : errors;
        W($"Errors other mods logged while a ship had no signal processor (test only): {unreadableErrors.Count}");
        foreach (string e in unreadableErrors.GroupBy(e => e.Length > 160 ? e.Substring(0, 160) : e).Select(gr => $"{gr.Count()}x {gr.Key}").Take(12)) W("  " + e);
        W("Errors and exceptions logged during the rest of the check: " + rest.Count);
        foreach (string e in rest.Take(60)) W("  " + e);
        Check(!errors.Any(e => e.Contains("PhilsNetworks")), "no errors or exceptions from Phil's Networks during the check");
        // KSP's own two lines each time a scene loads a save record whose mod is gone (Phil's save logs the same for
        // ResearchBodies): expected for the old DENetworks record once DETweaks 1.6 is in.
        bool Orphan(string e) => e.Contains("Error: Cannot find a Module of typename 'DENetworks'") || e.Contains("Error: ScenarioModule is null.");
        int orphan = rest.Count(Orphan);
        // KSP's own terrain lines when Set Orbit jumps the ship away from Kerbin ("PQS Kerbin: Restarted"), seen in run 6.
        bool Terrain(string e) => e.Contains("@ PQ.") || e.Contains("PQS.UpdateEdgeNormals") || e.Contains("Error: PQS ") && e.Contains(": Restarted");
        int terrain = rest.Count(e => !Orphan(e) && Terrain(e));
        Check(rest.Count(e => !Orphan(e) && !Terrain(e)) == 0,
            $"no errors or exceptions during the rest of the check, apart from KSP's own {orphan} lines for the old DENetworks record (its mod gone) " +
            $"and {terrain} from its terrain after Set Orbit");
        W($"[NETWORKS-CHECK-DONE] {pass} pass, {fail} fail");
        yield return new WaitForSeconds(2f);
        Application.Quit();
    }

    IEnumerator Arrive(GameScenes scene, float settle)
    {
        float t0 = Time.realtimeSinceStartup;
        while (HighLogic.LoadedScene != scene && Time.realtimeSinceStartup - t0 < 120) yield return new WaitForSeconds(0.5f);
        W($"Arrived in {HighLogic.LoadedScene} after {Time.realtimeSinceStartup - t0:0}s");
        yield return new WaitForSeconds(settle);
    }

    IEnumerator Shot(string name)
    {
        foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
        {
            Type pop = a.assembly.GetType("ClickThroughFix.OneTimePopup", false);
            if (pop != null) foreach (UnityEngine.Object o in FindObjectsOfType(pop)) { Destroy(o); W("Closed ClickThroughBlocker's question"); }
        }
        foreach (PopupDialog p in FindObjectsOfType<PopupDialog>())
        {
            W("Closed a stock popup: " + p.name);
            try { p.Dismiss(); } catch (Exception e) { W("  (couldn't: " + e.Message + ")"); }
        }
        yield return new WaitForSeconds(0.5f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Root, name + ".png"));
        yield return new WaitForSeconds(1f);
        W($"Screenshot {name}.png (drawn: {Stats()})");
    }

    static string Stats() =>
        $"inside {NetworkMap.ShownInside}/{NetworkMap.PairsInside} (alpha by network {string.Join("/", NetworkMap.InsideAlpha.Select(a => a.ToString("0.000")).ToArray())}), " +
        $"between {NetworkMap.ShownBetween}/{NetworkMap.PairsBetween}, science {NetworkMap.ShownScience} (alpha {NetworkMap.ScienceAlpha:0.00}), " +
        $"control {NetworkMap.ShownControl} (alpha {NetworkMap.ControlAlpha:0.00}), big networks {NetworkMap.BigNetworks}, RemoteTech lines {RtLines()}, frames {NetworkMap.Frames}";

    static bool Near(float a, float b, float within) => !float.IsNaN(a) && Math.Abs(a - b) <= within;
    static string Alphas(float[] a) => string.Join("/", a.Select(x => x.ToString("0.000")).ToArray());
    static string Lines(IEnumerable<NetworkMap.BetweenLine> ls) => string.Join(", ", ls.Select(l => $"{l.GroupA}-{l.GroupB} {l.AlphaA:0.000}/{l.AlphaB:0.000}").ToArray());

    // A line drawn between network g and another: g's end at `ratio` times the other's end if the other is a network
    // at 100 %, or the same as the other's end if the other is the ground stations (they take g's brightness).
    static bool EndsRight(NetworkMap.BetweenLine l, int g, float ratio)
    {
        bool atA = l.GroupA == g;
        float mine = atA ? l.AlphaA : l.AlphaB, other = atA ? l.AlphaB : l.AlphaA;
        int og = atA ? l.GroupB : l.GroupA;
        return og == RemoteTechNet.Home ? Near(mine, other, 0.001f) : other > 0 && Near(mine / other, ratio, 0.01f);
    }

    // Lines that run far off screen. Phil's KSP froze for good in 0.2.0 (12-09, a satellite into Minmus' SOI in map
    // view): a route's dashes were counted along a stretch hundreds of millions of pixels long, where adding one more
    // dash no longer moved the count on. Each line here is worked out without being drawn (the map counts the corners
    // it would send) and must come back in about a millisecond, with a count only the screen's size limits.
    void LineChecks(string where)
    {
        NetworkMap map = NetworkMap.Instance;
        if (map == null || map.LastCamera == null)
        {
            Check(false, where + ": the map has drawn a frame to try lines against");
            return;
        }
        float px = Mathf.Max(1f, Screen.height / 720f);
        int dashFull = 12 * Mathf.CeilToInt(300f / (13f * px)), solidFull = 8 + 12;   // a band is 12 corners, a glow 8
        int screenMost = 12 * Mathf.CeilToInt((Screen.width + Screen.height + 256f) / (13f * px)) + 40;
        var mid = new Vector2(Screen.width / 2f, Screen.height / 2f);
        var said = new List<string>();
        double slowest = 0.0, fastestMost = 0.0;
        bool allQuick = true, allBounded = true, allAsMeant = true;

        // One try, three times over: how long it takes (the fastest of three must be under 2 ms, none over 50 ms) and
        // how many corners it makes.
        int Timed(Func<bool> line, out bool drew)
        {
            double best = double.MaxValue;
            int corners = 0;
            drew = false;
            for (int i = 0; i < 3; i++)
            {
                NetworkMap.DryCorners = 0;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                drew = line();
                double ms = sw.Elapsed.TotalMilliseconds;
                corners = NetworkMap.DryCorners;
                best = Math.Min(best, ms);
                slowest = Math.Max(slowest, ms);
                if (ms > 50.0) allQuick = false;
            }
            fastestMost = Math.Max(fastestMost, best);
            if (best > 2.0) allQuick = false;
            return corners;
        }

        // A stretch on screen from p to q, as the control route draws it (dashes 7, gaps 6) and as a network's line
        // (solid, with a glow). dashed, solid: the corners each should make (-1: some, within what the screen holds).
        void Stretch(string name, Vector2 p, Vector2 q, int dashed, int solid)
        {
            int d = Timed(() => map.TryStretch(p, q, 7f, 6f), out bool _), s = Timed(() => map.TryStretch(p, q, 0f, 0f), out bool _);
            bool ok = (dashed < 0 ? d > 0 && d <= screenMost : d == dashed) && (solid < 0 ? s > 0 && s <= solidFull : s == solid);
            if (d > screenMost || s > screenMost) allBounded = false;
            if (!ok) allAsMeant = false;
            said.Add($"{name}: dashed {d}, solid {s} corners{(ok ? "" : " (not as meant)")}");
        }

        Stretch("on screen, 300 px", mid - new Vector2(150f, 0f), mid + new Vector2(150f, 0f), dashFull, solidFull);
        Stretch("to 1e9 px", mid, mid + new Vector2(1e9f, 0f), -1, -1);
        Stretch("to 1e12 px", mid, mid + new Vector2(1e12f, 0f), -1, -1);
        Stretch("to 1e12 px, slanting", mid, mid + new Vector2(1e12f, -6e11f), -1, -1);
        Stretch("across, -1e12 to 1e12 px", new Vector2(-1e12f, mid.y), new Vector2(1e12f, mid.y), -1, -1);
        Stretch("to +Infinity", mid, new Vector2(float.PositiveInfinity, mid.y), 0, 0);
        Stretch("to not a number", mid, new Vector2(float.NaN, float.NaN), 0, 0);
        Stretch("both ends far off screen", new Vector2(1e12f, 1e12f), new Vector2(2e12f, 1e12f), 0, 0);

        // Hops in the world close to the camera, through Line's cutting into pieces and its check for planets.
        Camera c = map.LastCamera;
        Vector3d at = map.CameraAt, f = c.transform.forward, r = c.transform.right;
        MapObject target = PlanetariumCamera.fetch != null ? PlanetariumCamera.fetch.target : null;
        double dist = target != null ? (ScaledSpace.ScaledToLocalSpace(target.transform.position) - at).magnitude : 1e8;
        if (!(dist > 1.0)) dist = 1e8;
        void Hop(string name, Vector3d a, Vector3d b)
        {
            int d = Timed(() => map.TryLine(a, b, 7f, 6f), out bool _), s = Timed(() => map.TryLine(a, b, 0f, 0f), out bool _);
            if (d > 48 * screenMost || s > 48 * screenMost) allBounded = false;
            Vector3 mp = c.WorldToScreenPoint(ScaledSpace.LocalToScaledSpace(Vector3d.Lerp(a, b, 0.5)));
            said.Add($"{name} (its middle on screen at {mp.x:G3}, {mp.y:G3}, depth {mp.z:G3}): dashed {d}, solid {s} corners");
        }
        // From well in front to well behind, its middle just in front of the camera and off to one side.
        Vector3d m1 = at + f * (dist * 1e-7) + r * (dist * 0.01);
        Hop("through the camera's plane", m1 + f * (dist * 0.3), m1 - f * (dist * 0.3));
        // Across the view just in front of the camera: both ends hundreds of millions of pixels out, either side.
        Vector3d m2 = at + f * (dist * 1e-4);
        Hop("across, just in front of the camera", m2 + r * (dist * 100.0), m2 - r * (dist * 100.0));

        W($"{where}, lines worked out without drawing (screen {Screen.width}x{Screen.height}, the camera {dist / 1000.0:0} km from its target): " +
          string.Join("; ", said.ToArray()) + $". Fastest of three, at most {fastestMost:0.000} ms; slowest try {slowest:0.000} ms");
        Check(allQuick, $"{where}: every line off screen comes back quickly (fastest of three at most {fastestMost:0.000} ms, slowest try {slowest:0.000} ms)");
        Check(allBounded, $"{where}: and makes no more than the screen holds");
        Check(allAsMeant, $"{where}: a line on screen looks as before ({dashFull / 12} dashes over 300 px); lines out to 1e9 px, 1e12 px or across are drawn on screen; endless or not-a-number ones are left out");
    }

    // Frame times for a few seconds as things stand: the median, the slowest, and how many frames took over twice the
    // median (a stutter); garbage collections and the Mono heap meanwhile; and Phil's Networks' own timings.
    float slowestFrame, medianFrame;
    int stutters, collections;
    IEnumerator Frames(string what, float seconds)
    {
        var ms = new List<float>();
        int gc0 = GC.CollectionCount(0);
        long heap0 = GC.GetTotalMemory(false);
        Perf.Clear();
        float t0 = Time.realtimeSinceStartup;
        yield return null;
        while (Time.realtimeSinceStartup - t0 < seconds)
        {
            yield return null;
            ms.Add(Time.unscaledDeltaTime * 1000f);
        }
        ms.Sort();
        medianFrame = ms.Count == 0 ? 0f : ms[ms.Count / 2];
        slowestFrame = ms.Count == 0 ? 0f : ms[ms.Count - 1];
        stutters = ms.Count(x => x > 2f * medianFrame);
        collections = GC.CollectionCount(0) - gc0;
        W($"{what}: {ms.Count} frames in {seconds:0} s, median {medianFrame:0.0} ms, slowest {slowestFrame:0.0} ms, {stutters} over twice the median; " +
          $"{collections} garbage collections; Mono heap {heap0 / 1048576.0:0} -> {GC.GetTotalMemory(false) / 1048576.0:0} MB");
        W($"  Phil's Networks meanwhile: {Perf.Report()}");
    }

    // RemoteTech's own line objects right now (NetworkRenderer.mLines).
    static int RtLines()
    {
        object r = RemoteTech.RTCore.Instance?.Renderer;
        if (r == null) return -1;
        FieldInfo f = typeof(RemoteTech.NetworkRenderer).GetField("mLines", BindingFlags.NonPublic | BindingFlags.Instance);
        return (f?.GetValue(r) as IList)?.Count ?? -1;
    }

    static void NoOp() { }

    // ---- Ships ----

    // A one-part ship saved as a flown ship would have it: a craft file with the part alone, loaded, then the part saved
    // with its modules; antennas written as RemoteTech saves them after flying. Its Guid is chosen here, so dishes can
    // be aimed at ships not spawned yet. dishTargets: one per dish, in order.
    Vessel Spawn(string name, string partName, Orbit orbit, VesselType type, Guid id, params Guid[] dishTargets)
    {
        var craft = new ConfigNode();
        craft.AddValue("ship", name);
        craft.AddValue("version", "1.12.5");
        craft.AddValue("description", "NetworksCheck test craft");
        craft.AddValue("type", "VAB");
        craft.AddValue("size", "1,1,1");
        var root = new ConfigNode("PART");
        root.AddValue("part", partName + "_4200000000");
        root.AddValue("partName", "Part");
        foreach (string k in new[] { "pos", "attPos", "attPos0" }) root.AddValue(k, "0,0,0");
        foreach (string k in new[] { "rot", "attRot", "attRot0" }) root.AddValue(k, "0,0,0,1");
        root.AddValue("mir", "1,1,1");
        root.AddValue("symMethod", "Radial");
        root.AddValue("autostrutMode", "Off");
        root.AddValue("rigidAttachment", "False");
        root.AddValue("istg", "0"); root.AddValue("resPri", "0"); root.AddValue("dstg", "0"); root.AddValue("sidx", "-1");
        root.AddValue("sqor", "-1"); root.AddValue("sepI", "0"); root.AddValue("attm", "0");
        root.AddValue("sameVesselCollision", "False");
        root.AddValue("modCost", "0"); root.AddValue("modMass", "0"); root.AddValue("modSize", "0,0,0");
        root.AddNode("EVENTS"); root.AddNode("ACTIONS"); root.AddNode("PARTDATA");
        craft.AddNode(root);
        string path = Path.Combine(Root, name.Replace(' ', '_') + ".craft");
        craft.Save(path);

        ConfigNode keep = ShipConstruction.ShipConfig;
        ShipConstruct ship = ShipConstruction.LoadShip(path);
        ShipConstruction.ShipConfig = keep;
        if (ship == null || ship.parts.Count != 1) { W($"Couldn't build {name} from {path}"); return null; }
        Part p0 = ship.parts[0];
        p0.flightID = ShipConstruction.GetUniqueFlightID(HighLogic.CurrentGame.flightState);
        p0.missionID = (uint)Guid.NewGuid().GetHashCode();
        p0.launchID = HighLogic.CurrentGame.launchID++;
        p0.flagURL = HighLogic.CurrentGame.flagURL;
        p0.temperature = 1.0;
        p0.UpdateOrgPosAndRot(p0);
        var dummyProto = new ProtoVessel(new ConfigNode(), null);
        Vessel dummy = new GameObject().AddComponent<Vessel>();
        dummy.parts = ship.parts;
        dummyProto.vesselRef = dummy;
        p0.vessel = dummy;
        var snap = new ProtoPartSnapshot(p0, dummyProto);
        dummyProto.protoPartSnapshots.Add(snap);
        snap.storePartRefs();
        var part = new ConfigNode("PART");
        snap.Save(part);
        Destroy(p0.gameObject);
        Destroy(dummy.gameObject);

        ConfigNode[] modules = part.GetNodes("MODULE");
        PartModuleList prefab = PartLoader.getPartInfoByName(partName).partPrefab.Modules;
        int dish = 0;
        var said = new List<string>();
        for (int i = 0; i < modules.Length; i++)
        {
            string mod = modules[i].GetValue("name");
            if (mod == "ModuleSPU") modules[i].SetValue("IsRTPowered", "True", true);
            if (mod != "ModuleRTAntenna") continue;
            var a = i < prefab.Count ? prefab[i] as RemoteTech.Modules.ModuleRTAntenna : null;
            if (a == null) { W($"{name}: module {i} isn't the part's antenna {i}"); continue; }
            modules[i].SetValue("IsRTActive", "True", true);
            modules[i].SetValue("IsRTPowered", "True", true);
            modules[i].SetValue("RTOmniRange", Math.Max(0f, a.Mode1OmniRange).ToString("R", CultureInfo.InvariantCulture), true);
            modules[i].SetValue("RTDishRange", Math.Max(0f, a.Mode1DishRange).ToString("R", CultureInfo.InvariantCulture), true);
            if (a.DishAngle > 0f)
            {
                modules[i].SetValue("RTDishCosAngle", Math.Cos(a.DishAngle / 2 * Math.PI / 180).ToString("R", CultureInfo.InvariantCulture), true);
                if (dish < dishTargets.Length) modules[i].SetValue("RTAntennaTarget", dishTargets[dish].ToString(), true);
                said.Add("dish > " + (dish < dishTargets.Length ? Label(dishTargets[dish]) : "none"));
                dish++;
            }
            else said.Add($"omni {a.Mode1OmniRange / 1e6:0.#} Mm");
        }
        ConfigNode vn = ProtoVessel.CreateVesselNode(name, type, orbit, 0, new[] { part });
        vn.SetValue("pid", id.ToString("N"), true);
        ProtoVessel pv = HighLogic.CurrentGame.AddVessel(vn);
        W($"Spawned {name} ({partName}, {type}, {pv?.vesselRef?.id}): " + string.Join("; ", said.ToArray()));
        return pv?.vesselRef;
    }

    readonly Dictionary<Guid, string> labels = new Dictionary<Guid, string>();
    string Label(Guid g) => labels.TryGetValue(g, out string s) ? s : g.ToString();

    static Vessel Find(string name) => FlightGlobals.Vessels.FirstOrDefault(x => x.vesselName == name);
    static double Wrap(double d) { while (d > 180) d -= 360; while (d < -180) d += 360; return d; }
    static string SetOf(IEnumerable<string> l) => string.Join(",", l.OrderBy(x => x).ToArray());

    // ---- The check ----

    IEnumerator Run()
    {
        yield return new WaitForSeconds(3f);
        Perf.On = true;

        // ---- Startup: patched; when it would stand aside ----
        MethodInfo vis = AccessTools.Method(typeof(RemoteTech.NetworkRenderer), "CheckVisibility");
        Patches info = Harmony.GetPatchInfo(vis);
        W("Patches on RemoteTech's CheckVisibility: " + (info == null ? "none" : string.Join(", ", info.Owners.ToArray())));
        Check(NetworksPatch.Patched && NetworksPatch.StoodAside == null && info != null && info.Owners.Count == 1 && info.Owners[0] == NetworksPatch.HarmonyId,
            "Phil's Networks patched RemoteTech's map lines, and nothing else did");
        Type routesApi = AccessTools.TypeByName("DETweaks.RoutesApi");
        Check(Routes.Bound && Routes.Available && routesApi?.Assembly.GetName().Name == "DETweaks",
            $"DETweaks 1.6's routes found by name and switched on (bound {Routes.Bound}, on {Routes.Available}, from {routesApi?.Assembly.GetName().Name})");
        Check(AccessTools.TypeByName("DETweaks.MapNetworks") != null && NetworksPatch.WhyStandAside(vis) == null,
            "DETweaks' old map class there, its MapLines.cfg setting absent: Phil's Networks draws (as after the install, MapLines.cfg removed)");
        UrlDir.UrlFile anyFile = GameDatabase.Instance.root.AllConfigFiles.First();
        var mapLines = new ConfigNode("DE_MAP_LINES");
        mapLines.AddValue("enabled", "True");
        var mapLinesCfg = new UrlDir.UrlConfig(anyFile, mapLines);
        anyFile.configs.Add(mapLinesCfg);
        string why1 = NetworksPatch.WhyStandAside(vis);
        anyFile.configs.Remove(mapLinesCfg);
        W("With DE_MAP_LINES enabled = True (test only, for one call): " + (why1 ?? "no reason"));
        Check(why1 != null && why1.Contains("DETweaks' own Networks map"), "DETweaks' own map switched on: Phil's Networks would stand aside");
        var other = new Harmony("zz.NetworksCheck");
        other.Patch(vis, postfix: new HarmonyMethod(typeof(NetworksCheck), nameof(NoOp)));
        string why2 = NetworksPatch.WhyStandAside(vis);
        other.Unpatch(vis, HarmonyPatchType.Postfix, "zz.NetworksCheck");
        W("With another mod's patch on CheckVisibility (test only, for one call): " + (why2 ?? "no reason"));
        Check(why2 != null && why2.Contains("zz.NetworksCheck"), "another mod patching RemoteTech's map lines: Phil's Networks would stand aside");
        Check(NetworksPatch.WhyStandAside(vis) == null && Harmony.GetPatchInfo(vis).Owners.Count == 1, "both taken away again: nothing to stand aside for");
        foreach (string p in new[] { "NetProbe", "NetRelay" })
        {
            AvailablePart ap = PartLoader.getPartInfoByName(p);
            int ants = ap == null ? 0 : ap.partPrefab.Modules.Cast<PartModule>().Count(m => m.moduleName == "ModuleRTAntenna");
            Check(ap != null && ants == (p == "NetRelay" ? 5 : 1), $"test part {p} has its test antennas ({ants})");
        }

        // ---- Sandbox save ----
        GameParameters gp = GameParameters.GetDefaultParameters(Game.Modes.SANDBOX, GameParameters.Preset.Normal);
        foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
        {
            Type ctb = a.assembly.GetType("ClickThroughFix.CTB", false);
            if (ctb == null) continue;
            object node = typeof(GameParameters).GetMethod("CustomParams", new[] { typeof(Type) })?.Invoke(gp, new object[] { ctb });
            FieldInfo f = ctb.GetField("showPopup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (node != null && f != null) { f.SetValue(node, false); W("ClickThroughBlocker's per-save question switched off"); }
        }
        Game g = GamePersistence.CreateNewGame(SaveName, Game.Modes.SANDBOX, gp, "Squad/Flags/default", GameScenes.SPACECENTER, EditorFacility.VAB);
        HighLogic.CurrentGame = g;
        HighLogic.SaveFolder = SaveName;
        g.startScene = GameScenes.SPACECENTER;
        g.Start();
        W("Created sandbox save " + SaveName);
        yield return Arrive(GameScenes.SPACECENTER, 6f);

        var rts = RemoteTech.RTSettings.Instance;
        rts.RangeModelType = RemoteTech.RangeModel.RangeModel.Root;
        rts.MultipleAntennaMultiplier = 0.5;
        rts.SignalRelayEnabled = false;
        rts.MapFilter = RemoteTech.MapFilter.Omni | RemoteTech.MapFilter.Dish | RemoteTech.MapFilter.Path;
        rts.Save();
        var gs = RemoteTech.RTCore.Instance.Network.GroundStations;
        Guid ksc = gs.Keys.First();
        RemoteTech.ISatellite mc = gs.Values.First();
        labels[ksc] = "KSC";
        W($"RemoteTech: {rts.RangeModelType}, multiplier {rts.MultipleAntennaMultiplier}, relay rule {rts.SignalRelayEnabled}, map filter {rts.MapFilter}; {mc.Name} omni {mc.Antennas.Max(x => x.Omni) / 1e6:0.#} Mm");

        // ---- Phil's network, roughly ----
        CelestialBody kerbin = FlightGlobals.GetHomeBody();
        CelestialBody mun = FlightGlobals.Bodies.First(b => b.bodyName == "Mun");
        CelestialBody duna = FlightGlobals.Bodies.First(b => b.bodyName == "Duna");
        double keo = Math.Pow(kerbin.gravParameter * Math.Pow(kerbin.rotationPeriod / (2 * Math.PI), 2), 1.0 / 3.0);
        double kscLon = kerbin.GetLongitude(mc.Position);
        double now = Planetarium.GetUniversalTime();
        Orbit Keo(double lonFromKsc)
        {
            double mEp = 0;
            for (int i = 0; i < 5; i++)
            {
                var o = new Orbit(0, 0, keo, 0, 0, mEp, now, kerbin);
                mEp += Wrap(kscLon + lonFromKsc - kerbin.GetLongitude(o.getPositionAtUT(now))) * Math.PI / 180;
            }
            return new Orbit(0, 0, keo, 0, 0, mEp, now, kerbin);
        }
        string[] names = { "zz Signal I", "zz Signal II", "zz Signal III", "zz Signal IV", "zz Mun Signal I", "zz Mun Signal II", "zz Mun Signal III",
            "zz Kerbin-Mun Link I", "zz Kerbin-Mun Link II", "zz Mun-Kerbin Link I", "zz Mun-Kerbin Link II", "zz Duna Relay", "zz Cosmographer", "zz Mun Probe" };
        var id = new Dictionary<string, Guid>();
        foreach (string n in names) { id[n] = Guid.NewGuid(); labels[id[n]] = n; }
        Guid dunaGuid = RTApi.GetCelestialBodyGuid(duna);
        labels[dunaGuid] = "Duna (planet)";

        double[] sigLon = { -25, 65, 155, 245 };
        Orbit[] sig = sigLon.Select(Keo).ToArray();
        Vector3d toDuna = (duna.position - kerbin.position).normalized;
        int facing = Enumerable.Range(0, 4).OrderByDescending(i => Vector3d.Dot((sig[i].getPositionAtUT(now) - kerbin.position).normalized, toDuna)).First();
        string sDuna = names[facing];
        W($"KSC at longitude {kscLon:0.#}; keostationary radius {keo / 1000:0} km; the Signal facing Duna: {sDuna}");
        for (int i = 0; i < 4; i++)
        {
            var t = new List<Guid> { id[names[(i + 1) % 4]], id[names[(i + 3) % 4]] };
            if (i == 0) t.Add(ksc);
            if (i == facing) t.Add(dunaGuid);
            Spawn(names[i], "NetRelay", sig[i], VesselType.Relay, id[names[i]], t.ToArray());
        }
        for (int i = 0; i < 3; i++)
            Spawn(names[4 + i], "NetRelay", new Orbit(0, 0, mun.Radius + 500000, 0, 0, i * 2 * Math.PI / 3, now, mun), VesselType.Relay, id[names[4 + i]],
                id[names[4 + (i + 1) % 3]], id[names[4 + (i + 2) % 3]]);
        // Over the poles, so each sees the other planet clear of its own.
        Spawn("zz Kerbin-Mun Link I", "NetRelay", new Orbit(90, 0, keo, 0, 0, Math.PI / 2, now, kerbin), VesselType.Relay, id["zz Kerbin-Mun Link I"],
            id["zz Mun-Kerbin Link I"], id["zz Mun-Kerbin Link II"], id["zz Signal II"]);
        Spawn("zz Kerbin-Mun Link II", "NetRelay", new Orbit(90, 0, keo, 0, 0, 3 * Math.PI / 2, now, kerbin), VesselType.Relay, id["zz Kerbin-Mun Link II"],
            id["zz Mun-Kerbin Link I"], id["zz Mun-Kerbin Link II"], id["zz Signal IV"]);
        Spawn("zz Mun-Kerbin Link I", "NetRelay", new Orbit(90, 0, mun.Radius + 1000000, 0, 0, Math.PI / 2, now, mun), VesselType.Relay, id["zz Mun-Kerbin Link I"],
            id["zz Kerbin-Mun Link I"], id["zz Kerbin-Mun Link II"], id["zz Mun Signal I"]);
        Spawn("zz Mun-Kerbin Link II", "NetRelay", new Orbit(90, 0, mun.Radius + 1000000, 0, 0, 3 * Math.PI / 2, now, mun), VesselType.Relay, id["zz Mun-Kerbin Link II"],
            id["zz Kerbin-Mun Link I"], id["zz Kerbin-Mun Link II"], id["zz Mun Signal II"]);
        Orbit dunaOrbit = Enumerable.Range(0, 36).Select(k => new Orbit(0, 0, duna.Radius + 1000000, 0, 0, k * Math.PI / 18, now, duna))
            .OrderByDescending(o => Vector3d.Dot((o.getPositionAtUT(now) - duna.position).normalized, (kerbin.position - duna.position).normalized)).First();
        Spawn("zz Duna Relay", "NetRelay", dunaOrbit, VesselType.Relay, id["zz Duna Relay"], id[sDuna]);
        Spawn("zz Cosmographer", "NetProbe", new Orbit(90, 0, kerbin.Radius + 300000, 30, 0, 1.0, now, kerbin), VesselType.Probe, id["zz Cosmographer"]);
        Spawn("zz Mun Probe", "NetProbe", new Orbit(90, 0, mun.Radius + 300000, 0, 0, 2.0, now, mun), VesselType.Probe, id["zz Mun Probe"]);
        // Stock's "Welcome to the ..." boxes (a new save's first visits) marked as seen, so they don't cover the shots.
        int flags = 0;
        foreach (ScenarioModule m in ScenarioRunner.GetLoadedModules())
            if (m is ScenarioNewGameIntro intro) { intro.kscComplete = intro.editorComplete = intro.tsComplete = true; flags++; }
        foreach (ProtoScenarioModule p in HighLogic.CurrentGame.scenarios)
            if (p.moduleName == "ScenarioNewGameIntro" && p.GetData() != null)
                foreach (string k in new[] { "kscComplete", "editorComplete", "tsComplete" }) { p.GetData().SetValue(k, "True", true); flags++; }
        W($"Test only: stock's welcome boxes marked as seen ({flags})");
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);

        // ---- A save made with DETweaks' own Networks map: its DENetworks record, as Phil's save has it ----
        // A ship's id from the save's ships, or (spawned in this scene, not saved yet) from the game's loaded ships.
        uint Pid(string n) => HighLogic.CurrentGame.flightState.protoVessels.FirstOrDefault(p => p.vesselName == n)?.persistentId
            ?? FlightGlobals.Vessels.First(v => v.vesselName == n).persistentId;
        string sfs = Path.Combine(KSPUtil.ApplicationRootPath, "saves", SaveName, "persistent.sfs");
        ConfigNode file = ConfigNode.Load(sfs);
        ConfigNode gameNode = file.GetNode("GAME");
        foreach (ConfigNode s in gameNode.GetNodes("SCENARIO").Where(n => n.GetValue("name") == "PhilsNetworksScenario" || n.GetValue("name") == "DENetworks").ToArray())
        {
            gameNode.RemoveNode(s);
            W("Test only: removed a " + s.GetValue("name") + " record from the new save");
        }
        ConfigNode de = gameNode.AddNode("SCENARIO");
        de.AddValue("name", "DENetworks");
        de.AddValue("scene", "7, 8");
        de.AddValue("networksLook", "True");
        de.AddValue("allLinks", "True");
        ConfigNode oldKeo = de.AddNode("NETWORK");
        oldKeo.AddValue("name", "Old KEO");
        oldKeo.AddValue("colour", "3");
        oldKeo.AddValue("orbitLines", "False");
        oldKeo.AddValue("linksInside", "True");
        foreach (string n in names.Take(4)) oldKeo.AddValue("ship", Pid(n));
        ConfigNode oldMun = de.AddNode("NETWORK");
        oldMun.AddValue("name", "Old Mun");
        oldMun.AddValue("colour", "6");
        oldMun.AddValue("orbitLines", "True");
        oldMun.AddValue("linksInside", "True");
        foreach (string n in names.Skip(4).Take(3)) oldMun.AddValue("ship", Pid(n));
        file.Save(sfs);
        W("Test only: wrote a DENetworks record into the save (Old KEO: green, no orbit lines, the 4 Signals; Old Mun: blue, the 3 Mun Signals; allLinks True)");

        // Loaded the way the main menu's Load button does it (MainMenu.OnLoadDialogPipelineFinished): the game from the
        // file, then the records of mods that aren't in it yet added (UpdateScenarioModules), saved, then started.
        // From the edited file itself, not GamePersistence.LoadGame (KSPCommunityFixes may answer that from memory).
        Game loaded = GamePersistence.LoadGameCfg(file, SaveName, true, false);
        Check(loaded != null && loaded.scenarios.Any(p => p.moduleName == "DENetworks") && !loaded.scenarios.Any(p => p.moduleName == "PhilsNetworksScenario"),
            "the save loads, its DENetworks record kept by KSP though no mod has that name, no Phil's Networks record yet");
        if (loaded == null) yield break;
        HighLogic.CurrentGame = loaded;
        GamePersistence.UpdateScenarioModules(loaded);
        Check(loaded.scenarios.Any(p => p.moduleName == "PhilsNetworksScenario"), "the main menu's load step adds Phil's Networks' record, as for any newly installed mod");
        GamePersistence.SaveGame(loaded, "persistent", SaveName, SaveMode.OVERWRITE);
        GameEvents.onGameStatePostLoad.Fire(file);
        HighLogic.SaveFolder = SaveName;
        loaded.startScene = GameScenes.TRACKSTATION;
        loaded.Start();
        yield return Arrive(GameScenes.TRACKSTATION, 10f);

        // ---- Tracking Station: carried over ----
        PhilsNetworksScenario sc = PhilsNetworksScenario.Instance;
        Check(sc != null && NetworkMap.Instance != null, "Tracking Station: the networks (from the save) and the map drawer are there");
        if (sc == null || NetworkMap.Instance == null) yield break;
        string Describe(Network m) => $"\"{m.Name}\" ({NetworkMap.PaletteNames[m.Colour]}, {m.Brightness}%, links {m.Links}, {m.Ships.Count} ships)";
        string RoutesNow() => $"science {NetworkMap.RoutePaletteNames[sc.Science.Colour]} {sc.Science.Brightness}%, control {NetworkMap.RoutePaletteNames[sc.Control.Colour]} {sc.Control.Brightness}%";
        W($"Carried over {PhilsNetworksScenario.Imported}: " + string.Join("; ", sc.Networks.Select(Describe).ToArray()) + $"; look {sc.Look}; {RoutesNow()}");
        Check(PhilsNetworksScenario.Imported == 2 && sc.Networks.Count == 2 && sc.Networks[0].Name == "Old KEO" && sc.Networks[0].Colour == 3
            && sc.Networks[0].Ships.Count == 4 && sc.Networks[0].Ships.Contains(Pid("zz Signal III")) && sc.Networks[1].Name == "Old Mun" && sc.Networks[1].Colour == 6
            && sc.Networks[1].Ships.Count == 3, "DETweaks' networks carried over: names, colours and ships");
        Check(sc.Look && sc.Networks.All(m => m.Brightness == 100) && sc.Science.Colour == 0 && sc.Science.Brightness == 100 && sc.Control.Colour == 1 && sc.Control.Brightness == 100,
            "the map switch carried over; each network starts at 100 %, the routes at 100 % in cyan and coral");
        ConfigNode deNow = HighLogic.CurrentGame.scenarios.FirstOrDefault(p => p.moduleName == "DENetworks")?.GetData();
        Check(deNow != null && deNow.GetValue("allLinks") == "True" && deNow.GetNodes("NETWORK").Length == 2 && deNow.GetNodes("NETWORK")[0].GetValue("name") == "Old KEO"
            && deNow.GetNodes("NETWORK")[0].GetValues("ship").Length == 4 && deNow.GetNodes("NETWORK")[1].GetValues("ship").Length == 3,
            "DETweaks' DENetworks record left as it was");

        RemoteTechNet.ReadAt = -1f;
        RemoteTechNet.Refresh();
        int ships = RemoteTechNet.Nodes.Values.Count(n => n.Vessel != null), rtLinks = RemoteTechNet.Links.Count;
        W($"RemoteTech network: {ships} ships, {RemoteTechNet.Nodes.Count - ships} ground stations, {rtLinks} links; speeds from DETweaks' routes: {RemoteTechNet.HadSpeeds}");
        foreach (RemoteTechNet.Link k in RemoteTechNet.Links.OrderBy(k => k.A.Name).ThenBy(k => k.B.Name))
            W($"  link {k.A.Name} - {k.B.Name}: {(k.Dish ? "dish" : "omni")}, {k.Distance / 1000:0} km, {(k.Speed >= 0 ? (k.Speed.ToString("0.##") + " kB/s") : "speed unknown")}, weight {k.Weight:0.##}");
        Check(ships == names.Length && rtLinks >= 15, $"all {names.Length} test ships in RemoteTech's network, with links ({rtLinks})");
        Check(RemoteTechNet.HadSpeeds && RemoteTechNet.Links.All(k => k.Speed >= 0 && Math.Abs(k.Weight - RemoteTechNet.Shade(k.Speed)) < 1e-9) && RemoteTechNet.Links.Any(k => k.Speed > 0),
            "with DETweaks' routes: every link has its speed, and its weight is that speed on the map's scale");

        PlanetariumCamera cam = PlanetariumCamera.fetch;
        void View(MapObject target, float distance, float pitchDeg, float hdgDeg)
        {
            cam.SetTarget(target);
            cam.SetDistance(Mathf.Clamp(distance, cam.minDistance, cam.maxDistance));
            cam.camPitch = pitchDeg * Mathf.Deg2Rad;
            cam.camHdg = hdgDeg * Mathf.Deg2Rad;
        }
        View(kerbin.MapObject, 6200f, 28f, 30f);
        yield return new WaitForSeconds(2.5f);
        W("Carried-over networks: " + Stats());
        Check(NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside > 0 && NetworkMap.BigNetworks == 2 && NetworkMap.ShownBetween > 0,
            "the carried-over networks are drawn, RemoteTech's own lines hidden");
        // 0.2, Phil: no rings round member ships, no network-coloured orbit lines, no Orbit lines setting.
        string[] ringDrawing = typeof(NetworkMap).GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).Where(n => n.Contains("Ring") || n.Contains("Circle") || n.Contains("Strip") || n.Contains("Mark")).ToArray();
        Check(ringDrawing.Length == 0 && typeof(Network).GetField("Orbits") == null,
            "no rings round ships and no orbit lines: the map has no ring drawing, a network no Orbit lines setting" + (ringDrawing.Length == 0 ? "" : " (still there: " + string.Join(", ", ringDrawing) + ")"));
        // 0.1.1, Phil: no network names on the map (the window keeps them). The names were drawn by NetworkMap itself
        // (DrawLabels, glyphs from KSP's font); none of that may be left in the installed mod.
        string[] nameDrawing = typeof(NetworkMap).GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).Where(n => n.Contains("Label") || n.Contains("Glyph") || n.Contains("Font") || n == "TextWidth").ToArray();
        Check(nameDrawing.Length == 0, "no network names on the map: the map draws no text" + (nameDrawing.Length == 0 ? "" : " (still there: " + string.Join(", ", nameDrawing) + ")"));
        yield return Shot("1-carried-over");

        // ---- The window, from its toolbar button ----
        var button = NetworkMap.Instance.Button;
        NetworksWindow w = NetworkMap.Instance.Window;
        Check(button != null, "the Phil's Networks button is on the toolbar in the Tracking Station");
        button?.SetTrue(true);
        yield return new WaitForSeconds(1.5f);
        Check(w.IsOpen && NetworkMap.WindowWanted, "clicking it opens the window");
        W("Window rows: " + string.Join(" | ", w.ShownRows().ToArray()));
        Check(w.ShownRows().Contains("network Old KEO (Green, 4 ships)") && w.ShownRows().Contains("network Old Mun (Blue, 3 ships)"), "the window lists the carried-over networks");
        Check(w.ShownRows().Take(2).SequenceEqual(new[] { "route Science route (Cyan)", "route Control route (Coral)" }), "above them, the two route rows: Science route, Control route");
        int b0 = NetworksWindow.Builds, f0 = Time.frameCount;
        Vector2 pos0 = w.Root.anchoredPosition, size0 = w.Root.sizeDelta;
        yield return new WaitForSeconds(3f);
        int rebuilt = NetworksWindow.Builds - b0, frames = Time.frameCount - f0;
        W($"Window over {frames} frames: rebuilt {rebuilt} times; at {pos0} size {size0}, then at {w.Root.anchoredPosition} size {w.Root.sizeDelta}");
        Check(rebuilt == 0 && frames > 30 && w.Root.anchoredPosition == pos0 && w.Root.sizeDelta == size0,
            "the window stays still while nothing changes: not rebuilt, not moved, not resized (the flicker's cause gone)");
        yield return Shot("2-window");

        // ---- Brightness, per network (0.2): Old KEO's own slider, in its open row ----
        w.Click("Network0");
        yield return new WaitForSeconds(0.5f);
        Check(w.ShownRows().Contains("network Old KEO (Green, 4 ships) open"), "Old KEO's row opens");
        float[] in100 = (float[])NetworkMap.InsideAlpha.Clone();
        int n100 = NetworkMap.ShownInside, builds = NetworksWindow.Builds;
        w.SlideBrightness(30);
        yield return new WaitForSeconds(1f);
        float[] in30 = (float[])NetworkMap.InsideAlpha.Clone();
        int n30 = NetworkMap.ShownInside;
        List<NetworkMap.BetweenLine> keoLines = NetworkMap.BetweenDrawn.Where(l => l.GroupA == 0 || l.GroupB == 0).ToList();
        W($"Old KEO at 100 %: inside alpha {Alphas(in100)} ({n100} links); at 30 %: {Alphas(in30)} ({n30}); its lines to others: {Lines(keoLines)}; " +
          $"window builds during the drag {NetworksWindow.Builds - builds}");
        Check(sc.Networks[0].Brightness == 30 && sc.Networks[1].Brightness == 100, "Old KEO's slider sets Old KEO's brightness only (30 %)");
        Check(NetworksWindow.Builds == builds, "dragging the slider doesn't rebuild the window");
        Check(in100.Length == 2 && in30.Length == 2 && n30 == n100 && in100[0] > 0 && in100[1] > 0 && Near(in30[0] / in100[0], 0.3f, 0.02f) && Near(in30[1] / in100[1], 1f, 0.05f),
            "Old KEO's own links at 0.3 times the alpha, Old Mun's unchanged, the same links drawn");
        // A line between two networks: each end at its own network's brightness; to the ground stations, KEO's all the way.
        Check(keoLines.Count > 0 && keoLines.All(l => EndsRight(l, 0, 0.3f)),
            "Old KEO's lines to the others: its end at 30 %, a line to the ground stations at 30 % all the way");
        yield return Shot("3-old-keo-at-30");
        w.SlideBrightness(150);
        yield return new WaitForSeconds(1f);
        float[] in150 = (float[])NetworkMap.InsideAlpha.Clone();
        W($"Old KEO at 150 %: inside alpha {Alphas(in150)}");
        // Every line's alpha x 1.5, capped at fully solid: fast dish links reach the cap, so the total rises less.
        Check(sc.Networks[0].Brightness == 150 && in150.Length == 2 && in150[0] > in100[0] * 1.05f && in150[0] <= in100[0] * 1.5f + 0.01f && Near(in150[1] / in100[1], 1f, 0.05f),
            "150 %: Old KEO brighter, each line at most fully solid; Old Mun unchanged");
        w.SlideBrightness(100);
        yield return new WaitForSeconds(0.5f);
        Check(sc.Networks[0].Brightness == 100, "back to 100 %");
        w.Click("Network0");
        yield return new WaitForSeconds(0.4f);

        // ---- The map switch ----
        Check(w.Click("RemoteTechLines"), "MAP: RemoteTech's lines clicked");
        yield return new WaitForSeconds(1.5f);
        int rtOff = RtLines();
        Check(!sc.Look && !NetworksPatch.Drawing && rtOff > 0, $"RemoteTech's own lines are back ({rtOff})");
        yield return Shot("4-remotetech-lines");
        Check(w.Click("YourNetworks"), "MAP: Your networks clicked");
        yield return new WaitForSeconds(1.5f);
        Check(sc.Look && NetworksPatch.Drawing && RtLines() == 0, "your networks again, RemoteTech's lines hidden again");

        // ---- Delete, with its confirm ----
        w.Click("Network0");
        yield return new WaitForSeconds(0.4f);
        Check(w.ShownRows().Contains("network Old KEO (Green, 4 ships) open") && w.ShownRows().Any(r => r.Contains("[x] zz Signal I")), "a row opens its network: its ships ticked");
        yield return Shot("5-network-open");
        w.Click("Delete");
        yield return new WaitForSeconds(0.4f);
        w.Click("DeleteNo");
        yield return new WaitForSeconds(0.4f);
        Check(sc.Networks.Count == 2, "Delete, then Keep: nothing deleted");
        w.Click("Delete");
        yield return new WaitForSeconds(0.4f);
        yield return Shot("5b-delete-confirm");
        w.Click("DeleteYes");
        yield return new WaitForSeconds(0.4f);
        Check(sc.Networks.Count == 1 && sc.Networks[0].Name == "Old Mun", "Delete, then Delete: the network is gone");
        w.Click("Network0");
        yield return new WaitForSeconds(0.4f);
        w.Click("Delete");
        yield return new WaitForSeconds(0.4f);
        w.Click("DeleteYes");
        yield return new WaitForSeconds(2f);
        Check(sc.Networks.Count == 0 && NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside == 0 && NetworkMap.ShownBetween == 0,
            "no networks: a quiet map, RemoteTech's lines still hidden");
        yield return Shot("6-no-networks");

        // ---- Suggestions, and networks made from them in the window ----
        List<Suggestion> sug = Suggestions.Find();
        foreach (Suggestion s in sug) W($"Suggestion: {s.Why}: {string.Join(", ", s.Ships.Select(n => n.Name).ToArray())} -> \"{s.Name}\"");
        var dishGroups = sug.Where(s => s.Why.StartsWith("Dishes")).Select(s => SetOf(s.Ships.Select(n => n.Name))).ToList();
        string keoSet = SetOf(names.Take(4)), munSet = SetOf(names.Skip(4).Take(3)), linkSet = SetOf(names.Skip(7).Take(4));
        Check(dishGroups.Count == 3 && dishGroups.Contains(keoSet) && dishGroups.Contains(munSet) && dishGroups.Contains(linkSet),
            "dishes aimed at each other suggest exactly the three groups (Signals, Mun Signals, the four links), as on Phil's network");
        Check(sug.Any(s => s.Why.StartsWith("Share one orbit (Kerbin, keostationary height, polar)") && s.Ships.Count == 2)
            && sug.Any(s => s.Why.StartsWith("Share one orbit (Mun") && s.Ships.Count == 2) && sug.Count == 5,
            $"shared orbits suggest the link pairs; groups already suggested aren't repeated ({sug.Count} suggestions)");
        Check(w.ShownRows().Count(r => r.StartsWith("suggestion ")) == 5, "with no networks, the window shows the suggestions unfolded");
        int iKeo = sug.FindIndex(s => SetOf(s.Ships.Select(n => n.Name)) == keoSet), iMun = sug.FindIndex(s => SetOf(s.Ships.Select(n => n.Name)) == munSet),
            iLink = sug.FindIndex(s => SetOf(s.Ships.Select(n => n.Name)) == linkSet);
        Check(w.Click("Make" + iKeo), "Make network clicked (the Signals)");
        yield return new WaitForSeconds(0.4f);
        Check(!w.ShownRows().Any(r => r.StartsWith("suggestion ")), "with a network, the suggestions fold away");
        w.Click("Suggestions");
        yield return new WaitForSeconds(0.4f);
        Check(w.ShownRows().Any(r => r.StartsWith("suggestion ") && r.Contains("(already zz Signal)")), "unfolded: the one already made says so");
        w.Click("Make" + iMun);
        yield return new WaitForSeconds(0.4f);
        w.Click("Make" + iLink);
        yield return new WaitForSeconds(0.4f);
        W("Made: " + string.Join("; ", sc.Networks.Select(Describe).ToArray()));
        Check(sc.Networks.Count == 3 && sc.Networks[0].Name == "zz Signal" && sc.Networks[1].Name == "zz Mun Signal" && sc.Networks[0].Colour == 0 && sc.Networks[1].Colour == 1
            && sc.Networks[2].Colour == 2 && sc.Networks[0].Ships.Count == 4 && sc.Networks[1].Ships.Count == 3 && sc.Networks[2].Ships.Count == 4,
            "each suggestion makes a network: the shared words as its name, the next free colour (gold, silver, violet), its ships");
        string[] newNames = { "KEO", "Mun Signal", "Link Daddies" };
        for (int i = 0; i < 3; i++)
        {
            w.Click("Network" + i);
            yield return new WaitForSeconds(0.4f);
            w.TypeName(newNames[i]);
            yield return new WaitForSeconds(0.2f);
        }
        Check(sc.Networks.Select(m => m.Name).SequenceEqual(newNames), "renamed in the name field: " + string.Join(", ", sc.Networks.Select(m => m.Name).ToArray()));
        uint dunaPid = Pid("zz Duna Relay");
        w.Click("NewNetwork");
        yield return new WaitForSeconds(0.4f);
        w.TypeName("Duna Relay");
        yield return new WaitForSeconds(0.2f);
        w.Click("Ship" + dunaPid);
        yield return new WaitForSeconds(0.4f);
        Network nDuna = sc.Networks.Count == 4 ? sc.Networks[3] : null;
        Check(nDuna != null && nDuna.Name == "Duna Relay" && nDuna.Colour == 3 && nDuna.Ships.Count == 1 && nDuna.Ships[0] == dunaPid,
            "+ New network, named, its ship ticked: \"Duna Relay\", the next free colour (green), zz Duna Relay in it");
        w.Click("ColourRose");
        yield return new WaitForSeconds(0.4f);
        w.SlideBrightness(40);
        yield return new WaitForSeconds(0.4f);
        w.Click("LinksInside");
        yield return new WaitForSeconds(0.4f);
        Check(nDuna != null && nDuna.Colour == 4 && nDuna.Brightness == 40 && !nDuna.Links, "a colour swatch, the slider and the Links inside box change it (rose, 40 %, no inside links)");
        w.Click("LinksInside");
        yield return new WaitForSeconds(0.4f);
        Check(nDuna != null && nDuna.Links && sc.Networks.Take(3).All(m => m.Brightness == 100), "and the box back on; the other networks still at 100 %");
        Check(w.ShownRows().Any(r => r.StartsWith("network Duna Relay (Rose") && r.EndsWith(" open")) && w.Has("LinksInside") && !w.Has("OrbitLines"), "Duna Relay's row open, with no Orbit lines box");
        yield return Shot("7-window-made-networks");
        w.Click("Close");
        yield return new WaitForSeconds(0.5f);
        Check(!w.IsOpen && !NetworkMap.WindowWanted, "the window's close button closes it (and the toolbar button)");

        // Expected from RemoteTech's own links, worked out here.
        var groupOf = new Dictionary<Guid, int>();
        foreach (RemoteTech.ISatellite s in RemoteTech.RTCore.Instance.Network)
        {
            if (gs.ContainsKey(s.Guid)) { groupOf[s.Guid] = -2; continue; }
            Vessel v = s.parentVessel;
            groupOf[s.Guid] = v == null ? -1 : sc.Networks.FindIndex(m => m.Ships.Contains(v.persistentId));
        }
        var expInside = new HashSet<string>();
        var expPairs = new HashSet<string>();
        foreach (var kv in RemoteTech.RTCore.Instance.Network.Graph)
            foreach (var l in kv.Value)
            {
                if (!groupOf.TryGetValue(kv.Key, out int ga) || !groupOf.TryGetValue(l.Target.Guid, out int gb) || ga == -1 || gb == -1) continue;
                string pair = kv.Key.CompareTo(l.Target.Guid) < 0 ? kv.Key + "|" + l.Target.Guid : l.Target.Guid + "|" + kv.Key;
                if (ga == gb) { if (ga >= 0) expInside.Add(pair); }
                else expPairs.Add(Math.Min(ga, gb) + "|" + Math.Max(ga, gb));
            }
        W($"Expected from RemoteTech's links: {expInside.Count} links inside networks, {expPairs.Count} pairs of networks linked ({string.Join(", ", expPairs.ToArray())})");

        View(kerbin.MapObject, 6200f, 28f, 30f);
        yield return new WaitForSeconds(2.5f);
        W("Kerbin and Mun: " + Stats());
        Check(NetworksPatch.Drawing && RtLines() == 0, "with networks: RemoteTech's own lines stay hidden");
        Check(NetworkMap.PairsInside == expInside.Count && NetworkMap.ShownInside > 0,
            $"each network's own links are drawn: {NetworkMap.PairsInside} (expected {expInside.Count}), {NetworkMap.ShownInside} on screen");
        Check(NetworkMap.PairsBetween == expPairs.Count && NetworkMap.ShownBetween > 0,
            $"one line per pair of linked networks: {NetworkMap.PairsBetween} (expected {expPairs.Count}), {NetworkMap.ShownBetween} on screen");
        Check(NetworkMap.InsideAlpha.Length == 4 && NetworkMap.InsideAlpha.Take(3).All(a => a > 0), $"KEO, Mun Signal and Link Daddies each draw their own links (alpha {Alphas(NetworkMap.InsideAlpha)})");
        yield return Shot("8-networks-kerbin-and-mun");
        View(kerbin.MapObject, 1900f, 22f, 60f);
        yield return new WaitForSeconds(2f);
        yield return Shot("9-networks-kerbin");
        View(mun.MapObject, 520f, 30f, 200f);
        yield return new WaitForSeconds(2f);
        Check(NetworkMap.ShownInside > 0 && NetworkMap.InsideAlpha.Length == 4 && NetworkMap.InsideAlpha[1] > 0, $"Mun view: the Mun's networks drawn ({NetworkMap.ShownInside} inside links)");
        yield return Shot("10-networks-mun");

        // ---- A ship in focus: its two routes, with and without DETweaks' routes ----
        Vessel munProbe = Find("zz Mun Probe");
        View(munProbe.mapObject, 6200f, 28f, 30f);
        yield return new WaitForSeconds(2.5f);
        Guid[] path = RTApi.GetControlPath(munProbe.id), sci = Routes.SciencePath(munProbe.id);
        W("zz Mun Probe: science route " + (sci == null ? "none" : string.Join(" > ", sci.Select(Label).ToArray())) +
          "; control route " + (path == null ? "none" : string.Join(" > ", path.Select(Label).ToArray())) + "; " + Stats());
        Check(sci != null && path != null && NetworkMap.ShownScience >= 1 && NetworkMap.ShownScience <= sci.Length && NetworkMap.ShownControl >= 1 && NetworkMap.ShownControl <= path.Length,
            $"with DETweaks' routes: the focused ship's science route ({NetworkMap.ShownScience} of {sci?.Length} hops) and control route ({NetworkMap.ShownControl} of {path?.Length}) are drawn");
        Check(Near(NetworkMap.ScienceAlpha, 1f, 0.001f) && Near(NetworkMap.ControlAlpha, 0.95f, 0.001f) && NetworkMap.ScienceColour == NetworkMap.RoutePalette[0]
            && NetworkMap.ControlColour == NetworkMap.RoutePalette[1], "the routes at 100 %, in cyan and coral, as before 0.2");
        yield return Shot("11-focused-ship-routes");

        // ---- The routes' own rows: colour and brightness ----
        button?.SetTrue(true);
        yield return new WaitForSeconds(1f);
        Check(w.Click("ScienceRoute"), "Science route row clicked");
        yield return new WaitForSeconds(0.4f);
        Check(w.ShownRows().Contains("route Science route (Cyan) open") && w.HasSlider && !w.Has("Delete") && !w.ShownRows().Any(r => r.StartsWith("  [")),
            "the Science route row opens: its brightness, no Delete, no ships");
        w.Click("ColourGold");
        yield return new WaitForSeconds(0.4f);
        builds = NetworksWindow.Builds;
        w.SlideBrightness(50);
        yield return new WaitForSeconds(0.4f);
        Check(sc.Science.Colour == 2 && sc.Science.Brightness == 50 && NetworksWindow.Builds == builds, "its colour (gold) and slider (50 %) set it, the slider without a rebuild");
        w.SlideBrightness(150);
        yield return new WaitForSeconds(0.4f);
        Check(sc.Science.Brightness == 100, "a route's slider stops at 100 %");
        w.SlideBrightness(50);
        yield return new WaitForSeconds(0.4f);
        yield return Shot("11c-science-route-open");
        w.Click("ControlRoute");
        yield return new WaitForSeconds(0.4f);
        w.Click("ColourViolet");
        yield return new WaitForSeconds(0.4f);
        w.SlideBrightness(40);
        yield return new WaitForSeconds(1f);
        W($"Routes set in the window: {RoutesNow()}; drawn science alpha {NetworkMap.ScienceAlpha:0.000}, control alpha {NetworkMap.ControlAlpha:0.000}; rows: " +
          string.Join(" | ", w.ShownRows().Take(3).ToArray()));
        Check(w.ShownRows().Contains("route Control route (Violet) open") && !w.ShownRows().Any(r => r.EndsWith(" open") && !r.StartsWith("route Control")),
            "the Control route row opens, the Science route row closes");
        Check(sc.Control.Colour == 4 && sc.Control.Brightness == 40 && NetworkMap.ControlColour == NetworkMap.RoutePalette[4] && Near(NetworkMap.ControlAlpha, 0.38f, 0.001f)
            && NetworkMap.ScienceColour == NetworkMap.RoutePalette[2] && Near(NetworkMap.ScienceAlpha, 0.5f, 0.001f) && NetworkMap.ShownScience >= 1 && NetworkMap.ShownControl >= 1,
            "the map draws them so: science gold at 50 %, control violet at 40 %");
        yield return Shot("11d-routes-recoloured");

        // DETweaks there but its fastest route switched off (as with FastestRoute.cfg off): RoutesApi.Available() false.
        FieldInfo routeOn = AccessTools.Field(AccessTools.TypeByName("DETweaks.FastestRoute"), "Enabled");
        routeOn.SetValue(null, false);
        RemoteTechNet.ReadAt = -1f;
        yield return new WaitForSeconds(1.5f);
        W("DETweaks' fastest route off: " + Stats());
        Check(!Routes.Available && NetworkMap.ShownScience == 0 && NetworkMap.ShownControl >= 1 && !RemoteTechNet.HadSpeeds && RemoteTechNet.Links.All(k => k.Speed < 0),
            "DETweaks' fastest route switched off: no science route, the control route still drawn, links weighted by range to spare");
        Check(!w.ShownRows().Any(r => r.StartsWith("route Science")) && w.ShownRows().First() == "route Control route (Violet) open", "and no Science route row in the window");
        routeOn.SetValue(null, true);
        RemoteTechNet.ReadAt = -1f;
        yield return new WaitForSeconds(1.5f);
        Check(Routes.Available && RemoteTechNet.HadSpeeds && NetworkMap.ShownScience >= 1, "switched back on: speeds and the science route back");
        Check(w.ShownRows().First() == "route Science route (Gold)", "and its row, as it was set");

        Routes.UseDETweaks = false;
        RemoteTechNet.ReadAt = -1f;
        yield return new WaitForSeconds(1.5f);
        W("Without DETweaks' routes: " + Stats());
        Check(NetworkMap.ShownScience == 0 && NetworkMap.ShownControl >= 1 && !RemoteTechNet.HadSpeeds && RemoteTechNet.Links.All(k => k.Speed < 0),
            "without DETweaks: no science route, the control route still drawn, links weighted by range to spare");
        Check(NetworkMap.ShownInside > 0 || NetworkMap.ShownBetween > 0, "and the networks still drawn");
        Check(!w.ShownRows().Any(r => r.StartsWith("route Science")), "and no Science route row");
        yield return Shot("11b-without-detweaks");
        Routes.UseDETweaks = true;
        RemoteTechNet.ReadAt = -1f;
        button?.SetFalse(true);

        // ---- Zoomed out to the solar system ----
        CelestialBody sun = Planetarium.fetch.Sun;
        View(sun.MapObject, 2.2e7f, 35f, 0f);
        yield return new WaitForSeconds(2.5f);
        W($"Solar system view (camera distance {cam.Distance:0}, max {cam.maxDistance:0}): " + Stats());
        Check(NetworkMap.BigNetworks == 0 && NetworkMap.ShownInside == 0,
            "zoomed out to the solar system: every network is too small on screen, so no inside lines");
        List<NetworkMap.BetweenLine> dunaLines = NetworkMap.BetweenDrawn.Where(l => l.GroupA == 3 || l.GroupB == 3).ToList();
        W("Lines drawn between networks: " + Lines(NetworkMap.BetweenDrawn));
        Check(NetworkMap.ShownBetween >= 1 && dunaLines.Count >= 1, "the long Kerbin-Duna line stays");
        Check(dunaLines.Count >= 1 && dunaLines.All(l => EndsRight(l, 3, 0.4f)) && dunaLines.Any(l => (l.GroupA == 3 ? l.GroupB : l.GroupA) >= 0),
            "it shades from KEO's 100 % to Duna Relay's 40 %, as its colour shades from gold to rose");
        yield return Shot("12-solar-system");

        // ---- An error while drawing ----
        View(kerbin.MapObject, 6200f, 28f, 30f);
        yield return new WaitForSeconds(1.5f);
        FieldInfo handle = typeof(RemoteTechNet).GetField("getCore", BindingFlags.NonPublic | BindingFlags.Static);
        int e0 = NetworksPatch.Errors;
        Check(handle != null && e0 == 0, $"no map errors before the error test ({e0})");
        object saved = handle?.GetValue(null);
        handle?.SetValue(null, null);
        RemoteTechNet.ReadAt = -1f;
        W("Test only: Phil's Networks' handle on RemoteTech itself taken away");
        yield return new WaitForSeconds(1f);
        int during = RtLines();
        Check(NetworksPatch.Errors >= e0 + 1 && !NetworksPatch.Drawing && during > 0, $"an error: RemoteTech's own lines back at once ({during}), errors counted ({NetworksPatch.Errors - e0})");
        handle?.SetValue(null, saved);
        W("Handle put back");
        yield return new WaitForSeconds(3f);
        Check(NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside > 0 && !NetworksPatch.GaveUp, "two seconds later the networks are back");
        Check(ours.Count(l => l.Contains("An error in")) == 1, "the error is logged once, with its stack");

        // ---- A ship RemoteTech can't read for a moment: no signal processor, as while KSP packs or moves it (Phil's
        // 0.1.1 error, for a newly registered ship). RemoteTech's own getters throw for it; other mods' too. ----
        Vessel ms2 = Find("zz Mun Signal II");
        RemoteTech.VesselSatellite unreadable = RemoteTech.RTCore.Instance.Satellites[ms2.id];
        List<RemoteTech.ISignalProcessor> keepSpus = unreadable?.SignalProcessors;
        int e1 = NetworksPatch.Errors, skipped0 = RemoteTechNet.Skipped, failures0 = Routes.Failures;
        Check(unreadable != null && keepSpus != null && keepSpus.Count > 0 && RemoteTechNet.Nodes.ContainsKey(ms2.id), "zz Mun Signal II is in RemoteTech's network and on the map");
        if (unreadable == null || keepSpus == null) yield break;
        brokeFrom = errors.Count;
        unreadable.SignalProcessors = new List<RemoteTech.ISignalProcessor>();
        RemoteTechNet.ReadAt = -1f;
        W("Test only: zz Mun Signal II's signal processors taken away in RemoteTech for two seconds");
        yield return new WaitForSeconds(2f);
        bool readWhileBroken = RemoteTechNet.Nodes.ContainsKey(ms2.id);
        W($"While RemoteTech can't read it: {Stats()}; left out {RemoteTechNet.Skipped - skipped0} times; map errors {NetworksPatch.Errors - e1}; " +
          $"DETweaks' routes failed {Routes.Failures - failures0} times; errors other mods logged meanwhile {errors.Count - brokeFrom}");
        Check(!readWhileBroken && RemoteTechNet.Skipped > skipped0, "the ship RemoteTech can't read is left out of the map's reads");
        Check(NetworksPatch.Errors == e1 && NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside > 0,
            "not a map error: the networks still drawn, RemoteTech's own lines still hidden");
        yield return Shot("12b-one-ship-unreadable");
        unreadable.SignalProcessors = keepSpus;
        W("Its signal processors put back");
        RemoteTechNet.ReadAt = -1f;
        yield return new WaitForSeconds(2.5f);
        brokeTo = errors.Count;
        Check(RemoteTechNet.Nodes.ContainsKey(ms2.id) && NetworksPatch.Errors == e1 && !NetworksPatch.GaveUp && Routes.Available && RemoteTechNet.HadSpeeds,
            "put back: the ship is on the map again; still no map errors, DETweaks' routes and speeds still on");

        // ---- Saved and loaded: brightness, routes and window spot kept, a renamed ship stays in, a destroyed one drops out ----
        button?.SetTrue(true);
        yield return new WaitForSeconds(1f);
        w.Click("Network0");
        yield return new WaitForSeconds(0.4f);
        Check(w.ShownRows().Contains("network KEO (Gold, 4 ships) open"), "KEO's row opens");
        w.SlideBrightness(70);
        yield return new WaitForSeconds(0.5f);
        button?.SetFalse(true);
        Vessel s2 = Find("zz Signal II");
        uint s2Id = s2.persistentId;
        s2.vesselName = "zz Signal Two";
        if (s2.protoVessel != null) s2.protoVessel.vesselName = "zz Signal Two";
        W($"KEO set to 70 %; renamed zz Signal II to zz Signal Two; networks {string.Join("; ", sc.Networks.Select(Describe).ToArray())}; {RoutesNow()}");
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        W("Saved, then left the Tracking Station (as its leave button does)");
        HighLogic.LoadScene(GameScenes.SPACECENTER);
        yield return Arrive(GameScenes.SPACECENTER, 4f);
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        file = ConfigNode.Load(sfs);
        ConfigNode[] scens = file?.GetNode("GAME")?.GetNodes("SCENARIO") ?? new ConfigNode[0];
        ConfigNode scen = scens.FirstOrDefault(n => n.GetValue("name") == "PhilsNetworksScenario");
        ConfigNode deSaved = scens.FirstOrDefault(n => n.GetValue("name") == "DENetworks");
        string DescribeNode(ConfigNode n) => n.GetValue("name") + " (colour " + n.GetValue("colour") + (n.HasValue("brightness") ? ", " + n.GetValue("brightness") + "%" : "") +
            (n.HasValue("orbitLines") ? ", orbitLines " + n.GetValue("orbitLines") : "") + (n.HasValue("ship") ? ", " + n.GetValues("ship").Length + " ships" : "") + ")";
        string DescribeRecord(ConfigNode n) => n == null ? "no PhilsNetworksScenario record" :
            $"version {n.GetValue("version")}, look {n.GetValue("networksLook")}, brightness {n.GetValue("brightness") ?? "(none)"}, window {n.GetValue("windowX")},{n.GetValue("windowY")}; " +
            string.Join("; ", n.GetNodes("NETWORK").Select(DescribeNode).ToArray()) + "; routes " + string.Join("; ", n.GetNodes("ROUTE").Select(DescribeNode).ToArray());
        W("In the save file: " + DescribeRecord(scen));
        ConfigNode[] savedNets = scen?.GetNodes("NETWORK") ?? new ConfigNode[0];
        ConfigNode Route(ConfigNode n, string name) => n?.GetNodes("ROUTE").FirstOrDefault(r => r.GetValue("name") == name);
        Check(scen != null && scen.GetValue("version") == "2" && !scen.HasValue("brightness") && scen.HasValue("windowX") && !scen.HasValue("allLinks")
            && savedNets.Length == 4 && savedNets[0].GetValue("name") == "KEO" && savedNets[0].GetValues("ship").Contains(s2Id.ToString()) && savedNets.All(n => !n.HasValue("orbitLines")),
            "saved in the save file: version 2, the window's spot, no All links, four networks, KEO with the renamed ship's persistent id, no orbit lines");
        Check(savedNets.Length == 4 && savedNets[0].GetValue("brightness") == "70" && savedNets[1].GetValue("brightness") == "100" && savedNets[3].GetValue("brightness") == "40"
            && Route(scen, "Science")?.GetValue("colour") == "2" && Route(scen, "Science")?.GetValue("brightness") == "50"
            && Route(scen, "Control")?.GetValue("colour") == "4" && Route(scen, "Control")?.GetValue("brightness") == "40",
            "each network's brightness saved (KEO 70, Mun Signal 100, Duna Relay 40), and both routes' colour and brightness");
        Check(deSaved != null && deSaved.GetNodes("NETWORK").Length == 2 && deSaved.GetNodes("NETWORK")[0].GetValue("name") == "Old KEO" && deSaved.GetValue("allLinks") == "True",
            "DETweaks' old DENetworks record still in the save, unchanged");
        HighLogic.LoadScene(GameScenes.TRACKSTATION);
        yield return Arrive(GameScenes.TRACKSTATION, 6f);
        sc = PhilsNetworksScenario.Instance;
        Check(sc != null && PhilsNetworksScenario.Imported == -1 && sc.Networks.Count == 4 && sc.Networks[0].Name == "KEO" && sc.Networks[0].Ships.Count == 4
            && sc.Networks[0].Ships.Contains(s2Id) && sc.Networks[2].Name == "Link Daddies" && sc.Networks[3].Colour == 4 && PhilsNetworksScenario.LoadedVersion == 2
            && sc.Networks[0].Brightness == 70 && sc.Networks[1].Brightness == 100 && sc.Networks[3].Brightness == 40
            && sc.Science.Colour == 2 && sc.Science.Brightness == 50 && sc.Control.Colour == 4 && sc.Control.Brightness == 40,
            "loaded back: names, colours, brightness, routes and ships kept, the renamed ship still in KEO, nothing carried over again");
        Vessel m3 = Find("zz Mun Signal III");
        uint m3Id = m3.persistentId;
        HighLogic.CurrentGame.flightState.protoVessels.Remove(m3.protoVessel);
        m3.Die();
        yield return new WaitForSeconds(2f);
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        sc = PhilsNetworksScenario.Instance;
        Check(sc != null && sc.Networks.Count > 1 && sc.Networks[1].Ships.Count == 2 && !sc.Networks[1].Ships.Contains(m3Id), "zz Mun Signal III destroyed: it drops out of Mun Signal when the game saves");
        cam = PlanetariumCamera.fetch;
        View(kerbin.MapObject, 6200f, 28f, 30f);
        yield return new WaitForSeconds(2f);
        W("After the reload: " + Stats());
        Check(NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside > 0, "after the reload the networks are drawn");
        yield return Shot("13-after-reload");

        // ---- A save from 0.1 (version 1): one brightness for all, an orbitLines setting per network, no routes ----
        // The record is the one just saved, written back as 0.1 wrote it; then the save is loaded as the main menu does.
        file = ConfigNode.Load(sfs);
        gameNode = file.GetNode("GAME");
        ConfigNode v2 = gameNode.GetNodes("SCENARIO").First(n => n.GetValue("name") == "PhilsNetworksScenario");
        ConfigNode v1 = new ConfigNode("SCENARIO");
        foreach (string key in new[] { "name", "scene" }) if (v2.HasValue(key)) v1.AddValue(key, v2.GetValue(key));
        v1.AddValue("version", "1");
        v1.AddValue("networksLook", "True");
        v1.AddValue("brightness", "60");
        v1.AddValue("windowX", v2.GetValue("windowX"));
        v1.AddValue("windowY", v2.GetValue("windowY"));
        bool orbits = false;
        foreach (ConfigNode n2 in v2.GetNodes("NETWORK"))
        {
            ConfigNode n1 = v1.AddNode("NETWORK");
            n1.AddValue("name", n2.GetValue("name"));
            n1.AddValue("colour", n2.GetValue("colour"));
            n1.AddValue("orbitLines", (orbits = !orbits) ? "True" : "False");
            n1.AddValue("linksInside", n2.GetValue("linksInside"));
            foreach (string ship in n2.GetValues("ship")) n1.AddValue("ship", ship);
        }
        gameNode.RemoveNode(v2);
        gameNode.AddNode(v1);
        file.Save(sfs);
        W("Test only: wrote the record back as 0.1 kept it: " + DescribeRecord(v1));
        loaded = GamePersistence.LoadGameCfg(file, SaveName, true, false);
        Check(loaded != null, "the save with a 0.1 record loads");
        if (loaded == null) yield break;
        HighLogic.CurrentGame = loaded;
        GamePersistence.UpdateScenarioModules(loaded);
        GamePersistence.SaveGame(loaded, "persistent", SaveName, SaveMode.OVERWRITE);
        GameEvents.onGameStatePostLoad.Fire(file);
        HighLogic.SaveFolder = SaveName;
        loaded.startScene = GameScenes.TRACKSTATION;
        loaded.Start();
        yield return Arrive(GameScenes.TRACKSTATION, 10f);
        sc = PhilsNetworksScenario.Instance;
        W(sc == null ? "No networks after loading the 0.1 record" : $"From the 0.1 record (version {PhilsNetworksScenario.LoadedVersion}): " +
            string.Join("; ", sc.Networks.Select(Describe).ToArray()) + $"; {RoutesNow()}");
        Check(sc != null && PhilsNetworksScenario.LoadedVersion == 1 && PhilsNetworksScenario.Imported == -1 && sc.Networks.Count == 4
            && sc.Networks.Select(m => m.Name).SequenceEqual(new[] { "KEO", "Mun Signal", "Link Daddies", "Duna Relay" }) && sc.Networks[3].Colour == 4 && sc.Networks[0].Ships.Count == 4,
            "a 0.1 save loads: its networks, colours and ships as they were");
        Check(sc != null && sc.Networks.All(m => m.Brightness == 60) && sc.Science.Colour == 0 && sc.Science.Brightness == 100 && sc.Control.Colour == 1 && sc.Control.Brightness == 100,
            "its one brightness (60 %) becomes each network's; the routes start at 100 % in cyan and coral");
        cam = PlanetariumCamera.fetch;
        View(kerbin.MapObject, 6200f, 28f, 30f);
        yield return new WaitForSeconds(2f);
        W("From the 0.1 record: " + Stats());
        Check(NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside > 0, "and it's drawn");
        yield return Shot("13b-from-a-0.1-save");
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        file = ConfigNode.Load(sfs);
        scen = file?.GetNode("GAME")?.GetNodes("SCENARIO").FirstOrDefault(n => n.GetValue("name") == "PhilsNetworksScenario");
        W("Saved again: " + DescribeRecord(scen));
        savedNets = scen?.GetNodes("NETWORK") ?? new ConfigNode[0];
        Check(scen != null && scen.GetValue("version") == "2" && !scen.HasValue("brightness") && savedNets.Length == 4
            && savedNets.All(n => n.GetValue("brightness") == "60" && !n.HasValue("orbitLines")) && Route(scen, "Science")?.GetValue("colour") == "0" && Route(scen, "Control")?.GetValue("colour") == "1",
            "saved again as version 2: each network at 60 %, no orbitLines, the routes' own records");

        // ---- A network about Phil's size (19 relays): Minmus ships and the links to them, a ring in low orbit. Spawned
        // in the Space Center, as at the start (run 5: spawned in the Tracking Station, they weren't in the save's ships). ----
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        HighLogic.LoadScene(GameScenes.SPACECENTER);
        yield return Arrive(GameScenes.SPACECENTER, 4f);
        CelestialBody minmus = FlightGlobals.Bodies.First(b => b.bodyName == "Minmus");
        double ut = Planetarium.GetUniversalTime();
        string[] more = { "zz Minmus Signal I", "zz Minmus Signal II", "zz Minmus Signal III", "zz Kerbin-Minmus Link I", "zz Kerbin-Minmus Link II",
            "zz Kerbin Low I", "zz Kerbin Low II", "zz Kerbin Low III" };
        foreach (string n in more) { id[n] = Guid.NewGuid(); labels[id[n]] = n; }
        for (int i = 0; i < 3; i++)
            Spawn(more[i], "NetRelay", new Orbit(0, 0, minmus.Radius + 300000, 0, 0, i * 2 * Math.PI / 3, ut, minmus), VesselType.Relay, id[more[i]],
                id[more[(i + 1) % 3]], id[more[(i + 2) % 3]], id[more[3 + i % 2]]);
        for (int i = 0; i < 2; i++)
            Spawn(more[3 + i], "NetRelay", new Orbit(0, 0, 30000000, 0, 0, i * Math.PI, ut, kerbin), VesselType.Relay, id[more[3 + i]],
                id[more[0]], id[more[1]], id[names[i * 2]]);
        for (int i = 0; i < 3; i++)
            Spawn(more[5 + i], "NetRelay", new Orbit(0, 0, kerbin.Radius + 600000, 0, 0, i * 2 * Math.PI / 3, ut, kerbin), VesselType.Relay, id[more[5 + i]]);
        yield return new WaitForSeconds(1f);
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        HighLogic.LoadScene(GameScenes.TRACKSTATION);
        yield return Arrive(GameScenes.TRACKSTATION, 6f);
        sc = PhilsNetworksScenario.Instance;
        var minmusNet = new Network { Name = "zz Minmus", Colour = 5 };
        foreach (string n in more.Take(5)) minmusNet.Ships.Add(Pid(n));
        sc.Networks.Add(minmusNet);
        cam = PlanetariumCamera.fetch;
        RemoteTechNet.ReadAt = -1f;
        RemoteTechNet.Refresh();
        int relays = RemoteTechNet.Nodes.Values.Count(n => n.Relay);
        W($"Phil-size network: {relays} relays, {RemoteTechNet.Nodes.Count} ships and stations, {RemoteTechNet.Links.Count} links; networks: " +
          string.Join("; ", sc.Networks.Select(Describe).ToArray()));
        Check(relays == 19 && sc.Networks.Count == 5, $"a network about Phil's size: {relays} relays (zz Mun Signal III was destroyed above), five networks (Minmus added)");
        View(kerbin.MapObject, 14000f, 30f, 30f);
        yield return new WaitForSeconds(2f);
        yield return Shot("13c-phil-size-network");
        LineChecks("Tracking Station");
        yield return Frames("Tracking Station, your networks", 10f);
        float tsSlowest = slowestFrame;
        int tsReads = Perf.Refresh.Count;
        sc.Look = false;
        yield return new WaitForSeconds(1f);
        yield return Frames("Tracking Station, RemoteTech's own lines (for comparison)", 10f);
        sc.Look = true;
        W($"Tracking Station slowest frame: {tsSlowest:0.0} ms with your networks, {slowestFrame:0.0} ms with RemoteTech's lines");
        Check(tsReads >= 12 && tsReads <= 24, $"the map reads RemoteTech's network about every half second ({tsReads} reads in 10 s)");
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);

        // ---- Flight, map view ----
        int idx = HighLogic.CurrentGame.flightState.protoVessels.FindIndex(p => p.vesselName == "zz Cosmographer");
        FlightDriver.StartAndFocusVessel("persistent", idx);
        yield return Arrive(GameScenes.FLIGHT, 6f);
        float t0 = Time.realtimeSinceStartup;
        while ((FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel.packed) && Time.realtimeSinceStartup - t0 < 30) yield return new WaitForSeconds(0.5f);
        yield return new WaitForSeconds(4f);
        Check(!MapView.MapIsEnabled && !NetworksPatch.Drawing, "flight, outside map view: nothing drawn");
        MapView.EnterMapView();
        yield return new WaitForSeconds(3f);
        cam = PlanetariumCamera.fetch;
        cam.SetDistance(Mathf.Clamp(5200f, cam.minDistance, cam.maxDistance));
        cam.camPitch = 30f * Mathf.Deg2Rad;
        yield return new WaitForSeconds(2.5f);
        Vessel cosmo = FlightGlobals.ActiveVessel;
        sc = PhilsNetworksScenario.Instance;
        Guid[] cp = RTApi.GetControlPath(cosmo.id);
        W($"Flight map view, {cosmo.vesselName}: control route " + (cp == null ? "none" : string.Join(" > ", cp.Select(Label).ToArray())) + "; " + Stats());
        Check(sc != null && sc.Networks.Count == 5 && NetworksPatch.Drawing && RtLines() == 0 && NetworkMap.ShownInside > 0,
            "flight map view: the save's networks drawn, RemoteTech's lines hidden");
        Check(cp != null && NetworkMap.ShownScience >= 1 && NetworkMap.ShownControl >= 1, "flight map view: the active ship's two routes drawn");
        Check(NetworkMap.Instance?.Button != null, "the Phil's Networks button is on the toolbar in flight map view");
        yield return Shot("14-flight-map-view");
        NetworkMap.Instance?.Button?.SetTrue(true);
        yield return new WaitForSeconds(1.5f);
        w = NetworkMap.Instance?.Window;
        Check(w != null && w.IsOpen, "the window opens in flight map view");
        yield return Shot("15-flight-map-window");
        LineChecks("flight map view");
        MapView.ExitMapView();
        yield return new WaitForSeconds(2f);
        Check(!NetworksPatch.Drawing && w != null && !w.IsOpen && NetworkMap.WindowWanted, "map view closed: nothing drawn, the window put away");
        MapView.EnterMapView();
        yield return new WaitForSeconds(2f);
        Check(w != null && w.IsOpen, "map view again: the window comes back");
        NetworkMap.Instance?.Button?.SetFalse(true);
        yield return new WaitForSeconds(0.5f);

        // ---- Speed in flight map view, then the active ship moved as the debug menu's Set Orbit does (Phil's stutter) ----
        yield return Frames("Flight map view, your networks", 10f);
        // Garbage from drawing is judged here, before the jump: right after it KSP rebuilds Kerbin's terrain, and the
        // whole-heap measure (the only one Unity's Mono has) takes that in too (run 6: 12 bytes a frame here, 5 KB after).
        string drawBytes = Perf.Draw.BytesCount == 0 ? "not measured" : Perf.Draw.Bytes / Perf.Draw.BytesCount + " bytes a frame";
        bool drawClean = Perf.Draw.BytesCount == 0 || Perf.Draw.Bytes / Perf.Draw.BytesCount < 256;
        int e2 = NetworksPatch.Errors, skipped2 = RemoteTechNet.Skipped;
        CelestialBody minmusNow = FlightGlobals.Bodies.First(b => b.bodyName == "Minmus");
        FlightGlobals.fetch.SetShipOrbit(minmusNow.flightGlobalsIndex, 0.0, minmusNow.Radius + 60000, 0.0, 0.0, 0.0, 0.0, 0.0);
        W("Set Orbit: zz Cosmographer to a circular orbit 60 km over Minmus (e = 0), in map view");
        yield return Frames("Flight map view, right after Set Orbit", 10f);
        Orbit o2 = FlightGlobals.ActiveVessel?.orbit;
        W($"Now: {FlightGlobals.ActiveVessel?.vesselName} round {o2?.referenceBody?.bodyName}, e {o2?.eccentricity:0.0000}; left out {RemoteTechNet.Skipped - skipped2} times; " +
          $"map errors {NetworksPatch.Errors - e2}; " + Stats());
        Check(o2 != null && o2.referenceBody == minmusNow && o2.eccentricity < 0.01, "Set Orbit put the ship in a circular Minmus orbit");
        Check(NetworksPatch.Errors == e2 && !NetworksPatch.GaveUp && NetworksPatch.Drawing && RtLines() == 0, "through Set Orbit: no map errors, the networks still drawn");
        Check(Perf.Refresh.Count >= 12 && Perf.Refresh.Count <= 24 && Perf.Draw.Count > 3 * Perf.Refresh.Count && Perf.Paths.Count <= Perf.Refresh.Count + 3,
            $"after Set Orbit: a read about every half second ({Perf.Refresh.Count}), and the focused ship's routes asked once a read ({Perf.Paths.Count}), not every frame ({Perf.Draw.Count})");
        Check(drawClean, $"drawing a frame makes next to no garbage in flight map view ({drawBytes}; right after Set Orbit, with KSP rebuilding " +
            $"terrain: {(Perf.Draw.BytesCount == 0 ? "not measured" : Perf.Draw.Bytes / Perf.Draw.BytesCount + " bytes a frame")}; {Perf.BytesHow})");
        // 0.2's own numbers from those ten seconds, before anything else adds to them.
        int reads2 = Math.Max(1, Perf.Refresh.Count), frames2 = Math.Max(1, Perf.Draw.Count);
        string new2 = $"0.2: a read {(Perf.Refresh.Ms - Perf.SpeedMs) / reads2:0.000} ms without DETweaks' link speeds (those {Perf.SpeedMs / reads2:0.000} ms a read, " +
            $"slowest call {Perf.SlowestSpeedMs:0.000} ms); a frame {Perf.Draw.Ms / frames2:0.000} ms, " +
            $"{(Perf.Draw.BytesCount == 0 ? "?" : (Perf.Draw.Bytes / Perf.Draw.BytesCount).ToString())} bytes; routes {Perf.Paths}";
        yield return Shot("16-after-set-orbit");

        // ---- For comparison (test only): what 0.1.1 did, timed now on this network. Each frame it asked RemoteTech for
        // the focused ship's control route and DETweaks for its science route, and read every ship's position through
        // reflection; each read went through reflection for every ship, antenna and link (DETweaks' speeds aside). ----
        Type satT = AccessTools.TypeByName("RemoteTech.ISatellite"), antT = AccessTools.TypeByName("RemoteTech.IAntenna");
        PropertyInfo posP = AccessTools.Property(satT, "Position"), guidP = AccessTools.Property(satT, "Guid"), antsP = AccessTools.Property(satT, "Antennas");
        PropertyInfo[] satPs = new[] { "Guid", "Name", "Visible", "isVessel", "parentVessel" }.Select(p => AccessTools.Property(satT, p)).ToArray();
        PropertyInfo[] antPs = new[] { "CanTarget", "Dish", "Target" }.Select(p => AccessTools.Property(antT, p)).ToArray();
        Type linkT = AccessTools.TypeByName("RemoteTech.SimpleTypes.NetworkLink`1").MakeGenericType(satT);
        FieldInfo targetF = AccessTools.Field(linkT, "Target"), portF = AccessTools.Field(linkT, "Port");
        Guid focusId = FlightGlobals.ActiveVessel.id;
        var oldFrame = new Perf.Tally("0.1.1's extra work each frame");
        var oldRead = new Perf.Tally("0.1.1's read without DETweaks' link speeds");
        List<RemoteTech.ISatellite> sats = RemoteTech.RTCore.Instance.Network.ToList();
        for (int i = 0; i < 60; i++)
        {
            Perf.Mark m = Perf.Start();
            RTApi.GetControlPath(focusId);
            Routes.SciencePath(focusId);
            foreach (RemoteTech.ISatellite s in sats) posP.GetValue(s, null);
            Perf.Stop(oldFrame, m);
            if (i % 3 == 0)
            {
                m = Perf.Start();
                foreach (RemoteTech.ISatellite s in RemoteTech.RTCore.Instance.Network)
                {
                    foreach (PropertyInfo p in satPs) p.GetValue(s, null);
                    if (antsP.GetValue(s, null) is IEnumerable ants) foreach (object a in ants) foreach (PropertyInfo p in antPs) p.GetValue(a, null);
                }
                foreach (var kv in RemoteTech.RTCore.Instance.Network.Graph)
                    foreach (var l in kv.Value)
                    {
                        object t = targetF.GetValue(l);
                        guidP.GetValue(t, null);
                        portF.GetValue(l)?.ToString();
                        posP.GetValue(t, null);
                        posP.GetValue(t, null);
                    }
                Perf.Stop(oldRead, m);
            }
            yield return null;
        }
        W($"Cost, 0.1.1's way against 0.2's, with {sats.Count} ships and stations: 0.1.1: {oldRead}; {oldFrame} (on top of the frame's drawing). {new2}");
        float flightSlowest = slowestFrame;
        sc = PhilsNetworksScenario.Instance;
        sc.Look = false;
        yield return new WaitForSeconds(1f);
        yield return Frames("Flight map view, RemoteTech's own lines (for comparison)", 10f);
        sc.Look = true;
        W($"Flight map view slowest frame after Set Orbit: {flightSlowest:0.0} ms with your networks, {slowestFrame:0.0} ms with RemoteTech's lines");
        MapView.ExitMapView();
        yield return new WaitForSeconds(1f);
    }
}

namespace DETweaks
{
    // Test only: DETweaks 1.5's map class (1.6 has none), by name only, so the stand-aside rule can be checked.
    public class MapNetworks { }
}
