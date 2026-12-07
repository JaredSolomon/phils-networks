// Phil's Networks: RemoteTech's network as the map needs it, read by name: its ships and ground stations, and the
// links between them. Read only; nothing here changes RemoteTech.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace PhilsNetworks
{
    public static class RemoteTechNet
    {
        public class Node
        {
            public Guid Id;
            public object Sat;
            public string Name;
            public bool Ground, Visible, Relay;
            public Vessel Vessel;
            public uint Pid;
            // This ship's switched-on dishes: what each is aimed at.
            public readonly List<Guid> DishTargets = new List<Guid>();
            // Worked out by the map each frame.
            public Vector3d Pos;
            public Vector3 Screen;
            public bool Shown;      // in front of the camera, not behind a planet
            public int Group;       // a network's index, Home for the ground stations, None
        }

        public class Link
        {
            public Node A, B;
            public bool Dish;
            public double Speed = -1.0;   // kB/s, the faster way, from DETweaks' fastest route; -1 if not known
            public double Weight;         // 0..1: the speed on a log scale (0.01 to 1000 kB/s), or the range to spare
            public double Distance;
        }

        public const int None = -1, Home = -2;

        static PropertyInfo coreInstance, coreNetwork, netGraph, netGround, satGuid, satName, satPosition, satVisible, satIsVessel,
            satVessel, satAntennas, antDish, antCanTarget, antTarget;
        static FieldInfo linkTarget, linkPort;
        static MethodInfo controlPath, maxRange;

        public static bool Find()
        {
            Type core = AccessTools.TypeByName("RemoteTech.RTCore");
            Type net = AccessTools.TypeByName("RemoteTech.NetworkManager");
            Type sat = AccessTools.TypeByName("RemoteTech.ISatellite");
            Type antenna = AccessTools.TypeByName("RemoteTech.IAntenna");
            Type link = AccessTools.TypeByName("RemoteTech.SimpleTypes.NetworkLink`1");
            Type api = AccessTools.TypeByName("RemoteTech.API.API");
            coreInstance = core == null ? null : AccessTools.Property(core, "Instance");
            coreNetwork = core == null ? null : AccessTools.Property(core, "Network");
            netGraph = net == null ? null : AccessTools.Property(net, "Graph");
            netGround = net == null ? null : AccessTools.Property(net, "GroundStations");
            satGuid = sat == null ? null : AccessTools.Property(sat, "Guid");
            satName = sat == null ? null : AccessTools.Property(sat, "Name");
            satPosition = sat == null ? null : AccessTools.Property(sat, "Position");
            satVisible = sat == null ? null : AccessTools.Property(sat, "Visible");
            satIsVessel = sat == null ? null : AccessTools.Property(sat, "isVessel");
            satVessel = sat == null ? null : AccessTools.Property(sat, "parentVessel");
            satAntennas = sat == null ? null : AccessTools.Property(sat, "Antennas");
            antDish = antenna == null ? null : AccessTools.Property(antenna, "Dish");
            antCanTarget = antenna == null ? null : AccessTools.Property(antenna, "CanTarget");
            antTarget = antenna == null ? null : AccessTools.Property(antenna, "Target");
            Type satLink = link == null || sat == null ? null : link.MakeGenericType(sat);
            linkTarget = satLink == null ? null : AccessTools.Field(satLink, "Target");
            linkPort = satLink == null ? null : AccessTools.Field(satLink, "Port");
            controlPath = api == null ? null : AccessTools.Method(api, "GetControlPath", new[] { typeof(Guid) });
            maxRange = api == null ? null : AccessTools.Method(api, "GetMaxRangeDistance", new[] { typeof(Guid), typeof(Guid) });
            object[] needed = { coreInstance, coreNetwork, netGraph, netGround, satGuid, satName, satPosition, satVisible, satIsVessel, satVessel,
                satAntennas, antDish, antCanTarget, antTarget, linkTarget, linkPort, controlPath, maxRange };
            return Array.IndexOf(needed, null) < 0 && satPosition.PropertyType == typeof(Vector3d);
        }

        public static readonly Dictionary<Guid, Node> Nodes = new Dictionary<Guid, Node>();
        public static readonly List<Link> Links = new List<Link>();
        public static float ReadAt = -1f;
        // Whether the last read had link speeds from DETweaks (else lines are weighted by range to spare).
        public static bool HadSpeeds;

        // Re-read at most every half second (RemoteTech refreshes its links in rotation, about once a second).
        public static void Refresh()
        {
            if (ReadAt >= 0f && Time.realtimeSinceStartup - ReadAt < 0.5f && Time.realtimeSinceStartup >= ReadAt) return;
            ReadAt = Time.realtimeSinceStartup;
            Nodes.Clear();
            Links.Clear();
            object core = coreInstance.GetValue(null, null);
            object network = core == null ? null : coreNetwork.GetValue(core, null);
            IDictionary graph = network == null ? null : netGraph.GetValue(network, null) as IDictionary;
            IDictionary stations = network == null ? null : netGround.GetValue(network, null) as IDictionary;
            if (graph == null) return;

            foreach (object s in (IEnumerable)network)
            {
                if (s == null) continue;
                var n = new Node { Id = (Guid)satGuid.GetValue(s, null), Sat = s, Name = (string)satName.GetValue(s, null) };
                n.Ground = stations != null && stations.Contains(n.Id);
                n.Visible = (bool)satVisible.GetValue(s, null);
                if (!n.Ground && (bool)satIsVessel.GetValue(s, null))
                {
                    n.Vessel = satVessel.GetValue(s, null) as Vessel;
                    if (n.Vessel == null) continue;
                    n.Pid = n.Vessel.persistentId;
                    n.Name = n.Vessel.vesselName;
                    n.Relay = n.Vessel.vesselType == VesselType.Relay;
                }
                if (satAntennas.GetValue(s, null) is IEnumerable antennas)
                    foreach (object a in antennas)
                        if (a != null && (bool)antCanTarget.GetValue(a, null) && (float)antDish.GetValue(a, null) > 0f)
                            n.DishTargets.Add((Guid)antTarget.GetValue(a, null));
                Nodes[n.Id] = n;
            }

            var pairs = new Dictionary<Guid, Dictionary<Guid, Link>>();
            bool speeds = Routes.Available;
            foreach (DictionaryEntry entry in graph)
            {
                if (!Nodes.TryGetValue((Guid)entry.Key, out Node a) || !(entry.Value is IList links)) continue;
                foreach (object l in links)
                {
                    object t = linkTarget.GetValue(l);
                    if (t == null || !Nodes.TryGetValue((Guid)satGuid.GetValue(t, null), out Node b) || b == a) continue;
                    Node lo = a.Id.CompareTo(b.Id) < 0 ? a : b, hi = lo == a ? b : a;
                    if (!pairs.TryGetValue(lo.Id, out Dictionary<Guid, Link> row)) pairs[lo.Id] = row = new Dictionary<Guid, Link>();
                    if (!row.TryGetValue(hi.Id, out Link k))
                    {
                        row[hi.Id] = k = new Link { A = lo, B = hi };
                        Links.Add(k);
                    }
                    if (linkPort.GetValue(l)?.ToString() == "Dish") k.Dish = true;
                    if (!speeds) continue;
                    if (Routes.LinkSpeed(a.Id, b.Id, out double rate)) k.Speed = Math.Max(k.Speed, rate * 1024.0);
                    else k.Speed = Math.Max(k.Speed, 0.0);
                }
            }
            speeds &= Routes.Available;   // still on: a failure while reading speeds turns them off for the session
            HadSpeeds = speeds;
            foreach (Link k in Links)
            {
                k.Distance = (Position(k.A) - Position(k.B)).magnitude;
                if (speeds && k.Speed >= 0.0) k.Weight = Shade(k.Speed);
                else
                {
                    double max = Math.Max((double)maxRange.Invoke(null, new object[] { k.A.Id, k.B.Id }), (double)maxRange.Invoke(null, new object[] { k.B.Id, k.A.Id }));
                    k.Speed = -1.0;
                    k.Weight = max > 0.0 ? Math.Max(0.0, Math.Min(1.0, 1.0 - k.Distance / max)) : 0.0;
                }
            }
        }

        // A speed in kB/s on the map's scale: 0.01 kB/s and slower = 0, 1000 kB/s and faster = 1.
        public static double Shade(double kBs) => Math.Max(0.0, Math.Min(1.0, (Math.Log10(Math.Max(kBs, 1e-4)) + 2.0) / 5.0));

        public static Vector3d Position(Node n) => (Vector3d)satPosition.GetValue(n.Sat, null);

        // RemoteTech's control route for a ship: the ships (and ground station) it goes through, or null.
        public static Guid[] ControlPath(Guid id) => controlPath.Invoke(null, new object[] { id }) as Guid[];
    }
}
