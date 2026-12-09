// Phil's Networks: the networks the map draws, kept in each save.
//
// SCENARIO { name = PhilsNetworksScenario
//   version = 2
//   networksLook = True       the map drawn as networks (False: RemoteTech's own lines, in this save)
//   windowX = ..  windowY = ..   where the window was left (absent until it's moved)
//   NETWORK { name = KEO  colour = 0  brightness = 100  linksInside = True  ship = <persistent id> ... }
//   ROUTE { name = Science  colour = 0  brightness = 100 }     the focused ship's routes: colour from
//   ROUTE { name = Control  colour = 1  brightness = 100 }     NetworkMap.RoutePalette, brightness 20 to 100
// }
// A network's brightness is in %, 20 to 150. Ships are kept by their persistent id, so renaming keeps them in. A ship
// that no longer exists (destroyed, recovered, docked into another) drops out when the game saves. A ship is in one
// network at most.
//
// Version 1 (Phil's Networks 0.1) had one brightness for every network and an orbitLines setting per network: the
// brightness is copied into each network, orbitLines is no longer read, and the routes start at 100 % in their usual
// colours, so the map looks as it did.
//
// Carried over: a save made with DETweaks' own Networks map (DETweaks 1.5) has a DENetworks record instead. The
// first time this loads in such a save (no "version" yet), it copies the map switch and the networks from that
// record, which is left exactly as it was. KSP keeps a record whose mod is gone, so going back stays possible.
//
// While Phil's Networks isn't drawing (RemoteTech missing, or it stood aside for DETweaks' own map), the record is
// saved back exactly as it was loaded: nothing in it is lost or changed.

using System.Collections.Generic;
using UnityEngine;

namespace PhilsNetworks
{
    public class Network
    {
        public string Name = "New network";
        public int Colour;
        public int Brightness = 100;
        public bool Links = true;
        public readonly List<uint> Ships = new List<uint>();
    }

