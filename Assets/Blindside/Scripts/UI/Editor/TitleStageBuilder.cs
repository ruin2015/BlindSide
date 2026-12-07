// Blindside > UI > Build Title Stage — makes the title's 3D background prefab (TitleStage.PrefabPath) and hooks it to the title scene:
//   Seat      turned a little toward the menu side: Crate Long (lengthwise) as the seat, FLARE on it (the sitting loop's first frame,
//             soles on the floor), the MX50 stood on its butt right beside his right thigh, leaning back on the crate's front edge
//   Rise      for getting up (TitleStage.Rise): the stand-up clip (TitleRise.fbx), the gun and the point the right hand takes it by
//   Set       SciFi Warehouse Kit: floor tiles, a back wall with a bay door, pillars, barrels / crates / a pallet / a shelf in the dark
//   Lights    a soft warm pool from above (the hanging lamp), a cool rim from behind, a dim key (the main light), two faint wall lamps
//   Camera    high and a little to his right, close: the lower body only (chest down to the boots), FLARE on the left third (the
//             menu takes the right half), FOV 30, post-processing on
// The title scene (opened additively when it is not the open one, saved, closed again): MainMenuScreen.stagePrefab is set and the
// scene's old Directional Light is switched off (the stage brings its own).
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;
using Blindside.Data;
using Blindside.UI;

namespace Blindside.UITools.EditorTools
{
    public static class TitleStageBuilder
    {
        const string Kit = "Assets/SciFi Warehouse Kit/Prefabs/";
        const string OperatorPath = "Assets/Blindside/Data/Operators/Operator_FLARE.asset";
        const string PosePath = "Assets/3DModels/AnimationPack/TitleSitting.fbx";
        const string TitleScenePath = "Assets/Blindside/Scenes/Title.unity";

        // the seat group: where it stands and how far it turns toward the menu side (+X)
        static readonly Vector3 SeatAt = new Vector3(0f, 0f, 0f);
        const float SeatTurn = 12f;
        // the figure on the crate: hips this far behind the crate's centre line (toward its back) and this far over the seat; the toe
        // bones this far over the floor (the boot soles under them)
        const float HipsBack = .04f, HipLift = .06f, ToeLift = .06f;
        const float CrateH = .60f;   // (Crate Long: 0.64 × 0.60 × 1.27)
        // the gun: its middle this far in from the crate's end (negative: out past it) and this far in front of its front face
        // (negative: behind it); leaning back and in toward the crate by these many degrees from upright
        const float GunIn = .29f, GunFront = .09f, GunBack = 11f, GunLean = -3f;   // (right beside his right leg — within his arm's reach as he gets up — on the crate's front edge)
        const float CrateD = .64f;
        // the camera: where it stands, the point it looks at
        // (close: the lower body only — the frame's top edge cuts him across the belly, his hands on the knees, the boots at the bottom)
        // (a high angle from his right — the camera ~30° up and ~15° to the left — looking down on the knees)
        static readonly Vector3 CamAt = new Vector3(-.45f, 1.27f, -1.78f);
        static readonly Vector3 LookAt = new Vector3(.28f, .12f, -.18f);
        const float CamFov = 30f;
        const float WallZ = 3.4f;

        [MenuItem("Blindside/UI/Build Title Stage")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[TitleStage] edit mode only."); return; }
            var prefab = BuildPrefab();
            if (prefab == null) return;
            HookTitleScene(prefab);
        }

        public static TitleStage BuildPrefab()
        {
            var op = AssetDatabase.LoadAssetAtPath<OperatorData>(OperatorPath);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PosePath);
            if (op == null || op.modelPrefab == null || clip == null) { Debug.LogError("[TitleStage] FLARE or the sitting clip is missing."); return null; }

