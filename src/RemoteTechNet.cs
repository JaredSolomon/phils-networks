// Phil's Networks: RemoteTech's network as the map needs it, read by name: its ships and ground stations, and the
// links between them. Read only; nothing here changes RemoteTech.
//
// RemoteTech's types are found by name at the main menu and read through compiled getters (no reflection calls,
// nothing boxed), at most every half second. Nodes and links are kept from read to read and reused, so a read makes
// next to no garbage. A ship whose RemoteTech data can't be read this moment (RemoteTech throws while a ship has no
// signal processor: while it's being made, packed or moved) is left out of that read only. That isn't an error.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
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
            public bool Broken;     // where it is couldn't be read this frame: left out of this frame
            public int Group;       // a network's index, Home for the ground stations, None
            internal int SeenAt;
        }

        public class Link
        {
            public Node A, B;
            public bool Dish;
            public double Speed = -1.0;   // kB/s, the faster way, from DETweaks' fastest route; -1 if not known
            public double Weight;         // 0..1: the speed on a log scale (0.01 to 1000 kB/s), or the range to spare
            public double Distance;
            internal int SeenAt;
        }

        public const int None = -1, Home = -2;

        static Func<object> getCore;
        static Func<object, object> getNetwork, getGraph, getStations, getVessel, getAntennas, getLinkTarget;
        static Func<object, Guid> getGuid, getAntennaTarget;
        static Func<object, string> getName;
        static Func<object, Vector3d> getPosition;
        static Func<object, bool> getVisible, getIsVessel, getCanTarget;
        static Func<object, float> getDish;
        static Func<object, int> getPort;
        static int dishPort;
        static Func<Guid, Guid, double> maxRange;
        static Func<Guid, Guid[]> controlPath;

        public static bool Find()
        {
            try
            {
                Type core = AccessTools.TypeByName("RemoteTech.RTCore");
                Type net = AccessTools.TypeByName("RemoteTech.NetworkManager");
                Type sat = AccessTools.TypeByName("RemoteTech.ISatellite");
                Type antenna = AccessTools.TypeByName("RemoteTech.IAntenna");
                Type link = AccessTools.TypeByName("RemoteTech.SimpleTypes.NetworkLink`1");
                Type api = AccessTools.TypeByName("RemoteTech.API.API");
                if (core == null || net == null || sat == null || antenna == null || link == null || api == null) return false;
                getCore = Static<object>(core, "Instance");
                getNetwork = Getter<object>(core, "Network");
                getGraph = Getter<object>(net, "Graph");
                getStations = Getter<object>(net, "GroundStations");
                getGuid = Getter<Guid>(sat, "Guid");
                getName = Getter<string>(sat, "Name");
                getPosition = Getter<Vector3d>(sat, "Position");
                getVisible = Getter<bool>(sat, "Visible");
                getIsVessel = Getter<bool>(sat, "isVessel");
                getVessel = Getter<object>(sat, "parentVessel");
                getAntennas = Getter<object>(sat, "Antennas");
                getDish = Getter<float>(antenna, "Dish");
                getCanTarget = Getter<bool>(antenna, "CanTarget");
                getAntennaTarget = Getter<Guid>(antenna, "Target");
                Type satLink = link.MakeGenericType(sat);
                FieldInfo port = AccessTools.Field(satLink, "Port");
                getLinkTarget = FieldGetter<object>(AccessTools.Field(satLink, "Target"));
                getPort = FieldGetter<int>(port);
                dishPort = Convert.ToInt32(Enum.Parse(port.FieldType, "Dish"));
                maxRange = (Func<Guid, Guid, double>)Delegate.CreateDelegate(typeof(Func<Guid, Guid, double>),
                    AccessTools.Method(api, "GetMaxRangeDistance", new[] { typeof(Guid), typeof(Guid) }));
                controlPath = (Func<Guid, Guid[]>)Delegate.CreateDelegate(typeof(Func<Guid, Guid[]>), AccessTools.Method(api, "GetControlPath", new[] { typeof(Guid) }));
                return true;
            }
            catch (Exception e)
            {
                Debug.Log("[PhilsNetworks] RemoteTech isn't as expected (" + e.GetType().Name + ": " + e.Message + ").");
                return false;
            }
        }

        // A compiled getter for a property: obj => ((Type)obj).Name, as T.
        static Func<object, T> Getter<T>(Type type, string name)
        {
            PropertyInfo p = AccessTools.Property(type, name) ?? throw new MissingMemberException(type.Name, name);
            ParameterExpression o = Expression.Parameter(typeof(object), "o");
            return Expression.Lambda<Func<object, T>>(As<T>(Expression.Property(Expression.Convert(o, type), p)), o).Compile();
        }

        static Func<T> Static<T>(Type type, string name)
        {
            PropertyInfo p = AccessTools.Property(type, name) ?? throw new MissingMemberException(type.Name, name);
            return Expression.Lambda<Func<T>>(As<T>(Expression.Property(null, p))).Compile();
        }

        static Func<object, T> FieldGetter<T>(FieldInfo f)
        {
            if (f == null) throw new MissingFieldException("NetworkLink", "Target/Port");
            ParameterExpression o = Expression.Parameter(typeof(object), "o");
            return Expression.Lambda<Func<object, T>>(As<T>(Expression.Field(Expression.Convert(o, f.DeclaringType), f)), o).Compile();
        }

        static Expression As<T>(Expression e) => e.Type == typeof(T) ? e : Expression.Convert(e, typeof(T));

        public static readonly Dictionary<Guid, Node> Nodes = new Dictionary<Guid, Node>();
        public static readonly List<Link> Links = new List<Link>();
        public static float ReadAt = -1f;
        // Whether the last read had link speeds from DETweaks (else lines are weighted by range to spare).
        public static bool HadSpeeds;
        // Reads so far: the map works out the focused ship's routes again when this changes.
        public static int Reads;
        // Ships (or links) left out because RemoteTech couldn't give their data that moment: for the in-game check.
        public static int Skipped;

        static readonly Dictionary<object, Node> nodeOfSat = new Dictionary<object, Node>(Same.Instance);
        static readonly Dictionary<Pair, Link> linkOf = new Dictionary<Pair, Link>();
        static readonly List<Guid> goneNodes = new List<Guid>();
        static readonly List<Pair> goneLinks = new List<Pair>();

        // Re-read at most every half second (RemoteTech refreshes its links in rotation, about once a second).
        public static void Refresh()
        {
            float now = Time.realtimeSinceStartup;
            if (ReadAt >= 0f && now - ReadAt < 0.5f && now >= ReadAt) return;
            ReadAt = now;
            Perf.Mark all = Perf.Start();
            object core = getCore();
            object network = core == null ? null : getNetwork(core);
            IDictionary graph = network == null ? null : getGraph(network) as IDictionary;
            IDictionary stations = network == null ? null : getStations(network) as IDictionary;
            int read = ++Reads;
            nodeOfSat.Clear();
            Links.Clear();
            if (graph == null)
            {
                Nodes.Clear();
                linkOf.Clear();
                return;
            }

            // Ships and ground stations, each read whole or not at all.
            Perf.Mark m = Perf.Start();
            foreach (object s in (IEnumerable)network)
            {
                if (s == null) continue;
                try { ReadNode(s, stations, read); }
                catch (Exception) { Skipped++; }
            }
            goneNodes.Clear();
            foreach (KeyValuePair<Guid, Node> kv in Nodes) if (kv.Value.SeenAt != read) goneNodes.Add(kv.Key);
            foreach (Guid g in goneNodes) Nodes.Remove(g);
            Perf.Stop(Perf.Ships, m);

            // Links, one per pair of ships, the faster way's speed from DETweaks when it's there.
            m = Perf.Start();
            bool speeds = Routes.Available;
            int failures = Routes.Failures;
            foreach (DictionaryEntry entry in graph)
            {
                if (!(entry.Value is IList links) || !Nodes.TryGetValue((Guid)entry.Key, out Node a)) continue;
                for (int i = 0; i < links.Count; i++)
                {
                    object l = links[i];
                    Node b = Target(l);
                    if (b == null || b == a) continue;
                    Node lo = a.Id.CompareTo(b.Id) < 0 ? a : b, hi = lo == a ? b : a;
                    var pair = new Pair(lo.Id, hi.Id);
                    if (!linkOf.TryGetValue(pair, out Link k)) linkOf[pair] = k = new Link();
                    if (k.SeenAt != read)
                    {
                        k.SeenAt = read;
                        k.A = lo;
                        k.B = hi;
                        k.Dish = false;
                        k.Speed = -1.0;
                        Links.Add(k);
                    }
                    if (getPort(l) == dishPort) k.Dish = true;
                    if (!speeds) continue;
                    long t = Perf.Ticks();
                    if (Routes.LinkSpeed(a.Id, b.Id, out double rate)) k.Speed = Math.Max(k.Speed, rate * 1024.0);
                    else k.Speed = Math.Max(k.Speed, 0.0);
                    Perf.SpeedCall(t);
                }
            }
            goneLinks.Clear();
            foreach (KeyValuePair<Pair, Link> kv in linkOf) if (kv.Value.SeenAt != read) goneLinks.Add(kv.Key);
            foreach (Pair p in goneLinks) linkOf.Remove(p);
            Perf.Stop(Perf.LinksRead, m);

            // Still on, and nothing failed this read (a failure: range to spare this time, speeds again next time).
            speeds &= Routes.Available && Routes.Failures == failures;
            HadSpeeds = speeds;
            m = Perf.Start();
            bool rangeOk = true;
            foreach (Link k in Links)
            {
                k.Distance = (k.A.Pos - k.B.Pos).magnitude;
                if (speeds && k.Speed >= 0.0) k.Weight = Shade(k.Speed);
                else
                {
                    double max = 0.0;
                    if (rangeOk)
                    {
                        // RemoteTech finds both ends by id among all its ships: one it can't read stops it for this read.
                        try { max = Math.Max(maxRange(k.A.Id, k.B.Id), maxRange(k.B.Id, k.A.Id)); }
                        catch (Exception) { rangeOk = false; Skipped++; }
                    }
                    k.Speed = -1.0;
                    k.Weight = max > 0.0 ? Math.Max(0.0, Math.Min(1.0, 1.0 - k.Distance / max)) : 0.0;
                }
            }
            Perf.Stop(Perf.Weights, m);
            Perf.Stop(Perf.Refresh, all);
        }

        static void ReadNode(object s, IDictionary stations, int read)
        {
            // Everything read before anything is kept, so a ship that throws halfway leaves nothing half-read.
            Guid id = getGuid(s);
            bool ground = stations != null && stations.Contains(id), visible = getVisible(s);
            Vessel vessel = null;
            string name = null;
            Vector3d pos;
            if (!ground && getIsVessel(s))
            {
                vessel = getVessel(s) as Vessel;
                if (vessel == null) return;
                pos = vessel.GetWorldPos3D();       // what RemoteTech's own Position gives, at double precision
            }
            else
            {
                name = getName(s);
                pos = getPosition(s);
            }
            if (!Nodes.TryGetValue(id, out Node n)) Nodes[id] = n = new Node { Id = id };
            n.SeenAt = -1;
            n.DishTargets.Clear();
            if (getAntennas(s) is IEnumerable antennas)
                foreach (object a in antennas)
                    if (a != null && getCanTarget(a) && getDish(a) > 0f) n.DishTargets.Add(getAntennaTarget(a));
            n.Sat = s;
            n.Ground = ground;
            n.Visible = visible;
            n.Vessel = vessel;
            n.Pid = vessel != null ? vessel.persistentId : 0u;
            n.Name = vessel != null ? vessel.vesselName : name;
            n.Relay = vessel != null && vessel.vesselType == VesselType.Relay;
            n.Pos = pos;
            n.Broken = false;
            n.SeenAt = read;
            nodeOfSat[s] = n;
        }

        // The ship or ground station a link of RemoteTech's goes to, if this read has it.
        static Node Target(object l)
        {
            try
            {
                object t = l == null ? null : getLinkTarget(l);
                if (t == null) return null;
                if (nodeOfSat.TryGetValue(t, out Node b) || Nodes.TryGetValue(getGuid(t), out b)) return b;
                return null;
            }
            catch (Exception)
            {
                Skipped++;
                return null;
            }
        }

        // A speed in kB/s on the map's scale: 0.01 kB/s and slower = 0, 1000 kB/s and faster = 1.
        public static double Shade(double kBs) => Math.Max(0.0, Math.Min(1.0, (Math.Log10(Math.Max(kBs, 1e-4)) + 2.0) / 5.0));

        // Where a ship or ground station is now. False if it can't be said this moment (the ship is gone, or RemoteTech
        // can't read it): it's left out of this frame.
        public static bool Where(Node n, out Vector3d pos)
        {
            if (n.Vessel != null)
            {
                pos = n.Vessel.GetWorldPos3D();
                return true;
            }
            if (n.Ground)
            {
                try
                {
                    pos = getPosition(n.Sat);
                    return true;
                }
                catch (Exception) { Skipped++; }
            }
            pos = default(Vector3d);
            return false;
        }

        // RemoteTech's control route for a ship: the ships (and ground station) it goes through, or null. RemoteTech
        // looks the ship up among all its ships, so one it can't read this moment makes this null for now.
        public static Guid[] ControlPath(Guid id)
        {
            try { return controlPath(id); }
            catch (Exception) { Skipped++; return null; }
        }

        struct Pair : IEquatable<Pair>
        {
            readonly Guid lo, hi;
            public Pair(Guid lo, Guid hi) { this.lo = lo; this.hi = hi; }
            public bool Equals(Pair o) => lo == o.lo && hi == o.hi;
            public override bool Equals(object o) => o is Pair p && Equals(p);
            public override int GetHashCode() => lo.GetHashCode() * 397 ^ hi.GetHashCode();
        }

        // RemoteTech's ships by object: their own Equals and GetHashCode read the ship's id, which throws while the ship
        // has no signal processor.
        sealed class Same : IEqualityComparer<object>
        {
            public static readonly Same Instance = new Same();
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
