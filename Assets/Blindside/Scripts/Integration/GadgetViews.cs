// The gas / camera / mirror parts of the renderer in blindside_source/03_renderer_threejs.js:
//   syncGadgets' cams (~190-193): pole (cyl r.035 h.9, 0x2a3038) + head box (.24×.15×.18 at y.95, 0x3d4652) + red LED
//     (sph .05 at (.13,.97,0), blinking sin(t/200)>0); defense also gets a GEO.ring ×3.2 (0xff6b8a, opacity .35);
//     rotation.y=sin(t/1500+c.x)*.8; visible when c.alive&&(G.side==='def'||c.discovered||cellVisible(G.side,c)).
//   syncGadgets' gas (~200-202): 9 spheres (0x8cff5a, opacity .16) — one centred, eight on a ring of g.r*.55,
//     y .55+rand*.3, scale sc×sc*.6×sc with sc=.75+rand*.35; the group spins rotation.y=t/4000; removed with the cloud.
//   cellMesh's mirror panel (~100, 109): col 0x0f3a4a, transparent, opacity .42 for Defense / .88 for Attack,
//     emissive 0x04303c, metalness .6, roughness .12 — plus a 0x2fe4ff strip (1.03×.04×1.03) on the top.
// c.discovered (attack-side discovery) isn't ported: an attack-side player sees a camera only while its cell is in sight.
using System.Collections.Generic;
using UnityEngine;
using Blindside.Abilities;
using Blindside.Data;
using Blindside.Map;
using Blindside.Rendering;
using Blindside.UI;
using Blindside.Vision;

namespace Blindside.Integration
{
    public class GadgetViews : MonoBehaviour
    {
        static readonly Color GasGreen = new Color32(0x8c, 0xff, 0x5a, 0xff);
        static readonly Color Pole = new Color32(0x2a, 0x30, 0x38, 0xff);
        static readonly Color Head = new Color32(0x3d, 0x46, 0x52, 0xff);
        static readonly Color Led = new Color32(0xff, 0x3b, 0x54, 0xff);
        static readonly Color CamRing = new Color32(0xff, 0x6b, 0x8a, 0xff);
        static readonly Color MirrorGlass = new Color32(0x0f, 0x3a, 0x4a, 0xff);
        static readonly Color MirrorEmissive = new Color32(0x04, 0x30, 0x3c, 0xff);
        static readonly Color MirrorStrip = new Color32(0x2f, 0xe4, 0xff, 0xff);

        AbilityContext ctx;
        IReadOnlyList<SimUnit> units;
        Transform root;
        Material unlitTemplate, mirrorMat;

        class CamGo { public GameObject go; public Transform head; public GameObject led; public FxShortCircuit shorted; }
        readonly Dictionary<SurveillanceCamera, CamGo> cams = new Dictionary<SurveillanceCamera, CamGo>();
        readonly Dictionary<GasCloud, GameObject> gases = new Dictionary<GasCloud, GameObject>();
        readonly Dictionary<Vector2Int, GameObject> mirrorStrips = new Dictionary<Vector2Int, GameObject>();

        public void Bind(AbilityContext ctx, IReadOnlyList<SimUnit> units)
        {
            Unbind();
            this.ctx = ctx; this.units = units;
        }

        public void Unbind()
        {
            ctx = null; units = null;
            if (root != null) Destroy(root.gameObject);
            root = null;
            cams.Clear(); gases.Clear(); smokes.Clear(); mirrorStrips.Clear();
            mirrorMat = null;   // re-made per match: its opacity depends on the side
        }

        static OperatorTeam Side => HudLog.Side;

        void LateUpdate()
        {
            if (ctx == null) return;
            if (root == null) { root = new GameObject("Gadgets").transform; root.SetParent(transform, false); }
            float t = Time.unscaledTime * 1000f;
            SyncCams(t);
            SyncGas(t);
            SyncSmoke(t);
            SyncMirrors();
        }

