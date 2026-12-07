// TitleStage, the rise (ニューゲーム / 読み込み, MainMenuScreen): FLARE gets up off the crate with his gun, RiseTime long, before the menu
// goes on to the chosen screen. The body is a clip (`rise`: TitleRise.fbx, made in Blender from the stand-up reference — it starts in
// the sitting loop's first frame, the feet planted, 2.5s at 30fps) cross-faded in over the sitting loop; on top of it, as a function
// of the rise's time t (SetRise, RiseMotion.Evaluate), the contacts FLARE's own proportions need:
//   hips       the clip's path stretched so that he ends over his own feet (the figure moved, in step with the clip's own run)
//   feet       kept exactly where they stood while he sat (two-bone IK on the legs)
//   left hand  braced on the left thigh (RestHand), sliding a little toward the knee, let go as he comes up (1.13–1.6s)
//   right hand reaches out, as he comes forward off the seat, to the gun standing beside him and takes its handguard (0.2–0.6s:
//              from its outer side, the palm back toward him, the thumb up, the fingers closing round its front — seated he could
//              not reach it)
//   gun        then comes up off the floor with him (it follows his hips), and settles upright in that hand at his side (0.7–1.7s)
//   camera     pulls back and up a little, following his chest (0.2–2.0s)
// No allocations per frame.
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Blindside.Rendering;

namespace Blindside.UI
{
    public partial class TitleStage
    {
        public const float RiseTime = 2.5f;
        const float FadeIn = .2f, ReachFrom = .2f, GrabAt = 18f / 30f, ReleaseAt = 34f / 30f;
        // up, his hips stand this far (metres) in front of the ankles' middle, the legs this share of their length
        const float StandLead = .03f, LegStretch = .99f;
        // the grip: the gun's line (the barrel there) runs across the palm this share of the way from the wrist to the middle finger's
        // knuckle, the palm's bones this far (metres) outside it — so the closing fingers go round its front
        const float GripAlong = .8f, GripOut = .024f;
        // the gun's way from following his hips to upright at his side: it starts right after the grab (his shoulder is nearest the
        // gun at 0.6s and then rises away from it faster than the hips — later, the arm would be pulled straight)
        const float HoldFrom = .7f, HoldTime = 1f;
        // the fingers closing round the gun as the hand arrives (seconds before GrabAt, and how long), and each joint's bend (degrees)
        // (the thumb, from the other side, by ThumbCurl of those)
        const float CloseLead = .12f, CloseTime = .15f, CurlRoot = 35f, CurlMid = 60f, CurlTip = 35f, ThumbCurl = .6f;

        [Header("Rise")]
        [Tooltip("The stand-up clip (TitleRise.fbx, humanoid): from the sitting loop's first frame to standing, the feet planted.")]
        public AnimationClip rise;
        [Tooltip("The gun stood beside him (Build Title Stage places it).")]
        public Transform gun;
        [Tooltip("Where the right hand takes the gun, in the gun's own space.")]
        public Vector3 gunGrab;
        [Tooltip("The barrel's direction in the gun's own space.")]
        public Vector3 gunForward = Vector3.left;
        [Tooltip("Where that point of the gun ends up when he is up, from his hips (metres: x to his right, y up, z forward).")]
        public Vector3 holdAt = new Vector3(.27f, .2f, .14f);
        [Tooltip("Degrees the held gun's muzzle tilts forward from upright.")]
        public float holdTilt = 8f;
        [Tooltip("How far the bracing left hand slides down the thigh toward the knee (a share of the thigh's length).")]
        public float thighSlide = .12f;
        [Tooltip("The camera's pull by the end of the rise (stage space: x right, y up, z toward the set).")]
        public Vector3 riseCamPull = new Vector3(.1f, .3f, -.55f);
        [Tooltip("The camera's field of view by the end of the rise.")]
        public float riseFov = 36f;

