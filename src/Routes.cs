// Phil's Networks: what DETweaks knows about science routes, when it's installed.
//
// DETweaks (the Definitive Edition pack's plugin) works out the fastest route home for science and each link's speed.
// From version 1.6 it offers them through DETweaks.RoutesApi, a class of plain static methods:
//   bool Available()                                         its fastest-route setting is on
//   bool LinkSpeed(Guid from, Guid to, out double mbPerSec)  one link's speed, the faster way
//   Guid[] SciencePath(Guid ship)                            the route home after the ship: each stop, last = ground
// They're found once at the main menu, by name, and kept as typed delegates. Without DETweaks (or with an older one)
// the map still works: links are weighted by range to spare, and the focused ship shows only its control route.

using System;
using HarmonyLib;
using UnityEngine;

namespace PhilsNetworks
{
    public static class Routes
    {
        delegate bool SpeedFn(Guid from, Guid to, out double rate);

        static Func<bool> available;
        static SpeedFn speed;
        static Func<Guid, Guid[]> sciencePath;
        // A failure (as when RemoteTech can't read a ship that's being moved) skips DETweaks' answers that moment; ten in
        // a row, with no answer between, and they're left alone for the session.
        static int inARow;
        static bool failed => inARow >= 10;
        // Failures this session: RemoteTechNet.Refresh notices one during its read.
        public static int Failures { get; private set; }

        // DETweaks' routes were found.
        public static bool Bound { get; private set; }
        // For the in-game check: false acts as if DETweaks weren't installed.
        public static bool UseDETweaks = true;

        public static void Bind()
        {
            Type api = AccessTools.TypeByName("DETweaks.RoutesApi");
            if (api == null) return;
            try
            {
                available = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.Method(api, "Available", Type.EmptyTypes));
                speed = (SpeedFn)Delegate.CreateDelegate(typeof(SpeedFn), AccessTools.Method(api, "LinkSpeed", new[] { typeof(Guid), typeof(Guid), typeof(double).MakeByRefType() }));
                sciencePath = (Func<Guid, Guid[]>)Delegate.CreateDelegate(typeof(Func<Guid, Guid[]>), AccessTools.Method(api, "SciencePath", new[] { typeof(Guid) }));
                Bound = true;
            }
            catch (Exception e)
            {
                Debug.Log("[PhilsNetworks] DETweaks.RoutesApi is there but not as expected (" + e.GetType().Name + "), so link speeds and science routes aren't used.");
            }
        }

        // DETweaks' routes are on (its fastest-route setting) and haven't failed this session.
        public static bool Available
        {
            get
            {
                if (!Bound || !UseDETweaks || failed) return false;
                try { return available(); }
                catch (Exception e) { Fail(e); return false; }
            }
        }

        // One link's speed in MB/s, the faster way. False if not known.
        public static bool LinkSpeed(Guid from, Guid to, out double rate)
        {
            rate = 0.0;
            if (!Bound || !UseDETweaks || failed) return false;
            try
            {
                bool known = speed(from, to, out rate);
                inARow = 0;
                return known;
            }
            catch (Exception e) { Fail(e); return false; }
        }

        // The focused ship's science route home: each stop after the ship, the last a ground station. Null if none.
        public static Guid[] SciencePath(Guid ship)
        {
            if (!Bound || !UseDETweaks || failed) return null;
            try
            {
                Guid[] path = sciencePath(ship);
                inARow = 0;
                return path;
            }
            catch (Exception e) { Fail(e); return null; }
        }

        static void Fail(Exception e)
        {
            Failures++;
            inARow++;
            if (Failures <= 3)
                Debug.Log("[PhilsNetworks] DETweaks' routes failed this moment (" + e.GetType().Name + ": " + e.Message + "); links are weighted by range to spare until they answer again.");
            if (inARow == 10)
                Debug.Log("[PhilsNetworks] DETweaks' routes failed ten times in a row, so this session links are weighted by range to spare and science routes aren't shown.");
        }
    }
}
