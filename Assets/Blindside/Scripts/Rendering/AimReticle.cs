// FIRE's reticle on the ground at the aim's end (PlayerSelectionController.SyncAimHelpers): a neon outline that is a triangle while
// the line of fire finds nobody — turning slowly, orange, breathing — and folds into a square the moment an enemy (or an enemy
// gadget) is in the line: it stops turning, snaps square to the view, goes red, a small diamond lights in its middle and the
// outline kicks out once (the lock). The shape is one outline whose radius at each angle blends the two polygons' (so the corners
// travel), rebuilt into the same arrays each frame (no allocation); flat on the ground (local XZ).
// ITimedEffect.Evaluate(t) poses the lock `t` seconds after it began (previews); Update runs it on the unscaled clock.
using Blindside.UI;
using UnityEngine;

namespace Blindside.Rendering
{
    public class AimReticle : MonoBehaviour, ITimedEffect
    {
        public const int Samples = 72;
        public const float Radius = .42f, Band = .065f, CoreRadius = .11f, SearchSpin = 50f, MorphTime = .16f, KickTime = .22f, Kick = .28f;
        public static readonly Color Search = new Color32(0xff, 0x8a, 0x2a, 0xff);   // the neon orange while searching
        public static readonly Color Locked = new Color32(0xff, 0x3b, 0x54, 0xff);   // the aim's red once an enemy is in the line

        Mesh mesh;
        Material mat;
        readonly Vector3[] verts = new Vector3[Samples * 2 + Samples + 1];
        int[] tris;
        bool locked;
        float morph, spin, kickT = -1f;
        Color shown = new Color(0, 0, 0, 0);

        // The holographic layers round it (additive decals, HoloTextures): a lock frame — corner brackets, axis ticks, a dotted ring — that
        // hangs wide and turning, faint, while searching and slams square and tight onto the target when it locks (overshooting, flashing
        // white), and segmented arcs with ticks turning the other way, slow while searching, fast once locked.
        public const float FrameSearch = 1.3f, FrameLocked = .75f, FrameFrom = 1.7f, FrameSpin = 30f, ArcR = .95f, ArcSpin = -40f, ArcLockedSpin = -160f;
        const float FrameSearchA = .35f, FrameLockedA = 1f, ArcSearchA = .3f, ArcLockedA = .85f;
        Transform frame, arcs;
        Material frameMat, arcMat;
        float arcTurn;

        public float Duration => KickTime;
        public bool IsLocked => locked;

        /// <summary>Takes over `go`'s mesh (a fresh dynamic one) and material (its colour).</summary>
        public static AimReticle Attach(GameObject go)
        {
            var r = go.AddComponent<AimReticle>();
            r.mesh = new Mesh { name = "AimReticle" };
            r.mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = r.mesh;
            r.mat = go.GetComponent<MeshRenderer>().sharedMaterial;
            r.BuildTriangles();
            r.frame = r.Decal("LockFrame", HoloTextures.LockOn, out r.frameMat);
            r.arcs = r.Decal("LockArcs", HoloTextures.FoeOuter, out r.arcMat);
            r.arcs.localScale = new Vector3(ArcR, 1f, ArcR);
            r.Pose();
            return r;
        }

        Transform Decal(string name, Texture tex, out Material m)
        {
            var rend = FxKit.Flat(transform, name, FxKit.Quad);
            m = FxKit.Decal(tex, Search, 3007);
            rend.sharedMaterial = m;
            return rend.transform;
        }

        void OnDestroyDecals()
        {
            if (frameMat != null) Destroy(frameMat);
            if (arcMat != null) Destroy(arcMat);
        }

        /// <summary>An enemy is (`on`) / isn't in the line of fire. A new lock kicks the outline out once.</summary>
        public void SetLocked(bool on)
        {
            if (on == locked) return;
            locked = on;
            if (on) kickT = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool reduce = UIMotionSettings.reduceMotion;
            morph = reduce ? (locked ? 1f : 0f) : Mathf.MoveTowards(morph, locked ? 1f : 0f, dt / MorphTime);
            if (!locked && !reduce) spin = Mathf.Repeat(spin + SearchSpin * dt, 360f);
            if (!reduce) arcTurn = Mathf.Repeat(arcTurn + (locked ? ArcLockedSpin : ArcSpin) * dt, 360f);
            if (kickT >= 0f) { kickT += dt; if (kickT > KickTime) kickT = -1f; }
            Pose();
        }

        /// <summary>Previews: the lock `t` seconds in (t &lt; 0: searching, the triangle).</summary>
        public void Evaluate(float t)
        {
            locked = t >= 0f;
            morph = t < 0f ? 0f : Mathf.Clamp01(t / MorphTime);
            kickT = t >= 0f && t < KickTime ? t : -1f;
            Pose();
        }

