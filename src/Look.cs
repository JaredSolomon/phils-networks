using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PhilsNetworks
{
    // The look Phil's mods share: flat dark panels, orange, Bahnschrift for names and
    // numbers and Segoe UI for text (both ship with Windows; other systems fall back to
    // their own sans-serif). Every box and symbol is drawn here in code, so the mod ships
    // no art but its toolbar icon. Made once and kept for the whole session.
    static class Look
    {
        public static readonly Color Void = Hex(0x090c13), Panel = Hex(0x111725), Panel2 = Hex(0x171f31), Panel3 = Hex(0x1e2840),
            Hero = Hex(0x141b2b), Line = Hex(0x263049), Line2 = Hex(0x334063),
            Ink = Hex(0xe8ecf5), Ink2 = Hex(0x9ba7c0), Ink3 = Hex(0x66718b),
            Amber = Hex(0xffa62b), AmberInk = Hex(0x2a1700), Warn = Hex(0xffcf5a);

        public static readonly Color AmberLine = Color.Lerp(Panel, Amber, 0.45f);
        public static readonly Color AmberHover = Color.Lerp(Amber, Color.white, 0.12f);

        public static Color Fade(Color c, float alpha) { c.a *= alpha; return c; }
        public static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static Font Display, Body;
        public static Texture2D Cross, Plus, ChevronRight, ChevronDown, Tick, Disc, Halo, Logo, ToolbarIcon;

        static bool ready;
        static readonly Dictionary<string, Sprite> rounds = new Dictionary<string, Sprite>();

        public static void Init()
        {
            if (ready) return;
            ready = true;
            Display = OsFont("Bahnschrift", "Segoe UI", "Helvetica Neue", "Arial", "Liberation Sans", "DejaVu Sans");
            Body = OsFont("Segoe UI", "Helvetica Neue", "Arial", "Liberation Sans", "DejaVu Sans");

            // Symbols, drawn at twice the size they're shown so they stay sharp at larger UI
            // scales. Coordinates run -1..1, y up.
            Cross = Glyph(32, p => Mathf.Min(Segment(p, new Vector2(-0.62f, -0.62f), new Vector2(0.62f, 0.62f)),
                                             Segment(p, new Vector2(-0.62f, 0.62f), new Vector2(0.62f, -0.62f))) - 0.12f);
            Plus = Glyph(24, p => Mathf.Min(Segment(p, new Vector2(-0.6f, 0), new Vector2(0.6f, 0)), Segment(p, new Vector2(0, -0.6f), new Vector2(0, 0.6f))) - 0.12f);
            ChevronRight = Glyph(24, p => Mathf.Min(Segment(p, new Vector2(-0.25f, 0.55f), new Vector2(0.3f, 0)), Segment(p, new Vector2(0.3f, 0), new Vector2(-0.25f, -0.55f))) - 0.11f);
            ChevronDown = Glyph(24, p => Mathf.Min(Segment(p, new Vector2(-0.55f, 0.25f), new Vector2(0, -0.3f)), Segment(p, new Vector2(0, -0.3f), new Vector2(0.55f, 0.25f))) - 0.11f);
            Tick = Glyph(32, p => Mathf.Min(Segment(p, new Vector2(-0.5f, 0.02f), new Vector2(-0.14f, -0.36f)), Segment(p, new Vector2(-0.14f, -0.36f), new Vector2(0.52f, 0.36f))) - 0.13f);
            // A filled circle (colour dots, swatches, the slider's knob) and the ring round the chosen swatch.
            Disc = Glyph(48, p => p.magnitude - 0.96f);
            Halo = Glyph(64, p => Mathf.Abs(p.magnitude - 0.9375f) - 0.0625f);

            // The window's title-bar mark: the toolbar icon's symbol, three relays linked round an orbit.
            Logo = Glyph(48, RelayRing);
            // The toolbar button: the look Phil's mods share (a small rocket P and the orange relay
            // ring), from Textures/ToolbarIcon.png. Read straight from the file, not through KSP's
            // texture loader, so it isn't compressed. The orange symbol alone stands in if the file is missing.
            ToolbarIcon = IconFile("Textures/ToolbarIcon.png") ?? Glyph(76, RelayRing);
        }

        // The relay ring, as in art/ToolbarIcon.svg: a ring of radius 6.8, a triangle across it and a
        // dot at each corner, in a box 19 wide.
        static float RelayRing(Vector2 p)
        {
            const float s = 1f / 9.5f;
            Vector2 a = new Vector2(0, 6.8f * s), b = new Vector2(5.889f * s, -3.4f * s), c = new Vector2(-5.889f * s, -3.4f * s);
            float ring = Mathf.Abs(p.magnitude - 6.8f * s) - 0.8f * s;
            float tri = Mathf.Min(Segment(p, a, b), Mathf.Min(Segment(p, b, c), Segment(p, c, a))) - 0.65f * s;
            float dots = Mathf.Min(Circle(p, a, 2.2f * s), Mathf.Min(Circle(p, b, 2.2f * s), Circle(p, c, 2.2f * s)));
            return Mathf.Min(ring, Mathf.Min(tri, dots));
        }

        // A picture shipped in the mod's folder, full quality (no compression, no mipmaps).
        static Texture2D IconFile(string path)
        {
            string file = System.IO.Path.Combine(KSPUtil.ApplicationRootPath, "GameData/PhilsNetworks/" + path);
            try
            {
                if (!System.IO.File.Exists(file)) return null;
                var t = new Texture2D(2, 2, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                if (ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(file), true)) return t;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PhilsNetworks] Couldn't read {path}: {e.Message}");
            }
            return null;
        }

        // A rounded rectangle with a 1-pixel border, as a nine-sliced sprite.
        public static Sprite Round(Color fill, Color border, int radius)
        {
            string key = ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + radius;
            if (rounds.TryGetValue(key, out Sprite s) && s != null) return s;
            int size = 2 * radius + 3;
            Texture2D t = Make(size, size, (x, y) =>
            {
                float d = RoundDistance(x, y, size, radius);
                Color c = Color.Lerp(fill, border, Mathf.Clamp01(d + 1.5f));
                c.a *= Mathf.Clamp01(0.5f - d);
                return c;
            });
            float b = radius + 1;
            s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.hideFlags = HideFlags.HideAndDontSave;
            return rounds[key] = s;
        }

        #region Drawing

        static Font OsFont(params string[] names)
        {
            try
            {
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                string[] have = names.Where(installed.Contains).ToArray();
                if (have.Length > 0)
                {
                    Font f = Font.CreateDynamicFontFromOSFont(have, 14);
                    if (f != null)
                    {
                        f.hideFlags = HideFlags.HideAndDontSave;
                        return f;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PhilsNetworks] System fonts unavailable: {e.Message}");
            }
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        static Texture2D Make(int w, int h, Func<int, int, Color> pixel)
        {
            var t = new Texture2D(w, h, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        // Signed distance from a pixel centre to a rounded rectangle filling the texture.
        static float RoundDistance(int x, int y, int size, float radius)
        {
            float half = size / 2f;
            float qx = Mathf.Abs(x + 0.5f - half) - (half - radius), qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
            float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
        }

        // A white symbol on transparent, from a signed distance function in -1..1.
        static Texture2D Glyph(int size, Func<Vector2, float> distance)
        {
            float pixel = 2f / size;
            return Make(size, size, (x, y) =>
            {
                var p = new Vector2((x + 0.5f) * pixel - 1, (y + 0.5f) * pixel - 1);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - distance(p) / pixel));
            });
        }

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + t * ab)).magnitude;
        }

        #endregion
    }
}
