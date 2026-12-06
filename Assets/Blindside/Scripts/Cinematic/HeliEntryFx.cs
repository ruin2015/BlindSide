// The helicopter's entry in the intro: what its rotor does to the air and the ground, and its lights. IntroCameraRig builds one,
// begins it when the intro plays and poses it with Evaluate(t) on the intro's clock every frame (ITimedEffect: t = seconds on the
// Timeline; emission follows the clock's own step, so a held clock emits nothing).
//   pass      while it skims past the camera (within StreakRange, flying fast): thin pale streaks of air torn along its course
//             round the lens
//   downwash  once it is low over something (WashRange above the roof it hovers over, or the ground): dust driven outward in a
//             ring from under the rotor, and leaves and grass torn off the lawn round the house, thrown up and out; both grow as
//             it comes down, with one burst as it flares into the hover (arriveAt) and a puff where the rope's end lands (ropeAt)
//   lights    red / green position lights on its sides, a white double-flash strobe on the tail, a red beacon under the hull
// Particle rigs the FxBlast way (emission off, Emit per step, world space; materials from Resources/FX). Nothing is allocated per
// frame once built.
using UnityEngine;
using Blindside.Rendering;
using Blindside.UI;

namespace Blindside.Cinematic
{
    public class HeliEntryFx : MonoBehaviour, ITimedEffect
    {
        /// <summary>The intro's length (Intro_Timeline).</summary>
        public float Duration => 22f;

        const float WashRange = 24f, DustRate = 130f, GroundDustRate = 70f, LeafRate = 90f;
        const float StreakRange = 34f, StreakRate = 140f, StreakMinSpeed = 12f, StreakSpeed = 60f;
        const float StrobePeriod = 1.2f, NavSize = .7f, StrobeSize = 1.8f, BeaconSize = 1.2f;
        // where the lights sit on the hull, in metres from the helicopter's root (the model's nose is +z, its origin under the
        // rotor mast; the hull is 2.2 - 2.6 m to either side there, its belly .65 m down, the fin's top 3.6 m up at the tail)
        static readonly Vector3 NavLeftAt = new Vector3(-2.7f, 1f, .9f), NavRightAt = new Vector3(2.35f, 1f, .9f),
            StrobeAt = new Vector3(-.17f, 3.7f, -8.8f), BeaconAt = new Vector3(-.17f, -.8f, -.7f);
        static readonly Color[] LeafTones =
        {
            new Color(.3f, .42f, .16f, 1f), new Color(.38f, .46f, .18f, 1f), new Color(.55f, .48f, .22f, 1f), new Color(.4f, .3f, .16f, 1f),
        };

        Transform heli;
        ParticleSystem dust, leaves, streaks;
        Transform navLeft, navRight, strobe, beacon;
        Material chipMat, redMat, greenMat, whiteMat;
        Vector3 house, lastPos;
        Vector2 half;
        float roofY, arriveAt, ropeAt;
        float last = -1f, dustDebt, groundDebt, leafDebt, streakDebt;
        float lightUnit = 1f;   // one metre in the units of what the lights ride on
        bool havePos, arrived, roped;

        public static HeliEntryFx Build(Transform parent)
        {
            var go = new GameObject("HeliEntryFx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<HeliEntryFx>();
            var glow = Resources.Load<Material>("FX/FX_MuzzleGlow");
            var smoke = Resources.Load<Material>("FX/FX_Smoke");
            // leaves: small flat chips in the particle's own colour (the smoke material without its texture)
            if (smoke != null)
            {
                fx.chipMat = new Material(smoke) { name = "FX_LeafChip" };
                if (fx.chipMat.HasProperty("_BaseMap")) fx.chipMat.SetTexture("_BaseMap", null);
                if (fx.chipMat.HasProperty("_MainTex")) fx.chipMat.SetTexture("_MainTex", null);
            }
            var cubeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cube = cubeGo.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cubeGo);

            fx.dust = FxBlast.Make(go, "Dust", smoke, ParticleSystemRenderMode.Billboard,
                life: new Vector2(1.3f, 2.2f), size: new Vector2(1.4f, 2.6f), speed: Vector2.zero,
                from: new Color(.74f, .7f, .62f, .55f), to: new Color(.76f, .73f, .67f, 0f), grow: 2.4f, gravity: .03f, spin: true, drag: 1.4f);
            fx.leaves = FxBlast.Make(go, "Leaves", fx.chipMat, ParticleSystemRenderMode.Mesh,
                life: new Vector2(1.6f, 3f), size: new Vector2(.1f, .2f), speed: Vector2.zero,
                from: Color.white, to: new Color(1f, 1f, 1f, 0f), grow: 1f, gravity: .55f, spin3D: true, drag: .5f);
            fx.leaves.GetComponent<ParticleSystemRenderer>().mesh = cube;
            fx.streaks = FxBlast.Make(go, "Streaks", glow, ParticleSystemRenderMode.Stretch,
                life: new Vector2(.22f, .4f), size: new Vector2(.03f, .06f), speed: Vector2.zero,
                from: new Color(.9f, .95f, 1f, .2f), to: new Color(.9f, .95f, 1f, 0f), grow: 1f);
            foreach (var ps in new[] { fx.dust, fx.leaves, fx.streaks })
            {
                var main = ps.main;
                main.maxParticles = 700;
            }
            var lm = fx.leaves.main;
            lm.startSize3D = true;

            fx.redMat = Tinted(glow, new Color(1f, .12f, .08f, 1f));
            fx.greenMat = Tinted(glow, new Color(.1f, 1f, .3f, 1f));
            fx.whiteMat = Tinted(glow, new Color(1f, 1f, 1f, 1f));
            fx.navLeft = MakeLight(go.transform, "NavLeft", fx.redMat);
            fx.navRight = MakeLight(go.transform, "NavRight", fx.greenMat);
            fx.strobe = MakeLight(go.transform, "Strobe", fx.whiteMat);
            fx.beacon = MakeLight(go.transform, "Beacon", fx.redMat);
            return fx;
        }