    // How one of the focused ship's routes is drawn: its colour (from NetworkMap.RoutePalette) and brightness.
    public class RouteLook
    {
        public readonly string Name;
        public readonly int DefaultColour;
        public int Colour, Brightness = 100;
        public RouteLook(string name, int colour) { Name = name; DefaultColour = Colour = colour; }
    }

    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.TRACKSTATION)]
    public class PhilsNetworksScenario : ScenarioModule
    {
        public const int Version = 2, MinBrightness = 20, MaxBrightness = 150, MaxRouteBrightness = 100;

        public static PhilsNetworksScenario Instance;
        public readonly List<Network> Networks = new List<Network>();
        public readonly RouteLook Science = new RouteLook("Science", 0), Control = new RouteLook("Control", 1);
        public bool Look = true;
        public Vector2? WindowPosition;

        // For the in-game check: networks copied from DETweaks' record at the last load (-1: none copied), and the
        // version of the record last loaded (0: none, or DETweaks' own).
        public static int Imported = -1, LoadedVersion;

        ConfigNode loaded;

        public override void OnAwake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public override void OnLoad(ConfigNode node)
        {
            loaded = node.CreateCopy();
            Networks.Clear();
            Imported = -1;
            LoadedVersion = 0;
            if (!node.HasValue("version"))
            {
                CarryOver();
                return;
            }
            node.TryGetValue("version", ref LoadedVersion);
            // Version 1's one brightness for all networks becomes each network's own.
            int all = 100;
            if (node.TryGetValue("brightness", ref all)) all = Mathf.Clamp(all, MinBrightness, MaxBrightness);
            ReadNetworks(node, all);
            foreach (ConfigNode r in node.GetNodes("ROUTE"))
            {
                RouteLook look = r.GetValue("name") == Science.Name ? Science : r.GetValue("name") == Control.Name ? Control : null;
                if (look == null) continue;
                r.TryGetValue("colour", ref look.Colour);
                r.TryGetValue("brightness", ref look.Brightness);
                if (look.Colour < 0 || look.Colour >= NetworkMap.RoutePalette.Length) look.Colour = look.DefaultColour;
                look.Brightness = Mathf.Clamp(look.Brightness, MinBrightness, MaxRouteBrightness);
            }
            float x = 0f, y = 0f;
            if (node.TryGetValue("windowX", ref x) && node.TryGetValue("windowY", ref y)) WindowPosition = new Vector2(x, y);
        }

        // A save with no record of this mod's yet (if KSP didn't hand it an empty one to load).
        void Start()
        {
            if (loaded == null)
            {
                loaded = new ConfigNode();
                Imported = -1;
                CarryOver();
            }
        }

        void CarryOver()
        {
            ConfigNode old = OldRecord();
            if (old == null) return;
            Networks.Clear();
            ReadNetworks(old, 100);
            Imported = Networks.Count;
            Debug.Log("[PhilsNetworks] Carried over " + Networks.Count + " network(s) from DETweaks' DENetworks record; that record is left as it was.");
        }

        // The record DETweaks' own Networks map kept in this save, if any.
        static ConfigNode OldRecord()
        {
            if (HighLogic.CurrentGame?.scenarios == null) return null;
            foreach (ProtoScenarioModule p in HighLogic.CurrentGame.scenarios)
                if (p != null && p.moduleName == "DENetworks") return p.GetData();
            return null;
        }

        // The networks; one without its own brightness (version 1, or DETweaks') gets `brightness`.
        void ReadNetworks(ConfigNode node, int brightness)
        {
            node.TryGetValue("networksLook", ref Look);
            var taken = new HashSet<uint>();
            foreach (ConfigNode n in node.GetNodes("NETWORK"))
            {
                var m = new Network { Name = Clean(n.GetValue("name")), Brightness = brightness };
                n.TryGetValue("colour", ref m.Colour);
                n.TryGetValue("brightness", ref m.Brightness);
                n.TryGetValue("linksInside", ref m.Links);
                if (m.Colour < 0 || m.Colour >= NetworkMap.Palette.Length) m.Colour = 0;
                m.Brightness = Mathf.Clamp(m.Brightness, MinBrightness, MaxBrightness);
                foreach (string s in n.GetValues("ship"))
                    if (uint.TryParse(s, out uint id) && taken.Add(id)) m.Ships.Add(id);
                Networks.Add(m);
            }
        }

        public override void OnSave(ConfigNode node)
        {
            if (!NetworksPatch.Patched)
            {
                if (loaded == null) return;
                foreach (ConfigNode.Value v in loaded.values)
                    if (v.name != "name" && v.name != "scene") node.AddValue(v.name, v.value);   // KSP writes those two itself
                foreach (ConfigNode n in loaded.nodes) node.AddNode(n.CreateCopy());
                return;
            }
            DropGone();
            node.AddValue("version", Version);
            node.AddValue("networksLook", Look);
            if (WindowPosition.HasValue)
            {
                node.AddValue("windowX", Mathf.Round(WindowPosition.Value.x));
                node.AddValue("windowY", Mathf.Round(WindowPosition.Value.y));
            }
            foreach (Network m in Networks)
            {
                ConfigNode n = node.AddNode("NETWORK");
                n.AddValue("name", Clean(m.Name));
                n.AddValue("colour", m.Colour);
                n.AddValue("brightness", m.Brightness);
                n.AddValue("linksInside", m.Links);
                foreach (uint id in m.Ships) n.AddValue("ship", id);
            }
            foreach (RouteLook look in new[] { Science, Control })
            {
                ConfigNode r = node.AddNode("ROUTE");
                r.AddValue("name", look.Name);
                r.AddValue("colour", look.Colour);
                r.AddValue("brightness", look.Brightness);
            }
        }

        // Ships that no longer exist leave their network.
        public void DropGone()
        {
            var have = new HashSet<uint>();
            if (FlightGlobals.Vessels != null)
                foreach (Vessel v in FlightGlobals.Vessels) if (v != null) have.Add(v.persistentId);
            if (HighLogic.CurrentGame?.flightState?.protoVessels != null)
                foreach (ProtoVessel pv in HighLogic.CurrentGame.flightState.protoVessels) if (pv != null) have.Add(pv.persistentId);
            if (have.Count == 0) return;
            foreach (Network m in Networks) m.Ships.RemoveAll(id => !have.Contains(id));
        }

        public Network NetworkOf(uint ship)
        {
            foreach (Network m in Networks) if (m.Ships.Contains(ship)) return m;
            return null;
        }

        // Puts a ship in a network (out of any other), or takes it out.
        public void SetMember(Network m, uint ship, bool member)
        {
            foreach (Network o in Networks) o.Ships.Remove(ship);
            if (member && m != null) m.Ships.Add(ship);
        }

        // A name the save file can hold: one line, no braces, no comment marks, at most 40 letters.
        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return "New network";
            name = name.Replace("{", "").Replace("}", "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (name.Contains("//")) name = name.Replace("//", "/");
            name = name.Trim();
            if (name.Length > 40) name = name.Substring(0, 40).Trim();
            return name.Length == 0 ? "New network" : name;
        }
    }
}
