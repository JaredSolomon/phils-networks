// Offline check of how Phil's Networks cuts a line to the screen and counts its dashes, outside KSP. It compiles the
// mod's own src/ScreenClip.cs and runs it the way NetworkMap.Flush does, on stretches that end far off screen, at
// infinity or at no number at all, and on hops past a camera (a pinhole camera stands in for Unity's). The old dash
// loop (0.1.1 to 0.2.0) is run beside it, stopped as soon as one more dash no longer moves it on: the freeze.
//
// Build and run (any C# compiler for .NET Framework, such as Visual Studio's Roslyn csc.exe):
//   csc -nologo -out:ClipCheck.exe Tests\Offline\ClipCheck.cs src\ScreenClip.cs
//   ClipCheck.exe
// It prints each case and ends with "N pass, M fail"; the exit code is the number failed.

using System;
using System.Diagnostics;
using PhilsNetworks;

static class ClipCheck
{
    const double Width = 2560, Height = 1440, Px = 2.0;          // a 1440p screen: the map's pixel scale is 2
    const double Dash = 7 * Px, Step = (7 + 6) * Px;             // the control route's dashes
    static int pass, fail;

    static void Check(bool ok, string what)
    {
        if (ok) pass++; else fail++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
    }

    struct Drawn
    {
        public ScreenClip.Cut Cut;
        public int Dashes;
        public double MinX, MaxX, MinY, MaxY, FirstS, Ms;
    }

    // What Flush does with a stretch from p to q: the cut, then each dash's two ends on screen.
    static Drawn Flush(double px, double py, double qx, double qy)
    {
        var sw = Stopwatch.StartNew();
        var d = new Drawn { MinX = double.MaxValue, MinY = double.MaxValue, MaxX = double.MinValue, MaxY = double.MinValue, FirstS = double.NaN };
        // NetworkMap hands ScreenClip floats (Unity's Vector2): do the same.
        d.Cut = ScreenClip.Stretch((float)px, (float)py, (float)qx, (float)qy, Width, Height,
            out double dx, out double dy, out double len, out double u0, out double u1);
        if (d.Cut == ScreenClip.Cut.OnScreen)
        {
            double from = u0 * len, to = u1 * len;
            int count = ScreenClip.Dashes(from, to, Step, out double first);
            for (int i = 0; i < count; i++)
                if (ScreenClip.Dash(i, first, Step, Dash, from, to, out double s, out double e))
                {
                    d.Dashes++;
                    if (double.IsNaN(d.FirstS)) d.FirstS = s;
                    foreach (double t in new[] { s / len, e / len })
                    {
                        double x = (float)((float)px + dx * t), y = (float)((float)py + dy * t);   // as At() makes them
                        d.MinX = Math.Min(d.MinX, x); d.MaxX = Math.Max(d.MaxX, x);
                        d.MinY = Math.Min(d.MinY, y); d.MaxY = Math.Max(d.MaxY, y);
                    }
                }
        }
        d.Ms = sw.Elapsed.TotalMilliseconds;
        return d;
    }

    // The old loop, `for (float s = 0f; s < len; s += step)`: how many dashes, or where it stops moving on.
    static string Old(double px, double py, double qx, double qy)
    {
        // As Unity's Vector2.magnitude did it, in floats.
        float fx = (float)qx - (float)px, fy = (float)qy - (float)py, len = (float)Math.Sqrt(fx * fx + fy * fy), step = (float)Step;
        if (float.IsNaN(len)) return "old loop: no dashes (length not a number)";
        long n = 0;
        for (float s = 0f; s < len; s += step)
        {
            n++;
            if (s + step == s) return $"old loop: STUCK at dash {n:N0}, s = {s:G4} px of {(float.IsInfinity(len) ? "infinity" : len.ToString("G4"))} (one more dash no longer moves it on)";
            if (n > 100000000) return "old loop: over 100,000,000 dashes";
        }
        return $"old loop: {n} dashes";
    }

