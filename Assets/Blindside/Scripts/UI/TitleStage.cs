// The title's 3D background (MainMenuScreen): FLARE sitting on a crate in a dim warehouse corner, legs a little apart, forearms on
// the thighs, the MX50 stood beside him. The set is a prefab (TitleStage.PrefabPath, made by Blindside > UI > Build Title Stage)
// placed far under everything (Origin) with its own still camera into a 1920×1080 RenderTexture that the menu shows full screen.
//   figure   the operator's model; its sitting loop (TitleSitting.fbx, humanoid) is played by a manual PlayableGraph, so the pose is a
//            function of t (Evaluate) in play and in previews alike. Only `motion` of the loop's movement is kept: the loop is mixed
//            with its own first frame held still. The hands are then laid on top of the thighs by two-bone IK (`handAlong`,
//            `handHeight`, `handOut`, `elbowOut`, `fingersIn`: the elbows a little out, the palm down on the thigh, the fingers in — the model's thick
//            trousers would swallow the clip's own hands)
//   rise     ニューゲーム / 読み込み: he gets up off the crate and takes his gun first (TitleStage.Rise.cs, SetRise)
//   look     the stage sets the active scene's ambient, fog and main light while it lives (the old values come back on destroy)
// In play the pose is applied again in LateUpdate (after the Animator's own pass). The camera renders only while the menu shows
// (SetLive) or once on demand (RenderNow). Nothing is allocated per frame.
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Blindside.UI
{
    // ExecuteAlways: for OnDestroy (a preview's stage dies with its preview scene in edit mode, and its RenderTexture and graph must go
    // with it — without this they would pile up in the GPU's memory, one per preview) and LateUpdate (play only)
    [ExecuteAlways]
    [AddComponentMenu("Blindside/UI/Title Stage")]
    public partial class TitleStage : MonoBehaviour, ITimedEffect
    {
        public static readonly Vector3 Origin = new Vector3(0f, -2000f, 0f);   // (beyond any other camera's far plane)
        public const int TexW = 1920, TexH = 1080;
        public const string PrefabPath = "Assets/Blindside/Prefabs/Title/TitleStage.prefab";

        [Tooltip("The stage camera (renders into the stage's RenderTexture; it does not move).")]
        public Camera cam;
        [Tooltip("The seated operator (humanoid).")]
        public Animator figure;
        [Tooltip("The sitting loop played on the figure.")]
        public AnimationClip pose;
        [Tooltip("The main light (rim and lit side of the toon shading).")]
        public Light key;

        [Header("Pose")]
        [Tooltip("How much of the loop's movement is kept (0: the first frame held still, 1: the loop as it is).")]
        [Range(0f, 1f)] public float motion = .3f;
        [Tooltip("Where each wrist rests along its thigh (0: the hip joint, 1: the knee).")]
        [Range(0f, 1f)] public float handAlong = .6f;
        [Tooltip("The wrist this far (metres) over the thigh's bone line — the trousers' top (~0.10) plus the hand's thickness.")]
        public float handHeight = .125f;
        [Tooltip("…and this far (metres) out to the side of it.")]
        public float handOut = .045f;
        [Tooltip("The elbows turned out to the sides (0: as the clip has them, 1: straight out) — the arms a little spread.")]
        [Range(0f, 1f)] public float elbowOut = .7f;
        [Tooltip("The fingers' direction on the thigh (0: down it toward the knee, 1: across it toward the body's middle).")]
        [Range(0f, 1f)] public float fingersIn = .8f;
        [Tooltip("How much of the hand's turn about the forearm is taken by the forearm (the rest by the wrist).")]
        [Range(0f, 1f)] public float forearmTwist = .6f;

        [Header("Look")]
        public Color ambient = new Color(.10f, .11f, .14f);
        public Color fogColor = new Color(.035f, .04f, .05f);
        public float fogStart = 2.5f, fogEnd = 10f;
        [Tooltip("Environment reflections (the sky's): low, so the metal stays dark.")]
        public float reflections = .25f;

        RenderTexture rt;
        PlayableGraph graph;
        AnimationClipPlayable still, moving;
        float time;
        bool ready, lookSet;
        Transform hips;
        readonly Arm[] arms = new Arm[2];

        // one arm and the thigh its hand rests on
        struct Arm
        {
            public Transform upper, lower, hand, index, middle, little, leg, knee;
            public bool left;
            public bool Ok => upper != null && lower != null && hand != null && leg != null && knee != null;
        }

        // the scene's look before the stage set its own
        AmbientMode oldMode; Color oldAmbient; SphericalHarmonicsL2 oldProbe; bool oldFog; FogMode oldFogMode; Color oldFogColor;
        float oldFogStart, oldFogEnd, oldReflections; Light oldSun;
        UnityEngine.SceneManagement.Scene lookScene;

        public RenderTexture Texture { get { Init(); return rt; } }

        /// <summary>One run of the sitting loop.</summary>
        public float Duration => pose != null && pose.length > 0f ? pose.length : 1f;

        /// <summary>A stage at Origin (null without a prefab).</summary>
        public static TitleStage Spawn(TitleStage prefab)
        {
            if (prefab == null) return null;
            var s = Instantiate(prefab, Origin, Quaternion.identity);
            s.name = "TitleStage";
            if (!Application.isPlaying) s.gameObject.hideFlags = HideFlags.DontSave;   // (previews: never saved into an open scene)
            s.Init();
            return s;
        }

        void Init()
        {
            if (ready) return;
            ready = true;
            if (cam != null)
            {
                rt = new RenderTexture(TexW, TexH, 24) { name = "TitleStageRT", antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.enabled = false;
            }
            if (figure != null && pose != null)
            {
                figure.applyRootMotion = false;
                figure.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // previews pose and render more than once in one editor frame (sitting, then the rise): without this the skin keeps
                // the first pose of the frame while the bones, the gun and the camera move on
                if (!Application.isPlaying)
                    foreach (var skin in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
                graph = PlayableGraph.Create("TitleStagePose");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Pose", figure);
                var mixer = AnimationMixerPlayable.Create(graph, 2);
                still = AnimationClipPlayable.Create(graph, pose);
                moving = AnimationClipPlayable.Create(graph, pose);
                still.SetApplyFootIK(false); moving.SetApplyFootIK(false);
                still.SetTime(0.0);
                graph.Connect(still, 0, mixer, 0);
                graph.Connect(moving, 0, mixer, 1);
                mixer.SetInputWeight(0, 1f - motion);
                mixer.SetInputWeight(1, motion);
                output.SetSourcePlayable(RiseGraph(mixer));        // (the stand-up clip beside the sitting loop: TitleStage.Rise)
                graph.Play();
                if (figure.isHuman)
                {
                    hips = figure.GetBoneTransform(HumanBodyBones.Hips);
                    arms[0] = ArmOf(true);
                    arms[1] = ArmOf(false);
                    InitRise();
                }
            }
            SetLook();
            Evaluate(0f);
        }

        void SetLook()
        {
            oldMode = RenderSettings.ambientMode; oldAmbient = RenderSettings.ambientLight; oldProbe = RenderSettings.ambientProbe;
            oldFog = RenderSettings.fog; oldFogMode = RenderSettings.fogMode; oldFogColor = RenderSettings.fogColor;
            oldFogStart = RenderSettings.fogStartDistance; oldFogEnd = RenderSettings.fogEndDistance; oldSun = RenderSettings.sun;
            oldReflections = RenderSettings.reflectionIntensity;
            lookSet = true;
            lookScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            RenderSettings.reflectionIntensity = reflections;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            if (key != null) RenderSettings.sun = key;
        }

        void RestoreLook()
        {
            if (!lookSet) return;
            lookSet = false;
            // only into the scene whose look was changed (a preview scene closing, or the title unloading, leaves another one active)
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() != lookScene) return;
            RenderSettings.ambientMode = oldMode; RenderSettings.ambientLight = oldAmbient; RenderSettings.ambientProbe = oldProbe;
            RenderSettings.fog = oldFog; RenderSettings.fogMode = oldFogMode; RenderSettings.fogColor = oldFogColor;
            RenderSettings.fogStartDistance = oldFogStart; RenderSettings.fogEndDistance = oldFogEnd;
            RenderSettings.sun = oldSun;
            RenderSettings.reflectionIntensity = oldReflections;
        }

        /// <summary>The figure `t` seconds into its loop.</summary>
        public void Evaluate(float t)
        {
            if (!ready) Init();
            time = t;
            ApplyPose();
        }

        void LateUpdate()
        {
            if (Application.isPlaying && ready) ApplyPose();   // (the Animator's pass in the frame came after the menu's Update)
        }

        void ApplyPose()
        {
            if (!graph.IsValid() || pose == null || pose.length <= 0f) return;
            moving.SetTime(time % pose.length);
            float w = PrepareRise();
            graph.Evaluate(0f);
            if (hips == null) return;
            if (riseT >= 0f) { RisePose(w); return; }
            for (int i = 0; i < arms.Length; i++) if (arms[i].Ok) RestHand(arms[i], handAlong, handHeight, 1f);
            RiseHome();
        }

        Arm ArmOf(bool left)
        {
            var a = figure;
            return new Arm
            {
                upper = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
                lower = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm),
                hand = a.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
                index = a.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal),
                middle = a.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal),
                little = a.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal),
                leg = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                knee = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg),
                left = left,
            };
        }

        // the hand laid on top of its thigh: the wrist handAlong down the thigh, handHeight over its bone line (two-bone IK: the elbow
        // bent to the distance, the upper arm swung to the point, the elbow turned out), then the palm laid on the thigh, the fingers
        // pointing in across it
        // (`along` / `height` in place of handAlong / handHeight; `weight` < 1: the arm only that far from the clip's toward it)
        void RestHand(Arm m, float along, float height, float weight)
        {
            if (weight <= 0f) return;
            Quaternion u0 = m.upper.localRotation, l0 = m.lower.localRotation, h0 = m.hand.localRotation;
            LayHand(m, along, height);
            if (weight >= 1f) return;
            m.upper.localRotation = Quaternion.Slerp(u0, m.upper.localRotation, weight);
            m.lower.localRotation = Quaternion.Slerp(l0, m.lower.localRotation, weight);
            m.hand.localRotation = Quaternion.Slerp(h0, m.hand.localRotation, weight);
        }

        void LayHand(Arm m, float along, float height)
        {
            Vector3 hip = m.leg.position, knee = m.knee.position;
            var axis = knee - hip;
            if (axis.sqrMagnitude < 1e-6f) return;
            axis.Normalize();
            var up = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
            var outward = Vector3.Cross(axis, up);
            if (Vector3.Dot(outward, hip - hips.position) < 0f) outward = -outward;
            var target = hip + (knee - hip) * along + up * height + outward * handOut;

            // the elbow: its inner angle set so the shoulder-to-wrist distance is the target's
            Vector3 a = m.upper.position, b = m.lower.position, c = m.hand.position;
            float lab = (b - a).magnitude, lbc = (c - b).magnitude;
            float lat = Mathf.Clamp((target - a).magnitude, Mathf.Abs(lab - lbc) + 1e-3f, lab + lbc - 1e-3f);
            float now = Vector3.Angle(a - b, c - b);
            float want = Mathf.Acos(Mathf.Clamp((lab * lab + lbc * lbc - lat * lat) / (2f * lab * lbc), -1f, 1f)) * Mathf.Rad2Deg;
            var bend = Vector3.Cross(a - b, c - b);
            if (bend.sqrMagnitude > 1e-8f) m.lower.rotation = Quaternion.AngleAxis(want - now, bend.normalized) * m.lower.rotation;
            // the upper arm: swung so the wrist reaches the target
            var reach = m.hand.position - a;
            if (reach.sqrMagnitude > 1e-8f) m.upper.rotation = Quaternion.FromToRotation(reach, target - a) * m.upper.rotation;
            // the elbow turned out (about the shoulder-to-wrist line, so the wrist stays): toward the side and a little back
            var line = target - a;
            if (line.sqrMagnitude > 1e-8f)
            {
                line.Normalize();
                var back = -Vector3.ProjectOnPlane(axis, Vector3.up).normalized;
                var elbowNow = Vector3.ProjectOnPlane(m.lower.position - a, line);
                var elbowPole = Vector3.ProjectOnPlane(outward + back * .4f, line);
                if (elbowNow.sqrMagnitude > 1e-8f && elbowPole.sqrMagnitude > 1e-8f)
                {
                    var elbowTo = Vector3.Slerp(elbowNow.normalized, elbowPole.normalized, elbowOut);
                    m.upper.rotation = Quaternion.FromToRotation(elbowNow, elbowTo) * m.upper.rotation;
                }
            }

            // the hand: its frame (along the fingers, the back of the hand) turned to lie on the thigh — the back up, the fingers
            // between down the thigh and across it to the inside (fingersIn). The palm is the side the hand's handedness says
            // (index − little) × fingers is: the palm for a left hand, the back for a right one.
            if (m.index == null || m.middle == null || m.little == null) return;
            var fingers = m.middle.position - m.hand.position;
            var palm = Vector3.Cross(m.index.position - m.little.position, fingers);
            if (palm.sqrMagnitude < 1e-8f || fingers.sqrMagnitude < 1e-8f) return;
            if (!m.left) palm = -palm;
            var down = Vector3.ProjectOnPlane(axis, up).normalized;
            var point = Vector3.Slerp(down, -outward, fingersIn);
            var turn = Quaternion.LookRotation(point, up) * Quaternion.Inverse(Quaternion.LookRotation(fingers, -palm));
            var lying = turn * m.hand.rotation;
            // part of that turn taken by the forearm (its twist about its own line), so the wrist does not wring
            var fore = m.hand.position - m.lower.position;
            if (fore.sqrMagnitude > 1e-8f)
            {
                fore.Normalize();
                // swing-twist: the twist's angle from the turn's vector part along the forearm and its scalar part
                float s = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), fore);
                float angle = 2f * Mathf.Atan2(s, turn.w) * Mathf.Rad2Deg;
                if (angle > 180f) angle -= 360f; else if (angle < -180f) angle += 360f;
                m.lower.rotation = Quaternion.AngleAxis(angle * forearmTwist, fore) * m.lower.rotation;
            }
            m.hand.rotation = lying;
        }

        public void SetLive(bool on)
        {
            if (!ready) Init();
            if (cam != null && cam.enabled != on) cam.enabled = on;
        }

        public void RenderNow()
        {
            if (!ready) Init();
            if (cam != null) cam.Render();
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (cam != null) cam.targetTexture = null;
            if (rt != null) { rt.Release(); if (Application.isPlaying) Destroy(rt); else DestroyImmediate(rt); }
            RestoreLook();
        }
    }
}