        float riseT = -1f;
        AnimationMixerPlayable body;
        AnimationClipPlayable rising;
        Transform figureRoot, space, footL, footR;
        // (in `space`, the figure's parent:) the feet as he sits, his hips at the moment the hand takes the gun
        Vector3 footHomeL, footHomeR, hipsGrab;
        // the clip's hips path fitted to FLARE's legs (the clip comes from a rig with other proportions): as he sits, the clip's whole
        // run from there, and what is added by its end so the hips stand over the feet (Lead)
        Vector3 figureHome, hipsSit, hipsRun, hipsShift;
        Quaternion footRotL, footRotR;
        Vector3 gunHomePos; Quaternion gunHomeRot; bool gunHomeSet;
        Vector3 camHomePos; Quaternion camHomeRot; float camHomeFov; bool camHomeSet;
        Quaternion grabRelRot; Vector3 grabRelPos; bool grabSet;
        // the right hand's thumb and four fingers (thumb to little, three joints each) and the axis they bend about, in the hand's
        // own space
        readonly Transform[] gripFingers = new Transform[15];
        Vector3 curlAxis;

        /// <summary>Getting up, `t` seconds in (negative: sitting). Takes effect at the next Evaluate.</summary>
        public void SetRise(float t) => riseT = t;

        /// <summary>He is getting up (or up).</summary>
        public bool Rising => riseT >= 0f;

        /// <summary>The rise as a timed effect (the sitting loop's clock stays where it is).</summary>
        public sealed class RiseMotion : ITimedEffect
        {
            readonly TitleStage s;
            public RiseMotion(TitleStage s) { this.s = s; }
            public float Duration => RiseTime;
            public void Evaluate(float t) { s.SetRise(t); s.Evaluate(s.time); }
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        // the graph's rising branch (Init: after the sitting mixer is made, before the output takes its source)
        Playable RiseGraph(Playable sitting)
        {
            body = AnimationMixerPlayable.Create(graph, 2);
            graph.Connect(sitting, 0, body, 0);
            if (rise != null)
            {
                rising = AnimationClipPlayable.Create(graph, rise);
                rising.SetApplyFootIK(false);
                graph.Connect(rising, 0, body, 1);
            }
            body.SetInputWeight(0, 1f);
            body.SetInputWeight(1, 0f);
            return body;
        }

        // the fixed references (Init, after the graph and the arms): the sitting pose's first frame, then the clip at the grab
        void InitRise()
        {
            figureRoot = figure.transform;
            figureHome = figureRoot.localPosition;
            space = figureRoot.parent != null ? figureRoot.parent : transform;
            footL = figure.GetBoneTransform(HumanBodyBones.LeftFoot);
            footR = figure.GetBoneTransform(HumanBodyBones.RightFoot);
            if (gun != null) { gunHomePos = gun.localPosition; gunHomeRot = gun.localRotation; gunHomeSet = true; }
            if (cam != null)
            {
                camHomePos = cam.transform.localPosition; camHomeRot = cam.transform.localRotation; camHomeFov = cam.fieldOfView;
                camHomeSet = true;
            }

            moving.SetTime(0.0);
            graph.Evaluate(0f);
            var inv = Quaternion.Inverse(space.rotation);
            if (footL != null) { footHomeL = space.InverseTransformPoint(footL.position); footRotL = inv * footL.rotation; }
            if (footR != null) { footHomeR = space.InverseTransformPoint(footR.position); footRotR = inv * footR.rotation; }
            hipsSit = space.InverseTransformPoint(hips.position);
            hipsGrab = hipsSit;

            // the right hand's hold on the standing gun, fixed in the gun's frame: from the gun's outer side (the side away from his
            // body) — the palm back toward him, the fingers forward across its line (they close round its front), the thumb up
            var r = arms[1];
            var rThumb = figure.GetBoneTransform(HumanBodyBones.RightThumbProximal);
            if (gun != null && r.Ok && r.middle != null && rThumb != null)
            {
                var hinv = Quaternion.Inverse(r.hand.rotation);
                var fingerL = hinv * (r.middle.position - r.hand.position);
                var thumbL = hinv * (rThumb.position - r.hand.position);
                var palmL = hinv * (Vector3.Lerp(r.hand.position, r.middle.position, GripAlong) - r.hand.position);
                var line = gun.TransformDirection(gunForward).normalized;
                // (the hand square to the gun's line: outward and forward, both taken across it)
                var side = Vector3.ProjectOnPlane(figureRoot.right, line).normalized;
                var fingers = Vector3.Cross(side, line);
                if (Vector3.Dot(fingers, figureRoot.forward) < 0f) fingers = -fingers;
                var thumb = Vector3.Cross(fingers, side);           // (a right hand: thumb = palm × fingers; the palm faces −side)
                var handRot = Quaternion.LookRotation(fingers, thumb) * Quaternion.Inverse(Quaternion.LookRotation(fingerL, thumbL));
                var wrist = gun.TransformPoint(gunGrab) + side * GripOut - handRot * palmL;
                grabRelRot = Quaternion.Inverse(gun.rotation) * handRot;
                grabRelPos = Quaternion.Inverse(gun.rotation) * (wrist - gun.position);
                grabSet = true;
                // the fingers bend toward the palm's side (−side), round the gun's front
                curlAxis = Quaternion.Inverse(handRot) * Vector3.Cross(fingers, -side);
                for (int i = 0; i < gripFingers.Length; i++) gripFingers[i] = figure.GetBoneTransform(HumanBodyBones.RightThumbProximal + i);
            }

            if (rising.IsValid())
            {
                body.SetInputWeight(0, 0f); body.SetInputWeight(1, 1f);
                // the clip's end: where his hips must then be for his own legs — over the feet, the legs just short of straight
                rising.SetTime(Mathf.Max(0f, rise.length - .001f));
                graph.Evaluate(0f);
                var end = space.InverseTransformPoint(hips.position);
                hipsRun = end - hipsSit;
                var want = (footHomeL + footHomeR) * .5f + figureRoot.localRotation * Vector3.forward * StandLead;
                var shift = new Vector3(want.x - end.x, 0f, want.z - end.z);
                shift.y = Mathf.Min(LegRoom(arms[0], footL, footHomeL, shift), LegRoom(arms[1], footR, footHomeR, shift));
                hipsShift = shift;
                // his hips when the hand closes on the gun (the gun follows them from there)
                rising.SetTime(GrabAt);
                graph.Evaluate(0f);
                var at = space.InverseTransformPoint(hips.position);
                hipsGrab = at + Lead(at);
                body.SetInputWeight(0, 1f); body.SetInputWeight(1, 0f);
                graph.Evaluate(0f);
            }
        }

