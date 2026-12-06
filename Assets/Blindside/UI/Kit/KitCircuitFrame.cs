// A neon circuit frame round a panel (the tactical-cyber look: bright corner brackets, hexagon nodes wired to the edge, a light
// running round the border). Pure decoration ("DecoCircuitFrame", never takes a click), stretched over its parent `Outset` px
// outside it. One Graphic, drawn in OnPopulateMesh:
//   corners   an L bracket at each corner (Corner long, Thick wide) over a faint wide glow, its outer corner cut at 45°
//   nodes     two hexagon outlines (NodeR) — on the top edge at 28 %, on the bottom at 72 % — each on a short stub off the edge
//   edge      the whole border as a hairline (EdgeAlpha)
//   scan      a bright segment (ScanLen) running clockwise round the border, once every ScanPeriod
// Entrance (IntroTime): the brackets and the hairline draw out from the corners, the nodes blink on. ITimedEffect.Evaluate(t)
// poses it; Update advances an unscaled clock and redraws (VertexHelper: nothing allocated per frame).
using UnityEngine;
using UnityEngine.UI;

namespace Blindside.UI
{
    [AddComponentMenu("Blindside/UI/Kit Circuit Frame")]
    [RequireComponent(typeof(CanvasRenderer))]
    public class KitCircuitFrame : MaskableGraphic, ITimedEffect
    {
        public const float Corner = 18f, Thick = 2f, Glow = 7f, Cut = 5f, NodeR = 4f, Stub = 7f, ScanLen = 46f, ScanPeriod = 2.6f;
        public const float IntroTime = .4f, EdgeAlpha = .28f, GlowAlpha = .22f;
        public static readonly Color Neon = new Color32(0xff, 0x8a, 0x2a, 0xff);
        static readonly Color Hot = new Color32(0xff, 0xe2, 0xb8, 0xff);

        float clock;
        bool running;

        public float Duration => IntroTime;

        /// <summary>The frame round `parent` (`outset` px outside its edges), in `tint` (default: the neon orange); it draws itself in.</summary>
        public static KitCircuitFrame Create(RectTransform parent, float outset = 6f, Color? tint = null)
        {
            var rt = HudKit.NewRect("DecoCircuitFrame", parent);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(.5f, .5f);
            rt.offsetMin = new Vector2(-outset, -outset); rt.offsetMax = new Vector2(outset, outset);
            var f = rt.gameObject.AddComponent<KitCircuitFrame>();
            f.raycastTarget = false;
            f.color = tint ?? Neon;
            rt.gameObject.AddComponent<LintIgnoreOverlap>().reason = "a decoration drawn round its panel, just outside its edges";
            f.clock = 0f;
            f.running = Application.isPlaying;
            if (!f.running) f.clock = IntroTime;   // (previews: settled)
            return f;
        }

        public void Evaluate(float t) { clock = t; running = false; SetVerticesDirty(); }

        /// <summary>Draws itself in again (its panel's entrance).</summary>
        public void Restart()
        {
            clock = Application.isPlaying ? 0f : IntroTime;
            running = Application.isPlaying;
            SetVerticesDirty();
        }

