// A unit's holographic floor marker in the match (MatchBootstrap puts one under every operator's view), in place of the flat team plate:
//   hostile  red: six arc segments with a ring of ticks turning one way (HoloTextures.FoeOuter), a thin ring with three chevrons pointing
//            in and a glass fill turning slowly the other way (FoeInner), and a ring pulsing out from under it
//   ally     team blue: the turning arcs and ticks only, fainter (an ally needs finding, not flagging)
// Shown while the figure is (UnitView.Hidden off) and alive. Additive decals on the floor (FxKit.Quad), each layer its own material whose
// colour is set in place. ITimedEffect.Evaluate(t) poses it `t` seconds into its loop (previews); Update runs it on the unscaled clock;
// nothing is allocated per frame.
using Blindside.UI;
using UnityEngine;

namespace Blindside.Rendering
{
    public class HoloUnitMarker : MonoBehaviour, ITimedEffect
    {
        public const string ObjectName = "HoloMarker";
        public const float Radius = .62f, Lift = .05f, OuterSpin = -26f, InnerSpin = 14f, PulseTime = 1.6f, PulseGrow = .55f;
        public static readonly Color Foe = new Color32(0xff, 0x3b, 0x54, 0xff), Ally = new Color32(0x3f, 0xa9, 0xff, 0xff);
        const float FoeOuterA = .95f, FoeInnerA = .8f, FoePulseA = .55f, AllyOuterA = .5f;
        const int Queue = 3003;   // (over the fog and the reach floor, under the vision cones and the aim)

        UnitView view;
        System.Func<bool> alive;
        bool foe, shown = true;
        Transform outer, inner, pulse;
        Renderer outerR, innerR, pulseR;
        Material outerMat, innerMat, pulseMat;
        float clock;

        public float Duration => PulseTime;

        /// <summary>A marker under `v` (hostile: `foe`), shown while `isAlive` says so; the view's flat team plate is put away.</summary>
        public static HoloUnitMarker Attach(UnitView v, bool foe, System.Func<bool> isAlive)
        {
            var go = new GameObject(ObjectName);
            go.transform.SetParent(v.transform, false);
            go.transform.localPosition = new Vector3(0f, Lift, 0f);
            var m = go.AddComponent<HoloUnitMarker>();
            m.view = v; m.foe = foe; m.alive = isAlive;
            m.Build();
            v.SetTeamPlate(false);
            m.Evaluate(0f);
            return m;
        }

        void Build()
        {
            var c = foe ? Foe : Ally;
            outer = Layer("Outer", HoloTextures.FoeOuter, c, Radius, out outerR, out outerMat);
            if (!foe) return;
            inner = Layer("Inner", HoloTextures.FoeInner, c, Radius, out innerR, out innerMat);
            pulseR = FxKit.Flat(transform, "Pulse", FxKit.Ring);
            pulseMat = new Material(FxKit.Additive) { name = "HoloMarker_Pulse", renderQueue = Queue };
            pulseR.sharedMaterial = pulseMat;
            pulse = pulseR.transform;
        }

        Transform Layer(string name, Texture tex, Color c, float r, out Renderer rend, out Material mat)
        {
            rend = FxKit.Flat(transform, name, FxKit.Quad);
            mat = FxKit.Decal(tex, c, Queue);
            rend.sharedMaterial = mat;
            rend.transform.localScale = new Vector3(r, 1f, r);
            return rend.transform;
        }

        void Update()
        {
            bool on = view != null && !view.Hidden && (alive == null || alive());
            if (on != shown)
            {
                shown = on;
                if (outerR != null) outerR.enabled = on;
                if (innerR != null) innerR.enabled = on;
                if (pulseR != null) pulseR.enabled = on;
            }
            if (!on) return;
            clock += Time.unscaledDeltaTime;
            Evaluate(clock);
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void Evaluate(float t)
        {
            bool still = UIMotionSettings.reduceMotion;
            var c = foe ? Foe : Ally;
            if (outer != null)
            {
                if (!still) outer.localRotation = Quaternion.Euler(0f, t * OuterSpin, 0f);
                outerMat.SetColor(BaseColor, new Color(c.r, c.g, c.b, foe ? FoeOuterA : AllyOuterA));
            }
            if (!foe) return;
            if (!still) inner.localRotation = Quaternion.Euler(0f, t * InnerSpin, 0f);
            // the glass breathes a little with the pulse
            float p = Mathf.Repeat(t, PulseTime) / PulseTime;
            innerMat.SetColor(BaseColor, new Color(c.r, c.g, c.b, FoeInnerA * (.85f + .15f * Mathf.Cos(p * Mathf.PI * 2f))));
            float s = Radius * (.9f + p * PulseGrow);
            pulse.localScale = new Vector3(s, 1f, s);
            pulseMat.SetColor(BaseColor, new Color(c.r, c.g, c.b, still ? 0f : FoePulseA * (1f - p) * (1f - p)));
        }

        void OnDestroy()
        {
            if (outerMat != null) Destroy(outerMat);
            if (innerMat != null) Destroy(innerMat);
            if (pulseMat != null) Destroy(pulseMat);
        }
    }
}
