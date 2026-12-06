// The first operation's look in the match: a timber house on an American residential street. Applied when a match starts on the
// operation's map (MatchBootstrap.RunOneMatch), taken back when the match is cleared — every change is recorded and restored (the wall
// materials are also restored by MapWallSync's next Bind).
//   set          Resources/Operation/Street/StreetSet.prefab, assembled by Blindside > Operation > Build Street Set (StreetSetBuilder):
//                lawn, the street to the south (sidewalks, kerbs, parked cars, lamps, poles), the neighbours' houses, fences, trees
//   map walls    brick (solid), thin boards (breakable — the only timber left, so the walls that give read at a glance; a reinforced
//                wall looks the same until ReinforcedWallViews' steel shows) —
//                one atlas each on TutorialStage.AtlasCube (the side face below, the top plate above)
//   floors       floorboards indoors; the outdoor plane steps aside for the set's lawn, walkway and driveway
// The map's heights, cells and logic are untouched. Without the set (not built yet) nothing changes.
using System.Collections.Generic;
using UnityEngine;
using Blindside.Map;

namespace Blindside.Rendering
{
    public static class HouseStreetStage
    {
        /// <summary>The map size the set is laid out around (the house inside it, the street past its south edge).</summary>
        public const int MapW = 26, MapH = 20;
        public const string OperationCode = "BLINDSIDE";
        public const string Folder = "Operation/Street/", SetResource = Folder + "StreetSet";
        public const string SidingMat = "M_Wall_Siding", PlanksMat = "M_Wall_Planks", BoardsMat = "M_Floor_Boards", BrickMat = "M_Wall_Brick";

        // The street's lines in grid rows (y grows south): the set and anything that frames it read them from here.
        public const float SidewalkY0 = 23f, SidewalkY1 = 25f, KerbY = 26.3f, RoadY0 = 26.5f, RoadY1 = 35.5f;
        /// <summary>The front door's walkway and the driveway (grid x).</summary>
        public const float WalkX0 = 10.5f, WalkX1 = 12.5f, DriveX0 = 18.5f, DriveX1 = 23.5f;

        static GameObject set;
        static readonly List<(Renderer r, bool enabled)> muted = new List<(Renderer, bool)>();
        static readonly List<(Renderer r, Material mat)> refloored = new List<(Renderer, Material)>();
        static readonly List<(MeshFilter mf, Mesh mesh)> remeshed = new List<(MeshFilter, Mesh)>();
        static readonly List<Object> owned = new List<Object>();

        public static bool Active => set != null;

        /// <summary>The operation's map (or the built-in house it grew from), at the size the set is built for.</summary>
        public static bool Fits(MapData d) =>
            d != null && d.width == MapW && d.height == MapH && (d.useHouseIntro || d.operationCode == OperationCode);

        /// <summary>Dresses the scene for `data` (after MapWallSync.Bind(map)); any other map only clears the last dressing.</summary>
        public static void Apply(MapData data, MapGrid map)
        {
            Clear();
            if (map == null || !Fits(data)) return;
            var prefab = Resources.Load<GameObject>(SetResource);
            var siding = Resources.Load<Material>(Folder + BrickMat) ?? Resources.Load<Material>(Folder + SidingMat);   // (solid walls)
            var planks = Resources.Load<Material>(Folder + PlanksMat);
            var boards = Resources.Load<Material>(Folder + BoardsMat);
            if (prefab == null || siding == null || planks == null || boards == null) return;

            set = Object.Instantiate(prefab);
            set.name = prefab.name;
            set.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // ---- floors: boards indoors (at the plane's own tiling, one tile per cell), the set's ground outdoors ----
            var floor = GameObject.Find("Blindside_MapRoot/Floor");
            if (floor != null)
                foreach (var r in floor.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name == "Floor_Outside") { muted.Add((r, r.enabled)); r.enabled = false; }
                    else if ((r.name == "Floor_Inside" || r.name == "Floor_InsideCells") && r.sharedMaterial != null)
                    {
                        var m = new Material(boards) { name = boards.name + " (map)" };
                        m.mainTextureScale = r.sharedMaterial.mainTextureScale;
                        owned.Add(m);
                        refloored.Add((r, r.sharedMaterial));
                        r.sharedMaterial = m;
                    }
                }

            // ---- the map's walls: the atlas block, in timber ----
            var walls = GameObject.Find("Blindside_MapRoot/Walls");
            var block = Blindside.Tutorial.TutorialStage.AtlasCube();
            if (walls != null)
                foreach (Transform c in walls.transform)
                {
                    if (!c.name.StartsWith("Wall_Wood_") && !c.name.StartsWith("Hard_Block_")) continue;
                    var mf = c.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == block) continue;
                    remeshed.Add((mf, mf.sharedMesh));
                    mf.sharedMesh = block;
                }
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < MapGrid.Width; x++)
                {
                    var t = map.TileAt(x, y);
                    if (t == TileType.Hard) MapWallSync.SetMainMaterial(new Vector2Int(x, y), siding);
                    else if (t == TileType.Wall) MapWallSync.SetMainMaterial(new Vector2Int(x, y), planks);
                }
        }

        /// <summary>Everything Apply changed, back as it was. Safe at any time.</summary>
        public static void Clear()
        {
            foreach (var (mf, mesh) in remeshed) if (mf != null) mf.sharedMesh = mesh;
            remeshed.Clear();
            foreach (var (r, mat) in refloored) if (r != null) r.sharedMaterial = mat;
            refloored.Clear();
            foreach (var (r, en) in muted) if (r != null) r.enabled = en;
            muted.Clear();
            foreach (var o in owned) if (o != null) Kill(o);
            owned.Clear();
            if (set != null) Kill(set);
            set = null;
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