        void Update()
        {
            if (!running) return;
            clock += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (r.width < 4f || r.height < 4f) return;
            bool reduce = UIMotionSettings.reduceMotion;
            float p = reduce ? 1f : UIEase.Tactical(Mathf.Clamp01(clock / IntroTime));
            Color c = color;

            // the hairline round the edge, drawn out from the corners
            var edge = new Color(c.r, c.g, c.b, c.a * EdgeAlpha * p);
            float hx = r.width * .5f * p, hy = r.height * .5f * p;
            Line(vh, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin + hx, r.yMax), 1f, edge);
            Line(vh, new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - hx, r.yMax), 1f, edge);
            Line(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + hx, r.yMin), 1f, edge);
            Line(vh, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax - hx, r.yMin), 1f, edge);
            Line(vh, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - hy), 1f, edge);
            Line(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMin + hy), 1f, edge);
            Line(vh, new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMax - hy), 1f, edge);
            Line(vh, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + hy), 1f, edge);

            // the corner brackets: a soft glow, then the bright core
            float len = Corner * p;
            var glow = new Color(c.r, c.g, c.b, c.a * GlowAlpha);
            for (int pass = 0; pass < 2; pass++)
            {
                float w = pass == 0 ? Glow : Thick;
                var col = pass == 0 ? glow : c;
                Bracket(vh, new Vector2(r.xMin, r.yMax), 1f, -1f, len, w, col);
                Bracket(vh, new Vector2(r.xMax, r.yMax), -1f, -1f, len, w, col);
                Bracket(vh, new Vector2(r.xMin, r.yMin), 1f, 1f, len, w, col);
                Bracket(vh, new Vector2(r.xMax, r.yMin), -1f, 1f, len, w, col);
            }

            // the nodes: blinking on as the frame lands, then steady
            bool nodesOn = reduce || clock >= IntroTime * .6f && !(clock < IntroTime && ((int)(clock * 30f) & 1) == 1);
            if (nodesOn)
            {
                Node(vh, new Vector2(r.xMin + r.width * .28f, r.yMax), 1f, c);
                Node(vh, new Vector2(r.xMin + r.width * .72f, r.yMin), -1f, c);
            }

            // the light running round the border
            if (!reduce && clock >= IntroTime)
            {
                float per = 2f * (r.width + r.height);
                float s0 = Mathf.Repeat((clock - IntroTime) / ScanPeriod, 1f) * per;
                Perimeter(vh, r, s0, ScanLen, 2f, Hot);
            }
        }

        // an L at corner `at`, its legs going (dx, 0) and (0, dy); the outer corner cut at 45°
        void Bracket(VertexHelper vh, Vector2 at, float dx, float dy, float len, float w, Color c)
        {
            if (len <= 0f) return;
            var h0 = at + new Vector2(dx * Cut, 0f); var h1 = at + new Vector2(dx * len, 0f);
            var v0 = at + new Vector2(0f, dy * Cut); var v1 = at + new Vector2(0f, dy * len);
            Line(vh, h0, h1, w, c);
            Line(vh, v0, v1, w, c);
            Line(vh, h0, v0, w, c);   // (the cut)
        }

        // a hexagon outline on a stub off the edge at `at` (`out`: +1 up, −1 down)
        void Node(VertexHelper vh, Vector2 at, float outDir, Color c)
        {
            var centre = at + new Vector2(0f, outDir * (Stub + NodeR));
            Line(vh, at, at + new Vector2(0f, outDir * Stub), 1.5f, c);
            for (int i = 0; i < 6; i++)
            {
                float a0 = Mathf.PI / 3f * i + Mathf.PI / 6f, a1 = a0 + Mathf.PI / 3f;
                Line(vh, centre + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * NodeR, centre + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * NodeR, 1.5f, c);
            }
        }

        // a segment of the border, `len` long from distance `s0` along it (clockwise from the top left), wrapping round the corners
        void Perimeter(VertexHelper vh, Rect r, float s0, float len, float w, Color c)
        {
            float per = 2f * (r.width + r.height);
            float s = s0, left = len;
            int guard = 0;
            while (left > .01f && guard++ < 6)
            {
                s = Mathf.Repeat(s, per);
                Vector2 a, dir; float room;
                if (s < r.width) { a = new Vector2(r.xMin + s, r.yMax); dir = Vector2.right; room = r.width - s; }
                else if (s < r.width + r.height) { a = new Vector2(r.xMax, r.yMax - (s - r.width)); dir = Vector2.down; room = r.width + r.height - s; }
                else if (s < 2f * r.width + r.height) { a = new Vector2(r.xMax - (s - r.width - r.height), r.yMin); dir = Vector2.left; room = 2f * r.width + r.height - s; }
                else { a = new Vector2(r.xMin, r.yMin + (s - 2f * r.width - r.height)); dir = Vector2.up; room = per - s; }
                float step = Mathf.Min(left, room);
                Line(vh, a, a + dir * step, w, c);
                s += step; left -= step;
            }
        }

        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float w, Color c)
        {
            var d = b - a;
            float l = d.magnitude;
            if (l < .01f) return;
            var n = new Vector2(-d.y, d.x) / l * (w * .5f);
            // (lengthened by half the width at both ends: the joins close)
            var e = d / l * (w * .5f);
            int i = vh.currentVertCount;
            vh.AddVert(a - e - n, c, Vector2.zero);
            vh.AddVert(a - e + n, c, Vector2.zero);
            vh.AddVert(b + e + n, c, Vector2.zero);
            vh.AddVert(b + e - n, c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
