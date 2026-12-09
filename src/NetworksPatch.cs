// Phil's Networks: RemoteTech's map lines, drawn as your networks.
//
// RemoteTech draws every link between ships as a line of the same width (NetworkRenderer: one NetworkLine per link,
// coloured omni or dish), so a few relays fill the map with a tangle of lines.
//
// With Phil's Networks, RemoteTech's link lines are hidden and this mod draws the map instead, in map view and the
// Tracking Station:
//   - Networks you make in the window (a toolbar button in map view and the Tracking Station): a name, a colour and
//     its ships. Each network's own links and its ships' orbit rings are shown in its colour, with its name above.
//   - Between two networks (or a network and the ground stations): one line, their strongest link right now (fastest
//     for science, from DETweaks' fastest route when it's installed; otherwise the one with most range to spare),
//     shaded from one network's colour to the other's.
//   - The ship in focus: its control route (coral, dashed, RemoteTech's own) and, with DETweaks, its science route
//     home (cyan).
//   - A brightness setting for the network lines (20 to 150 %), and a switch back to RemoteTech's own lines.
// Networks are kept in the save (a PhilsNetworksScenario record), each ship by its persistent id: renaming keeps it
// in; a ship that's destroyed, recovered or docked into another drops out. They change only what the map draws:
// never links, routes or speeds.
//
// Untouched: which links RemoteTech makes and every rule behind them, its control route, signal delay, flight
// computer, ground station marks, dish cones and its map buttons (its line buttons have nothing to show while this
// draws; the cone button still works).
//
// One patch, found by name at the main menu: a prefix on RemoteTech's NetworkRenderer.CheckVisibility that hides its
// link lines while this mod draws. If anything is missing, this logs one line and patches nothing. It also patches
// nothing, with a log line and a message on screen, if DETweaks' own Networks map (DETweaks 1.5) is switched on or
// anything else already patches that method: two mods drawing the map would fight. An error while drawing puts
// RemoteTech's own lines back at once for two seconds, then this tries again; after ten errors in a session
// RemoteTech's lines stay until KSP restarts. The first error is logged with its stack, later ones only counted.

using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

[assembly: KSPAssembly("PhilsNetworks", 0, 1)]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]
[assembly: AssemblyTitle("Phil's Networks")]

namespace PhilsNetworks
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class NetworksPatch : MonoBehaviour
    {
        public const string HarmonyId = "PhilsNetworks";

        // Patched this session (RemoteTech found, nothing else drawing the map).
        public static bool Patched;
        // Not patched because DETweaks' own map or another mod already does this; why, in a player's words.
        public static string StoodAside;
        // True while this mod draws the map this frame; RemoteTech's own link lines are hidden only then.
        public static bool Drawing;
        // Errors while drawing this session, the count at which the next one is logged, and the pause after one.
        public static int Errors;
        public static bool GaveUp;
        static int nextLogged = 10;
        static float holdUntil = -1f;

        void Start() => StartCoroutine(Setup());

        IEnumerator Setup()
        {
            // Two frames: other mods' main-menu setup (DETweaks' among them) patches first, so it can be seen below.
            yield return null;
            yield return null;
            Routes.Bind();

            Type renderer = AccessTools.TypeByName("RemoteTech.NetworkRenderer");
            MethodInfo visibility = renderer == null ? null : AccessTools.Method(renderer, "CheckVisibility");
            string why = WhyStandAside(visibility);
            if (why != null)
            {
                StoodAside = why;
                Debug.Log("[PhilsNetworks] Not drawing the map: " + why + ". Two mods drawing it would fight, so the map is left to that one.");
                yield break;
            }
            if (visibility == null || visibility.ReturnType != typeof(bool) || visibility.GetParameters().Length != 1 || !RemoteTechNet.Find())
            {
                Debug.Log("[PhilsNetworks] RemoteTech not found (or changed); the map keeps RemoteTech's own lines.");
                yield break;
            }
            new Harmony(HarmonyId).Patch(visibility, prefix: new HarmonyMethod(typeof(NetworksPatch), nameof(HideRemoteTechLine)));
            Patched = true;
            Debug.Log("[PhilsNetworks] RemoteTech's map lines are drawn as networks, in map view and the Tracking Station." +
                (Routes.Bound ? " Link speeds and science routes come from DETweaks." : " Without DETweaks' routes, links are weighted by range to spare."));
        }

        // Why this mod leaves the map alone, or null: DETweaks' own Networks map (DETweaks 1.5) switched on, or another
        // mod already patching RemoteTech's CheckVisibility. Public for the in-game check.
        public static string WhyStandAside(MethodInfo visibility)
        {
            if (AccessTools.TypeByName("DETweaks.MapNetworks") != null && DETweaksMapOn())
                return "DETweaks' own Networks map is switched on (zzz_DefinitiveEdition/Settings/MapLines.cfg)";
            Patches info = visibility == null ? null : Harmony.GetPatchInfo(visibility);
            string other = info?.Owners?.FirstOrDefault(o => o != HarmonyId);
            return other == null ? null : "another mod (" + other + ") already changes RemoteTech's map lines";
        }

        static bool DETweaksMapOn()
        {
            bool on = false;
            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("DE_MAP_LINES"))
            {
                bool value = false;
                if (node.TryGetValue("enabled", ref value)) on = value;
            }
            return on;
        }

        // Before RemoteTech's NetworkRenderer.CheckVisibility: while this mod draws the map, none of RemoteTech's link
        // lines is visible, so RemoteTech frees its own line objects, and makes them again as soon as this stops.
        static bool HideRemoteTechLine(ref bool __result)
        {
            if (!Drawing) return true;
            __result = false;
            return false;
        }

        // Paused after an error (or given up for the session): RemoteTech's own lines show.
        public static bool Holding => GaveUp || Time.realtimeSinceStartup < holdUntil;

        public static void Failed(string what, Exception e)
        {
            Drawing = false;
            Errors++;
            holdUntil = Time.realtimeSinceStartup + 2f;
            if (Errors == 1)
                Debug.Log("[PhilsNetworks] An error in " + what + ", so RemoteTech's own lines are back for two seconds; then Phil's Networks tries again. Later errors are only counted. " + e);
            else if (Errors == nextLogged)
            {
                nextLogged = nextLogged > int.MaxValue / 10 ? int.MaxValue : nextLogged * 10;
                Debug.Log("[PhilsNetworks] " + Errors + " errors so far this session; each put RemoteTech's own lines back for two seconds.");
            }
            if (Errors >= 10 && !GaveUp)
            {
                GaveUp = true;
                Debug.Log("[PhilsNetworks] 10 errors this session, so RemoteTech's own lines stay until KSP restarts.");
            }
        }
    }
}
