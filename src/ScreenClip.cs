using System;

namespace PhilsNetworks
{
    // Cutting a line to the screen and counting out its dashes: plain maths with no Unity in it, so the same code can
    // be run outside the game (Tests/Offline/ClipCheck.cs). A point just in front of the camera lands millions of
    // pixels away or at infinity; a line is only ever drawn as far as the screen (plus a margin), and its dashes are
    // counted, never stepped along it.
    public static class ScreenClip
    {
        // How far past the screen's edges a line is drawn, in pixels (more than its glow is wide).
        public const double Margin = 64.0;
        // The most dashes one stretch can have; cut to the screen, a stretch has a few hundred at most.
        public const int MaxDashes = 4000;

        public enum Cut
        {
            Skip,       // not drawn: an end that isn't a finite number, or under half a pixel long
            OffScreen,  // in view, but no part of it on screen
            OnScreen,   // its part from u0 to u1 (shares of p to q) is on screen
        }

        // The stretch from (px, py) to (qx, qy), on a screen width x height.
        public static Cut Stretch(double px, double py, double qx, double qy, double width, double height,
            out double dx, out double dy, out double len, out double u0, out double u1)
        {
            dx = qx - px;
            dy = qy - py;
            len = Math.Sqrt(dx * dx + dy * dy);
            u0 = 0.0;
            u1 = 1.0;
            if (!Finite(px) || !Finite(py) || !Finite(qx) || !Finite(qy) || !(len >= 0.5) || !Finite(len)) return Cut.Skip;
            bool on = Edge(-dx, px + Margin, ref u0, ref u1) && Edge(dx, width + Margin - px, ref u0, ref u1)
                && Edge(-dy, py + Margin, ref u0, ref u1) && Edge(dy, height + Margin - py, ref u0, ref u1) && u1 > u0;
            return on ? Cut.OnScreen : Cut.OffScreen;
        }

        // Dashes `step` apart along a line, numbered from its start, that fall between `from` and `to` along it:
        // the first one's number and how many (at most MaxDashes). Numbering from the line's start keeps each dash in
        // its place however the line is cut.
        public static int Dashes(double from, double to, double step, out double first)
        {
            first = Math.Floor(from / step);
            double n = Math.Ceiling(to / step - first);
            return n > 0.0 ? (int)Math.Min(MaxDashes, n) : 0;
        }

        // The i-th of those dashes, `on` long: from s to e along the line, false if none of it is between from and to.
        public static bool Dash(int i, double first, double step, double on, double from, double to, out double s, out double e)
        {
            s = (first + i) * step;
            e = Math.Min(s + on, to);
            s = Math.Max(s, from);
            return e > s;
        }

        static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        // One edge of the screen: the line runs `towards` it and starts `room` inside it (Liang-Barsky).
        static bool Edge(double towards, double room, ref double u0, ref double u1)
        {
            if (towards == 0.0) return room >= 0.0;
            double u = room / towards;
            if (towards < 0.0) { if (u > u1) return false; if (u > u0) u0 = u; }
            else { if (u < u0) return false; if (u < u1) u1 = u; }
            return true;
        }
    }
}
