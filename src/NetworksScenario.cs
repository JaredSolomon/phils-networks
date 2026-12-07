// Phil's Networks: the networks the map draws, kept in each save.
//
// SCENARIO { name = PhilsNetworksScenario
//   version = 1
//   networksLook = True       the map drawn as networks (False: RemoteTech's own lines, in this save)
//   brightness = 100          the network lines' brightness, in %: 20 to 150
//   windowX = ..  windowY = ..   where the window was left (absent until it's moved)
//   NETWORK { name = KEO  colour = 0  orbitLines = True  linksInside = True  ship = <persistent id> ... }
// }
// Ships are kept by their persistent id, so renaming keeps them in. A ship that no longer exists (destroyed,
// recovered, docked into another) drops out when the game saves. A ship is in one network at most.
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
        public bool Orbits = true, Links = true;
        public readonly List<uint> Ships = new List<uint>();
    }

    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.TRACKSTATION)]
    public class PhilsNetworksScenario : ScenarioModule
    {
        public const int Version = 1, MinBrightness = 20, MaxBrightness = 150;

        public static PhilsNetworksScenario Instance;
        public readonly List<Network> Networks = new List<Network>();
        public bool Look = true;
        public int Brightness = 100;
        public Vector2? WindowPosition;

        // For the in-game check: networks copied from DETweaks' record at the last load (-1: none copied).
        public static int Imported = -1;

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
            if (!node.HasValue("version"))
            {
                CarryOver();
                return;
            }
            ReadNetworks(node);
            int b = Brightness;
            if (node.TryGetValue("brightness", ref b)) Brightness = Mathf.Clamp(b, MinBrightness, MaxBrightness);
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
            ReadNetworks(old);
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

        void ReadNetworks(ConfigNode node)
        {
            node.TryGetValue("networksLook", ref Look);
            var taken = new HashSet<uint>();
            foreach (ConfigNode n in node.GetNodes("NETWORK"))
            {
                var m = new Network { Name = Clean(n.GetValue("name")) };
                n.TryGetValue("colour", ref m.Colour);
                n.TryGetValue("orbitLines", ref m.Orbits);
                n.TryGetValue("linksInside", ref m.Links);
                if (m.Colour < 0 || m.Colour >= NetworkMap.Palette.Length) m.Colour = 0;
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
            node.AddValue("brightness", Brightness);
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
                n.AddValue("orbitLines", m.Orbits);
                n.AddValue("linksInside", m.Links);
                foreach (uint id in m.Ships) n.AddValue("ship", id);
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