            var root = new GameObject("TitleStage");
            try
            {
                var stage = root.AddComponent<TitleStage>();
                stage.pose = clip;

                // ---- the seat: crate, figure, gun ----
                var seat = Group("Seat", root.transform, SeatAt, SeatTurn);
                var crate = Place(Kit + "Props/Crates Barrels Pallets/Crate Long.prefab", seat, Vector3.zero, 90f);
                var cb = Bounds(crate);
                var cc = seat.InverseTransformPoint(cb.center);
                crate.transform.localPosition -= new Vector3(cc.x, 0f, cc.z);       // (centred on the seat group)
                cb = Bounds(crate);
                float seatTop = cb.max.y - root.transform.position.y;
                const float halfLen = .635f;                                       // (Crate Long is 1.27 long)

                var fig = (GameObject)PrefabUtility.InstantiatePrefab(op.modelPrefab, seat);
                fig.name = "Figure_" + op.key;
                var ft = fig.transform;
                ft.localPosition = Vector3.zero; ft.localRotation = Quaternion.Euler(0f, 180f, 0f);   // (facing −Z: the camera)
                var fb = Bounds(fig);
                float want = op.animationProfile != null ? op.animationProfile.modelHeight : 1.75f;
                if (fb.size.y > 1e-3f) ft.localScale *= want / fb.size.y;
                var anim = fig.GetComponentInChildren<Animator>();
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // (culled — unseen in edit mode — the graph writes no pose)
                stage.figure = anim;
                // the loop's first frame as the stage plays it (a manual graph, like TitleStage: SampleAnimation places the body
                // differently): the toes ToeLift over the floor, the hips over the crate a little behind its centre line, and the crate
                // cut down to the seat under them (skinned bounds don't follow a pose in edit mode: the bones are measured)
                var graph = PlayableGraph.Create("TitleStageBuild");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var cp = AnimationClipPlayable.Create(graph, clip);
                cp.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Pose", anim).SetSourcePlayable(cp);
                graph.Play();
                cp.SetTime(0f); graph.Evaluate(0f);
                var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                float toes = Mathf.Min(anim.GetBoneTransform(HumanBodyBones.LeftToes).position.y, anim.GetBoneTransform(HumanBodyBones.RightToes).position.y);
                ft.position += Vector3.up * (root.transform.position.y + ToeLift - toes);
                var hipLocal = seat.InverseTransformPoint(hips.position);
                ft.localPosition += new Vector3(-hipLocal.x, 0f, HipsBack - hipLocal.z);
                hipLocal = seat.InverseTransformPoint(hips.position);
                graph.Destroy();
                float seatH = hipLocal.y - HipLift;
                crate.transform.localScale = new Vector3(1f, seatH / CrateH, 1f);   // (fresh instances' bounds can be stale: its known height)
                seatTop = seatH;

                // the gun on its butt in front of the crate's end on his right (−X), muzzle up, leaning back on the crate's front
                // face and a little in toward him; its side to the camera
                var w = op.weapon;
                if (w != null && w.model != null)
                {
                    var gun = (GameObject)PrefabUtility.InstantiatePrefab(w.model, seat);
                    gun.name = "Gun_" + w.name;
                    var muzzle = new Vector3(w.modelForwardSign < 0f ? -1f : 1f, 0f, 0f);
                    gun.transform.localRotation = Quaternion.AngleAxis(GunBack, Vector3.right) * Quaternion.AngleAxis(-GunLean, Vector3.forward)
                                                  * Quaternion.FromToRotation(muzzle, Vector3.up);
                    gun.transform.localPosition = Vector3.zero;
                    var gb = Bounds(gun);
                    var gl = seat.InverseTransformPoint(gb.center);
                    var floorY = root.transform.position.y;
                    gun.transform.localPosition = new Vector3(-halfLen + GunIn - gl.x, 0f, -CrateD * .5f - GunFront - gl.z);
                    gb = Bounds(gun);
                    gun.transform.position += Vector3.up * (floorY - gb.min.y);
                    foreach (var c in gun.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    SetUpRise(stage, gun, w);
                }

                // ---- the warehouse ----
                var set = Group("Set", root.transform, Vector3.zero, 0f);
                for (int ix = -2; ix < 2; ix++)
                    for (int iz = -1; iz < 2; iz++)
                        Place(Kit + "Structures/Floor/Floor Tile 0" + (1 + ((ix + iz + 4) % 2)) + ".prefab", set, new Vector3(ix * 6f, 0f, iz * 6f), 0f);
                // the back wall along X (a wall piece runs along its local Z: turned 90°)
                for (int i = -2; i < 2; i++)
                    Place(Kit + (i == 0 ? "Structures/Walls/Wall BayDoor.prefab" : "Structures/Walls/Wall Plain.prefab"), set, new Vector3(i * 6f, 0f, WallZ), 90f);
                foreach (float x in new[] { -6f, 0f, 6f })
                    Place(Kit + "Structures/Pillars and Beams/Pillar.prefab", set, new Vector3(x, 0f, WallZ - .3f), 0f);
                Place(Kit + "Structures/Structure Props/Pipes 02.prefab", set, new Vector3(-3.2f, 0f, WallZ - .2f), 90f);
                Place(Kit + "Structures/Structure Props/Fusebox 01.prefab", set, new Vector3(-1.6f, 1.4f, WallZ - .2f), 90f);

                // props in the dark around him
                Place(Kit + "Props/Crates Barrels Pallets/Barrel.prefab", set, new Vector3(-2.7f, 0f, 1.9f), 20f);
                Place(Kit + "Props/Crates Barrels Pallets/Barrel.prefab", set, new Vector3(-1.85f, 0f, 2.45f), 70f);
                Place(Kit + "Props/Crates Barrels Pallets/Pallet.prefab", set, new Vector3(2.2f, 0f, 1.8f), 8f);
                Place(Kit + "Props/Crates Barrels Pallets/Crate Short.prefab", set, new Vector3(2.0f, .2f, 1.6f), 5f);
                Place(Kit + "Props/Crates Barrels Pallets/Crate Short.prefab", set, new Vector3(2.75f, .2f, 1.75f), -8f);
                Place(Kit + "Props/Crates Barrels Pallets/Crate Short.prefab", set, new Vector3(2.35f, .8f, 1.7f), 14f);
                Place(Kit + "Props/Crates Barrels Pallets/Crate Long.prefab", set, new Vector3(-3.6f, 0f, .4f), 35f);
                Place(Kit + "Props/Shelves/Shelf Variation 02.prefab", set, new Vector3(8.2f, 0f, WallZ - 1.1f), 0f);
                Place(Kit + "Props/Misc Props/Hanging Light.prefab", set, new Vector3(-.25f, 3.3f, -.35f), 0f);

                // ---- lights ----
                var lights = Group("Lights", root.transform, Vector3.zero, 0f);
                var key = AddLight(lights, "Key", LightType.Directional, Vector3.zero, new Color(1f, .93f, .84f), .18f, 0f);
                key.transform.localRotation = Quaternion.Euler(38f, 152f, 0f);
                key.shadows = LightShadows.Soft; key.shadowStrength = .75f;
                stage.key = key;
                var pool = AddLight(lights, "Pool", LightType.Spot, new Vector3(-.25f, 3.1f, -.35f), new Color(1f, .86f, .68f), 30f, 7f);
                pool.spotAngle = 70f; pool.innerSpotAngle = 28f; pool.shadows = LightShadows.Soft;
                pool.transform.LookAt(seat.position + Vector3.up * .8f);
                var rim = AddLight(lights, "Rim", LightType.Spot, new Vector3(1.6f, 2.5f, 2.3f), new Color(.45f, .68f, 1f), 26f, 7f);
                rim.spotAngle = 45f; rim.innerSpotAngle = 20f;
                rim.transform.LookAt(seat.position + Vector3.up * 1.0f);
                var wl = AddLight(lights, "WallLampL", LightType.Point, new Vector3(-4.2f, 2.4f, WallZ - .6f), new Color(.35f, .75f, .85f), 2.2f, 3.5f);
                var wr = AddLight(lights, "WallLampR", LightType.Point, new Vector3(4.0f, 2.6f, WallZ - .6f), new Color(1f, .55f, .3f), 1.6f, 3.2f);

                // ---- the camera ----
                var cgo = new GameObject("TitleCamera");
                cgo.transform.SetParent(root.transform, false);
                var cam = cgo.AddComponent<Camera>();
                cam.fieldOfView = CamFov; cam.nearClipPlane = .1f; cam.farClipPlane = 40f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.035f, .04f, .05f);
                cam.cullingMask = ~(1 << 5);   // (never the UI layer)
                cam.transform.localPosition = CamAt;
                cam.transform.localRotation = Quaternion.LookRotation(LookAt - CamAt, Vector3.up);
                var cd = cgo.AddComponent<UniversalAdditionalCameraData>();
                cd.renderPostProcessing = true;
                cd.antialiasing = AntialiasingMode.None;
                cam.enabled = false;
                stage.cam = cam;

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(TitleStage.PrefabPath));
                var saved = PrefabUtility.SaveAsPrefabAsset(root, TitleStage.PrefabPath, out bool ok);
                if (!ok) { Debug.LogError("[TitleStage] the prefab could not be saved."); return null; }
                Debug.Log($"[TitleStage] {TitleStage.PrefabPath}: seat top {seatTop:0.00}, hips {hipLocal.y:0.00} over the floor");
                return saved.GetComponent<TitleStage>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        // the rise (TitleStage.Rise): the stand-up clip, the gun, and where on it (its own space) the right hand takes it
        const string RisePath = "Assets/3DModels/AnimationPack/TitleRise.fbx";
        const float GrabFromRear = .74f, GrabHeight = .55f;   // (on the barrel above the handguard: about his shoulder's height as he comes off the seat)
        const float GrabSlice = .012f;                        // (half the length of gun the cross-section is taken over)
        static void SetUpRise(TitleStage stage, GameObject gun, WeaponData w)
        {
            stage.rise = AssetDatabase.LoadAssetAtPath<AnimationClip>(RisePath);
            if (stage.rise == null) Debug.LogWarning("[TitleStage] the stand-up clip is missing: " + RisePath);
            stage.gun = gun.transform;
            var mesh = new UnityEngine.Bounds(); bool first = true;
            foreach (var mf in gun.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                var m = gun.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    var q = m.MultiplyPoint3x4(corner);
                    if (first) { mesh = new UnityEngine.Bounds(q, Vector3.zero); first = false; } else mesh.Encapsulate(q);
                }
            }
            float sign = w.modelForwardSign >= 0f ? 1f : -1f;
            float rearX = sign > 0f ? mesh.min.x : mesh.max.x;
            stage.gunForward = new Vector3(sign, 0f, 0f);
            var grab = new Vector3(rearX + sign * GrabFromRear * mesh.size.x, mesh.min.y + GrabHeight * mesh.size.y, mesh.center.z);
            // the hand closes round what is actually there (the barrel): the middle of the mesh's cross-section at that length
            // (GrabHeight is only the fallback, for a mesh with no vertices near it)
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity; bool any = false;
            foreach (var mf in gun.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = gun.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var q = m.MultiplyPoint3x4(v);
                    if (Mathf.Abs(q.x - grab.x) > GrabSlice) continue;
                    lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); any = true;
                }
            }
            if (any) { grab.y = (lo.y + hi.y) * .5f; grab.z = (lo.z + hi.z) * .5f; }
            stage.gunGrab = grab;
        }

        static void HookTitleScene(TitleStage prefab)
        {
            var open = EditorSceneManager.GetSceneByPath(TitleScenePath);
            bool opened = false;
            if (!open.IsValid() || !open.isLoaded) { open = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Additive); opened = true; }
            bool changed = false;
            foreach (var r in open.GetRootGameObjects())
            {
                var menu = r.GetComponentInChildren<MainMenuScreen>(true);
                if (menu != null && menu.stagePrefab != prefab) { menu.stagePrefab = prefab; EditorUtility.SetDirty(menu); changed = true; }
                if (r.name == "Directional Light" && r.activeSelf) { r.SetActive(false); changed = true; }
            }
            if (changed) { EditorSceneManager.MarkSceneDirty(open); EditorSceneManager.SaveScene(open); }
            if (opened) EditorSceneManager.CloseScene(open, true);
            Debug.Log(changed ? "[TitleStage] the title scene's menu now shows the stage" : "[TitleStage] the title scene was already hooked");
        }

        // ---- helpers -------------------------------------------------------------------------------------------------------------
        static Transform Group(string name, Transform parent, Vector3 pos, float yaw)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = pos; g.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        static GameObject Place(string path, Transform parent, Vector3 pos, float yaw)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (pf == null) { Debug.LogWarning("[TitleStage] missing " + path); return new GameObject("Missing"); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            l.type = type; l.color = c; l.intensity = intensity;
            if (type != LightType.Directional) l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
