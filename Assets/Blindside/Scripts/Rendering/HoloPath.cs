// The holographic line on the floor for the player's aiming (PlayerSelectionController), two looks:
//   Move   the path being drawn: a soft amber glow band under a stream of gold chevrons flowing toward its end, and at the end a
//          hexagon marker turning slowly with an arrow in it pointing the way the path arrives (a ring pulsing out under it)
//   Fire   the line of fire: a blade of red-orange light — thin at the shooter, widening toward the end — under chevrons racing to
//          the target; `hot` (an enemy in the line) runs it faster and brighter
// Each is a pair of LineRenderers laid flat (TransformZ, the object turned to face up), additive, textured with HoloTextures (Tile
// along the length) and scrolled on the unscaled clock. Points are set only when the line changes; per frame only the texture
// offsets, the marker's turn and a colour move (no allocation).
using System.Collections.Generic;
using UnityEngine;

namespace Blindside.Rendering
{
    public class HoloPath : MonoBehaviour
    {
        public enum Style { Move, Fire }

        // looks
        // the move path is gold (the selection ring's and the path label's colour), apart from the cyan reach floor and the lime sight
        static readonly Color MoveCore = new Color(1f, .9f, .55f, 1f), MoveGlow = new Color(1f, .6f, .1f, .55f);
        static readonly Color FireCore = new Color(1f, .62f, .32f, 1f), FireGlow = new Color(1f, .16f, .2f, .65f);
        static readonly Color FireHotCore = new Color(1f, .85f, .6f, 1f);
        public const float MoveWidth = .2f, MoveGlowWidth = .5f, ChevronLen = .42f, MoveSpeed = 1.4f;
        public const float FireTip = .06f, FireEnd = .36f, FireGlowScale = 2.6f, FireSpeed = 3.2f, FireHotSpeed = 5.5f;
        public const float MarkerR = .34f, MarkerSpin = 40f, PulseTime = 1.1f;
        const int MaxPoints = 512;

        Style style;
        LineRenderer core, glow;
        Material coreMat, glowMat, markMat;
        Transform marker, pulse, hexSpin, arrowTurn;
        Material pulseMat;
        float clock, scroll;
        bool hot;
        int count;

        /// <summary>A line of `style` under `parent` (hidden until points are given).</summary>
        public static HoloPath Create(Transform parent, Style style)
        {
            var go = new GameObject(style == Style.Move ? "HoloPath" : "HoloAim");
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HoloPath>();
            h.style = style;
            h.Build();
            go.SetActive(false);
            return h;
        }

        // ---- API ----
        /// <summary>The path through grid points `pts` at height `y` (Move); hidden with fewer than two.</summary>
        public void SetPath(IList<Vector2> pts, float y)
        {
            if (pts == null || pts.Count < 2) { gameObject.SetActive(false); return; }
            int n = Mathf.Min(pts.Count, MaxPoints);
            Lay(core, pts, n, y); Lay(glow, pts, n, y);
            count = n;
            if (marker != null)
            {
                var end = pts[n - 1]; var before = pts[Mathf.Max(0, n - 4)];
                marker.position = GridSpace.GridToWorld(end.x, end.y, y + .005f);
                float ang = Mathf.Atan2(end.y - before.y, end.x - before.x);
                // the arrow along the way the path comes in (grid +y is world −z: a turn of +ang about Y takes +x there)
                arrowTurn.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);
            }
            if (!gameObject.activeSelf) { gameObject.SetActive(true); clock = 0f; }
        }

        /// <summary>The straight line a → b (grid) at height `y` (Fire).</summary>
        public void SetLine(Vector2 a, Vector2 b, float y)
        {
            core.positionCount = 2; glow.positionCount = 2;
            var pa = GridSpace.GridToWorld(a.x, a.y, y); var pb = GridSpace.GridToWorld(b.x, b.y, y);
            core.SetPosition(0, pa); core.SetPosition(1, pb);
            glow.SetPosition(0, pa); glow.SetPosition(1, pb + Vector3.up * -.002f);
            count = 2;
            if (!gameObject.activeSelf) { gameObject.SetActive(true); clock = 0f; }
        }

        /// <summary>An enemy in the line of fire: faster, hotter.</summary>
        public void SetHot(bool on) => hot = on;

