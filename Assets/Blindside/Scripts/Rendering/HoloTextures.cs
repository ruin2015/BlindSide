// The holographic aiming textures (made once in code, kept for the run; no image files):
//   Chevron   a ">" pointing along +U with a soft glow round it — tiled along a line (LineRenderer, Tile) and scrolled, it flows
//   Band      a soft band across V (bright middle, clear edges) — a line's glow
//   Hex       a seamless grid of flat-topped hexagon outlines with a faint fill — the floor a move can reach
//   Sonar     a ring wave along U — the sight cone (mapped by distance, scrolled: rings travel out); Dash — the cone's dashed edge
//   FoeOuter / FoeInner   a hostile's floor marker (segmented turning arcs and ticks / a ring, inward chevrons, glass)
//   LockOn    the aim's lock frame (corner brackets, axis ticks, a dotted ring)
// Built with plain loops; nothing is drawn from UnityEngine.Random.
using UnityEngine;

namespace Blindside.Rendering
{
    public static class HoloTextures
    {
        static Texture2D chevron, band, hex, sonar, dash, foeOuter, foeInner, lockOn;

        public static Texture2D Chevron => chevron != null ? chevron : (chevron = MakeChevron());
        public static Texture2D Band => band != null ? band : (band = MakeBand());
        public static Texture2D Hex => hex != null ? hex : (hex = MakeHex());
        /// <summary>One period of the sight cone's sonar along U (repeat): a faint fill, a bright wavefront near the end and its glow
        /// trailing back toward the viewer. Mapped by distance from the viewer and scrolled, the rings travel outward.</summary>
        public static Texture2D Sonar => sonar != null ? sonar : (sonar = MakeSonar());
        /// <summary>A dash along U (repeat): the sight cone's edge, tiled and scrolled.</summary>
        public static Texture2D Dash => dash != null ? dash : (dash = MakeDash());
        /// <summary>A hostile's floor marker, outer layer (square, clamp; radius 1 = the edge): six arc segments and a ring of ticks.</summary>
        public static Texture2D FoeOuter => foeOuter != null ? foeOuter : (foeOuter = MakeFoeOuter());
        /// <summary>A hostile's floor marker, inner layer: a thin ring, three chevrons pointing in, a faint glass fill.</summary>
        public static Texture2D FoeInner => foeInner != null ? foeInner : (foeInner = MakeFoeInner());
        /// <summary>Scan lines for holographic UI glass (repeat): one bright row in four, the rest faint.</summary>
        public static Texture2D Scan => scan != null ? scan : (scan = MakeScan());
        static Texture2D scan;

        static Texture2D MakeScan()
        {
            const int W = 2, H = 4;
            var t = New(W, H, "HoloScan", TextureWrapMode.Repeat, TextureWrapMode.Repeat);
            t.filterMode = FilterMode.Point;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++) px[y * W + x] = new Color32(255, 255, 255, (byte)(y == 0 ? 255 : y == 1 ? 70 : 18));
            t.SetPixels32(px); t.Apply(false, false);
            return t;
        }

        /// <summary>The aim's lock frame: four corner brackets, tick marks on the axes and a dotted inner ring.</summary>
        public static Texture2D LockOn => lockOn != null ? lockOn : (lockOn = MakeLockOn());