        // how far up (negative: down) a hip joint, moved by `shift`, may go for its leg to reach the foot's spot at LegStretch
        float LegRoom(Arm m, Transform foot, Vector3 home, Vector3 shift)
        {
            if (m.leg == null || m.knee == null || foot == null) return 0f;
            float reach = (Vector3.Distance(m.leg.position, m.knee.position) + Vector3.Distance(m.knee.position, foot.position)) * LegStretch;
            var joint = space.InverseTransformPoint(m.leg.position) + shift;
            float dx = home.x - joint.x, dz = home.z - joint.z;
            return home.y + Mathf.Sqrt(Mathf.Max(0f, reach * reach - dx * dx - dz * dz)) - joint.y;
        }

        // what is added to the clip's hips (at `at`, in `space`) for FLARE's legs: all of hipsShift by the clip's end, in step with
        // how far along the clip's own run the hips are
        Vector3 Lead(Vector3 at)
        {
            float n = hipsRun.sqrMagnitude;
            return n < 1e-6f ? Vector3.zero : hipsShift * Mathf.Clamp01(Vector3.Dot(at - hipsSit, hipsRun) / n);
        }

        // before the graph runs: the clip's weight (returned) and time
        float PrepareRise()
        {
            if (figureRoot != null) figureRoot.localPosition = figureHome;
            float w = riseT < 0f || !rising.IsValid() ? 0f : Smooth(riseT / FadeIn);
            if (body.IsValid())
            {
                body.SetInputWeight(0, 1f - w);
                body.SetInputWeight(1, w);
            }
            if (rising.IsValid()) rising.SetTime(Mathf.Clamp(riseT, 0f, Mathf.Max(0f, rise.length - .001f)));
            return w;
        }

        // sitting: the gun on the floor, the camera still
        void RiseHome()
        {
            if (gun != null && gunHomeSet) { gun.localPosition = gunHomePos; gun.localRotation = gunHomeRot; }
            if (cam != null && camHomeSet)
            {
                cam.transform.localPosition = camHomePos; cam.transform.localRotation = camHomeRot;
                if (cam.fieldOfView != camHomeFov) cam.fieldOfView = camHomeFov;
            }
        }

