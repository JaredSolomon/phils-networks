// Phil's Networks: how long the map's work takes and how much memory it asks for, for the in-game check. Off (and
// costing nothing) unless the check switches it on.

using System;
using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace PhilsNetworks
{
    public static class Perf
    {
        public static bool On;

        public class Tally
        {
            public readonly string Name;
            public int Count, BytesCount;
            public double Ms, MaxMs;
            public long Bytes;
            public Tally(string name) { Name = name; }
            public void Clear() { Count = BytesCount = 0; Ms = MaxMs = 0.0; Bytes = 0; }
            public override string ToString() => Count == 0 ? $"{Name}: none" :
                $"{Name}: {Count}x, {Ms / Count:0.000} ms each, slowest {MaxMs:0.000} ms" + (BytesCount == 0 ? "" : $", {Bytes / BytesCount} bytes each");
        }

        // RemoteTechNet.Refresh (at most every half second) and its parts; then each frame's drawing, without the read.
        public static readonly Tally Refresh = new Tally("read"), Ships = new Tally("  ships and antennas"), LinksRead = new Tally("  links"),
            Weights = new Tally("  distances and weights"), Draw = new Tally("drawing a frame"), Paths = new Tally("the focused ship's routes");
        // DETweaks' RoutesApi.LinkSpeed, called per link during a read: the first call after half a second redoes DETweaks'
        // whole route search (FastestRoute.Build), so the slowest call is about that search.
        public static int SpeedCalls;
        public static double SpeedMs, SlowestSpeedMs;

        public struct Mark { public long Ticks, Bytes; }

        public static Mark Start() => On ? new Mark { Ticks = Stopwatch.GetTimestamp(), Bytes = Allocated() } : default(Mark);

        public static void Stop(Tally t, Mark m)
        {
            if (!On) return;
            double ms = Ms(m.Ticks);
            t.Count++;
            t.Ms += ms;
            if (ms > t.MaxMs) t.MaxMs = ms;
            long b = Allocated() - m.Bytes;
            if (b >= 0) { t.Bytes += b; t.BytesCount++; }     // below 0: the garbage collector ran meanwhile
        }

        public static long Ticks() => On ? Stopwatch.GetTimestamp() : 0L;

        public static void SpeedCall(long ticks)
        {
            if (!On) return;
            double ms = Ms(ticks);
            SpeedCalls++;
            SpeedMs += ms;
            if (ms > SlowestSpeedMs) SlowestSpeedMs = ms;
        }

        static double Ms(long from) => (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;

        public static void Clear()
        {
            foreach (Tally t in new[] { Refresh, Ships, LinksRead, Weights, Draw, Paths }) t.Clear();
            SpeedCalls = 0;
            SpeedMs = SlowestSpeedMs = 0.0;
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            foreach (Tally t in new[] { Refresh, Ships, LinksRead, Weights }) sb.Append(t).Append("; ");
            sb.Append(SpeedCalls == 0 ? "  DETweaks' link speeds: none" :
                $"  DETweaks' link speeds: {SpeedCalls} calls, {SpeedMs:0.000} ms in all, slowest {SlowestSpeedMs:0.000} ms").Append("; ");
            sb.Append(Draw).Append("; ").Append(Paths).Append(" (bytes: ").Append(BytesHow).Append(')');
            return sb.ToString();
        }

        // Memory asked for: by this thread if Mono counts it, else the Mono heap's growth (coarser: it moves in blocks).
        static Func<long> allocated;
        public static string BytesHow = "";

        static long Allocated()
        {
            if (allocated == null)
            {
                allocated = () => GC.GetTotalMemory(false);
                BytesHow = "Mono heap growth, coarse";
                MethodInfo m = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (m != null)
                {
                    try
                    {
                        var f = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), m);
                        long a = f();
                        byte[] probe = new byte[4096];
                        if (f() - a >= probe.Length) { allocated = f; BytesHow = "allocated by this thread"; }
                    }
                    catch (Exception) { }
                }
            }
            return allocated();
        }
    }
}
