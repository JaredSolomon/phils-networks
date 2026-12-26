using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PhilsNetworks
{
    // The symbols this mod draws for itself, and its toolbar icon. KSP's own graphics, the colors and
    // the font are in Skin.cs.
    static partial class Look
    {
        public static Texture2D Cross, ChevronRight, ChevronDown, Tick, Disc, Halo, ToolbarIcon;

        static bool ready;

        public static void Init()
        {
            if (ready && Window != null) return;
            ready = true;
            InitSkin();

            // Symbols, drawn at twice the size they're shown so they stay sharp at larger UI
            // scales. Coordinates run -1..1, y up.
            Cross = Glyph(32, p => Mathf.Min(Segment(p, new Vector2(-0.62f, -0.62f), new Vector2(0.62f, 0.62f)),
                                             Segment(p, new Vector2(-0.62f, 0.62f), new Vector2(0.62f, -0.62f))) - 0.12f);
            ChevronRight = Glyph(24, p => Mathf.Min(Segment(p, new Vector2(-0.25f, 0.55f), new Vector2(0.3f, 0)), Segment(p, new Vector2(0.3f, 0), new Vector2(-0.25f, -0.55f))) - 0.11f);
            ChevronDown = Glyph(24, p => Mathf.Min(Segment(p, new Vector2(-0.55f, 0.25f), new Vector2(0, -0.3f)), Segment(p, new Vector2(0, -0.3f), new Vector2(0.55f, 0.25f))) - 0.11f);
            Tick = Glyph(32, p => Mathf.Min(Segment(p, new Vector2(-0.5f, 0.02f), new Vector2(-0.14f, -0.36f)), Segment(p, new Vector2(-0.14f, -0.36f), new Vector2(0.52f, 0.36f))) - 0.13f);
            // A filled circle (colour dots, swatches, the slider's knob) and the ring round the chosen swatch.
            Disc = Glyph(48, p => p.magnitude - 0.96f);
            Halo = Glyph(64, p => Mathf.Abs(p.magnitude - 0.9375f) - 0.0625f);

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

        #region Drawing

        #endregion
    }
}
