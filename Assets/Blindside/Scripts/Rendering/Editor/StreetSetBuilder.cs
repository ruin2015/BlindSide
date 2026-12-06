// Blindside > Operation > Build Street Set: assembles the first operation's surroundings (HouseStreetStage) into
// Resources/Operation/Street/StreetSet.prefab — a timber house's lot on an American residential street.
//   ground     lawn everywhere, the front walkway and the driveway (inside the map's rectangle: flat, below the floor's overlays)
//   street     south of the map: sidewalk, kerb, a two-lane road with a double yellow line, the far sidewalk; a cross street to the east
//   houses     the neighbours on both sides, across the street and on the next street behind — the country house pack
//              (Assets/ALP_Assets), its siding in four colours, drawn double-sided (the model's front wall is one-sided)
//   props      StreetKit.fbx (made in Blender: cars, mailboxes, a hydrant, bins, lamps, utility poles with wires, picket fences, a stop
//              sign), trees and hedges from the nature pack
//   IntroOnly  (switched off; the intro's wide shot switches it on — IntroStreetWorld) the blocks beyond: more streets, rows of
//              low-poly houses (Street_HouseFar.asset, built here), their driveways, back fences and trees
//   Holo       (switched off, never drawn) what the intro's hologram copies as the town: one low-poly house per house (Town), the
//              road slabs (Streets)
// Root children: Ground, Street, Houses, Props, Trees, IntroOnly, Holo (no colliders, no scripts). Coordinates are the map's:
// world (x, h, -y).
// StreetIntroHouse.prefab: the house the intro shows over the map — the pack's house at IntroHouseScale (the map's footprint),
// its origin under the middle of its roof's top, RoofPoint on it (where the rope comes down).
// Blindside > Operation > Render Street Set Preview renders the set with the operation's walls on it into UIPreview/, and the
// intro's wide and low shots with the intro's house.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Blindside.Flow;
using Blindside.Map;

namespace Blindside.Rendering.EditorTools
{
    public static class StreetSetBuilder
    {
        const string Dir = "Assets/Blindside/Resources/Operation/Street/";
        const string SetPath = Dir + "StreetSet.prefab";
        const string KitPath = Dir + "StreetKit.fbx";
        const string OperationMapId = "map_7554805a";
        static readonly string[] PackRoots = { "Assets/ALP_Assets", "Assets/InnerverseInteractive" };

        // the street runs along x from StreetX0 to the cross street (CrossX0..CrossX1); lots are LotW wide
        const float StreetX0 = -170f, CrossX0 = 58f, CrossX1 = 67f, StreetX1 = 200f, LotW = 28f;
        const float HouseRow = 9.5f, BackRow = -25f, FarRow = 49f, BackFenceY = -7f;
        const float FarKerbY = 35.7f, FarWalkY0 = 37f, FarWalkY1 = 39f;
        static float Y0 => HouseStreetStage.SidewalkY0;
        static float Y1 => HouseStreetStage.SidewalkY1;
        static float RoadY0 => HouseStreetStage.RoadY0;
        static float RoadY1 => HouseStreetStage.RoadY1;
        static Vector3 G(float gx, float gy, float h = 0f) => new Vector3(gx, h, -gy);

        // ---- the blocks beyond (IntroOnly): the streets parallel to ours (their centre lines, grid y), two more cross streets where
        // ours ends, and the rows of houses on them (row y, the yaw that turns the front to its street)
        const string IntroHousePath = Dir + "StreetIntroHouse.prefab", FarMeshPath = Dir + "Street_HouseFar.asset";
        const float IntroHouseScale = 1.33f, LawnSize = 1400f;
        const float FarX0 = -300f, FarX1 = 320f, FarY0 = -300f, FarY1 = 150f;
        const float WestX0 = -179f, WestX1 = -170f, EastX0 = 200f, EastX1 = 209f;
        static readonly float[] FarStreets = { -44f, -119f, -194f, -269f, 106f };
        static readonly (float y, float yaw)[] FarRows = { (-63f, 180f), (-100f, 0f), (-138f, 180f), (-175f, 0f), (-213f, 180f), (-250f, 0f), (87f, 180f) };
        static readonly (float y, float yaw)[] NearRows = { (HouseRow, 180f), (FarRow, 0f), (BackRow, 0f) };
        static readonly float[] BackFences = { -81.5f, -156.5f, -231.5f, 68f };
        static readonly (float x0, float x1)[] Crossings = { (WestX0, WestX1), (CrossX0, CrossX1), (EastX0, EastX1) };

        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly string[] Sidings = { "M_Street_HouseTan", "M_Street_HouseGreen", "M_Street_HouseBlue", "M_Street_HouseRose" };
        static readonly string[] FarWalls = { "M_Street_FarWall0", "M_Street_FarWall1", "M_Street_FarWall2", "M_Street_FarWall3" };
        // every house standing in the set (the pack's and the far ones): the hologram's town is one block for each
        static readonly List<(Vector3 pos, float yaw, float scale)> houseSpots = new List<(Vector3, float, float)>();
        static Mesh farMesh;

        // ================================================================
        //  Build
        // ================================================================
        [MenuItem("Blindside/Operation/Build Street Set")]
        public static void Build()
        {
            prefabs.Clear(); mats.Clear(); houseSpots.Clear();
            PrepareAssets();
            farMesh = FarHouseMesh();
            var root = new GameObject("StreetSet");
            try
            {
                BuildGround(Child(root, "Ground"));
                BuildStreet(Child(root, "Street"));
                BuildHouses(Child(root, "Houses"));
                BuildProps(Child(root, "Props"));
                BuildTrees(Child(root, "Trees"));
                var far = Child(root, "IntroOnly");
                BuildFar(far);
                var holo = Child(root, "Holo");
                BuildHolo(holo);
                Strip(root);
                far.gameObject.SetActive(false);
                holo.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, SetPath);
            }
            finally { Object.DestroyImmediate(root); }
            BuildIntroHouse();
            AssetDatabase.SaveAssets();
            Debug.Log("[StreetSet] built " + SetPath + " and " + IntroHousePath);
        }