        // ---------------- smoke screens (スモーク弾): a particle cloud (FxSmokeCloud) that thins away when the screen ends ----------------
        readonly Dictionary<SmokeCloud, FxSmokeCloud> smokes = new Dictionary<SmokeCloud, FxSmokeCloud>();

        void SyncSmoke(float t)
        {
            foreach (var s in ctx.Smokes)
                if (!smokes.ContainsKey(s)) smokes[s] = FxSmokeCloud.Create(root, GridSpace.GridToWorld(s.x, s.y, 0f), s.r);
            if (smokes.Count == ctx.Smokes.Count) return;
            List<SmokeCloud> gone = null;
            foreach (var kv in smokes) if (!ctx.Smokes.Contains(kv.Key)) (gone ??= new List<SmokeCloud>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { if (smokes[s] != null) smokes[s].Dissipate(); smokes.Remove(s); }
        }

        // ---------------- cams ----------------
        void SyncCams(float t)
        {
            bool def = Side == OperatorTeam.Defense;
            foreach (var c in ctx.Cameras)
            {
                if (!cams.TryGetValue(c, out var o)) { o = BuildCam(c, def); cams[c] = o; }
                bool show = c.alive && (def || c.discovered || CellSeenByAttack(c.x, c.y));
                if (o.go.activeSelf != show) o.go.SetActive(show);
                if (!show) continue;
                // knocked out (SILENCE's EMP): it stops sweeping, the LED goes dark and the head shorts out until it comes back on
                bool dead = c.disabledLeft > 0;
                o.shorted.SetOn(dead);
                if (dead) { if (o.led.activeSelf) o.led.SetActive(false); continue; }
                // (only the head sweeps: the stand stays put)
                o.head.localRotation = Quaternion.Euler(0f, -Mathf.Sin(t / 1500f + c.x) * .8f * Mathf.Rad2Deg, 0f);
                o.led.SetActive(Mathf.Sin(t / 200f) > 0f);
            }
        }

        // cellVisible('atk', c): some living attacker's fovCells holds the camera's cell (no drones deploy yet).
        bool CellSeenByAttack(float x, float y)
        {
            if (units == null || ctx.Vision == null) return false;
            int cx = Mathf.FloorToInt(x + .5f), cy = Mathf.FloorToInt(y + .5f), k = cy * MapGrid.Width + cx;
            foreach (var u in units)
                if (u.Alive && u.Team == OperatorTeam.Attack && ctx.Vision.SeesPoint(u, cx, cy, exceptCell: k)) return true;
            return false;
        }

        // The camera's look (the source's pole + box, redrawn): a bullet camera on a stand, as tall as before (its head at .95).
        //   stand   the map's fixed cameras: a floor plate and a slim mast; a placed one (a gadget): a tripod with a battery pack
        //           (an accent stripe on it) and an aerial
        //   head    on a pan joint at the mast's top (Head: the part that sweeps) — a pale housing lying along +x, tipped down
        //           CamTilt degrees, under a sun visor; a dark bezel and a glass lens at its front, a dark cap at its back
        //   LED     red, on the visor's back (seen from above, where the match's camera is) and a small one under the lens;
        //           both blink together
        // The head is drawn CamHeadScale times its real size, so that it reads from the match's camera, high above. The shell's
        // grey is what the scene's light turns into off-white (a brighter one burns out to a flat white).
        const float CamHeadY = .86f, CamHeadScale = 1.5f, CamTilt = 12f, MastWidth = .06f;
        static readonly Color CamShell = new Color32(0xa2, 0xa8, 0xaf, 0xff), CamVisor = new Color32(0x5a, 0x63, 0x6d, 0xff),
            CamDark = new Color32(0x1c, 0x20, 0x26, 0xff), CamGlass = new Color32(0x0c, 0x1c, 0x30, 0xff),
            CamAccent = new Color32(0xff, 0xc8, 0x1e, 0xff);
        Material camPoleMat, camJointMat, camShellMat, camVisorMat, camDarkMat, camGlassMat, camAccentMat, camLedMat;

        /// <summary>A cylinder lying along x: `length` long, `width` across, centred on `at`.</summary>
        static GameObject Barrel(string name, Transform parent, Material mat, Vector3 at, float length, float width)
        {
            var b = Prim(PrimitiveType.Cylinder, name, parent, mat);
            b.transform.localPosition = at;
            b.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            b.transform.localScale = new Vector3(width, length / 2f, width);   // Unity cylinder: 2 tall, 1 wide
            return b;
        }

        /// <summary>An upright part: a cylinder `width` across from `from` to `to`.</summary>
        static GameObject Rod(string name, Transform parent, Material mat, Vector3 from, Vector3 to, float width)
        {
            var r = Prim(PrimitiveType.Cylinder, name, parent, mat);
            var d = to - from;
            r.transform.localPosition = (from + to) / 2f;
            r.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            r.transform.localScale = new Vector3(width, d.magnitude / 2f, width);
            return r;
        }

        CamGo BuildCam(SurveillanceCamera c, bool def)
        {
            if (camPoleMat == null)
            {
                camPoleMat = Lit(Pole); camJointMat = Lit(Head); camShellMat = Lit(CamShell); camVisorMat = Lit(CamVisor); camDarkMat = Lit(CamDark);
                camGlassMat = Lit(CamGlass); camAccentMat = Lit(CamAccent); camLedMat = Unlit(Led, 3000);
                if (camGlassMat.HasProperty("_Smoothness")) camGlassMat.SetFloat("_Smoothness", .9f);
            }
            var go = new GameObject(c.placed ? "Camera_Placed" : "Camera_Fixed");
            go.transform.SetParent(root, false);
            go.transform.position = GridSpace.GridToWorld(c.x, c.y, 0f);
            var t = go.transform;

            // ---- the stand ----
            Rod("Mast", t, camPoleMat, new Vector3(0f, c.placed ? .4f : 0f, 0f), new Vector3(0f, CamHeadY, 0f), MastWidth);
            if (c.placed)
            {
                var hub = new Vector3(0f, .44f, 0f);
                for (int i = 0; i < 3; i++)
                {
                    float a = (i * 120f + 30f) * Mathf.Deg2Rad;
                    Rod("Leg" + i, t, camPoleMat, hub, new Vector3(Mathf.Cos(a) * .24f, .01f, Mathf.Sin(a) * .24f), .03f);
                }
                var hubGo = Prim(PrimitiveType.Cylinder, "Hub", t, camJointMat);
                hubGo.transform.localPosition = hub; hubGo.transform.localScale = new Vector3(.085f, .035f, .085f);
                var pack = Prim(PrimitiveType.Cube, "Pack", t, camDarkMat);
                pack.transform.localPosition = new Vector3(-.055f, .62f, 0f); pack.transform.localScale = new Vector3(.07f, .14f, .1f);
                var stripe = Prim(PrimitiveType.Cube, "PackStripe", t, camAccentMat);
                stripe.transform.localPosition = new Vector3(-.055f, .665f, 0f); stripe.transform.localScale = new Vector3(.074f, .022f, .104f);
                Rod("Aerial", t, camDarkMat, new Vector3(-.07f, .69f, .03f), new Vector3(-.085f, .86f, .03f), .012f);
            }
            else
            {
                var plate = Prim(PrimitiveType.Cylinder, "Plate", t, camJointMat);
                plate.transform.localPosition = new Vector3(0f, .012f, 0f); plate.transform.localScale = new Vector3(.3f, .012f, .3f);
                var foot = Prim(PrimitiveType.Cylinder, "Foot", t, camPoleMat);
                foot.transform.localPosition = new Vector3(0f, .05f, 0f); foot.transform.localScale = new Vector3(.09f, .03f, .09f);
            }

            // ---- the head: what sweeps ----
            var head = new GameObject("Head").transform;
            head.SetParent(t, false);
            head.localPosition = new Vector3(0f, CamHeadY, 0f);
            head.localScale = Vector3.one * CamHeadScale;
            var joint = Prim(PrimitiveType.Cylinder, "PanJoint", head, camJointMat);
            joint.transform.localPosition = new Vector3(0f, .015f, 0f); joint.transform.localScale = new Vector3(.075f, .025f, .075f);
            var arm = Prim(PrimitiveType.Cube, "Arm", head, camJointMat);
            arm.transform.localPosition = new Vector3(0f, .06f, 0f); arm.transform.localScale = new Vector3(.045f, .07f, .045f);
            var tilt = new GameObject("Tilt").transform;
            tilt.SetParent(head, false);
            tilt.localPosition = new Vector3(0f, .11f, 0f);
            tilt.localRotation = Quaternion.Euler(0f, 0f, -CamTilt);   // (its nose, +x, down)
            Barrel("Housing", tilt, camShellMat, new Vector3(.02f, 0f, 0f), .3f, .13f);
            var visor = Prim(PrimitiveType.Cube, "Visor", tilt, camVisorMat);   // (narrower than the housing: the pale shell shows either side of it from above)
            visor.transform.localPosition = new Vector3(.05f, .073f, 0f); visor.transform.localScale = new Vector3(.36f, .014f, .1f);
            Barrel("Bezel", tilt, camDarkMat, new Vector3(.176f, 0f, 0f), .024f, .136f);
            var lens = Prim(PrimitiveType.Sphere, "Lens", tilt, camGlassMat);
            lens.transform.localPosition = new Vector3(.186f, 0f, 0f); lens.transform.localScale = new Vector3(.04f, .09f, .09f);
            Barrel("BackCap", tilt, camDarkMat, new Vector3(-.138f, 0f, 0f), .02f, .112f);

            var led = new GameObject("Led");
            led.transform.SetParent(tilt, false);
            var ledTop = Prim(PrimitiveType.Sphere, "LedTop", led.transform, camLedMat);
            ledTop.transform.localPosition = new Vector3(-.08f, .09f, 0f); ledTop.transform.localScale = Vector3.one * .07f;   // Unity sphere: diameter 1
            var ledFront = Prim(PrimitiveType.Sphere, "LedFront", led.transform, camLedMat);
            ledFront.transform.localPosition = new Vector3(.19f, -.05f, 0f); ledFront.transform.localScale = Vector3.one * .03f;
            foreach (var mr in led.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (def)
            {
                var ring = Flat("Range", go.transform, ElectricFieldView.BuildRing(.975f, 1f, 128), Unlit(new Color(CamRing.r, CamRing.g, CamRing.b, .35f), 3002));
                ring.transform.localPosition = new Vector3(0f, .05f, 0f);
                ring.transform.localScale = new Vector3(3.2f, 3.2f, 3.2f);
            }
            var shorted = FxShortCircuit.Attach(go.transform, new Vector3(0f, CamHeadY + .11f * CamHeadScale, 0f), 1f, c.GetHashCode());
            return new CamGo { go = go, head = head, led = led, shorted = shorted };
        }

        // ---------------- gas ----------------
        void SyncGas(float t)
        {
            foreach (var g in ctx.Gases)
            {
                if (!gases.TryGetValue(g, out var o)) { o = BuildGas(g); gases[g] = o; }
                o.transform.rotation = Quaternion.Euler(0f, -(t / 4000f) * Mathf.Rad2Deg, 0f);
            }
            List<GasCloud> gone = null;
            foreach (var kv in gases) if (!ctx.Gases.Contains(kv.Key)) (gone ??= new List<GasCloud>()).Add(kv.Key);
            if (gone != null) foreach (var g in gone) { Destroy(gases[g]); gases.Remove(g); }
        }

        GameObject BuildGas(GasCloud g)
        {
            var o = new GameObject("GasCloud");
            o.transform.SetParent(root, false);
            o.transform.position = GridSpace.GridToWorld(g.x, g.y, 0f);
            var mat = Unlit(new Color(GasGreen.r, GasGreen.g, GasGreen.b, .16f), 3005);
            for (int i = 0; i < 9; i++)
            {
                var s = Prim(PrimitiveType.Sphere, "Puff", o.transform, mat);
                float a = i / 9f * 6.28f, r = i > 0 ? g.r * .55f : 0f;
                s.transform.localPosition = new Vector3(Mathf.Cos(a) * r, .55f + Random.value * .3f, -Mathf.Sin(a) * r);
                float sc = (.75f + Random.value * .35f) * 2f;          // SphereGeometry(1) → Unity sphere (diameter 1)
                s.transform.localScale = new Vector3(sc, sc * .6f, sc);
                s.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return o;
        }

        // ---------------- mirrors ----------------
        void SyncMirrors()
        {
            var map = ctx.Map;
            foreach (var p in map.Panels)
            {
                if (!p.mirror) continue;
                foreach (var c in p.cells)
                {
                    if (mirrorStrips.ContainsKey(c)) continue;
                    MapWallSync.SetMainMaterial(c, MirrorMat());
                    mirrorStrips[c] = BuildStrip(c);
                }
            }
            // A mirror panel that broke (breakPanel clears p.mirror): the block is hidden by MapWallSync; drop the strip.
            List<Vector2Int> gone = null;
            foreach (var kv in mirrorStrips)
            {
                var pp = map.PanelAt(kv.Key.x, kv.Key.y);
                if (!pp.HasValue || !pp.Value.mirror) (gone ??= new List<Vector2Int>()).Add(kv.Key);
            }
            if (gone != null) foreach (var c in gone) { Destroy(mirrorStrips[c]); mirrorStrips.Remove(c); MapWallSync.SetMainMaterial(c, null); }
        }

        GameObject BuildStrip(Vector2Int c)
        {
            if (!MapWallSync.TryGetBlockBounds(c, out var b)) b = new Bounds(GridSpace.GridToWorld(c.x, c.y, .5f), Vector3.one);
            var s = Prim(PrimitiveType.Cube, $"MirrorStrip_{c.x}_{c.y}", root, Unlit(MirrorStrip, 3001));
            s.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
            s.transform.localScale = new Vector3(b.size.x * 1.03f, .04f, b.size.z * 1.03f);
            s.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return s;
        }

        Material MirrorMat()
        {
            if (mirrorMat != null) return mirrorMat;
            var shader = Blindside.Rendering.ToonShader.Lit ?? Shader.Find("Standard");
            var m = new Material(shader) { name = "MirrorPanel" };
            float a = Side == OperatorTeam.Defense ? .42f : .88f;
            var col = new Color(MirrorGlass.r, MirrorGlass.g, MirrorGlass.b, a);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", .6f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .88f);   // roughness .12
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", MirrorEmissive); }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mirrorMat = m;
        }

        // ---------------- helpers ----------------
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Flat(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Material Lit(Color c)
        {
            var m = new Material(Blindside.Rendering.ToonShader.Lit ?? Shader.Find("Standard"));
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        Material Unlit(Color color, int queue)
        {
            if (unlitTemplate == null)
            {
                unlitTemplate = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
                unlitTemplate.SetFloat("_Surface", 1f);
                unlitTemplate.SetFloat("_Blend", 0f);
                unlitTemplate.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                unlitTemplate.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                unlitTemplate.SetFloat("_ZWrite", 0f);
                unlitTemplate.SetFloat("_Cull", 0f);
                unlitTemplate.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            var m = new Material(unlitTemplate);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            m.renderQueue = queue;
            return m;
        }
    }
}
