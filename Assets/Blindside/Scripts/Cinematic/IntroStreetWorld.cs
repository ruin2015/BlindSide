// The first operation's intro world: the timber house on its American street, in the place of the scene's own intro house and
// town (IntroSequence/IntroHouse: HouseModel, Lawn, Environment) — those are only switched off while the intro plays and come
// back when it ends, nothing in the scene is changed.
//   street   Resources/Operation/Street/StreetSet.prefab (the same set the match stands on — HouseStreetStage), with its
//            IntroOnly group switched on: the blocks beyond, which only the intro's wide shot sees
//   house    Resources/Operation/Street/StreetIntroHouse.prefab over the map's building (its middle), RoofPoint = where the
//            rope comes down
//   hologram the set's Holo group (never drawn): Town (a block per house) and Streets (the road slabs) for IntroHologram to copy
// IntroCameraRig begins it when the intro plays on a map the set fits (HouseStreetStage.Fits) and ends it at the cut to the game.
using System.Collections.Generic;
using UnityEngine;
using Blindside.Map;
using Blindside.Rendering;

namespace Blindside.Cinematic
{
    public static class IntroStreetWorld
    {
        public const string HouseResource = HouseStreetStage.Folder + "StreetIntroHouse";

        static GameObject set, house;
        static readonly List<GameObject> switchedOff = new List<GameObject>();

        public static bool Active => set != null;
        /// <summary>What the hologram copies as the town and its roads (null when the set has none).</summary>
        public static Transform Town { get; private set; }
        public static Transform Streets { get; private set; }
        /// <summary>The house's middle (grid) and the height of its roof's top there.</summary>
        public static Vector2 HouseGrid { get; private set; }
        public static float RoofY { get; private set; }

        /// <summary>Puts the street and the house under `introHouse` for map `d`; false (and nothing changed) when the set
        /// does not fit the map or has not been built.</summary>
        public static bool Begin(GameObject introHouse, MapData d)
        {
            End();
            if (introHouse == null || !HouseStreetStage.Fits(d)) return false;
            var setPrefab = Resources.Load<GameObject>(HouseStreetStage.SetResource);
            var housePrefab = Resources.Load<GameObject>(HouseResource);
            if (setPrefab == null || housePrefab == null) return false;
            HouseStreetStage.Clear();   // (a set a match left standing: the intro brings its own)

            // the scene's own intro house, lawn and town step aside (the wind zone stays)
            foreach (Transform c in introHouse.transform)
            {
                if (c.name == "Environment") { foreach (Transform e in c) if (e.name != "Wind") SwitchOff(e.gameObject); }
                else if (c.name == "HouseModel" || c.name == "Lawn") SwitchOff(c.gameObject);
            }

            set = Object.Instantiate(setPrefab, introHouse.transform);
            set.name = setPrefab.name;
            set.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var far = set.transform.Find("IntroOnly");
            if (far != null) far.gameObject.SetActive(true);
            var holo = set.transform.Find("Holo");
            Town = holo != null ? holo.Find("Town") : null;
            Streets = holo != null ? holo.Find("Streets") : null;

            var b = d.BuiltBounds();
            HouseGrid = new Vector2(b.xMin + (b.width - 1) * .5f, b.yMin + (b.height - 1) * .5f);
            house = Object.Instantiate(housePrefab, introHouse.transform);
            house.name = housePrefab.name;
            house.transform.SetPositionAndRotation(GridSpace.GridToWorld(HouseGrid.x, HouseGrid.y), Quaternion.identity);
            var roof = house.transform.Find("RoofPoint");
            RoofY = roof != null ? roof.position.y : 9f;
            return true;
        }

        static void SwitchOff(GameObject go)
        {
            if (!go.activeSelf) return;
            go.SetActive(false);
            switchedOff.Add(go);
        }

        /// <summary>The street and the house gone, the scene's own intro world as it was. Safe at any time.</summary>
        public static void End()
        {
            if (set != null) Object.Destroy(set);
            if (house != null) Object.Destroy(house);
            set = house = null;
            Town = Streets = null;
            foreach (var go in switchedOff) if (go != null) go.SetActive(true);
            switchedOff.Clear();
        }
    }
}
