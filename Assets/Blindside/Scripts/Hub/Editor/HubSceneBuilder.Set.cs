// HubSceneBuilder, the set: what makes the blockout a unit's depot — concrete panel walls, a slab floor with painted lanes, a
// corrugated roof on beams, a bay door, racks of stores, lockers, a gun wall.
//   surfaces   the training hall's textures (Resources/Tutorial/Hall: T_Hall_Wall, T_Hall_Floor, T_Metal, T_Crate, T_Hazard, its
//              sign plates) on URP Lit materials under Art/Hub (Hub_Set_*), laid in metres: Slab makes a box whose UVs are its
//              faces' sizes, so a wall of any length carries the same 1.8 × 0.9 m panels
//   pieces     the SciFi Warehouse Kit's prefabs (by file name) and the training hall kit's props (Kit_*): Put by the pivot (wall-mounted
//              pieces: the wall's centre line, the room side is local +x), Drop by the bounds (free-standing ones). Scripts, lights,
//              rigid bodies are stripped; what stands on the floor keeps (or gets) a collider, what hangs has none
//   layout     nothing here moves a wall, a door, a station or an area: the floor plan stays HubSceneBuilder's. The lobby's middle
//              (the squad's way in, the tour) stays clear — stores stand within 2.2 m of the walls
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Blindside.Data;

namespace Blindside.Hub.EditorTools
{
    public static partial class HubSceneBuilder
    {
        const string KitRoot = "Assets/SciFi Warehouse Kit";
        const string HallDir = "Assets/Blindside/Resources/Tutorial/Hall/";
        const string HallKit = HallDir + "TrainingHallKit.fbx";

        static readonly Dictionary<string, GameObject> kit = new Dictionary<string, GameObject>();
        static readonly Dictionary<Vector3, Mesh> slabs = new Dictionary<Vector3, Mesh>();

        static void SetBegin()
        {
            kit.Clear();
            slabs.Clear();   // (the last build's meshes went with its scene)
        }

        // ---- surfaces ------------------------------------------------------------------------------------------------------------------
        static Material Concrete => Tex("Concrete", "T_Hall_Wall", true, new Color(.9f, .9f, .9f), 0f, .15f, new Vector2(3.6f, 2.7f));
        static Material FloorMat => Tex("Floor", "T_Hall_Floor", true, new Color(.6f, .61f, .63f), 0f, .35f, new Vector2(2.4f, 2.4f));
        static Material Roof => Tex("Roof", "T_Metal", true, new Color(.17f, .18f, .2f), .4f, .3f, new Vector2(2f, 2f));
        static Material SteelDark => Tex("SteelDark", "T_Metal", true, new Color(.22f, .24f, .27f), .7f, .45f, new Vector2(1.5f, 1.5f));
        static Material ShutterMat => Tex("Shutter", "T_Metal", true, new Color(.62f, .64f, .67f), .6f, .45f, new Vector2(2f, 2f));
        static Material WoodMat => Tex("Wood", "T_Crate", true, new Color(.75f, .7f, .62f), 0f, .2f, new Vector2(1f, 1f));
        static Material HazardMat => Tex("Hazard", "T_Hazard", false, Color.white, 0f, .3f, new Vector2(1f, 1f));
        static Material Paint => Tex("Paint", null, false, new Color(.93f, .72f, .12f), 0f, .3f, Vector2.one);
        static Material Board => Tex("Board", null, false, new Color(.78f, .8f, .82f), 0f, .2f, Vector2.one);
        static Material Glow => Tex("Glow", null, false, Color.black, 0f, 0f, Vector2.one, new Color(1f, .97f, .9f) * 2.5f);