        static Texture2D MakeSonar()
        {
            const int W = 128, H = 4;
            var t = New(W, H, "HoloSonar", TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            var px = new Color32[W * H];
            for (int x = 0; x < W; x++)
            {
                float u = (x + .5f) / W, d = .9f - u;
                float front = 1f - Smooth(0f, .03f, Mathf.Abs(d));
                float trail = d > 0f ? Mathf.Exp(-d * 6f) * .5f : Mathf.Exp(d * 50f) * .3f;
                float a = Mathf.Clamp01(.3f + .7f * Mathf.Max(front, trail));
                byte g = (byte)(255f * (.8f + .2f * front));
                for (int y = 0; y < H; y++) px[y * W + x] = new Color32(g, g, g, (byte)(255f * a));
            }
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        static Texture2D MakeDash()
        {
            const int W = 32, H = 4;
            var t = New(W, H, "HoloDash", TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            var px = new Color32[W * H];
            for (int x = 0; x < W; x++)
            {
                float u = (x + .5f) / W;
                float a = Smooth(0f, .06f, u) * (1f - Smooth(.52f, .6f, u));
                for (int y = 0; y < H; y++) px[y * W + x] = new Color32(255, 255, 255, (byte)(255f * a));
            }
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        // a band of width w round radius r0 (soft by `soft`), as 0..1
        static float RingAt(float r, float r0, float w, float soft) => 1f - Smooth(w * .5f, w * .5f + soft, Mathf.Abs(r - r0));

        delegate float Shape(float x, float y, float r, float ang);

        static Texture2D Square(string name, int n, Shape f)
        {
            var t = New(n, n, name, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = (x + .5f) / n * 2f - 1f, fy = (y + .5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(fx * fx + fy * fy), ang = Mathf.Atan2(fy, fx);
                    float a = Mathf.Clamp01(f(fx, fy, r, ang));
                    byte g = (byte)(255f * (.78f + .22f * a));
                    px[y * n + x] = new Color32(g, g, g, (byte)(255f * a));
                }
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        static Texture2D MakeFoeOuter() => Square("HoloFoeOuter", 256, (x, y, r, ang) =>
        {
            float turn = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f);
            // six arcs with gaps between them
            float seg = Mathf.Repeat(turn * 6f, 1f);
            float arcs = RingAt(r, .86f, .06f, .012f) * Smooth(.06f, .1f, seg) * (1f - Smooth(.9f, .94f, seg));
            // a tick every 10°, longer every 30°
            float tk = Mathf.Repeat(turn * 36f, 1f), tickW = Mathf.Min(tk, 1f - tk);
            bool major = Mathf.Repeat(turn * 12f + .02f, 1f) < .04f;
            float ticks = (1f - Smooth(.04f, .09f, tickW)) * (major ? RingAt(r, .96f, .07f, .01f) : RingAt(r, .965f, .035f, .01f) * .7f);
            float glow = Mathf.Exp(-Mathf.Pow((r - .86f) * 9f, 2f)) * .22f;
            return Mathf.Max(arcs, Mathf.Max(ticks, glow));
        });

        static Texture2D MakeFoeInner() => Square("HoloFoeInner", 256, (x, y, r, ang) =>
        {
            float ring = RingAt(r, .64f, .022f, .012f) * .9f;
            // glass: faint inside, brighter toward the ring, with fine scan lines
            float scan = .75f + .25f * Mathf.Sin(y * 90f);
            float glass = r < .64f ? (.05f + .16f * Smooth(.25f, .64f, r)) * scan : 0f;
            // three chevrons pointing in (at 90°, 210°, 330°), between the ring and the outer arcs
            float best = 0f;
            for (int i = 0; i < 3; i++)
            {
                float a0 = Mathf.PI * .5f + i * Mathf.PI * 2f / 3f;
                float ca = Mathf.Cos(a0), sa = Mathf.Sin(a0);
                float along = x * ca + y * sa, across = -x * sa + y * ca;   // (along: out from the centre)
                float spine = .69f + Mathf.Abs(across) * .9f;               // a "V" whose point faces the centre
                float d = Mathf.Abs(along - spine);
                float v = (1f - Smooth(.022f, .034f, d)) * (1f - Smooth(.12f, .14f, Mathf.Abs(across)));
                if (v > best) best = v;
            }
            return Mathf.Max(Mathf.Max(ring, glass), best);
        });

        static Texture2D MakeLockOn() => Square("HoloLockOn", 256, (x, y, r, ang) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            const float E = .74f, Arm = .26f, Wd = .045f;
            // corner brackets: the square's edge near each corner
            float hx = (1f - Smooth(Wd * .5f, Wd * .5f + .015f, Mathf.Abs(ax - E))) * (ay <= E + Wd * .5f && ay >= E - Arm ? 1f : 0f);
            float hy = (1f - Smooth(Wd * .5f, Wd * .5f + .015f, Mathf.Abs(ay - E))) * (ax <= E + Wd * .5f && ax >= E - Arm ? 1f : 0f);
            float brackets = Mathf.Max(hx, hy);
            // ticks on the axes, outside the square
            float tickX = (1f - Smooth(.012f, .025f, ay)) * (ax > .84f && ax < .98f ? 1f : 0f);
            float tickY = (1f - Smooth(.012f, .025f, ax)) * (ay > .84f && ay < .98f ? 1f : 0f);
            // a dotted inner ring (24 dots)
            float turn = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f) * 24f;
            float dot = Mathf.Abs(Mathf.Repeat(turn, 1f) - .5f);
            float dots = RingAt(r, .46f, .035f, .012f) * (1f - Smooth(.14f, .22f, dot)) * .85f;
            return Mathf.Max(brackets, Mathf.Max(Mathf.Max(tickX, tickY), dots));
        });

        static Texture2D New(int w, int h, string name, TextureWrapMode wrapU, TextureWrapMode wrapV)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, true)
            { name = name, wrapModeU = wrapU, wrapModeV = wrapV, filterMode = FilterMode.Bilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
        }

        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

        static Texture2D MakeChevron()
        {
            const int W = 64, H = 64;
            var t = New(W, H, "HoloChevron", TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / H;
                    // the chevron's spine: its tip at u .72 on the middle line, its arms back to u .32 at the edges
                    float spine = .72f - Mathf.Abs(v - .5f) * .8f;
                    float d = Mathf.Abs(u - spine);
                    float core = 1f - Smooth(.05f, .09f, d);
                    float glow = (1f - Smooth(.06f, .26f, d)) * .45f;
                    float edge = 1f - Smooth(.38f, .5f, Mathf.Abs(v - .5f));   // (clear at the line's sides)
                    float a = Mathf.Clamp01(Mathf.Max(core, glow) * edge);
                    float w = core;                                            // the core runs white-hot
                    byte g = (byte)(255f * (.75f + .25f * w));
                    px[y * W + x] = new Color32(g, g, g, (byte)(255f * a));
                }
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        static Texture2D MakeBand()
        {
            const int W = 4, H = 64;
            var t = New(W, H, "HoloBand", TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + .5f) / H, d = Mathf.Abs(v - .5f) * 2f;
                float a = Mathf.Exp(-d * d * 5f) * (1f - Smooth(.85f, 1f, d));
                float core = Mathf.Exp(-d * d * 60f);
                byte g = (byte)(255f * (.7f + .3f * core));
                for (int x = 0; x < W; x++) px[y * W + x] = new Color32(g, g, g, (byte)(255f * Mathf.Clamp01(a)));
            }
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        // flat-topped hexagons, circumradius A: centres every 1.5A across, √3·A down (odd columns half a row lower) — the tile is 3A × √3A
        static Texture2D MakeHex()
        {
            const int W = 128, H = 74;
            const float A = W / 3f;
            float rowH = H;   // (≈ √3·A)
            var t = New(W, H, "HoloHex", TextureWrapMode.Repeat, TextureWrapMode.Repeat);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float best = float.MaxValue;
                    // the nearest centre among the lattice round this pixel (the tile's own and its wrapped neighbours)
                    for (int ci = -1; ci <= 2; ci++)
                        for (int cj = -1; cj <= 1; cj++)
                        {
                            float cx = ci * 1.5f * A, cy = (cj + ((ci & 1) == 1 ? .5f : 0f)) * rowH;
                            float dx = Mathf.Abs(x + .5f - cx), dy = Mathf.Abs(y + .5f - cy);
                            float hd = Mathf.Max(dy, dx * .8660254f + dy * .5f);   // the flat-topped hexagon's own distance
                            if (hd < best) best = hd;
                        }
                    float edge = A * .8660254f;
                    float line = 1f - Smooth(1.2f, 2.6f, Mathf.Abs(edge - best));
                    float fill = .32f + .18f * Smooth(edge * .55f, edge, best);   // (brighter towards the edges: a cell's glass)
                    float a = Mathf.Clamp01(Mathf.Max(line, fill));
                    byte g = (byte)(255f * (.8f + .2f * line));
                    px[y * W + x] = new Color32(g, g, g, (byte)(255f * a));
                }
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }
    }
}
