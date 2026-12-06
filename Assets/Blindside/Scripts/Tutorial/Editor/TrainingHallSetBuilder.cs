// The training hall's set — Blindside > Tutorial > Build Training Hall Set.
// Assembles Resources/Tutorial/Hall/TrainingHallSet.prefab, which TutorialStage drops over the tutorial map (16 x 16) in place of the
// old white-panel hall: a warehouse built from the SciFi Warehouse Kit's 6 m modules (floor, walls, catwalk, ceiling, the corridor
// outside the west door), dressed with that kit's props and the hall's own kit (TrainingHallKit.fbx: targets, barriers, tyres,
// lockers …), standing in a forest clearing (Ultimate Nature – Starter: spruces, rocks, cliffs, mountains).
//   layout     world x = grid x, world z = -grid y. Interior x -4.5 … 19.5 (4 modules), grid y -7.4 … 22.6 (5 modules) so the west
//              wall's door module is centred on TutorialStage.DoorRow. Wall prefabs: pivot at one end, 6 m along local +z, the
//              inside (where wall-mounted props stick out) is local +x.
//   moving     DoorPanelL / DoorPanelR (TutorialStage.SetDoorOpen) and HallCeiling (SetCeiling: the entrance shot only).
//   stripped   colliders, lights, scripts — the set is scenery; the map's own walls and floor logic are untouched.
// Also makes what the set needs: the hall textures' import settings, the materials (M_*.mat beside the textures) and the kit
// FBX's material remap. Running it again rebuilds everything in place. Render Preview draws the set with the map's walls, without Play.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Blindside.Flow;
using Blindside.Map;

namespace Blindside.Tutorial.EditorTools
{
    public static class TrainingHallSetBuilder
    {
        const string Dir = "Assets/Blindside/Resources/Tutorial/Hall/";
        const string SetPath = Dir + "TrainingHallSet.prefab";
        const string KitPath = Dir + "TrainingHallKit.fbx";
        static readonly string[] PackRoots = { "Assets/SciFi Warehouse Kit", "Assets/InnerverseInteractive" };
        const float Mod = 6f, CeilY = 9f;

        static float XW => TutorialStage.HallX0;
        static float XE => TutorialStage.HallX1;
        static float ZN => -TutorialStage.HallY0;
        static float ZS => -TutorialStage.HallY1;
        static int NX => Mathf.RoundToInt((XE - XW) / Mod);
        static int NZ => Mathf.RoundToInt((ZN - ZS) / Mod);
        static Vector3 G(float gx, float gy, float h = 0f) => new Vector3(gx, h, -gy);

        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        // ================================================================
        //  Build
        // ================================================================
        [MenuItem("Blindside/Tutorial/Build Training Hall Set")]
        public static void Build()
        {
            prefabs.Clear(); mats.Clear();
            PrepareAssets();
            var root = new GameObject("TrainingHallSet");
            try
            {
                BuildFloor(Child(root, "Floor"));
                BuildWalls(Child(root, "Walls"));
                BuildDressing(Child(root, "Dressing"));
                BuildCorridor(Child(root, "Corridor"));
                BuildCeiling(Child(root, "HallCeiling"));
                BuildDoor(root.transform);
                BuildExterior(Child(root, "Exterior"));
                Strip(root);
                PrefabUtility.SaveAsPrefabAsset(root, SetPath);
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainingHall] built " + SetPath);
        }

        static Transform Child(GameObject root, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go.transform;
        }