        /// <summary>A lit material of the set: one of the hall's textures (null: plain colour) repeating every `metres`.</summary>
        static Material Tex(string name, string tex, bool normal, Color col, float metal, float smooth, Vector2 metres, Color? emission = null)
        {
            string key = "Set_" + name;
            if (mats.TryGetValue(key, out var have)) return have;
            string path = MatDir + "/Hub_" + key + ".mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetTexture("_BaseMap", tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(HallDir + tex + ".png") : null);
            var n = normal && tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(HallDir + tex + "_N.png") : null;
            m.SetTexture("_BumpMap", n);
            if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetTextureScale("_BaseMap", new Vector2(1f / metres.x, 1f / metres.y));
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            mats[key] = m;
            return m;
        }

        /// <summary>One of the kit's materials in another colour (its textures kept): Art/Hub/Hub_Set_`name`.</summary>
        static Material Tinted(string name, string kitMat, Color tint)
        {
            string key = "Set_" + name;
            if (mats.TryGetValue(key, out var have)) return have;
            var src = AssetDatabase.LoadAssetAtPath<Material>(KitRoot + "/Art/Materials/" + kitMat + ".mat");
            if (src == null) { Debug.LogWarning("[Hub] no kit material named " + kitMat); return null; }
            string path = MatDir + "/Hub_" + key + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else { m.shader = src.shader; m.CopyPropertiesFromMaterial(src); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            mats[key] = m;
            return m;
        }

        /// <summary>A box `size` at `centre` whose UVs are in metres (u along each face's width, v up; on the top and the bottom, x and z).</summary>
        static GameObject Slab(string name, Vector3 centre, Vector3 size, Material m, bool shadows = true, bool collide = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world, false);
            go.transform.position = centre;
            go.AddComponent<MeshFilter>().sharedMesh = SlabMesh(size);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collide) go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
            return go;
        }

        static Mesh SlabMesh(Vector3 s)
        {
            if (slabs.TryGetValue(s, out var have) && have != null) return have;
            var h = s * .5f;
            var v = new List<Vector3>(24); var n = new List<Vector3>(24); var uv = new List<Vector2>(24); var tri = new List<int>(36);
            // a face seen from outside: `up` up, its width to the viewer's right (normal × up)
            void Face(Vector3 normal, Vector3 up, float w, float ht, float d)
            {
                var right = Vector3.Cross(normal, up);
                int i0 = v.Count;
                var c = normal * d;
                v.Add(c - right * w - up * ht); v.Add(c + right * w - up * ht); v.Add(c + right * w + up * ht); v.Add(c - right * w + up * ht);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(w * 2f, 0f)); uv.Add(new Vector2(w * 2f, ht * 2f)); uv.Add(new Vector2(0f, ht * 2f));
                tri.Add(i0); tri.Add(i0 + 3); tri.Add(i0 + 2); tri.Add(i0); tri.Add(i0 + 2); tri.Add(i0 + 1);
            }
            Face(Vector3.right, Vector3.up, h.z, h.y, h.x); Face(Vector3.left, Vector3.up, h.z, h.y, h.x);
            Face(Vector3.forward, Vector3.up, h.x, h.y, h.z); Face(Vector3.back, Vector3.up, h.x, h.y, h.z);
            Face(Vector3.up, Vector3.forward, h.x, h.z, h.y); Face(Vector3.down, Vector3.forward, h.x, h.z, h.y);
            var mesh = new Mesh { name = "Slab" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            slabs[s] = mesh;
            return mesh;
        }

        /// <summary>A sign plate of the hall's sheet (0 安全第一, 1 火気厳禁, 3 実弾使用中 · 立入禁止): readable from the side `yaw` turns
        /// it to (0: from the south, 90: from the west, 180: from the north, 270: from the east).</summary>
        static void SignPlate(int row, Vector3 centre, float yaw, float width)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(HallDir + "M_Hall_Sign" + row + ".mat");
            if (m == null) { Debug.LogWarning("[Hub] no sign material " + row); return; }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "DecoSign" + row;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(world, false);
            go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(width, width * .25f, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
        }