        public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }

        static void Lay(LineRenderer lr, IList<Vector2> pts, int n, float y)
        {
            lr.positionCount = n;
            for (int i = 0; i < n; i++) lr.SetPosition(i, GridSpace.GridToWorld(pts[i].x, pts[i].y, y));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            clock += dt;
            bool reduce = Blindside.UI.UIMotionSettings.reduceMotion;
            float speed = style == Style.Move ? MoveSpeed : hot ? FireHotSpeed : FireSpeed;
            if (!reduce) scroll = Mathf.Repeat(scroll + speed * dt, 1000f);
            // chevrons flow toward the end (the texture slides back along U)
            coreMat.SetTextureOffset(BaseMap, new Vector2(-scroll, 0f));
            if (style == Style.Fire)
            {
                var c = hot ? FireHotCore : FireCore;
                float flick = reduce ? 1f : .85f + .15f * Mathf.Sin(clock * 38f);
                coreMat.SetColor(BaseColor, new Color(c.r, c.g, c.b, c.a * flick));
                glowMat.SetColor(BaseColor, new Color(FireGlow.r, FireGlow.g, FireGlow.b, FireGlow.a * (hot ? 1f : .75f)));
            }
            if (marker != null)
            {
                if (!reduce) hexSpin.localRotation = Quaternion.Euler(0f, clock * MarkerSpin, 0f);
                float p = (clock % PulseTime) / PulseTime;
                float s = MarkerR * (1f + p * 1.1f);
                pulse.localScale = new Vector3(s, s, s);
                pulseMat.SetColor(BaseColor, new Color(MoveGlow.r, MoveGlow.g, MoveGlow.b, (1f - p) * .7f));
            }
        }

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor");

        // ---- build ----
        void Build()
        {
            bool move = style == Style.Move;
            glowMat = Mat(HoloTextures.Band, move ? MoveGlow : FireGlow);
            coreMat = Mat(HoloTextures.Chevron, move ? MoveCore : FireCore);
            glow = Line("Glow", glowMat, LineTextureMode.Stretch);
            core = Line("Chevrons", coreMat, LineTextureMode.Tile);
            core.textureScale = new Vector2(1f / ChevronLen, 1f);
            if (move)
            {
                glow.widthMultiplier = MoveGlowWidth;
                core.widthMultiplier = MoveWidth;
            }
            else
            {
                // the blade: a hair at the muzzle, widening to the end, a point at the very tip
                var w = new AnimationCurve(new Keyframe(0f, FireTip), new Keyframe(.85f, FireEnd), new Keyframe(1f, FireEnd * .35f));
                core.widthCurve = w; core.widthMultiplier = 1f;
                glow.widthCurve = w; glow.widthMultiplier = FireGlowScale;
            }
            if (move) BuildMarker();
        }

        static Material Mat(Texture tex, Color c)
        {
            var m = new Material(FxKit.Additive) { name = "Holo_" + tex.name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.renderQueue = 3007;
            return m;
        }

        LineRenderer Line(string name, Material m, LineTextureMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // (TransformZ: the strip lies flat, facing up)
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.TransformZ;
            lr.textureMode = mode;
            lr.numCornerVertices = 3; lr.numCapVertices = 2;
            lr.sharedMaterial = m;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 0;
            return lr;
        }

        // the end of a move: a turning hexagon, an arrow inside it pointing the way in, a ring pulsing out under it
        void BuildMarker()
        {
            marker = new GameObject("EndMarker").transform;
            marker.SetParent(transform, false);
            markMat = Mat(HoloTextures.Band, MoveCore);
            hexSpin = Loop("Hex", 6, MarkerR, 0f, .07f);
            arrowTurn = Loop("Arrow", 3, MarkerR * .42f, 0f, .06f);
            var ring = new GameObject("Pulse");
            ring.transform.SetParent(marker, false);
            ring.AddComponent<MeshFilter>().sharedMesh = FxKit.Ring;
            var mr = ring.AddComponent<MeshRenderer>();
            pulseMat = new Material(FxKit.Additive) { name = "Holo_Pulse" };
            pulseMat.renderQueue = 3006;
            mr.sharedMaterial = pulseMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pulse = ring.transform;
            pulse.localScale = new Vector3(MarkerR, MarkerR, MarkerR);
            pulseMat.SetColor(BaseColor, new Color(MoveGlow.r, MoveGlow.g, MoveGlow.b, .7f));   // (Update takes it from here)
        }

        // a closed polygon outline (n corners, radius r, first corner at angle a0 — on the floor), flat, in the marker's material; the
        // returned holder turns about Y (the line inside it is laid flat)
        Transform Loop(string name, int n, float r, float a0, float width)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(marker, false);
            var go = new GameObject("Line");
            go.transform.SetParent(holder.transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.TransformZ;
            lr.loop = true;
            lr.positionCount = n;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 2;
            lr.sharedMaterial = markMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + i * Mathf.PI * 2f / n;
                // (the line object is turned 90° about X: its local XY is the floor's XZ)
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            return holder.transform;
        }
    }
}