        /// <summary>The intro's house: the pack's, at the map building's size, its origin under the middle of the roof's top.</summary>
        static void BuildIntroHouse()
        {
            var root = new GameObject("StreetIntroHouse");
            try
            {
                var h = House(root.transform, new Vector3(0f, -.03f, 0f), 180f, 0, IntroHouseScale);
                if (h == null) return;
                var top = RoofTop(h);
                h.transform.position -= new Vector3(top.x, 0f, top.z);
                var rp = new GameObject("RoofPoint");
                rp.transform.SetParent(root.transform, false);
                rp.transform.position = new Vector3(0f, top.y, 0f);
                Strip(root);
                PrefabUtility.SaveAsPrefabAsset(root, IntroHousePath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>The middle of the roof's top (world) and its height there: the roof's highest wide part, chimneys aside.</summary>
        static Vector3 RoofTop(GameObject house)
        {
            var b = BoundsOf(house);
            var tri = new List<Vector3>();
            float half = b.min.y + b.size.y * .5f;
            foreach (var mf in house.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var vs = mesh.vertices; var ts = mesh.triangles; var m = mf.transform.localToWorldMatrix;
                for (int i = 0; i + 2 < ts.Length; i += 3)
                {
                    Vector3 p0 = m.MultiplyPoint3x4(vs[ts[i]]), p1 = m.MultiplyPoint3x4(vs[ts[i + 1]]), p2 = m.MultiplyPoint3x4(vs[ts[i + 2]]);
                    if (Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) < half) continue;
                    tri.Add(p0); tri.Add(p1); tri.Add(p2);
                }
            }
            float TopAt(float x, float z)
            {
                float best = float.NegativeInfinity;
                for (int i = 0; i < tri.Count; i += 3)
                {
                    Vector3 p0 = tri[i], p1 = tri[i + 1], p2 = tri[i + 2];
                    float d = (p1.z - p2.z) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.z - p2.z);
                    if (Mathf.Abs(d) < 1e-7f) continue;
                    float w0 = ((p1.z - p2.z) * (x - p2.x) + (p2.x - p1.x) * (z - p2.z)) / d;
                    float w1 = ((p2.z - p0.z) * (x - p2.x) + (p0.x - p2.x) * (z - p2.z)) / d;
                    float w2 = 1f - w0 - w1;
                    if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                    float y = w0 * p0.y + w1 * p1.y + w2 * p2.y;
                    if (y > best) best = y;
                }
                return best;
            }
            var hits = new List<Vector3>();
            for (float x = b.min.x; x <= b.max.x; x += .3f)
                for (float z = b.min.z; z <= b.max.z; z += .3f)
                {
                    float y = TopAt(x, z);
                    if (!float.IsNegativeInfinity(y)) hits.Add(new Vector3(x, y, z));
                }
            if (hits.Count == 0) return new Vector3(b.center.x, b.max.y, b.center.z);
            var ys = new List<float>();
            foreach (var h in hits) ys.Add(h.y);
            ys.Sort();
            float top = ys[Mathf.Min(ys.Count - 1, Mathf.FloorToInt(ys.Count * .97f))];
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var h in hits) if (h.y >= top - .4f && h.y <= top + .15f) { sum += h; n++; }
            var mid = n > 0 ? sum / n : new Vector3(b.center.x, top, b.center.z);
            float at = TopAt(mid.x, mid.z);
            mid.y = float.IsNegativeInfinity(at) || at > top + .15f ? top : at;
            return mid;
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
            var macro = AssetImporter.GetAtPath(Dir + "T_LawnMacro.png") as TextureImporter;   // a detail map: linear, mean .5
            // (uncompressed: block compression turns its slow gradients into 4-texel squares, over a metre wide on the ground)
            if (macro != null && (macro.sRGBTexture || macro.textureCompression != TextureImporterCompression.Uncompressed))
            {
                macro.sRGBTexture = false; macro.textureCompression = TextureImporterCompression.Uncompressed;
                macro.SaveAndReimport();
            }

            // the map's own surfaces (HouseStreetStage loads these by name)
            Mat(HouseStreetStage.SidingMat, "T_Wall_Siding", true, Color.white, 0f, .15f);
            Mat(HouseStreetStage.PlanksMat, "T_Wall_Planks", true, Color.white, 0f, .18f);
            Mat(HouseStreetStage.BrickMat, "T_Wall_Brick", true, Color.white, 0f, .12f);
            Mat(HouseStreetStage.BoardsMat, "T_Floor_Boards", true, Color.white, 0f, .25f);
            // the kit (names as in the FBX)
            Mat("M_Street_PaintWood", "T_PaintWood", true, Color.white, 0f, .25f);
            Mat("M_Street_Metal", null, false, new Color(.55f, .56f, .57f), .8f, .5f);
            Mat("M_Street_Dark", null, false, new Color(.07f, .07f, .08f), .2f, .4f);
            Mat("M_Street_Tyre", null, false, new Color(.04f, .04f, .045f), 0f, .12f);
            Mat("M_Street_Glass", null, false, new Color(.07f, .1f, .13f), .3f, .92f);
            Mat("M_Street_Red", null, false, new Color(.62f, .07f, .06f), .2f, .7f);
            Mat("M_Street_Blue", null, false, new Color(.1f, .2f, .38f), .2f, .7f);
            Mat("M_Street_White", null, false, new Color(.84f, .84f, .82f), .1f, .7f);
            Mat("M_Street_Silver", null, false, new Color(.5f, .52f, .54f), .6f, .7f);
            Mat("M_Street_Green", null, false, new Color(.1f, .27f, .15f), 0f, .5f);
            Mat("M_Street_Pole", null, false, new Color(.26f, .19f, .13f), 0f, .08f);
            Glow(Mat("M_Street_Tail", null, false, new Color(.5f, .04f, .03f), 0f, .7f), new Color(.7f, .05f, .04f) * .6f);
            Glow(Mat("M_Street_Lamp", null, false, new Color(.8f, .78f, .7f), 0f, .6f), new Color(1f, .96f, .86f) * .5f);
            Mat("M_Street_StopSign", "T_StopSign", false, Color.white, 0f, .4f);
            // the set's own
            // the lawn: 6 m tiles, and the large tone changes laid over the whole ground (the detail map, ~160 m a repeat) —
            // from the intro's height the tiles alone read as a grid
            var lawn = Tile(Mat("M_Street_Lawn", "T_Lawn", true, Color.white, 0f, .05f), new Vector2(LawnSize / 6f, LawnSize / 6f));
            lawn.SetTexture("_DetailAlbedoMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "T_LawnMacro.png"));
            // (the shader lays the detail map over the base map's own, tiled UVs: its scale is per 6 m tile — one repeat every 160 m)
            lawn.SetTextureScale("_DetailAlbedoMap", new Vector2(6f / 160f, 6f / 160f));
            lawn.SetFloat("_DetailAlbedoMapScale", 1f);
            lawn.EnableKeyword("_DETAIL_MULX2");
            // the far houses (IntroOnly): painted boards in the pack sidings' tones, pale shingles, dark panes
            Mat(FarWalls[0], "T_PaintWood", false, new Color(.34f, .28f, .23f), 0f, .1f);
            Mat(FarWalls[1], "T_PaintWood", false, new Color(.33f, .36f, .25f), 0f, .1f);
            Mat(FarWalls[2], "T_PaintWood", false, new Color(.31f, .35f, .39f), 0f, .1f);
            Mat(FarWalls[3], "T_PaintWood", false, new Color(.41f, .29f, .25f), 0f, .1f);
            Mat("M_Street_FarRoof", "T_ShinglesPale", false, new Color(.8f, .86f, .9f), 0f, .1f);
            Mat("M_Street_FarConcrete", null, false, new Color(.6f, .59f, .56f), 0f, .1f);
            Mat("M_Street_Kerb", "T_Sidewalk", true, new Color(.82f, .82f, .8f), 0f, .1f);
            Mat("M_Street_LineYellow", null, false, new Color(.86f, .66f, .08f), 0f, .2f);
            Mat("M_Street_LineWhite", null, false, new Color(.86f, .86f, .84f), 0f, .2f);
            Mat("M_Street_Wire", null, false, new Color(.03f, .03f, .03f), 0f, .3f);
            Mat("M_Street_Rock", null, false, new Color(.4f, .39f, .37f), 0f, .08f);

            // the house's siding, double-sided, in four colours (the pack's two textures, two more by tint)
            Siding(Sidings[0], "OldHouseMapWood01", Color.white);
            Siding(Sidings[1], "OldHouseMapWoodGreen", Color.white);
            Siding(Sidings[2], "OldHouseMapWood01", new Color(.72f, .82f, .95f));
            Siding(Sidings[3], "OldHouseMapWood01", new Color(1f, .78f, .7f));
            var leaves = FindAsset<Material>("UNS_Bush_Leaves");
            if (leaves != null) Copy("M_Street_Hedge", leaves).SetColor("_BaseColor", new Color(.24f, .36f, .15f));
            AssetDatabase.SaveAssets();

            var mi = AssetImporter.GetAtPath(KitPath) as ModelImporter;
            if (mi != null)
            {
                foreach (var kv in mats)
                    if (kv.Key.StartsWith("M_Street_")) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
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
            m.SetTexture("_BaseMap", tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + tex + ".png") : null);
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

        static Material Tile(Material m, Vector2 scale)
        {
            m.SetTextureScale("_BaseMap", scale);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Glow(Material m, Color emission)
        {
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }

        /// <summary>A copy of a pack material under the set's folder (the pack's own stays as it is).</summary>
        static Material Copy(string name, Material src)
        {
            string path = Dir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else { m.shader = src.shader; m.CopyPropertiesFromMaterial(src); }
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static void Siding(string name, string source, Color tint)
        {
            var src = FindAsset<Material>(source);
            if (src == null) { Debug.LogWarning("[StreetSet] no material named " + source); return; }
            var m = Copy(name, src);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
        }

        /// <summary>A surface material tiled for a slab of sx by sz metres (the cube's top face carries the texture once).</summary>
        static Material Surface(string tex, float sx, float sz, float tileMetres)
        {
            string name = "M_Street_" + tex.Substring(2) + "_" + Mathf.RoundToInt(sx) + "x" + Mathf.RoundToInt(sz);
            if (mats.TryGetValue(name, out var m)) return m;
            return Tile(Mat(name, tex, true, Color.white, 0f, tex == "T_Asphalt" ? .18f : .1f), new Vector2(sx / tileMetres, sz / tileMetres));
        }

        static T FindAsset<T>(string name) where T : Object
        {
            // a pack ships each prop twice (the model and the prefab made from it): the prefab is the one with its materials and LODs
            T found = null;
            foreach (var g in AssetDatabase.FindAssets(name + " t:" + typeof(T).Name, PackRoots))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) != name) continue;
                if (p.EndsWith(".prefab") || p.EndsWith(".mat")) return AssetDatabase.LoadAssetAtPath<T>(p);
                if (found == null) found = AssetDatabase.LoadAssetAtPath<T>(p);
            }
            return found;
        }

        // ---------------------------------------------------------------- placing
        /// <summary>A pack prefab by file name, or one of the kit's props (Street_*).</summary>
        static GameObject Prefab(string name)
        {
            if (prefabs.TryGetValue(name, out var p)) return p;
            if (name.StartsWith("Street_"))
            {
                var kit = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
                var t = kit != null ? kit.transform.Find(name) : null;
                p = t != null ? t.gameObject : null;
            }
            else p = FindAsset<GameObject>(name);
            if (p == null) Debug.LogWarning("[StreetSet] no prefab named " + name);
            prefabs[name] = p;
            return p;
        }

        /// <summary>By its bounds: centred on pos, standing on pos.y (whatever the prefab's pivot or offset).</summary>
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

        /// <summary>By its pivot (the kit's props: origin on the ground at the centre).</summary>
        static GameObject Put(string name, Transform parent, Vector3 pos, float yaw)
        {
            var p = Prefab(name);
            if (p == null) return null;
            var go = Object.Instantiate(p, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        static GameObject Repaint(GameObject go, string mat, string only = null)
        {
            if (go == null || !mats.ContainsKey(mat)) return go;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (only == null || (ms[i] != null && ms[i].name.StartsWith(only))) ms[i] = mats[mat];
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

        static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material mat, bool shadows = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A flat slab over grid x0..x1, y0..y1 with its top at `top`, textured at `tileMetres` per repeat.</summary>
        static void Slab(string name, Transform parent, float x0, float x1, float y0, float y1, float top, string tex, float tileMetres)
        {
            float sx = x1 - x0, sz = y1 - y0;
            Box(name, parent, G((x0 + x1) * .5f, (y0 + y1) * .5f, top - .05f), new Vector3(sx, .1f, sz), Surface(tex, sx, sz, tileMetres));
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

        // The lots along the near side of the street (their centres, grid x): ours is the one at the map's middle.
        static IEnumerable<float> Lots(bool withOurs)
        {
            float ours = (HouseStreetStage.MapW - 1) * .5f;
            for (int i = -5; i <= 6; i++)
            {
                float cx = ours + LotW * i;
                if (i == 0 && !withOurs) continue;
                if (cx + LotW * .5f > CrossX0 && cx - LotW * .5f < CrossX1) continue;   // the cross street
                yield return cx;
            }
        }

        // ---------------------------------------------------------------- ground
        static void BuildGround(Transform t)
        {
            var mid = G((HouseStreetStage.MapW - 1) * .5f, (HouseStreetStage.MapH - 1) * .5f);
            var lawn = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lawn.name = "Lawn";
            lawn.transform.SetParent(t, false);
            lawn.transform.position = mid + new Vector3(0f, -.05f, 0f);
            lawn.transform.localScale = new Vector3(LawnSize / 10f, 1f, LawnSize / 10f);
            lawn.GetComponent<MeshRenderer>().sharedMaterial = mats["M_Street_Lawn"];
            lawn.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // our lot: the walkway from the front door and the driveway, both down to the sidewalk (flat: units walk over them)
            Slab("Walkway", t, HouseStreetStage.WalkX0, HouseStreetStage.WalkX1, 16.5f, Y0, -.006f, "T_Sidewalk", 3f);
            Slab("Driveway", t, HouseStreetStage.DriveX0, HouseStreetStage.DriveX1, 16.5f, Y0, -.006f, "T_Sidewalk", 3f);
            Slab("DrivewayApron", t, HouseStreetStage.DriveX0, HouseStreetStage.DriveX1, Y1, RoadY0, -.006f, "T_Sidewalk", 3f);
            // the neighbours' driveways and walkways
            foreach (float cx in Lots(false))
            {
                Slab("Driveway", t, cx + 8f, cx + 12.5f, 16.5f, Y0, -.006f, "T_Sidewalk", 3f);
                Slab("DrivewayApron", t, cx + 8f, cx + 12.5f, Y1, RoadY0, -.006f, "T_Sidewalk", 3f);
                Slab("Walkway", t, cx - 1f, cx + 1f, 16.8f, Y0, -.006f, "T_Sidewalk", 3f);
            }
        }

        // ---------------------------------------------------------------- the street
        static void BuildStreet(Transform t)
        {
            float len = StreetX1 - StreetX0, mx = (StreetX0 + StreetX1) * .5f;
            Slab("Sidewalk", t, StreetX0, CrossX0 - 2f, Y0, Y1, -.004f, "T_Sidewalk", 3f);
            Slab("SidewalkEast", t, CrossX1 + 2f, StreetX1, Y0, Y1, -.004f, "T_Sidewalk", 3f);
            Slab("SidewalkFar", t, StreetX0, CrossX0 - 2f, FarWalkY0, FarWalkY1, -.004f, "T_Sidewalk", 3f);
            Slab("SidewalkFarEast", t, CrossX1 + 2f, StreetX1, FarWalkY0, FarWalkY1, -.004f, "T_Sidewalk", 3f);
            Slab("Road", t, StreetX0, StreetX1, RoadY0, RoadY1, -.015f, "T_Asphalt", 4f);
            Slab("CrossRoad", t, CrossX0, CrossX1, -150f, 190f, -.014f, "T_Asphalt", 4f);
            // kerbs (broken at the driveways' aprons is more than the camera ever shows: one run each side)
            var kerb = mats["M_Street_Kerb"];
            Box("Kerb", t, G((StreetX0 + CrossX0) * .5f, (HouseStreetStage.KerbY + RoadY0) * .5f, 0f), new Vector3(CrossX0 - StreetX0, .06f, .2f), kerb);
            Box("KerbEast", t, G((CrossX1 + StreetX1) * .5f, (HouseStreetStage.KerbY + RoadY0) * .5f, 0f), new Vector3(StreetX1 - CrossX1, .06f, .2f), kerb);
            Box("KerbFar", t, G((StreetX0 + CrossX0) * .5f, (RoadY1 + FarKerbY) * .5f, 0f), new Vector3(CrossX0 - StreetX0, .06f, .2f), kerb);
            Box("KerbFarEast", t, G((CrossX1 + StreetX1) * .5f, (RoadY1 + FarKerbY) * .5f, 0f), new Vector3(StreetX1 - CrossX1, .06f, .2f), kerb);
            // the double yellow line, stopping short of the crossing; stop lines at it
            float cy = (RoadY0 + RoadY1) * .5f;
            foreach (float dy in new[] { -.12f, .12f })
            {
                Box("LineYellow", t, G((StreetX0 + CrossX0 - 6f) * .5f, cy + dy, -.005f), new Vector3(CrossX0 - 6f - StreetX0, .01f, .1f), mats["M_Street_LineYellow"]);
                Box("LineYellow", t, G((CrossX1 + 6f + StreetX1) * .5f, cy + dy, -.005f), new Vector3(StreetX1 - CrossX1 - 6f, .01f, .1f), mats["M_Street_LineYellow"]);
            }
            Box("StopLine", t, G(CrossX0 - 2.2f, (cy + RoadY0) * .5f, -.005f), new Vector3(.4f, .01f, cy - RoadY0 - .3f), mats["M_Street_LineWhite"]);
            Box("StopLine", t, G(CrossX1 + 2.2f, (cy + RoadY1) * .5f, -.005f), new Vector3(.4f, .01f, RoadY1 - cy - .3f), mats["M_Street_LineWhite"]);
        }

        // ---------------------------------------------------------------- the neighbours
        static GameObject House(Transform t, Vector3 pos, float yaw, int colour, float scale = 1f)
        {
            var h = Drop(colour == 1 ? "House_Green_Prefab" : "House_Prefab", t, pos, yaw, scale);
            if (h == null) return null;
            // the pack's bake helpers (white emissive cards in the window openings) are not for a lit scene
            var cards = new List<GameObject>();
            foreach (var r in h.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name == "BakeMat") cards.Add(r.gameObject);
            // nor is its inside ever seen (rooms, ceilings, the stove, an inner door): the shell, the windows and the doors stay
            foreach (var c in h.GetComponentsInChildren<Transform>(true))
                if (c.name == "mainIndoor01" || c.name == "ceiling" || c.name == "Bake01" || c.name.StartsWith("Door01")) cards.Add(c.gameObject);
            foreach (var c in cards) if (c != null) Object.DestroyImmediate(c);
            // the doors and windows carry their own LOD groups, which cull them (and at the intro's distance the whole house): one
            // level each, always drawn
            foreach (var lg in h.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lg.GetLODs();
                var keep = new HashSet<Renderer>();
                if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) keep.Add(r);
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null && !keep.Contains(r)) Object.DestroyImmediate(r.gameObject);
                Object.DestroyImmediate(lg);
            }
            Repaint(h, Sidings[colour], "OldHouseMapWood01");
            if (colour == 1) Repaint(h, Sidings[1], "OldHouseMapWoodGreen");
            return h;
        }

        static void Neighbour(Transform t, float gx, float gy, float yaw, int colour)
        {
            House(t, G(gx, gy, -.03f), yaw, colour);
            houseSpots.Add((G(gx, gy), yaw, 1f));
        }

        static void BuildHouses(Transform t)
        {
            int n = 0;
            // our side of the street: fronts to the south (the model's front is its +z)
            foreach (float cx in Lots(false)) Neighbour(t, cx - 2f, HouseRow, 180f, n++ % 4);
            // across the street and on the next street behind: fronts to the north
            foreach (float cx in Lots(true)) { Neighbour(t, cx + 4f, FarRow, 0f, (n++ + 1) % 4); Neighbour(t, cx - 3f, BackRow, 0f, (n++ + 2) % 4); }
        }

        // ---------------------------------------------------------------- the far houses' mesh
        /// <summary>A house in a few dozen triangles, the pack house's size and outline (front: +z, origin on the ground under its
        /// middle): walls with a porch and a chimney (submesh 0), a hipped roof with a flat top (1), dark panes and a door (2).
        /// UVs in metres / 2.</summary>
        static Mesh FarHouseMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(FarMeshPath);
            if (mesh == null) { mesh = new Mesh { name = "Street_HouseFar" }; AssetDatabase.CreateAsset(mesh, FarMeshPath); }
            mesh.Clear();
            var v = new List<Vector3>(); var uv = new List<Vector2>();
            // (the second set: 0..1 across each face — the hologram draws a face's outline from it, Blindside/HoloSolid)
            var uv2 = new List<Vector2>();
            var corners = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            var tris = new[] { new List<int>(), new List<int>(), new List<int>() };

            // a face seen from outside: bottom left, top left, top right, bottom right
            void Face(int sub, Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br)
            {
                var u = (br - bl).normalized;
                var up = tl - bl; up -= u * Vector3.Dot(up, u); up.Normalize();
                int i0 = v.Count;
                foreach (var p in new[] { bl, tl, tr, br })
                {
                    v.Add(p);
                    uv.Add(new Vector2(Vector3.Dot(p - bl, u), Vector3.Dot(p - bl, up)) * .5f);
                    uv2.Add(corners[v.Count - 1 - i0]);
                }
                tris[sub].AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
            }
            // an upright wall from `from` to `to` (left to right, seen from outside), between two heights
            void Wall(int sub, float x0, float z0, float x1, float z1, float y0, float y1) =>
                Face(sub, new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1));
            void Walls(int sub, float cx, float cz, float hx, float hz, float y0, float y1)
            {
                Wall(sub, cx + hx, cz + hz, cx - hx, cz + hz, y0, y1);
                Wall(sub, cx - hx, cz + hz, cx - hx, cz - hz, y0, y1);
                Wall(sub, cx - hx, cz - hz, cx + hx, cz - hz, y0, y1);
                Wall(sub, cx + hx, cz - hz, cx + hx, cz + hz, y0, y1);
            }
            void Top(int sub, float cx, float cz, float hx, float hz, float y) =>
                Face(sub, new Vector3(cx - hx, y, cz - hz), new Vector3(cx - hx, y, cz + hz), new Vector3(cx + hx, y, cz + hz), new Vector3(cx + hx, y, cz - hz));

            const float hw = 7.5f, hd = 5.2f, wallH = 3.6f, roofH = 7.2f, ex = hw + .5f, ez = hd + .5f, tx = 3.75f, tz = 1.2f;
            Walls(0, 0f, 0f, hw, hd, 0f, wallH);
            Walls(0, 0f, hd + 1.1f, 2.3f, 1.1f, 0f, 2.9f);                       // the porch
            Walls(0, 3.2f, -.5f, .35f, .35f, roofH - .6f, roofH + .9f);          // the chimney
            Top(0, 3.2f, -.5f, .35f, .35f, roofH + .9f);
            // the roof: four slopes from the eaves to the flat top, the porch's lean-to
            var eave = new[] { new Vector3(ex, wallH, ez), new Vector3(-ex, wallH, ez), new Vector3(-ex, wallH, -ez), new Vector3(ex, wallH, -ez) };
            var crown = new[] { new Vector3(tx, roofH, tz), new Vector3(-tx, roofH, tz), new Vector3(-tx, roofH, -tz), new Vector3(tx, roofH, -tz) };
            for (int i = 0; i < 4; i++) Face(1, eave[i], crown[i], crown[(i + 1) % 4], eave[(i + 1) % 4]);
            Top(1, 0f, 0f, tx, tz, roofH);
            Face(1, new Vector3(2.6f, 2.85f, hd + 2.5f), new Vector3(2.6f, 3.55f, hd), new Vector3(-2.6f, 3.55f, hd), new Vector3(-2.6f, 2.85f, hd + 2.5f));
            // panes: two beside the porch, three at the back, two on each side; the door
            const float o = .03f, w0 = 1.15f, w1 = 2.65f;
            foreach (float x in new[] { -4.9f, 4.9f }) Wall(2, x + .8f, hd + o, x - .8f, hd + o, w0, w1);
            foreach (float x in new[] { -4.6f, 0f, 4.6f }) Wall(2, x - .8f, -hd - o, x + .8f, -hd - o, w0, w1);
            foreach (float z in new[] { -2.4f, 2.4f })
            {
                Wall(2, -hw - o, z + .8f, -hw - o, z - .8f, w0, w1);
                Wall(2, hw + o, z - .8f, hw + o, z + .8f, w0, w1);
            }
            Wall(2, .5f, hd + 2.2f + o, -.5f, hd + 2.2f + o, 0f, 2.1f);

            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv2);
            mesh.subMeshCount = 3;
            for (int i = 0; i < 3; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static GameObject FarHouse(Transform t, Vector3 pos, float yaw, int colour, float scale)
        {
            var go = new GameObject("FarHouse", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(t, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<MeshFilter>().sharedMesh = farMesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { mats[FarWalls[colour]], mats["M_Street_FarRoof"], mats["M_Street_Glass"] };
            return go;
        }

        // ---------------------------------------------------------------- the blocks beyond (the intro's wide shot)
        static bool OnCrossing(float cx)
        {
            foreach (var c in Crossings) if (cx + LotW * .5f > c.x0 && cx - LotW * .5f < c.x1) return true;
            return false;
        }

        /// <summary>The lots' centres across the whole town (grid x); `near`: the ones the set's own houses stand on.</summary>
        static IEnumerable<(float cx, bool near)> FarLots()
        {
            float ours = (HouseStreetStage.MapW - 1) * .5f;
            for (int i = -12; i <= 12; i++)
            {
                float cx = ours + LotW * i;
                if (cx - LotW * .5f < FarX0 || cx + LotW * .5f > FarX1 || OnCrossing(cx)) continue;
                yield return (cx, i >= -5 && i <= 6);
            }
        }

        /// <summary>x0..x1 without the cross streets (and `gap` m either side of each).</summary>
        static IEnumerable<(float a, float b)> Between(float x0, float x1, float gap)
        {
            float a = x0;
            foreach (var c in Crossings)
            {
                if (c.x1 + gap <= a || c.x0 - gap >= x1) continue;
                if (c.x0 - gap > a) yield return (a, c.x0 - gap);
                a = Mathf.Max(a, c.x1 + gap);
            }
            if (a < x1) yield return (a, x1);
        }

        static void BuildFar(Transform t)
        {
            var rnd = new System.Random(57);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var street = Child(t.gameObject, "Street"); var houses = Child(t.gameObject, "Houses"); var trees = Child(t.gameObject, "Trees");
            var yellow = mats["M_Street_LineYellow"]; var concrete = mats["M_Street_FarConcrete"]; var white = mats["M_Street_White"];

            // the parallel streets, whole; ours carried on past its ends; the cross streets
            void Road(float x0, float x1, float cy)
            {
                Slab("Road", street, x0, x1, cy - 4.5f, cy + 4.5f, -.016f, "T_Asphalt", 4f);
                foreach (var s in Between(x0, x1, 2f))
                {
                    float len = s.b - s.a, mx = (s.a + s.b) * .5f;
                    Box("Sidewalk", street, G(mx, cy - 7f, -.03f), new Vector3(len, .05f, 2f), concrete);
                    Box("Sidewalk", street, G(mx, cy + 7f, -.03f), new Vector3(len, .05f, 2f), concrete);
                    Box("LineYellow", street, G(mx, cy, -.008f), new Vector3(len - 8f, .01f, .3f), yellow);
                }
            }
            foreach (float cy in FarStreets) Road(FarX0, FarX1, cy);
            float ourY = (RoadY0 + RoadY1) * .5f;
            Road(FarX0, WestX0, ourY);
            Road(EastX1, FarX1, ourY);
            Slab("CrossRoad", street, WestX0, WestX1, FarY0, FarY1, -.014f, "T_Asphalt", 4f);
            Slab("CrossRoad", street, EastX0, EastX1, FarY0, FarY1, -.014f, "T_Asphalt", 4f);
            Slab("CrossRoad", street, CrossX0, CrossX1, FarY0, -150f, -.014f, "T_Asphalt", 4f);

            // the rows of houses: every lot of the far rows, and the near rows' lots past the set's own houses
            int n = 0;
            var cars = new[] { "Street_SedanBlue", "Street_PickupGreen", "Street_SedanWhite", "Street_SedanRed", "Street_PickupSilver" };
            void Row(float y, float yaw, bool nearRow)
            {
                float front = yaw == 0f ? -1f : 1f;   // toward its street, in grid y
                foreach (var lot in FarLots())
                {
                    if (nearRow && lot.near) continue;
                    float cx = lot.cx + R(-1.5f, 1.5f), scale = R(.95f, 1.08f);
                    FarHouse(houses, G(cx, y), yaw, n++ % 4, scale);
                    houseSpots.Add((G(cx, y), yaw, scale));
                    Box("Driveway", street, G(lot.cx + 11.6f, y + front * 4f, -.03f), new Vector3(3.2f, .05f, 14f), concrete);
                    if (n % 3 != 0) Put(cars[n % cars.Length], houses, G(lot.cx + 11.6f, y + front * R(1f, 6f), -.006f), front > 0f ? -90f : 90f);
                    if (R(0f, 1f) < .75f)
                        Drop(R(0f, 1f) < .6f ? "UNS_Spruce_01" : "UNS_Spruce_02", trees, G(lot.cx + R(-12.5f, -9f), y - front * R(7f, 11f), -.03f), R(0f, 360f), R(.8f, 1.25f));
                    if (R(0f, 1f) < .35f)
                        Drop("UNS_Spruce_01", trees, G(lot.cx + R(-12f, -9.5f), y + front * R(8f, 10.5f), -.03f), R(0f, 360f), R(.5f, .8f));
                }
            }
            foreach (var r in FarRows) Row(r.y, r.yaw, false);
            foreach (var r in NearRows) Row(r.y, r.yaw, true);

            // the back fences between the rows: one white line each (the pickets are not seen from up there)
            foreach (float y in BackFences)
                foreach (var s in Between(FarX0 + 6f, FarX1 - 6f, 6f))
                    Box("BackFence", houses, G((s.a + s.b) * .5f, y, .45f), new Vector3(s.b - s.a, .9f, .08f), white, true);
        }

        /// <summary>The hologram's town: a block for every house, the roads.</summary>
        static void BuildHolo(Transform t)
        {
            var town = Child(t.gameObject, "Town"); var streets = Child(t.gameObject, "Streets");
            foreach (var s in houseSpots) FarHouse(town, s.pos, s.yaw, 0, s.scale).name = "Block";
            var mat = mats["M_Street_Dark"];
            float ourY = (RoadY0 + RoadY1) * .5f;
            Box("Road", streets, G((FarX0 + FarX1) * .5f, ourY, 0f), new Vector3(FarX1 - FarX0, .02f, RoadY1 - RoadY0), mat);
            foreach (float cy in FarStreets) Box("Road", streets, G((FarX0 + FarX1) * .5f, cy, 0f), new Vector3(FarX1 - FarX0, .02f, 9f), mat);
            foreach (var c in Crossings) Box("Road", streets, G((c.x0 + c.x1) * .5f, (FarY0 + FarY1) * .5f, 0f), new Vector3(c.x1 - c.x0, .02f, FarY1 - FarY0), mat);
        }

        // ---------------------------------------------------------------- props
        static void BuildProps(Transform t)
        {
            float verge = (Y1 + HouseStreetStage.KerbY) * .5f, farVerge = (FarKerbY + FarWalkY0) * .5f;

            // our lot: a mailbox and the bins at the driveway, a pickup on it (outside the map's rectangle), the hydrant
            Put("Street_Mailbox", t, G(HouseStreetStage.DriveX0 - .9f, verge), 180f);
            Put("Street_BinGreen", t, G(HouseStreetStage.DriveX1 + .7f, 21.3f), 12f);
            Put("Street_BinBlue", t, G(HouseStreetStage.DriveX1 + 1.5f, 21.4f), -6f);
            Put("Street_PickupSilver", t, G(21f, 22.4f, -.006f), -90f);
            Put("Street_Hydrant", t, G(2.5f, verge), 0f);

            int k = 0;
            foreach (float cx in Lots(false))
            {
                Put("Street_Mailbox", t, G(cx + 7.1f, verge), 180f);
                Put(k % 2 == 0 ? "Street_BinGreen" : "Street_BinBlue", t, G(cx + 13.2f, 18.6f), 8f * k);
                if (k % 3 != 1) Put(k % 2 == 0 ? "Street_SedanBlue" : "Street_PickupGreen", t, G(cx + 10.2f, 20.4f, -.006f), -90f);
                k++;
            }
            // parked along both kerbs (noses with the traffic: east on our side, west on the far side)
            var cars = new[] { "Street_SedanRed", "Street_SedanWhite", "Street_PickupGreen", "Street_SedanBlue", "Street_PickupSilver", "Street_SedanWhite" };
            float[] near = { -52f, -21f, 4.5f, 37f, 96f, 131f }, far = { -66f, -31f, 9f, 30f, 88f, 124f };
            for (int i = 0; i < near.Length; i++)
            {
                Put(cars[i % cars.Length], t, G(near[i], RoadY0 + 1.15f, -.015f), 0f);
                Put(cars[(i + 2) % cars.Length], t, G(far[i], RoadY1 - 1.15f, -.015f), 180f);
            }

            // street lamps on our verge (arms over the road), utility poles and their wires along the far verge
            for (float x = StreetX0 + 20f; x < StreetX1; x += 34f)
                if (x < CrossX0 - 4f || x > CrossX1 + 4f) Put("Street_Lamp", t, G(x, verge + .3f), 180f);
            var poles = new List<float>();
            for (float x = StreetX0 + 8f; x < StreetX1; x += 36f) poles.Add(x > CrossX0 - 4f && x < CrossX1 + 4f ? CrossX0 - 4f : x);
            for (int i = 0; i < poles.Count; i++)
            {
                Put("Street_Pole", t, G(poles[i], farVerge), 0f);
                if (i == 0) continue;
                float a = poles[i - 1], b = poles[i];
                foreach (float dy in new[] { -1.1f, -.45f, .45f, 1.1f })
                    Box("Wire", t, G((a + b) * .5f + .12f, farVerge + dy, 9.5f), new Vector3(b - a, .025f, .025f), mats["M_Street_Wire"]);
            }
            Put("Street_StopSign", t, G(CrossX0 - 2.6f, verge + .2f), 90f);    // faces the traffic coming from the west
            Put("Street_StopSign", t, G(CrossX1 + 2.6f, farVerge - .2f), -90f);

            // picket fences: between the lots beside the houses and along the back line (ours 4.5 m off the map's edge)
            foreach (float cx in Lots(true))
            {
                float x0 = cx - LotW * .5f;
                for (float y = BackFenceY + 1.5f; y < 16f; y += 3f) Put("Street_Fence", t, G(x0, y), 90f);
                for (float x = x0 + 1.5f; x < x0 + LotW; x += 3f) Put("Street_Fence", t, G(x, BackFenceY), 0f);
            }
        }

        // ---------------------------------------------------------------- trees and hedges
        static void BuildTrees(Transform t)
        {
            var rnd = new System.Random(23);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            float ours = (HouseStreetStage.MapW - 1) * .5f;
            // the intro's low camera stands in the next back yard (IntroCameraRig.LowCamOffset from the house's middle), looking up
            // over the house at the helicopter: nothing tall within SightClear m of that line
            const float SightClear = 9f;
            Vector2 lowCam = new Vector2(ours + 19.5f, HouseRow - 19f), houseMid = new Vector2(ours, HouseRow);
            void Tree(string name, float x, float y, float scale)
            {
                var p = new Vector2(x, y); var ab = houseMid - lowCam;
                float k = Mathf.Clamp01(Vector2.Dot(p - lowCam, ab) / ab.sqrMagnitude);
                float yaw = R(0f, 360f);
                if (Vector2.Distance(p, lowCam + ab * k) < SightClear) return;
                Drop(name, t, G(x, y, -.03f), yaw, scale);
            }

            // one or two conifers in each back yard and by each front corner, away from the houses and the map
            foreach (float cx in Lots(true))
            {
                bool mine = Mathf.Abs(cx - ours) < 1f;
                Tree("UNS_Spruce_01", cx - LotW * .5f + R(2.5f, 4f), R(-5f, -2.5f), R(.8f, 1.15f));
                if (!mine) Tree("UNS_Spruce_02", cx + R(9f, 12f), R(-4f, 0f), R(.7f, 1f));
                if (!mine) Tree("UNS_Spruce_01", cx - R(10.5f, 12.5f), R(18.5f, 21f), R(.55f, .8f));
                // across the street and on the back street
                Tree("UNS_Spruce_02", cx + R(-11f, -8f), FarRow + R(9f, 13f), R(.8f, 1.2f));
                Tree("UNS_Spruce_01", cx + R(8f, 12f), FarRow - R(7f, 9f), R(.5f, .75f));
                Tree("UNS_Spruce_01", cx + R(-12f, 12f), BackRow + R(8.5f, 11f), R(.8f, 1.2f));
                // hedges under the front windows (the neighbours'), a few shrubs at the lot's edge
                if (!mine)
                    for (float x = cx - 8f; x <= cx + 3f; x += 2.2f)
                        Repaint(Drop("UNS_Bush", t, G(x, 16.9f, -.03f), R(0f, 360f), R(.9f, 1.2f)), "M_Street_Hedge", "UNS_Bush_Leaves");
                Repaint(Drop("UNS_Bush", t, G(cx + LotW * .5f - R(1f, 2f), R(19.5f, 22f), -.03f), R(0f, 360f), R(.9f, 1.4f)), "M_Street_Hedge", "UNS_Bush_Leaves");
            }
            // (what lies past these rows is the intro's: IntroOnly)
        }

        // ================================================================
        //  Preview (edit mode, no Play): the set with the operation's walls and floor on it
        // ================================================================
        [MenuItem("Blindside/Operation/Render Street Set Preview")]
        public static void RenderPreviewMenu() => RenderPreview(Path.Combine(Directory.GetCurrentDirectory(), "UIPreview"));

        public static void RenderPreview(string dir)
        {
            var set = AssetDatabase.LoadAssetAtPath<GameObject>(SetPath);
            if (set == null) { Debug.LogError("[StreetSet] build the set first"); return; }
            var data = MapCatalog.DataOf(MapCatalog.Find(OperationMapId));
            var off = new Vector3(3000f, 0f, 3000f);
            var holder = new GameObject("StreetSetPreview") { hideFlags = HideFlags.HideAndDontSave };
            holder.transform.position = off;
            RenderTexture rt = null;
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;   // (a variant still compiling would leave its objects out of the picture)
            try
            {
                var inst = Object.Instantiate(set, holder.transform);
                inst.transform.localPosition = Vector3.zero;

                var mapHolder = new GameObject("Map");
                mapHolder.transform.SetParent(holder.transform, false);
                var mid = new Vector2(12.5f, 9.5f);
                if (data != null)
                {
                    var built = data.BuiltBounds();
                    mid = new Vector2(built.xMin + (built.width - 1) * .5f, built.yMin + (built.height - 1) * .5f);
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    floor.transform.SetParent(mapHolder.transform, false);
                    floor.transform.localPosition = G(built.xMin + (built.width - 1) * .5f, built.yMin + (built.height - 1) * .5f, .01f);
                    floor.transform.localScale = new Vector3(built.width / 10f, 1f, built.height / 10f);
                    var fm = new Material(AssetDatabase.LoadAssetAtPath<Material>(Dir + HouseStreetStage.BoardsMat + ".mat")) { hideFlags = HideFlags.HideAndDontSave };
                    fm.mainTextureScale = new Vector2(built.width, built.height);
                    floor.GetComponent<MeshRenderer>().sharedMaterial = fm;
                    for (int y = 0; y < data.height; y++)
                        for (int x = 0; x < data.width; x++)
                        {
                            var k = data.TerrainAt(x, y);
                            if (k != MapTerrain.Solid && k != MapTerrain.Breakable && k != MapTerrain.Reinforced) continue;
                            var b = new GameObject("Block");
                            b.transform.SetParent(mapHolder.transform, false);
                            b.transform.localPosition = new Vector3(x, 0f, -y);
                            b.transform.localScale = new Vector3(1f, k == MapTerrain.Solid ? 1.5f : 1.2f, 1f);   // (the scene's blocks, centred on the floor)
                            b.AddComponent<MeshFilter>().sharedMesh = Blindside.Tutorial.TutorialStage.AtlasCube();
                            b.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                                Dir + (k == MapTerrain.Solid ? HouseStreetStage.BrickMat : HouseStreetStage.PlanksMat) + ".mat");
                        }
                }

                var camGo = new GameObject("Cam");
                camGo.transform.SetParent(holder.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = .1f; cam.farClipPlane = 2500f;
                rt = new RenderTexture(1600, 900, 24);
                cam.targetTexture = rt;
                Directory.CreateDirectory(dir);

                void Shot(string name, Vector3 pos, Quaternion rot, float fov)
                {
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
                    var pos = G(gx, gy + h * Mathf.Tan(BattlefieldCamera.Tilt), h);
                    Shot(name, pos, Quaternion.LookRotation(G(gx, gy) - pos, Vector3.forward), BattlefieldCamera.Fov);
                }
                void Look(string name, Vector3 eye, Vector3 at, float fov) => Shot(name, eye, Quaternion.LookRotation(at - eye), fov);

                Game("street_set_game", 12.5f, 10f, 27f);
                Game("street_set_game_near", 11.5f, 15f, 14f);
                Game("street_set_game_south", 12.5f, 22f, 42f);
                Game("street_set_game_north", 12.5f, 0f, 42f);
                Look("street_set_street", G(-16f, 31.5f, 1.7f), G(14f, 20f, 2.2f), 55f);
                Look("street_set_kerb", G(30f, 28f, 1.6f), G(11f, 16f, 1f), 50f);
                Look("street_set_aerial", G(12.5f + 150f, 10f + 110f, 100f), G(12.5f, 10f, 1.2f), 30f);
                Look("street_set_block", G(-40f, 90f, 60f), G(12.5f, 20f, 0f), 45f);

                // the intro (IntroStreetWorld): the blocks beyond switched on, the house over the map; IntroCameraRig's wide camera
                // (bearing 1 rad, 215 → 195 m out, 108 → 98 m up, 30°) and its low one (off the back corner, 1.5 m up, 50°)
                Object.DestroyImmediate(mapHolder);
                var far = inst.transform.Find("IntroOnly");
                if (far != null) far.gameObject.SetActive(true);
                var housePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IntroHousePath);
                if (housePrefab != null)
                {
                    var ih = Object.Instantiate(housePrefab, holder.transform);
                    ih.transform.localPosition = G(mid.x, mid.y);
                }
                Look("street_set_intro_wide", G(mid.x + Mathf.Cos(1f) * 215f, mid.y + Mathf.Sin(1f) * 215f, 108f), G(mid.x, mid.y, 1.2f), 30f);
                Look("street_set_intro_wide_end", G(mid.x + Mathf.Cos(1.08f) * 195f, mid.y + Mathf.Sin(1.08f) * 195f, 98f), G(mid.x, mid.y, 1.2f), 30f);
                Look("street_set_intro_low", G(mid.x + 19.5f, mid.y - 19f, 1.5f), G(mid.x, mid.y, 15f), 50f);
                Look("street_set_intro_house", G(mid.x - 14f, mid.y + 26f, 6f), G(mid.x, mid.y, 4f), 45f);
                cam.targetTexture = null;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                Object.DestroyImmediate(holder);
            }
        }
    }
}