        // the radius of a regular n-gon (circumradius 1) at angle a, its first corner at `rot`
        static float Poly(float a, int n, float rot)
        {
            float seg = Mathf.PI * 2f / n;
            float x = Mathf.Repeat(a - rot, seg) - seg * .5f;
            return Mathf.Cos(seg * .5f) / Mathf.Cos(x);
        }

        void Pose()
        {
            if (mesh == null) return;
            float k = morph * morph * (3f - 2f * morph);
            // turning while searching, square to the view once locked
            float rot = spin * Mathf.Deg2Rad * (1f - k);
            float breathe = locked ? 1f : 1f + .06f * Mathf.Sin(Time.unscaledTime * 5f);
            float kick = kickT >= 0f ? 1f + Kick * (1f - kickT / KickTime) * (1f - kickT / KickTime) : 1f;
            float R = Radius * breathe * kick * Mathf.Lerp(1.08f, .9f, k);
            for (int i = 0; i < Samples; i++)
            {
                float a = i * Mathf.PI * 2f / Samples;
                // triangle (a corner pointing up the screen) → square (flat to the view)
                float r = Mathf.Lerp(Poly(a, 3, Mathf.PI * .5f + rot), Poly(a, 4, Mathf.PI * .25f + rot), k);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = d * (R * r * (1f - Band / Radius));   // (the inner edge: the same shape scaled in — straight sides)
                verts[i * 2 + 1] = d * (R * r);
            }
            // the core: a small diamond growing in as it locks
            int c = Samples * 2;
            verts[c] = Vector3.zero;
            float cr = CoreRadius * k;
            for (int i = 0; i < Samples; i++)
            {
                float a = i * Mathf.PI * 2f / Samples;
                verts[c + 1 + i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (cr * Poly(a, 4, 0f));
            }
            mesh.SetVertices(verts);
            if (mesh.GetIndexCount(0) == 0) { mesh.SetTriangles(tris, 0); }
            mesh.RecalculateBounds();

            var col = Color.Lerp(Search, Locked, k);
            if (col != shown && mat != null)
            {
                shown = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            }
            PoseDecals(k, rot);
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // the lock frame: wide, turning with the triangle and faint while searching; on the lock it slams in from FrameFrom past its
        // size (an overshoot that settles over the kick) square to the view, flashing white as it lands
        void PoseDecals(float k, float rot)
        {
            if (frame == null) return;
            float kickU = kickT >= 0f ? kickT / KickTime : 1f;
            float size;
            if (!locked) size = FrameSearch;
            else
            {
                float m = 1f - (1f - morph) * (1f - morph);                           // (ease out over the morph)
                size = Mathf.Lerp(FrameFrom, FrameLocked, m);
                if (kickT >= 0f) size *= 1f - .12f * Mathf.Sin(kickU * Mathf.PI);   // the bite: a dip under its size and back
            }
            frame.localScale = new Vector3(size, 1f, size);
            frame.localRotation = Quaternion.Euler(0f, -(rot * Mathf.Rad2Deg) + 45f * (1f - k), 0f);
            var c = Color.Lerp(Search, Locked, k);
            float flash = locked && kickT >= 0f ? 1f - kickU : 0f;
            var fc = Color.Lerp(c, Color.white, flash * .8f);
            fc.a = Mathf.Lerp(FrameSearchA, FrameLockedA, k);
            frameMat.SetColor(BaseColorId, fc);
            arcs.localRotation = Quaternion.Euler(0f, arcTurn, 0f);
            float ar = ArcR * (1f + .15f * flash);
            arcs.localScale = new Vector3(ar, 1f, ar);
            var ac = c; ac.a = Mathf.Lerp(ArcSearchA, ArcLockedA, k);
            arcMat.SetColor(BaseColorId, ac);
        }

        void BuildTriangles()
        {
            tris = new int[Samples * 6 + Samples * 3];
            int t = 0;
            for (int i = 0; i < Samples; i++)
            {
                int i0 = i * 2, o0 = i0 + 1, i1 = ((i + 1) % Samples) * 2, o1 = i1 + 1;
                tris[t++] = i0; tris[t++] = o1; tris[t++] = i1;
                tris[t++] = i0; tris[t++] = o0; tris[t++] = o1;
            }
            int c = Samples * 2;
            for (int i = 0; i < Samples; i++)
            {
                tris[t++] = c; tris[t++] = c + 1 + i; tris[t++] = c + 1 + (i + 1) % Samples;
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); OnDestroyDecals(); }
    }
}