        // ---- pieces --------------------------------------------------------------------------------------------------------------------
        /// <summary>A warehouse kit prefab by file name, or one of the hall kit's props (Kit_*).</summary>
        static GameObject Kit(string name)
        {
            if (kit.TryGetValue(name, out var p)) return p;
            if (name.StartsWith("Kit_"))
            {
                var hall = AssetDatabase.LoadAssetAtPath<GameObject>(HallKit);
                var t = hall != null ? hall.transform.Find(name) : null;
                p = t != null ? t.gameObject : null;
            }
            else
                foreach (var g in AssetDatabase.FindAssets(name + " t:Prefab", new[] { KitRoot + "/Prefabs" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    if (Path.GetFileNameWithoutExtension(path) != name) continue;
                    p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    break;
                }
            if (p == null) Debug.LogWarning("[Hub] no set piece named " + name);
            kit[name] = p;
            return p;
        }

        /// <summary>By its pivot (wall-mounted and ceiling pieces). Not solid unless asked.</summary>
        static GameObject Put(string name, Vector3 pos, float yaw, bool solid = false)
        {
            var p = Kit(name);
            if (p == null) return null;
            var go = Object.Instantiate(p, world);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Tidy(go, solid);
            return go;
        }

        /// <summary>By its bounds: centred on pos, standing on pos.y (free-standing pieces, whatever their pivot). Solid unless told.</summary>
        static GameObject Drop(string name, Vector3 pos, float yaw, float scale = 1f, bool solid = true)
        {
            var p = Kit(name);
            if (p == null) return null;
            var go = Object.Instantiate(p, world);
            go.name = name;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * p.transform.rotation;
            go.transform.localScale = p.transform.localScale * scale;
            go.transform.position = Vector3.zero;
            var b = BoundsOf(go);
            go.transform.position = pos - new Vector3(b.center.x, b.min.y, b.center.z);
            Tidy(go, solid);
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

        // scenery only: no scripts, lights, bodies or sounds; solid pieces keep their colliders (or get a box), the rest lose them
        static void Tidy(GameObject go, bool solid)
        {
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<ReflectionProbe>(true)) Object.DestroyImmediate(c);
            var cols = go.GetComponentsInChildren<Collider>(true);
            if (!solid) foreach (var c in cols) Object.DestroyImmediate(c);
            else if (cols.Length == 0)
            {
                var b = BoundsOf(go);
                var block = new GameObject("Blocker");
                block.transform.position = b.center;
                block.transform.SetParent(go.transform, true);
                var box = block.AddComponent<BoxCollider>();
                var ls = block.transform.lossyScale;
                box.size = new Vector3(b.size.x / Mathf.Max(1e-4f, ls.x), b.size.y / Mathf.Max(1e-4f, ls.y), b.size.z / Mathf.Max(1e-4f, ls.z));
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        }

        static GameObject Repaint(GameObject go, Material to, string only)
        {
            if (go == null || to == null) return go;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && ms[i].name == only) ms[i] = to;
                r.sharedMaterials = ms;
            }
            return go;
        }

        /// <summary>The kit's crates in service olive.</summary>
        static GameObject Olive(GameObject crate)
        {
            var olive = new Color(.52f, .58f, .38f);
            Repaint(crate, Tinted("CrateLongOlive", "Crate Long Mat", olive), "Crate Long Mat");
            Repaint(crate, Tinted("CrateShortOlive", "Crate Short Mat", olive), "Crate Short Mat");
            return crate;
        }

        // ---- the building's fittings -----------------------------------------------------------------------------------------------------
        /// <summary>A lamp's fitting: the kit's hanging light at the lamp, on a rod from the roof.</summary>
        static void Fixture(Vector3 lamp)
        {
            float top = lamp.y + .9f;
            Put("Hanging Light", new Vector3(lamp.x, top, lamp.z), 0f);
            if (WallH - top > .05f)
                Slab("DecoLampRod", new Vector3(lamp.x, (top + WallH) * .5f, lamp.z), new Vector3(.04f, WallH - top, .04f), SteelDark, false, false);
        }

        /// <summary>Roof beams across the whole building, pilasters on the lobby's walls, two duct runs under the roof, wall lights,
        /// pipes, a fuse box, cameras.</summary>
        static void Structure()
        {
            // beams (6 m pieces along x; the 7 m wings take one stretched)
            foreach (float z in new[] { -9f, -5f, -1f, 3f, 7f })
            {
                Beam(-16f, z, 7f / 6f);
                for (int i = 0; i < 3; i++) Beam(-9f + 6f * i, z, 1f);
                Beam(9f, z, 7f / 6f);
            }
            // pilasters: between the west wall's doors, at the 訓練所 opening's jambs, beside the bay door
            foreach (float z in new[] { -3f, 4.5f }) Put("Wall Support", new Vector3(-9f, 0f, z), 0f);
            foreach (float z in new[] { -2.7f, 2.7f }) Put("Wall Support", new Vector3(9f, 0f, z), 180f);
            Put("Wall Support", new Vector3(-4.2f, 0f, MultiZ0), 270f);
            // ducts along the lobby's sides, wall to wall
            foreach (float x in new[] { -7.4f, 7.4f })
                for (int i = 0; i < 3; i++)
                {
                    var d = NoShadows(Put("Duct Straight", new Vector3(x, 7.3f, -11f + 22f / 3f * i), 0f));   // (no bands across the floor)
                    if (d != null) d.transform.localScale = Vector3.Scale(d.transform.localScale, new Vector3(1f, 1f, 22f / 18f));
                }
            // wall lights
            Put("Wall Light", new Vector3(-9f, 3.5f, -4.4f), 0f);
            Put("Wall Light", new Vector3(-9f, 3.5f, 5.6f), 0f);
            Put("Wall Light", new Vector3(9f, 3.5f, 3.9f), 180f);
            Put("Wall Light", new Vector3(-3.8f, 3.6f, 5f), 90f);
            Put("Wall Light", new Vector3(3.8f, 3.6f, 5f), 90f);
            Put("Wall Light", new Vector3(4.1f, 4.2f, MultiZ0), 270f);
            // services
            Put("Pipes 05", new Vector3(9f, .5f, 8f), 180f);
            Put("Pipes 01", new Vector3(-9f, .7f, -9.6f), 0f);
            Put("Fusebox 01", new Vector3(2.2f, 1.2f, MultiZ0), 270f);
            Put("Security Cam", new Vector3(-9f, 4.4f, 3.4f), 0f);
            Put("Security Cam", new Vector3(9f, 4.4f, -10.4f), 180f);
            Put("Fire Extinguisher", new Vector3(-9f, 0f, 2.6f), 0f);
            Put("Fire Extinguisher", new Vector3(9f, 0f, -10.1f), 180f);
        }

        static GameObject NoShadows(GameObject go)
        {
            if (go != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static void Beam(float x, float z, float stretch)
        {
            var b = NoShadows(Put("Ceiling Support", new Vector3(x, WallH - .1f, z), 0f));
            if (b != null && stretch != 1f) b.transform.localScale = Vector3.Scale(b.transform.localScale, new Vector3(stretch, 1f, 1f));
        }

        // ---- the lobby -----------------------------------------------------------------------------------------------------------------
        /// <summary>The lobby as the depot's bay: the roller door in the south wall (x −8.6 … −4.6) with its marked bay, a full rack
        /// on the east wall, a smaller one between the west wall's doors, lockers, stores in the two north corners, a bench.</summary>
        static void LobbyDressing()
        {
            Shutter(-6.6f, 4f, 4.2f);

            // racks
            Drop("Shelf Variation 02", new Vector3(8f, 0f, -5.95f), 90f, .9f);   // (z −8.8 … −3.1: clear of the 電子戦室 door at x 7 in the south wall)
            Drop("Shelf Variation 05", new Vector3(-8.1f, 0f, -3f), 90f, .8f);
            // lockers on the west wall, north of the 装備購入 door (the pilaster stands between them)
            Drop("Kit_Lockers", new Vector3(-8.55f, 0f, 3.2f), 90f);
            Drop("Kit_Lockers", new Vector3(-8.55f, 0f, 5.9f), 90f);

            // the north-west corner (the way to 隊員・装備管理 stays open along the west wall)
            Drop("Pallet Variation 03", new Vector3(-6.95f, 0f, 10.05f), 0f);
            Drop("Barrel", new Vector3(-6.7f, 0f, 8.6f), 0f);
            Olive(Drop("Crate Long", new Vector3(-6.55f, 0f, 6.3f), 0f));
            Olive(Drop("Crate Short", new Vector3(-6.55f, .6f, 6.1f), 14f));
            // the north-east corner: stores
            Drop("Pallet Variation 02", new Vector3(7.95f, 0f, 10.05f), 0f);
            Drop("Pallet Variation 06", new Vector3(7.95f, 0f, 8.2f), 90f);
            Drop("Barrel", new Vector3(6.75f, 0f, 6.3f), 0f);
            Drop("Barrel", new Vector3(6.8f, 0f, 7.25f), 40f);
            Drop("Cart", new Vector3(7.9f, 0f, 3.9f), 80f);

            // the south wall, east of the 炊事場 door: a bench under 安全第一
            Bench(new Vector3(4.2f, 0f, -10.45f), 2.2f);
            SignPlate(0, new Vector3(4.1f, 2.7f, MultiZ0 + .17f), 180f, 2.4f);
            // west of that door: drums under 火気厳禁
            Drop("Barrel", new Vector3(-3.4f, 0f, -10.3f), 0f);
            Drop("Barrel", new Vector3(-2.45f, 0f, -10.35f), 25f);
            SignPlate(1, new Vector3(-2.9f, 2.5f, MultiZ0 + .17f), 180f, 1.6f);
            Drop("Garbage Bin", new Vector3(8.4f, 0f, -10.4f), 0f);
        }

        /// <summary>A roller door set in the lobby's south wall, centred on x: slats, guide posts, the housing over it, its bottom bar; on
        /// the floor a hazard strip and the bay's outline, a pallet and nothing else in it.</summary>
        static void Shutter(float x, float width, float height)
        {
            float face = MultiZ0 + WallT * .5f;   // the wall's lobby side
            const float Slat = .2f;
            int slats = Mathf.RoundToInt(height / Slat);
            for (int i = 0; i < slats; i++)
                Slab("DecoShutterSlat", new Vector3(x, Slat * (i + .5f), face + .03f + (i % 2) * .014f), new Vector3(width, Slat, .04f), ShutterMat, false, false);
            Slab("DecoShutterBar", new Vector3(x, .06f, face + .07f), new Vector3(width, .12f, .07f), Paint, false, false);
            for (int s = -1; s <= 1; s += 2)
                Slab("DecoShutterPost", new Vector3(x + s * (width * .5f + .11f), (height + .2f) * .5f, face + .08f), new Vector3(.22f, height + .2f, .16f), SteelDark, false, false);
            Slab("DecoShutterHousing", new Vector3(x, height + .42f, face + .15f), new Vector3(width + .5f, .45f, .3f), SteelDark, false, false);
            for (int s = -1; s <= 1; s += 2)
                Slab("DecoShutterLamp", new Vector3(x + s * width * .25f, height + .8f, face + .08f), new Vector3(.7f, .07f, .12f), Glow, false, false);
            Put("Exit Sign", new Vector3(x, height + 1.25f, MultiZ0), 270f);

            // the floor in front of it
            const float Bay = 5f, Line = .1f;
            Slab("DecoHazard_Bay", new Vector3(x, .006f, face + .45f), new Vector3(width, .012f, .6f), HazardMat, false, false);
            for (int s = -1; s <= 1; s += 2)
                Slab("DecoLine_Bay", new Vector3(x + s * width * .5f, .005f, face + Bay * .5f), new Vector3(Line, .01f, Bay), Paint, false, false);
            Slab("DecoLine_Bay", new Vector3(x, .005f, face + Bay), new Vector3(width + Line, .01f, Line), Paint, false, false);
            Drop("Pallet Variation 01", new Vector3(x - 1f, 0f, face + 2f), 0f);
        }

        /// <summary>A plank bench along x.</summary>
        static void Bench(Vector3 centre, float length)
        {
            Slab("Bench", centre + Vector3.up * .44f, new Vector3(length, .06f, .42f), WoodMat);
            for (int s = -1; s <= 1; s += 2)
                Slab("DecoBenchLeg", centre + new Vector3(s * (length * .5f - .15f), .205f, 0f), new Vector3(.06f, .41f, .38f), SteelDark, true, false);
        }

        // ---- rooms ---------------------------------------------------------------------------------------------------------------------
        /// <summary>装備購入: the stock on two racks along the west wall behind the clerk (the kit's racks at 0.6: shoulder-high shelves),
        /// crates by the door.</summary>
        static void ShopStock()
        {
            Drop("Shelf Variation 03", new Vector3(-15.3f, 0f, -.9f), 90f, .6f);
            Drop("Shelf Variation 02", new Vector3(-15.3f, 0f, 2.9f), 90f, .6f);
            Olive(Drop("Crate Long", new Vector3(-10.1f, 0f, 4.25f), 90f));
            Olive(Drop("Crate Long", new Vector3(-10.1f, .6f, 4.25f), 96f));
            Olive(Drop("Crate Short", new Vector3(-11.3f, 0f, 4.3f), 0f));
            Olive(Drop("Crate Short", new Vector3(-10f, 0f, -2.3f), 10f));
        }

        /// <summary>訓練所's range: four targets before their bullet traps on the east wall, a firing line of barriers, tyres, the range sign.</summary>
        static void RangeLane()
        {
            for (int i = 0; i < 4; i++)
            {
                float z = 3.5f + i * 1.8f;
                Drop("Kit_BulletTrap", new Vector3(15.6f, 0f, z), 270f, .88f, false);
                Drop("Kit_Target", new Vector3(15f, 0f, z), 270f);
            }
            Drop("Kit_Barrier", new Vector3(11.5f, 0f, 5f), 90f);
            Drop("Kit_Barrier", new Vector3(11.5f, 0f, 7.1f), 90f);
            Drop("Kit_Tyres", new Vector3(10f, 0f, 10.2f), 0f);
            Drop("Kit_Tyres", new Vector3(10.8f, 0f, 10.3f), 30f);
            SignPlate(3, new Vector3(15.83f, 3.4f, 6.2f), 90f, 2.8f);
        }

        /// <summary>The squad's guns (every WeaponData with a model, one of each) hung muzzle up on a board on a north wall: `centre` is
        /// the board's face, the guns `step` apart.</summary>
        static void GunWall(Vector3 centre, int count, float step)
        {
            var seen = new HashSet<GameObject>();
            int placed = 0;
            foreach (var g in AssetDatabase.FindAssets("t:WeaponData"))
            {
                if (placed >= count) break;
                var w = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g));
                if (w == null || w.model == null || !seen.Add(w.model)) continue;
                var gun = Object.Instantiate(w.model, world);
                gun.name = "RackGun_" + w.name;
                var muzzle = new Vector3(w.modelForwardSign < 0f ? -1f : 1f, 0f, 0f);
                gun.transform.rotation = Quaternion.FromToRotation(muzzle, Vector3.up);
                gun.transform.position = Vector3.zero;
                Tidy(gun, false);
                var b = BoundsOf(gun);
                float x = centre.x + (placed - (count - 1) * .5f) * step;
                gun.transform.position = new Vector3(x - b.center.x, centre.y - b.center.y, centre.z - b.max.z);
                placed++;
            }
        }
    }
}
