// Phil's Networks: networks the window suggests, from the ships marked Relay, and the words it uses for orbits.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PhilsNetworks
{
    public class Suggestion
    {
        public string Why;
        public readonly List<RemoteTechNet.Node> Ships = new List<RemoteTechNet.Node>();
        public string Name => Suggestions.SuggestedName(Ships.Select(s => s.Name).ToList());
    }

    public static class Suggestions
    {
        static readonly Regex Numeral = new Regex(@"^(#?\d+|[IVXL]+)$");
        static readonly Regex TrailingNumerals = new Regex(@"(\s+(#?\d+|[IVXL]+))+$");

        // From the ships marked Relay: dishes aimed at each other (both ways), a shared orbit, a shared name.
        public static List<Suggestion> Find()
        {
            var relays = RemoteTechNet.Nodes.Values.Where(n => n.Relay && n.Vessel != null).OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList();
            var found = new List<Suggestion>();
            var seen = new HashSet<string>();
            void Push(string why, List<RemoteTechNet.Node> ships)
            {
                if (ships.Count < 2) return;
                string key = string.Join(",", ships.Select(s => s.Pid.ToString()).OrderBy(s => s).ToArray());
                if (!seen.Add(key)) return;
                var s2 = new Suggestion { Why = why };
                s2.Ships.AddRange(ships);
                found.Add(s2);
            }
            bool Aims(RemoteTechNet.Node a, RemoteTechNet.Node b) => a.DishTargets.Contains(b.Id);

            var left = new HashSet<RemoteTechNet.Node>(relays);
            foreach (RemoteTechNet.Node s in relays)
            {
                if (!left.Remove(s)) continue;
                var group = new List<RemoteTechNet.Node>();
                var stack = new Stack<RemoteTechNet.Node>();
                stack.Push(s);
                while (stack.Count > 0)
                {
                    RemoteTechNet.Node x = stack.Pop();
                    group.Add(x);
                    foreach (RemoteTechNet.Node o in relays)
                        if (left.Contains(o) && Aims(x, o) && Aims(o, x)) { left.Remove(o); stack.Push(o); }
                }
                Push("Dishes aimed at each other", group.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList());
            }

            var orbits = new Dictionary<string, List<RemoteTechNet.Node>>();
            foreach (RemoteTechNet.Node s in relays)
            {
                Orbit o = s.Vessel.orbit;
                if (s.Vessel.LandedOrSplashed || o == null || o.referenceBody == null || o.eccentricity >= 1.0) continue;
                string key = o.referenceBody.bodyName + (Stationary(o) ? "geo" : Math.Round(o.semiMajorAxis / 50000.0) + (o.inclination > 45.0 && o.inclination < 135.0 ? "p" : "e"));
                if (!orbits.TryGetValue(key, out List<RemoteTechNet.Node> l)) orbits[key] = l = new List<RemoteTechNet.Node>();
                l.Add(s);
            }
            foreach (List<RemoteTechNet.Node> l in orbits.Values) Push("Share one orbit (" + OrbitText(l[0].Vessel) + ")", l);

            var stems = new Dictionary<string, List<RemoteTechNet.Node>>();
            foreach (RemoteTechNet.Node s in relays)
            {
                string key = TrailingNumerals.Replace(s.Name.Trim(), "");
                if (!stems.TryGetValue(key, out List<RemoteTechNet.Node> l)) stems[key] = l = new List<RemoteTechNet.Node>();
                l.Add(s);
            }
            foreach (KeyValuePair<string, List<RemoteTechNet.Node>> kv in stems) Push("Share a name (\"" + kv.Key + "\")", kv.Value);
            return found;
        }

        // The words every ship's name has, numbers left out: "Signal I" and "Signal II" make "Signal".
        public static string SuggestedName(List<string> names)
        {
            if (names.Count == 0) return "New network";
            List<string>[] words = names.Select(n => n.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Where(w => !Numeral.IsMatch(w)).ToList()).ToArray();
            string common = string.Join(" ", words[0].Where(w => words.All(l => l.Contains(w))).ToArray());
            return common.Length == 0 ? "New network" : PhilsNetworksScenario.Clean(common);
        }

        // The first colour no network has yet.
        public static int FreeColour(PhilsNetworksScenario sc)
        {
            for (int i = 0; i < NetworkMap.Palette.Length; i++)
                if (!sc.Networks.Any(n => n.Colour == i)) return i;
            return sc.Networks.Count % NetworkMap.Palette.Length;
        }

        // A network from a suggestion, as its "Make network" button does. Its ships leave any other network.
        public static Network Make(PhilsNetworksScenario sc, Suggestion s)
        {
            var m = new Network { Name = s.Name, Colour = FreeColour(sc) };
            sc.Networks.Add(m);
            foreach (RemoteTechNet.Node n in s.Ships) sc.SetMember(m, n.Pid, true);
            return m;
        }

        // The network a suggestion already is, if any.
        public static Network Already(PhilsNetworksScenario sc, Suggestion s)
        {
            foreach (Network m in sc.Networks)
                if (m.Ships.Count == s.Ships.Count && s.Ships.All(n => m.Ships.Contains(n.Pid))) return m;
            return null;
        }

        static bool Stationary(Orbit o) => o.eccentricity <= 0.01 && o.inclination <= 5.0 && StationaryHeight(o);

        static bool StationaryHeight(Orbit o)
        {
            CelestialBody b = o.referenceBody;
            if (b.rotationPeriod <= 0.0) return false;
            double r = Math.Pow(b.gravParameter * Math.Pow(b.rotationPeriod / (2.0 * Math.PI), 2.0), 1.0 / 3.0);
            return Math.Abs(o.semiMajorAxis - r) < Math.Max(5000.0, r * 0.002);
        }

        // "Kerbin, keostationary, equatorial", "Mun, 500 km, polar", ...
        public static string OrbitText(Vessel v)
        {
            if (v == null) return "";
            if (v.LandedOrSplashed) return v.mainBody.bodyName + ", on the ground";
            Orbit o = v.orbit;
            if (o == null || o.referenceBody == null) return "";
            string body = o.referenceBody.bodyName;
            if (o.eccentricity >= 1.0) return body + ", escaping";
            if (o.eccentricity > 0.3) return body + ", long orbit";
            string tilt = o.inclination < 5.0 || o.inclination > 175.0 ? "equatorial" : Math.Abs(o.inclination - 90.0) < 10.0 ? "polar" : "tilted " + Math.Round(o.inclination) + "°";
            string stationary = o.referenceBody.isHomeWorld ? "keostationary" : "stationary";
            if (Stationary(o)) return body + ", " + stationary + ", " + tilt;
            if (StationaryHeight(o)) return body + ", " + stationary + " height, " + tilt;
            return body + ", " + Km(o.semiMajorAxis - o.referenceBody.Radius) + ", " + tilt;
        }

        static string Km(double m) => Math.Round(m / 1000.0).ToString("#,0") + " km";
    }
}