    static bool OnScreen(Drawn d) => d.MinX >= -ScreenClip.Margin - 0.01 && d.MaxX <= Width + ScreenClip.Margin + 0.01
        && d.MinY >= -ScreenClip.Margin - 0.01 && d.MaxY <= Height + ScreenClip.Margin + 0.01;

    static string Show(Drawn d) => d.Cut != ScreenClip.Cut.OnScreen ? $"{d.Cut}, {d.Ms:0.000} ms"
        : $"{d.Dashes} dashes, x {d.MinX:0.#}..{d.MaxX:0.#}, y {d.MinY:0.#}..{d.MaxY:0.#}, {d.Ms:0.000} ms";

    // Far stretches: each must be quick, on screen only, and as many dashes as the screen holds at most.
    static void Far(string name, double px, double py, double qx, double qy, ScreenClip.Cut want)
    {
        Drawn d = Flush(px, py, qx, qy);
        Console.WriteLine($"  {name}: {Show(d)}; {Old(px, py, qx, qy)}");
        int most = (int)Math.Ceiling((Width + Height + 4 * ScreenClip.Margin) / Step) + 1;
        Check(d.Cut == want && d.Ms < 2.0 && (want != ScreenClip.Cut.OnScreen || d.Dashes > 0 && d.Dashes <= most && OnScreen(d)),
            $"{name}: {want}{(want == ScreenClip.Cut.OnScreen ? $", 1 to {most} dashes, all on screen" : "")}, under 2 ms");
    }

    // A pinhole camera at the origin looking along +z, as Unity's WorldToScreenPoint: x, y in pixels, z the depth.
    const double Focal = 1500;
    static double[] Project(double x, double y, double z) => new[] { Width / 2 + Focal * x / z, Height / 2 + Focal * y / z, z };

    // A hop from a to b cut into 48 pieces, as NetworkMap.Line does when an end is off screen; pieces with both ends in
    // front of the camera make up a run, and each run goes through Flush. (No planets here to hide any of it.)
    static void Hop(string name, double[] a, double[] b)
    {
        var sw = Stopwatch.StartNew();
        const int pieces = 48;
        var cut = new double[pieces + 1][];
        for (int i = 0; i <= pieces; i++)
        {
            double t = (double)i / pieces;
            // NetworkMap projects floats (Unity's Vector3): do the same.
            cut[i] = Array.ConvertAll(Project(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t), v => (double)(float)v);
        }
        int runs = 0, dashes = 0;
        double ms = 0.0;     // the new code's time: projecting, cutting into runs and each run's Flush (not the old loop beside it)
        bool allOnScreen = true;
        string said = "", old = "";
        int start = -1;
        for (int i = 0; i <= pieces; i++)
        {
            bool vis = i < pieces && cut[i][2] > 0 && cut[i + 1][2] > 0;
            if (vis && start < 0) start = i;
            if (!vis && start >= 0)
            {
                double[] p = cut[start], q = cut[i];
                Drawn d = Flush(p[0], p[1], q[0], q[1]);
                runs++;
                dashes += d.Dashes;
                if (d.Cut == ScreenClip.Cut.OnScreen && !OnScreen(d)) allOnScreen = false;
                said += $"; run {runs}, from ({p[0]:G3}, {p[1]:G3}) to ({q[0]:G3}, {q[1]:G3}): {Show(d)}";
                ms += sw.Elapsed.TotalMilliseconds;
                old += $"; run {runs}: {Old(p[0], p[1], q[0], q[1])}";
                sw.Restart();
                start = -1;
            }
        }
        ms += sw.Elapsed.TotalMilliseconds;
        Console.WriteLine($"  {name}: {runs} run(s), {dashes} dashes in all, {ms:0.000} ms{said}{old}");
        Check(ms < 2.0 && allOnScreen && dashes > 0, $"{name}: drawn on screen only, under 2 ms");
    }