        // a foot kept on its spot (the leg solved to it)
        void Plant(Arm m, Transform foot, Vector3 home, Quaternion rot, float weight)
        {
            if (weight <= 0f || foot == null || m.leg == null || m.knee == null) return;
            var hint = m.knee.position + figureRoot.forward * .3f;
            GunRig.TwoBone(m.leg, m.knee, foot, space.TransformPoint(home), space.rotation * rot, weight, hint, 0f);
        }

        // after the graph: the feet, the hands, the gun and the camera at rise time t (`w`: the clip's weight)
        void RisePose(float w)
        {
            float t = riseT;
            figureRoot.localPosition = figureHome + Lead(space.InverseTransformPoint(hips.position));
            Plant(arms[0], footL, footHomeL, footRotL, w);
            Plant(arms[1], footR, footHomeR, footRotR, w);

            // the left hand braced on its thigh, sliding a little toward the knee; let go as he comes up
            float brace = 1f - Smooth((t - ReleaseAt) / .45f);
            if (arms[0].Ok) RestHand(arms[0], handAlong + thighSlide * Smooth(t / .4f), handHeight, brace);

            // the right hand off its thigh onto the gun; the gun then up with him, and upright at his side
            var r = arms[1];
            float reach = Smooth((t - ReachFrom) / (GrabAt - ReachFrom));
            if (r.Ok && reach < 1f) RestHand(r, handAlong, handHeight, 1f);
            if (gun != null && gunHomeSet && grabSet && r.Ok)
            {
                var gp = gun.parent != null ? gun.parent.TransformPoint(gunHomePos) : gunHomePos;
                var gr = gun.parent != null ? gun.parent.rotation * gunHomeRot : gunHomeRot;
                if (t >= GrabAt)
                {
                    gp += hips.position - space.TransformPoint(hipsGrab);
                    float s = Smooth((t - HoldFrom) / HoldTime);
                    if (s > 0f)
                    {
                        var right = figureRoot.right; right.y = 0f; right.Normalize();
                        var fwd = figureRoot.forward; fwd.y = 0f; fwd.Normalize();
                        var hr = Quaternion.FromToRotation(gr * gunForward, Quaternion.AngleAxis(holdTilt, right) * Vector3.up) * gr;
                        var at = hips.position + right * holdAt.x + Vector3.up * holdAt.y + fwd * holdAt.z;
                        var hp = at - hr * Vector3.Scale(gunGrab, gun.lossyScale);
                        gp = Vector3.Lerp(gp, hp, s);
                        gr = Quaternion.Slerp(gr, hr, s);
                    }
                }
                gun.SetPositionAndRotation(gp, gr);
                if (reach > 0f)
                {
                    var hint = r.upper.position + figureRoot.right * .3f - Vector3.up * .25f - figureRoot.forward * .15f;
                    GunRig.TwoBone(r.upper, r.lower, r.hand, gp + gr * grabRelPos, gr * grabRelRot, reach, hint, .6f);
                    // the fingers close round it as the hand arrives (each joint about the same axis, root to tip)
                    float close = Smooth((t - (GrabAt - CloseLead)) / CloseTime);
                    if (close > 0f)
                    {
                        var axis = r.hand.rotation * curlAxis;
                        for (int i = 0; i < gripFingers.Length; i++)
                        {
                            var f = gripFingers[i];
                            if (f == null) continue;
                            int joint = i % 3;
                            float bend = (joint == 0 ? CurlRoot : joint == 1 ? CurlMid : CurlTip) * close * (i < 3 ? ThumbCurl : 1f);
                            f.rotation = Quaternion.AngleAxis(bend, axis) * f.rotation;
                        }
                    }
                }
            }

            // the camera: back and up a little, turning to his chest
            if (cam != null && camHomeSet && hips != null)
            {
                float e = Smooth((t - .2f) / 1.8f);
                var ct = cam.transform;
                ct.localPosition = camHomePos + riseCamPull * e;
                var home = (ct.parent != null ? ct.parent.rotation : Quaternion.identity) * camHomeRot;
                var look = hips.position + Vector3.up * .3f - ct.position;
                var to = look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look, Vector3.up) : home;
                ct.rotation = Quaternion.Slerp(home, to, e * .8f);
                float fov = Mathf.Lerp(camHomeFov, riseFov, e);
                if (cam.fieldOfView != fov) cam.fieldOfView = fov;
            }
        }
    }
}