        static Material Tinted(Material glow, Color c)
        {
            if (glow == null) return null;
            var m = new Material(glow);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        static Transform MakeLight(Transform parent, string name, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            q.SetActive(false);
            return q.transform;
        }

        /// <summary>A new run: the helicopter (`body`: what pitches and banks — the lights ride on it), the house it comes to (its
        /// middle on the ground, half its footprint, its roof's top), when it settles into the hover and when the rope is down.</summary>
        public void Begin(Transform heliRoot, Transform body, Vector3 houseWorld, Vector2 houseHalf, float roofTop, float arriveTime, float ropeTime)
        {
            heli = heliRoot;
            house = houseWorld; half = houseHalf; roofY = roofTop; arriveAt = arriveTime; ropeAt = ropeTime;
            last = -1f; dustDebt = groundDebt = leafDebt = streakDebt = 0f;
            havePos = arrived = roped = false;
            var on = body != null ? body : heliRoot;
            // (the body is scaled inside the rig: the lights' places and sizes are in metres)
            float rootScale = heliRoot != null ? heliRoot.lossyScale.x : 1f, onScale = on != null ? on.lossyScale.x : 1f;
            lightUnit = Mathf.Abs(onScale) > 1e-4f ? 1f / onScale : 1f;
            float k = rootScale * lightUnit;
            Place(navLeft, on, NavLeftAt * k); Place(navRight, on, NavRightAt * k); Place(strobe, on, StrobeAt * k); Place(beacon, on, BeaconAt * k);
            dust.Clear(); leaves.Clear(); streaks.Clear();
        }

        static void Place(Transform light, Transform on, Vector3 at)
        {
            if (light == null) return;
            light.SetParent(on, false);
            light.localPosition = at;
            light.localScale = Vector3.zero;
            light.gameObject.SetActive(on != null);
        }

        /// <summary>The run over (the cut to the game): the lights off, what is in the air gone.</summary>
        public void End()
        {
            foreach (var l in new[] { navLeft, navRight, strobe, beacon }) if (l != null) l.gameObject.SetActive(false);
            if (dust != null) dust.Clear();
            if (leaves != null) leaves.Clear();
            if (streaks != null) streaks.Clear();
            last = -1f; havePos = false;
        }

        void OnDestroy()
        {
            foreach (var m in new[] { chipMat, redMat, greenMat, whiteMat }) if (m != null) Destroy(m);
            // (the lights ride on the helicopter, not under this object)
            foreach (var l in new[] { navLeft, navRight, strobe, beacon }) if (l != null) Destroy(l.gameObject);
        }

        /// <summary>Poses the lights for intro time `t` and emits what the step since the last call calls for.</summary>
        public void Evaluate(float t)
        {
            float dt = last < 0f ? 0f : Mathf.Clamp(t - last, 0f, .1f);
            last = t;
            if (heli == null || !heli.gameObject.activeInHierarchy) { havePos = false; return; }
            var cam = Camera.main;
            var p = heli.position;
            var vel = havePos && dt > 1e-4f ? (p - lastPos) / dt : Vector3.zero;
            lastPos = p; havePos = true;

            // ---- lights: steady red / green, the tail's double flash, the beacon between the flashes ----
            float ph = Mathf.Repeat(t, StrobePeriod);
            Glow(navLeft, cam, NavSize * lightUnit);
            Glow(navRight, cam, NavSize * lightUnit);
            Glow(strobe, cam, ph < .06f || (ph > .16f && ph < .22f) ? StrobeSize * lightUnit : 0f);
            Glow(beacon, cam, ph > .6f && ph < .74f ? BeaconSize * lightUnit : 0f);
            if (dt <= 0f) return;

            // ---- the pass: streaks of air round the lens, along its course ----
            float speed = vel.magnitude;
            if (cam != null && speed > StreakMinSpeed)
            {
                var ct = cam.transform;
                float near = 1f - Vector3.Distance(ct.position, p) / StreakRange;
                if (near > 0f)
                {
                    var dir = vel / speed;
                    streakDebt += StreakRate * near * dt;
                    while (streakDebt >= 1f)
                    {
                        streakDebt -= 1f;
                        var ep = new ParticleSystem.EmitParams();
                        ep.position = ct.position + ct.forward * Random.Range(3f, 14f) + ct.right * Random.Range(-6f, 6f) + ct.up * Random.Range(-3.5f, 3.5f);
                        ep.velocity = dir * (StreakSpeed * Random.Range(.75f, 1.2f));
                        streaks.Emit(ep, 1);
                    }
                }
            }

            // ---- the downwash: over the roof it hovers on, or the ground ----
            bool overRoof = Mathf.Abs(p.x - house.x) <= half.x && Mathf.Abs(p.z - house.z) <= half.y;
            float surface = overRoof ? roofY : 0f;
            float wash = Mathf.Clamp01(1f - (p.y - surface) / WashRange);
            if (wash > 0f)
            {
                dustDebt += DustRate * wash * dt;
                while (dustDebt >= 1f) { dustDebt -= 1f; EmitDust(p, surface, wash); }
                // over the roof the wash spills off its edges: dust along the foot of the walls too, blown out across the lawn
                if (overRoof)
                {
                    groundDebt += GroundDustRate * wash * dt;
                    while (groundDebt >= 1f) { groundDebt -= 1f; EmitGroundDust(wash); }
                }
                leafDebt += LeafRate * wash * dt;
                while (leafDebt >= 1f) { leafDebt -= 1f; EmitLeaf(p, wash); }
            }
            // the flare into the hover: one burst; the rope's end on the roof: a puff
            if (!arrived && t >= arriveAt - .6f)
            {
                arrived = true;
                for (int i = 0; i < 36; i++) EmitDust(p, surface, 1f);
                for (int i = 0; i < 30; i++) EmitLeaf(p, 1f);
            }
            if (!roped && t >= ropeAt)
            {
                roped = true;
                FxBlast.Landing(new Vector3(p.x, surface + .03f, p.z));
            }
        }

        static void Glow(Transform light, Camera cam, float size)
        {
            if (light == null) return;
            light.localScale = new Vector3(size, size, size);
            if (cam != null && size > 0f) light.rotation = cam.transform.rotation;
        }

        void EmitDust(Vector3 under, float surface, float wash)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(1.5f, 4.5f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var ep = new ParticleSystem.EmitParams();
            ep.position = new Vector3(under.x, surface + .15f, under.z) + dir * r;
            ep.velocity = (dir + Vector3.up * .06f) * (Random.Range(5f, 10f) * (.5f + .5f * wash));
            dust.Emit(ep, 1);
        }

        /// <summary>One puff at the foot of the house's walls (a point on its footprint's edge), driven away from the house.</summary>
        void EmitGroundDust(float wash)
        {
            float u = Random.Range(-1f, 1f);
            bool alongX = Random.value < half.x / (half.x + half.y);
            float side = Random.value < .5f ? -1f : 1f;
            var off = alongX ? new Vector3(u * half.x, 0f, side * (half.y + .8f)) : new Vector3(side * (half.x + .8f), 0f, u * half.y);
            var dir = off.normalized;
            var ep = new ParticleSystem.EmitParams();
            ep.position = new Vector3(house.x + off.x, .25f, house.z + off.z);
            ep.velocity = (dir + Vector3.up * .1f) * (Random.Range(4f, 8f) * (.5f + .5f * wash));
            dust.Emit(ep, 1);
        }

        void EmitLeaf(Vector3 under, float wash)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(8f, 18f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float k = Random.Range(.7f, 1.3f);
            var ep = new ParticleSystem.EmitParams();
            ep.position = new Vector3(under.x, .1f, under.z) + dir * r;
            ep.velocity = dir * (Random.Range(3f, 7f) * (.5f + .5f * wash)) + Vector3.up * Random.Range(2f, 5.5f)
                + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            ep.startSize3D = new Vector3(.3f * k, .02f, .18f * k);
            ep.startColor = LeafTones[Random.Range(0, LeafTones.Length)];
            leaves.Emit(ep, 1);
        }
    }
}