    static int Main()
    {
        Console.WriteLine($"Screen {Width}x{Height}, dashes {Dash} px every {Step} px, margin {ScreenClip.Margin} px, at most {ScreenClip.MaxDashes} dashes a stretch");
        double cx = Width / 2, cy = Height / 2;

        // On screen, lines look as before: the same dashes as the old loop, in the same places.
        Drawn a = Flush(cx - 150, cy, cx + 150, cy);
        Console.WriteLine($"  on screen, 300 px: {Show(a)}; {Old(cx - 150, cy, cx + 150, cy)}");
        Check(a.Cut == ScreenClip.Cut.OnScreen && a.Dashes == 12 && a.MinX == cx - 150 && a.MaxX == cx + 150, "on screen, 300 px: 12 dashes end to end, as the old loop drew");
        Drawn b = Flush(100, 100, 1100, 900);
        Console.WriteLine($"  on screen, 1,280 px slanting: {Show(b)}; {Old(100, 100, 1100, 900)}");
        Check(b.Dashes == 50, "on screen, 1,280 px slanting: 50 dashes, as the old loop drew");
        // Cut at the left edge, the dashes left on screen sit where the uncut line's do: on its 26 px beat from -1000.
        Drawn c = Flush(-1000, cy, 500, cy);
        Console.WriteLine($"  from -1000 to 500 px (cut at the left): {Show(c)}, its first dash starts {c.FirstS} px along");
        Check(c.Dashes == 22 && Math.Abs(c.FirstS % Step) < 1e-9 && c.MaxX == 496, "cut at the screen's edge, the dashes keep their places");

        Console.WriteLine("Far off screen:");
        Far("to 1e9 px", cx, cy, cx + 1e9, cy, ScreenClip.Cut.OnScreen);
        Far("to 1e12 px", cx, cy, cx + 1e12, cy, ScreenClip.Cut.OnScreen);
        Far("to 1e12 px, slanting", cx, cy, cx + 1e12, cy - 6e11, ScreenClip.Cut.OnScreen);
        Far("to 1e30 px", cx, cy, cx + 1e30, cy, ScreenClip.Cut.OnScreen);
        Far("across, -1e12 to 1e12 px", -1e12, cy, 1e12, cy, ScreenClip.Cut.OnScreen);
        Far("up and down, -1e12 to 1e12 px", cx, -1e12, cx, 1e12, ScreenClip.Cut.OnScreen);
        Far("to +Infinity", cx, cy, double.PositiveInfinity, cy, ScreenClip.Cut.Skip);
        Far("from -Infinity", double.NegativeInfinity, cy, cx, cy, ScreenClip.Cut.Skip);
        Far("to not a number", cx, cy, double.NaN, double.NaN, ScreenClip.Cut.Skip);
        Far("both ends far off screen", 1e12, 1e12, 2e12, 1e12, ScreenClip.Cut.OffScreen);
        // Across the screen from the largest float to the other: a double can't find the screen in it, so it's left out.
        Far("across, largest float either side", -3.4e38, cy, 3.4e38, cy, ScreenClip.Cut.OffScreen);

        Console.WriteLine("Hops past the camera (48 pieces, as Line):");
        // Through the camera's plane: from 300 km in front to 300 km behind, 10 km to the side, its middle 1 mm in front.
        Hop("through the camera's plane", new[] { 10000.0, 0, 300000.001 }, new[] { 10000.0, 0, -299999.999 });
        // Across the view 1 m in front of the camera, from 100,000 km to one side to 100,000 km to the other.
        Hop("across, 1 m in front of the camera", new[] { 1e8, 0, 1.0 }, new[] { -1e8, 0, 1.0 });
        // The same, 1 mm in front.
        Hop("across, 1 mm in front of the camera", new[] { 1e8, 0, 0.001 }, new[] { -1e8, 0, 0.001 });

        Console.WriteLine($"{pass} pass, {fail} fail");
        return fail;
    }
}