        // ---------------------------------------------------------------- assets: import settings, materials, the kit's remap
        static void PrepareAssets()
        {
            foreach (var path in Directory.GetFiles(Dir, "*_N.png"))
            {
                var ti = AssetImporter.GetAtPath(path.Replace('\\', '/')) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            }
            foreach (var path in Directory.GetFiles(Dir, "T_*.png"))
            {
                var ti = AssetImporter.GetAtPath(path.Replace('\\', '/')) as TextureImporter;
                if (ti != null && ti.anisoLevel != 8) { ti.anisoLevel = 8; ti.SaveAndReimport(); }
            }

            // the map's walls (TutorialStage: one atlas per kind — side face below, top face in the upper quarter)
            Mat("M_Wall_Plywood", "T_Wall_Plywood", true, Color.white, 0f, .22f);
            Mat("M_Wall_Block", "T_Wall_Block", true, new Color(.8f, .78f, .74f), 0f, .15f);
            Mat("M_Wall_Steel", "T_Wall_Steel", true, Color.white, .75f, .5f);
            // the hall's own kit (names as in the FBX)
            Mat("M_Hall_Metal", "T_Metal", true, Color.white, .8f, .5f);
            Mat("M_Hall_MetalDark", "T_Metal", true, new Color(.25f, .27f, .3f), .7f, .45f);
            Mat("M_Hall_Yellow", "T_Metal", true, new Color(.95f, .72f, .1f), .2f, .45f);
            Mat("M_Hall_Blue", "T_Metal", true, new Color(.16f, .3f, .52f), .2f, .45f);
            Mat("M_Hall_Red", "T_Metal", true, new Color(.7f, .12f, .1f), .2f, .5f);
            Mat("M_Hall_Rubber", "T_Rubber", true, Color.white, 0f, .15f);
            Mat("M_Hall_Crate", "T_Crate", true, Color.white, 0f, .2f);
            Mat("M_Hall_Target", "T_Target", false, Color.white, 0f, .1f);
            Mat("M_Hall_Hazard", "T_Hazard", false, Color.white, 0f, .3f);
            Mat("M_Hall_Concrete", "T_Hall_Wall", true, Color.white, 0f, .15f);
            var glow = Mat("M_Hall_LampGlow", null, false, Color.black, 0f, 0f);
            glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(1f, .97f, .9f) * 3f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            // the set's own surfaces
            Mat("M_Hall_Paint", "T_Hall_Floor", false, new Color(.95f, .74f, .1f), 0f, .3f);
            Tile(Mat("M_Hall_HazardFloor", "T_Hazard", false, Color.white, 0f, .3f), new Vector2(1.2f, 5.6f), Vector2.zero);
            Tile(Mat("M_Hall_Apron", "T_Hall_Floor", true, new Color(.42f, .42f, .43f), 0f, .2f), new Vector2(10f, 12f), Vector2.zero);
            Mat("M_Hall_Roof", "T_Metal", true, new Color(.3f, .32f, .34f), .5f, .35f);
            for (int i = 0; i < 4; i++)
                Tile(Mat("M_Hall_Sign" + i, "T_Signs", false, Color.white, 0f, .2f), new Vector2(1f, .25f), new Vector2(0f, .75f - .25f * i));
            Tile(Mat("M_Hall_Ground", "T_Ground", true, Color.white, 0f, .05f), new Vector2(16f, 16f), Vector2.zero);
            // the nature pack's rocks are painted from a palette (cream, bright moss): plain weathered stone here, and a duller bush
            Mat("M_Hall_Rock", null, false, new Color(.4f, .39f, .37f), 0f, .08f);
            var leaves = FindAsset<Material>("UNS_Bush_Leaves");
            if (leaves != null)
            {
                var bush = AssetDatabase.LoadAssetAtPath<Material>(Dir + "M_Hall_Bush.mat");
                if (bush == null) { bush = new Material(leaves); AssetDatabase.CreateAsset(bush, Dir + "M_Hall_Bush.mat"); }
                else { bush.shader = leaves.shader; bush.CopyPropertiesFromMaterial(leaves); }
                bush.SetColor("_BaseColor", new Color(.3f, .39f, .17f));
                EditorUtility.SetDirty(bush);
                mats["M_Hall_Bush"] = bush;
            }
            AssetDatabase.SaveAssets();

            var mi = AssetImporter.GetAtPath(KitPath) as ModelImporter;
            if (mi != null)
            {
                foreach (var kv in mats)
                    if (kv.Key.StartsWith("M_Hall_")) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                mi.SaveAndReimport();
            }
        }

        static Material Mat(string name, string tex, bool normal, Color col, float metal, float smooth)
        {
            string path = Dir + name + ".mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + tex + ".png"));
            var n = normal && tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + tex + "_N.png") : null;
            m.SetTexture("_BumpMap", n);
            if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static Material Tile(Material m, Vector2 scale, Vector2 offset)
        {
            m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset);
            EditorUtility.SetDirty(m);
            return m;
        }

        static T FindAsset<T>(string name) where T : Object
        {
            // a pack ships each prop twice (the model and the prefab made from it): the prefab is the one with its materials and LODs
            T found = null;
            foreach (var g in AssetDatabase.FindAssets(name + " t:" + typeof(T).Name, PackRoots))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) != name) continue;
                if (p.EndsWith(".prefab")) return AssetDatabase.LoadAssetAtPath<T>(p);
                if (found == null) found = AssetDatabase.LoadAssetAtPath<T>(p);
            }
            return found;
        }

        // ---------------------------------------------------------------- placing
        /// <summary>A pack prefab by file name, or one of the hall kit's props (Kit_*).</summary>
        static GameObject Prefab(string name)
        {
            if (prefabs.TryGetValue(name, out var p)) return p;
            if (name.StartsWith("Kit_"))
            {
                var kit = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
                var t = kit != null ? kit.transform.Find(name) : null;
                p = t != null ? t.gameObject : null;
            }
            else p = FindAsset<GameObject>(name);
            if (p == null) Debug.LogWarning("[TrainingHall] no prefab named " + name);
            prefabs[name] = p;
            return p;
        }

        /// <summary>By its pivot: the prefab's own offset and rotation are dropped (modules, wall-mounted props).</summary>
        static GameObject Put(string name, Transform parent, Vector3 pos, float yaw)
        {
            var p = Prefab(name);
            if (p == null) return null;
            var go = Object.Instantiate(p, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        /// <summary>By its bounds: centred on pos, standing on pos.y (free-standing props, whatever their pivot).</summary>
        static GameObject Drop(string name, Transform parent, Vector3 pos, float yaw, float scale = 1f)
        {
            var p = Prefab(name);
            if (p == null) return null;
            var go = Object.Instantiate(p, parent);
            go.name = name;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * p.transform.rotation;
            go.transform.localScale = p.transform.localScale * scale;
            go.transform.position = Vector3.zero;
            var b = BoundsOf(go);
            go.transform.position = pos - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        /// <summary>The prop's materials swapped for one of the set's: every slot, or only the slots using `only`.</summary>
        static GameObject Repaint(GameObject go, string mat, string only = null)
        {
            if (go == null || !mats.ContainsKey(mat)) return go;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (only == null || (ms[i] != null && ms[i].name == only)) ms[i] = mats[mat];
                r.sharedMaterials = ms;
            }
            return go;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, string mat, bool shadows = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mats[mat];
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A sign plate: readable from the side `yaw` turns it to (0: from the south, 270: from the east).</summary>
        static void Sign(Transform parent, int row, Vector3 centre, float yaw, float width)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Sign" + row;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(width, width * .25f, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mats["M_Hall_Sign" + row];
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void NoShadows(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Strip(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<ReflectionProbe>(true)) Object.DestroyImmediate(c);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        }

        // ---------------------------------------------------------------- the hall
        static void BuildFloor(Transform t)
        {
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                    Put("Floor Tile 0" + (1 + (i + j * 3) % 4), t, new Vector3(XW + Mod * i, -.02f, ZS + Mod * j), 0f);
            NoShadows(t);

            // painted on the concrete: the shoot house's footprint and the hazard strip inside the door
            float w = TutorialStage.SetW, h = TutorialStage.SetH, y = -.016f, k = .1f;
            Box("PaintN", t, G(w * .5f - .5f, -.5f, y), new Vector3(w + k, .006f, k), "M_Hall_Paint");
            Box("PaintS", t, G(w * .5f - .5f, h - .5f, y), new Vector3(w + k, .006f, k), "M_Hall_Paint");
            Box("PaintW", t, G(-.5f, h * .5f - .5f, y), new Vector3(k, .006f, h + k), "M_Hall_Paint");
            Box("PaintE", t, G(w - .5f, h * .5f - .5f, y), new Vector3(k, .006f, h + k), "M_Hall_Paint");
            Box("DoorHazard", t, G(XW + .65f, TutorialStage.DoorRow, y), new Vector3(.6f, .006f, 2.8f), "M_Hall_HazardFloor");
        }

        static void BuildWalls(Transform t)
        {
            string[] west = { "Wall Plain", "Wall Door", "Wall Plain", "Wall BayDoor", "Wall Window" };    // from the south
            string[] east = { "Wall Plain", "Wall Window", "Wall Plain", "Wall Window", "Wall Plain" };
            string[] north = { "Wall Window", "Wall Plain", "Wall Plain", "Wall Window" };                 // from the west
            string[] south = { "Wall Plain", "Wall Window", "Wall Window", "Wall Plain" };
            for (int j = 0; j < NZ; j++)
            {
                Put(west[j % west.Length], t, new Vector3(XW, 0f, ZS + Mod * j), 0f);
                Put(east[j % east.Length], t, new Vector3(XE, 0f, ZS + Mod * (j + 1)), 180f);
                if (j > 0) { Put("Wall Support", t, new Vector3(XW, 0f, ZS + Mod * j), 0f); Put("Wall Support", t, new Vector3(XE, 0f, ZS + Mod * j), 180f); }
            }
            for (int i = 0; i < NX; i++)
            {
                Put(north[i % north.Length], t, new Vector3(XW + Mod * i, 0f, ZN), 90f);
                Put(south[i % south.Length], t, new Vector3(XW + Mod * (i + 1), 0f, ZS), 270f);
                if (i > 0) { Put("Wall Support", t, new Vector3(XW + Mod * i, 0f, ZN), 90f); Put("Wall Support", t, new Vector3(XW + Mod * i, 0f, ZS), 270f); }
            }
            NoShadows(t);   // (9 m of wall would put the whole floor in shade)
        }

        static void BuildDressing(Transform t)
        {
            // ---- east: the observation catwalk along the wall (rails toward the hall), stores under it
            for (int j = 1; j < NZ; j++) Put("Catwalk Long Rails", t, new Vector3(XE - .15f, 0f, ZS + Mod * (j + 1)), 180f);
            Drop("Pallet Variation 06", t, G(18.3f, 1.6f), 0f);
            Drop("Pallet Variation 07", t, G(18.3f, 5.8f), 90f);
            Drop("Pallet Variation 01", t, G(18.2f, -3.2f), 0f);
            Drop("Kit_Lockers", t, G(18.6f, 10.2f), 270f);
            Drop("Kit_Workbench", t, G(18.5f, 13.4f), 90f);
            Drop("Garbage Bin", t, G(16.9f, -5.9f), 0f);

            // ---- north: storage racks against the wall, pallets and a cart in front
            for (int k = 0; k < 3; k++) Drop("Shelf Variation 0" + (k == 1 ? 3 : k == 2 ? 5 : 2), t, new Vector3(XW + 3.9f + 6.4f * k, 0f, ZN - 1.15f), 0f);
            Drop("Pallet Variation 02", t, G(1.2f, -3.7f), 8f);
            Drop("Pallet Variation 05", t, G(3.3f, -4.1f), -6f);
            Drop("Pallet Variation 08", t, G(9.6f, -3.6f), 90f);
            Drop("Pallet Variation 03", t, G(11.8f, -3.9f), 4f);
            Drop("Cart", t, G(6.6f, -2.7f), 28f);
            Drop("Barrel", t, G(14.2f, -3.3f), 0f); Drop("Barrel", t, G(15.2f, -3.6f), 40f); Drop("Barrel", t, G(14.7f, -2.4f), 110f);
            Sign(t, 2, new Vector3((XW + XE) * .5f, 6.7f, ZN - .2f), 0f, 7f);

            // ---- south: the firing lane — targets in front of bullet traps, barriers on the line
            for (int k = 0; k < 5; k++)
            {
                float gx = 1.5f + 3f * k;
                Drop("Kit_BulletTrap", t, G(gx, 22.1f), 0f);
                Drop("Kit_Target", t, G(gx, 21.2f), 0f);
            }
            Drop("Kit_Barrier", t, G(2f, 17.6f), 0f); Drop("Kit_Barrier", t, G(7.5f, 17.6f), 0f); Drop("Kit_Barrier", t, G(13f, 17.6f), 0f);
            Drop("Kit_Tyres", t, G(-2.6f, 17.3f), 0f); Drop("Kit_Tyres", t, G(-3.2f, 17.9f), 30f); Drop("Kit_Tyres", t, G(16.9f, 18.3f), 0f);
            Drop("Kit_CrateStack", t, G(16.6f, 20.6f), 20f);
            Drop("Kit_Crate", t, G(-3.2f, 20.7f), 12f);
            Sign(t, 0, new Vector3(XW + Mod * 2.5f, 5.2f, ZS + .2f), 180f, 4f);   // mid-module: clear of the wall supports

            // ---- west: the way in (kept clear), the bay door, drums by the wall
            Drop("Pallet Variation 09", t, G(-2.9f, 7.6f), 0f);
            Drop("Barrel", t, G(-3.7f, 9.7f), 0f); Drop("Barrel", t, G(-2.9f, 10.2f), 70f);
            Drop("Kit_BarrelRed", t, G(-3.8f, 6f), 0f); Drop("Kit_BarrelBlue", t, G(-3.8f, -5.6f), 0f); Drop("Kit_BarrelBlue", t, G(-3.1f, -6.1f), 0f);
            Drop("Garbage Bin", t, G(-3.9f, 16.7f), 0f);
            Put("Fire Extinguisher", t, G(XW, 11.6f, 0f), 0f);
            Put("Fusebox 01", t, G(XW, 16.4f, 1.3f), 0f);
            Put("Exit Sign", t, G(XW, TutorialStage.DoorRow, 2.95f), 0f);
            Put("Security Cam", t, G(XW, 8.6f, 4.6f), 0f);
            Put("Pipes 05", t, G(XW, 7.6f, .5f), 0f);
            Put("Pipes 05", t, new Vector3(XE, .5f, ZS + 3f), 180f);
            Sign(t, 3, G(XW + .22f, TutorialStage.DoorRow, 3.65f), 270f, 2.6f);
            Sign(t, 1, G(XW + .22f, 8.4f, 2.7f), 270f, 2f);

            // ---- wall lights at the middle of the plain modules
            foreach (int j in new[] { 0, 2 }) Put("Wall Light", t, new Vector3(XW, 3.5f, ZS + Mod * j + 3f), 0f);
            Put("Wall Light", t, new Vector3(XE, 3.5f, ZS + 3f), 180f);
            foreach (int i in new[] { 1, 2 }) Put("Wall Light", t, new Vector3(XW + Mod * i + 3f, 6f, ZN), 90f);
            foreach (int i in new[] { 0, 3 }) Put("Wall Light", t, new Vector3(XW + Mod * i + 3f, 3.5f, ZS), 270f);
        }

        // The corridor the entrance shot starts in: two modules west of the door, closed at the far end, a roof over them.
        static void BuildCorridor(Transform t)
        {
            float zTop = -(TutorialStage.DoorRow - 3f);
            Put("Corridor Passthrough", t, new Vector3(XW - Mod, 0f, zTop), 90f);
            Put("Corridor Passthrough", t, new Vector3(XW - Mod * 2f, 0f, zTop), 90f);
            Put("Corridor Deadend", t, new Vector3(XW - Mod * 2f, 0f, zTop - Mod), 0f);
            Put("Hanging Light", t, new Vector3(XW - 3f, 4.78f, zTop - 3f), 0f);
            Put("Hanging Light", t, new Vector3(XW - 9f, 4.78f, zTop - 3f), 0f);
            NoShadows(t);
            Box("CorridorRoof", t, new Vector3(XW - Mod, 4.95f, zTop - 3f), new Vector3(Mod * 2f + .3f, .3f, Mod + .6f), "M_Hall_Roof");
        }

        static void BuildCeiling(Transform t)
        {
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    bool sky = (i == 1 || i == 2) && j % 2 == 1;
                    Put(sky ? "Ceiling Skylight" : "Ceiling Closed", t, new Vector3(XW + Mod * i, CeilY + .2f, ZS + Mod * j), 0f);
                    Put("Hanging Light", t, new Vector3(XW + Mod * i + 3f, CeilY - .45f, ZS + Mod * j + (sky ? .6f : 3f)), 0f);
                }
            for (int j = 0; j <= NZ; j++)
                for (int i = 0; i < NX; i++)
                    Put("Ceiling Support", t, new Vector3(XW + Mod * i, CeilY - .05f, ZS + Mod * j), 0f);
            for (int j = 0; j < NZ; j++)
            {
                Put("Duct Straight", t, new Vector3(XW + 8.2f, CeilY - 1.75f, ZS + Mod * j), 0f);
                Put("Sprinkler 01", t, new Vector3(XW + 15f, CeilY, ZS + Mod * j), 0f);
                Put("Sprinkler 01", t, new Vector3(XW + 3.2f, CeilY, ZS + Mod * j), 0f);
            }
            NoShadows(t);
        }

        // Two sliding leaves behind the west wall's door frame (TutorialStage.SetDoorOpen places them).
        static void BuildDoor(Transform root)
        {
            foreach (var name in new[] { "DoorPanelL", "DoorPanelR" })
            {
                var leaf = Box(name, root, Vector3.zero, new Vector3(.12f, TutorialStage.DoorHeight, TutorialStage.DoorWidth * .5f), "M_Hall_Metal");
                var band = Box("DecoBand", leaf.transform, Vector3.zero, Vector3.one, "M_Hall_Hazard");
                band.transform.localPosition = new Vector3(0f, -.36f, 0f);
                band.transform.localScale = new Vector3(1.1f, .08f, 1.002f);
            }
        }

        // ---------------------------------------------------------------- outside: a concrete apron, grass, the forest
        static void BuildExterior(Transform t)
        {
            var mid = new Vector3((XW + XE) * .5f, 0f, (ZN + ZS) * .5f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(t, false);
            ground.transform.position = mid + new Vector3(0f, -.32f, 0f);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = mats["M_Hall_Ground"];
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            float ax = (XE - XW) * .5f + 9f, az = (ZN - ZS) * .5f + 7f;
            Box("Apron", t, mid + new Vector3(-3f, -.36f, 0f), new Vector3(ax * 2f + 6f, .1f, az * 2f), "M_Hall_Apron");

            var rnd = new System.Random(11);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            bool Clear(Vector3 p, float pad) => Mathf.Abs(p.x - (mid.x - 3f)) > ax + 3f + pad || Mathf.Abs(p.z - mid.z) > az + pad;

            // the forest: denser away from the building, nothing tall close to the camera's side (south)
            int placed = 0;
            for (int n = 0; n < 400 && placed < 46; n++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(26f, 78f);
                var p = mid + new Vector3(Mathf.Cos(a) * d, -.32f, Mathf.Sin(a) * d);
                if (!Clear(p, 4f) || (p.z < ZS && p.z > ZS - 14f)) continue;
                Drop(R(0f, 1f) < .7f ? "UNS_Spruce_01" : "UNS_Spruce_02", t, p, R(0f, 360f), R(.8f, 1.35f));
                placed++;
            }
            for (int n = 0, done = 0; n < 200 && done < 22; n++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(22f, 50f);
                var p = mid + new Vector3(Mathf.Cos(a) * d, -.32f, Mathf.Sin(a) * d);
                if (!Clear(p, 1f)) continue;
                Repaint(Drop("UNS_Bush", t, p, R(0f, 360f), R(.8f, 1.4f)), "M_Hall_Bush", "UNS_Bush_Leaves");
                done++;
            }
            for (int n = 0, done = 0; n < 200 && done < 14; n++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(22f, 60f);
                var p = mid + new Vector3(Mathf.Cos(a) * d, -.4f, Mathf.Sin(a) * d);
                if (!Clear(p, 1.5f)) continue;
                Repaint(Drop("UNS_Standard_Rock_0" + (1 + done % 5), t, p, R(0f, 360f), R(.8f, 1.6f)), "M_Hall_Rock");
                done++;
            }
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.PI * (.15f + .2f * k);   // an arc behind the hall (north)
                Repaint(Drop("UNS_Rock_Cliff_0" + (1 + k), t, mid + new Vector3(Mathf.Cos(a) * 70f, -.6f, Mathf.Sin(a) * 66f), R(0f, 360f), 1.8f), "M_Hall_Rock");
            }
            Repaint(Drop("UNS_Mountain", t, mid + new Vector3(-40f, -2f, 150f), 20f, 2f), "M_Hall_Rock");
            Repaint(Drop("UNS_Mountain", t, mid + new Vector3(95f, -2f, 120f), 200f, 1.6f), "M_Hall_Rock");
            Repaint(Drop("UNS_Mountain", t, mid + new Vector3(-150f, -2f, 30f), 110f, 1.8f), "M_Hall_Rock");
        }

        // ================================================================
        //  Preview (no Play): the set with the tutorial map's walls as TutorialStage dresses them, from the game's camera, an
        //  overview and the entrance shot. PNGs go to `dir`.
        // ================================================================
        [MenuItem("Blindside/Tutorial/Render Training Hall Preview")]
        public static void RenderPreviewMenu() => RenderPreview(Path.Combine(Directory.GetCurrentDirectory(), "UIPreview"));

        public static void RenderPreview(string dir)
        {
            var set = AssetDatabase.LoadAssetAtPath<GameObject>(SetPath);
            if (set == null) { Debug.LogError("[TrainingHall] build the set first"); return; }
            var data = MapCatalog.DataOf(MapCatalog.Find(TutorialMap.TrainingMapId));
            var off = new Vector3(3000f, 0f, 3000f);
            var holder = new GameObject("TrainingHallPreview") { hideFlags = HideFlags.HideAndDontSave };
            holder.transform.position = off;
            var sky = GameObject.Find("SkyDome");
            bool skyWas = sky != null && sky.activeSelf;
            var ambMode = RenderSettings.ambientMode; var ambLight = RenderSettings.ambientLight;
            RenderTexture rt = null;
            try
            {
                if (sky != null) sky.SetActive(false);
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = TutorialStage.SetAmbient;
                var inst = Object.Instantiate(set, holder.transform);
                inst.transform.localPosition = Vector3.zero;
                var ceiling = inst.transform.Find("HallCeiling");
                var doorL = inst.transform.Find("DoorPanelL"); var doorR = inst.transform.Find("DoorPanelR");

                if (data != null)
                    for (int y = 0; y < data.height; y++)
                        for (int x = 0; x < data.width; x++)
                        {
                            var k = data.TerrainAt(x, y);
                            if (k != MapTerrain.Solid && k != MapTerrain.Breakable && k != MapTerrain.Reinforced) continue;
                            var b = new GameObject("Block");
                            b.transform.SetParent(holder.transform, false);
                            b.transform.localPosition = new Vector3(x, 0f, -y);
                            b.transform.localScale = new Vector3(1f, (k == MapTerrain.Solid ? TutorialStage.HardHeight : TutorialStage.WallHeight) * 2f, 1f);
                            b.AddComponent<MeshFilter>().sharedMesh = TutorialStage.AtlasCube();
                            b.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                                Dir + (k == MapTerrain.Solid ? "M_Wall_Block" : k == MapTerrain.Breakable ? "M_Wall_Plywood" : "M_Wall_Steel") + ".mat");
                        }

                var camGo = new GameObject("Cam");
                camGo.transform.SetParent(holder.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = .1f; cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = TutorialStage.SetSky;
                rt = new RenderTexture(1600, 900, 24);
                cam.targetTexture = rt;
                Directory.CreateDirectory(dir);

                void Leaves(float open)
                {
                    float half = TutorialStage.DoorWidth * .25f, slide = TutorialStage.DoorWidth * .5f * open, x = TutorialStage.WestWallX - .38f;
                    if (doorL != null) doorL.position = off + G(x, TutorialStage.DoorRow - half - slide, TutorialStage.DoorHeight * .5f);
                    if (doorR != null) doorR.position = off + G(x, TutorialStage.DoorRow + half + slide, TutorialStage.DoorHeight * .5f);
                }
                void Shot(string name, Vector3 pos, Quaternion rot, float fov, bool ceil, float door)
                {
                    if (ceiling != null) ceiling.gameObject.SetActive(ceil);
                    Leaves(door);
                    cam.transform.SetPositionAndRotation(off + pos, rot);
                    cam.fieldOfView = fov;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    RenderTexture.active = null;
                }
                // the game's camera (BattlefieldCamera): height h over grid (x, y), pulled back south by h·tan(Tilt)
                void Game(string name, float gx, float gy, float h)
                {
                    var pos = G(gx, gy + h * Mathf.Tan(Blindside.Rendering.BattlefieldCamera.Tilt), h);
                    Shot(name, pos, Quaternion.LookRotation(G(gx, gy) - pos, Vector3.forward), Blindside.Rendering.BattlefieldCamera.Fov, false, 0f);
                }
                Game("training_hall_game", 7.5f, 7.5f, 27f);
                Game("training_hall_game_near", 6f, 11f, 14f);
                Game("training_hall_game_far", 7.5f, 7.5f, 42f);
                var eye = new Vector3(7.5f, 60f, -70f);
                Shot("training_hall_overview", eye, Quaternion.LookRotation(new Vector3(7.5f, 0f, -7.6f) - eye), 40f, false, 0f);
                Shot("training_hall_corridor", G(-10.9f, 13.6f, 1.62f), Quaternion.Euler(-1f, 90f, 0f), 62f, true, .35f);
                Shot("training_hall_entrance", G(-2.6f, 13.65f, 1.62f), Quaternion.Euler(-3f, 92f, 0f), 60f, true, 1f);
                Shot("training_hall_lookup", G(0f, 13.85f, 1.62f), Quaternion.Euler(-15f, 72f, 0f), 58f, true, 1f);
                Shot("training_hall_yard", G(1.2f, 13.95f, 1.62f), Quaternion.Euler(4f, 28f, 0f), 56f, true, 1f);
                cam.targetTexture = null;
            }
            finally
            {
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                Object.DestroyImmediate(holder);
                if (sky != null) sky.SetActive(skyWas);
                RenderSettings.ambientMode = ambMode; RenderSettings.ambientLight = ambLight;
            }
        }
    }
}
