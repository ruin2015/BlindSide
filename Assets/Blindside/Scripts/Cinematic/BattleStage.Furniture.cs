// The house room's furnishings (BattleStage.BuildHouseRoom, a timber map's indoor set): what stands where a hall has crates.
//   cover   the fighters crouch by furniture — a sofa and a side table with a lamp behind the left one, an armchair and a dresser behind
//           the right, a table knocked on its side and a kitchen island on the near side (where a hall has its barricades); a rug under
//           each side
//   walls   one furnishing per bay along both walls: under a window a radiator or a potted plant beside it; on a plain wall a bookcase,
//           a sideboard with a lamp, a vase and a picture over it, or pictures (a clock among them) with a floor lamp and a plant
// Every furnishing is one object (Item) holding its parts; on a wall its origin is the wall's face, local -z out into the room.
using UnityEngine;

namespace Blindside.Cinematic
{
    public partial class BattleStage
    {
        class FurnMats
        {
            public Material woodDark, woodLight, fabric, fabricLight, cushion, paint, metal, black, shade, leaf, leafDark, pot,
                rug, rugBorder, rug2, rug2Border, stone, fruit;
            public Material[] books, art;
        }
        FurnMats furn;

        FurnMats Furn()
        {
            if (furn != null) return furn;
            furn = new FurnMats
            {
                woodDark = Flat(new Color(.3f, .19f, .12f), false),
                woodLight = Flat(new Color(.58f, .42f, .27f), false),
                fabric = Flat(new Color(.27f, .36f, .4f), false),
                fabricLight = Flat(new Color(.4f, .49f, .52f), false),
                cushion = Flat(new Color(.78f, .58f, .3f), false),
                paint = Flat(new Color(.86f, .84f, .79f), false),
                metal = Flat(new Color(.62f, .6f, .55f), false),
                black = Flat(new Color(.08f, .08f, .09f), false),
                shade = Flat(new Color(1f, .88f, .66f), true),
                leaf = Flat(new Color(.22f, .42f, .2f), false),
                leafDark = Flat(new Color(.14f, .3f, .15f), false),
                pot = Flat(new Color(.62f, .33f, .2f), false),
                rug = Flat(new Color(.45f, .15f, .13f), false),
                rugBorder = Flat(new Color(.78f, .64f, .42f), false),
                rug2 = Flat(new Color(.2f, .27f, .38f), false),
                rug2Border = Flat(new Color(.82f, .8f, .72f), false),
                stone = Flat(new Color(.22f, .22f, .24f), false),
                fruit = Flat(new Color(.95f, .55f, .15f), false),
                books = new[]
                {
                    Flat(new Color(.55f, .15f, .14f), false), Flat(new Color(.14f, .22f, .4f), false), Flat(new Color(.18f, .36f, .22f), false),
                    Flat(new Color(.8f, .62f, .2f), false), Flat(new Color(.85f, .8f, .68f), false), Flat(new Color(.4f, .26f, .17f), false),
                },
                art = new[]
                {
                    Flat(new Color(.55f, .7f, .82f), false), Flat(new Color(.2f, .38f, .5f), false), Flat(new Color(.55f, .6f, .3f), false),
                    Flat(new Color(.9f, .6f, .35f), false), Flat(new Color(.35f, .3f, .45f), false), Flat(new Color(.82f, .74f, .58f), false),
                },
            };
            return furn;
        }

        /// <summary>An empty furnishing at `at` (the set's local space), turned `yaw` degrees.</summary>
        Transform Item(string name, Vector3 at, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        /// <summary>A part of `item`, in the item's own space (a Unity cylinder is 2 tall and 1 wide at scale 1).</summary>
        GameObject Part(Transform item, PrimitiveType type, string name, Vector3 local, Vector3 scale, Material mat)
        {
            var go = Block(type, local, scale, mat);
            go.name = name;
            go.transform.SetParent(item, false);
            return go;
        }

        GameObject Glow(Transform item, PrimitiveType type, string name, Vector3 local, Vector3 scale, Material mat)
        {
            var go = Part(item, type, name, local, scale, mat);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ---- the fighters' cover ------------------------------------------------------------------------------------------------
        void BuildFurnitureCover()
        {
            float l = -ActorX, r = ActorX;
            var f = Furn();
            Rug(new Vector3(l - .8f, 0f, .55f), new Vector2(3.6f, 2.6f), f.rug, f.rugBorder);
            Rug(new Vector3(r + 1.2f, 0f, .6f), new Vector2(2.8f, 2.1f), f.rug2, f.rug2Border);
            Sofa(Item("Sofa", new Vector3(l - .9f, 0f, 1.3f), 0f), 2.1f);
            SideTable(Item("SideTable", new Vector3(l - 2.35f, 0f, 1.35f), 0f));
            TableOnSide(Item("Table", new Vector3(l - 2.6f, 0f, -1.1f), 6f));
            Sofa(Item("Armchair", new Vector3(r + .8f, 0f, 1.05f), 20f), 1.05f);
            Dresser(Item("Dresser", new Vector3(r + 1.95f, 0f, 1.9f), 0f));
            Island(Item("Island", new Vector3(r + 2.6f, 0f, -1.1f), 0f));
        }

        void Rug(Vector3 at, Vector2 size, Material body, Material border)
        {
            var it = Item("Rug", at, 0f);
            Glow(it, PrimitiveType.Cube, "RugBorder", new Vector3(0f, .004f, 0f), new Vector3(size.x, .008f, size.y), border);
            Glow(it, PrimitiveType.Cube, "RugField", new Vector3(0f, .007f, 0f), new Vector3(size.x - .28f, .008f, size.y - .28f), body);
        }

        /// <summary>A sofa `w` wide (one seat cushion under 1.4 m: an armchair), its back to +z.</summary>
        void Sofa(Transform it, float w)
        {
            var f = Furn();
            for (int i = 0; i < 4; i++)
                Part(it, PrimitiveType.Cube, "Foot", new Vector3((i % 2 == 0 ? -1f : 1f) * (w / 2f - .12f), .04f, (i < 2 ? -1f : 1f) * .33f),
                    new Vector3(.06f, .08f, .06f), f.woodDark);
            Part(it, PrimitiveType.Cube, "Base", new Vector3(0f, .2f, 0f), new Vector3(w, .24f, .85f), f.fabric);
            Part(it, PrimitiveType.Cube, "Back", new Vector3(0f, .58f, .33f), new Vector3(w, .52f, .2f), f.fabric);
            foreach (float s in new[] { -1f, 1f })
                Part(it, PrimitiveType.Cube, "Arm", new Vector3(s * (w / 2f - .1f), .4f, 0f), new Vector3(.2f, .4f, .85f), f.fabric);
            int n = w > 1.4f ? 2 : 1;
            float cw = (w - .4f) / n;
            for (int i = 0; i < n; i++)
            {
                float x = -w / 2f + .2f + cw * (i + .5f);
                Part(it, PrimitiveType.Cube, "Seat", new Vector3(x, .39f, -.06f), new Vector3(cw - .03f, .14f, .66f), f.fabricLight);
                Part(it, PrimitiveType.Cube, "BackCushion", new Vector3(x, .62f, .17f), new Vector3(cw - .05f, .36f, .14f), f.fabricLight);
            }
            var pillow = Part(it, PrimitiveType.Cube, "Pillow", new Vector3(-w / 2f + .42f, .6f, .06f), new Vector3(.32f, .3f, .1f), f.cushion);
            pillow.transform.localRotation = Quaternion.Euler(-12f, 18f, 8f);
        }

        void TableLamp(Transform it, Vector3 at)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cylinder, "LampBase", at + new Vector3(0f, .03f, 0f), new Vector3(.13f, .03f, .13f), f.metal);
            Part(it, PrimitiveType.Cylinder, "LampStem", at + new Vector3(0f, .16f, 0f), new Vector3(.025f, .11f, .025f), f.metal);
            Glow(it, PrimitiveType.Cylinder, "LampShade", at + new Vector3(0f, .34f, 0f), new Vector3(.3f, .1f, .3f), f.shade);
        }

        void SideTable(Transform it)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "TableTop", new Vector3(0f, .58f, 0f), new Vector3(.55f, .04f, .55f), f.woodDark);
            for (int i = 0; i < 4; i++)
                Part(it, PrimitiveType.Cube, "Leg", new Vector3((i % 2 == 0 ? -1f : 1f) * .23f, .28f, (i < 2 ? -1f : 1f) * .23f),
                    new Vector3(.04f, .56f, .04f), f.woodDark);
            TableLamp(it, new Vector3(0f, .6f, 0f));
        }

        /// <summary>A dining table knocked on its side: its top stands up, the legs point at the camera.</summary>
        void TableOnSide(Transform it)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "TableTop", new Vector3(0f, .45f, 0f), new Vector3(1.6f, .9f, .05f), f.woodLight);
            foreach (float x in new[] { -.7f, .7f })
                foreach (float y in new[] { .12f, .78f })
                    Part(it, PrimitiveType.Cube, "Leg", new Vector3(x, y, -.385f), new Vector3(.07f, .07f, .72f), f.woodLight);
        }

        void Dresser(Transform it)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "Dresser", new Vector3(0f, .44f, 0f), new Vector3(.9f, .8f, .45f), f.woodDark);
            Part(it, PrimitiveType.Cube, "DresserTop", new Vector3(0f, .855f, 0f), new Vector3(.94f, .03f, .48f), f.woodDark);
            foreach (float y in new[] { .2f, .44f, .68f })
            {
                Part(it, PrimitiveType.Cube, "Drawer", new Vector3(0f, y, -.231f), new Vector3(.82f, .2f, .012f), f.woodLight);
                foreach (float x in new[] { -.22f, .22f })
                    Part(it, PrimitiveType.Sphere, "Knob", new Vector3(x, y, -.245f), Vector3.one * .035f, f.metal);
            }
            var photo = Part(it, PrimitiveType.Cube, "Photo", new Vector3(-.22f, .99f, .05f), new Vector3(.18f, .24f, .02f), f.black);
            photo.transform.localRotation = Quaternion.Euler(-10f, 12f, 0f);
            Part(it, PrimitiveType.Cylinder, "Vase", new Vector3(.24f, .97f, 0f), new Vector3(.12f, .1f, .12f), f.fabricLight);
            Part(it, PrimitiveType.Sphere, "Flowers", new Vector3(.24f, 1.13f, 0f), new Vector3(.22f, .18f, .22f), f.cushion);
        }

        void Island(Transform it)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "Plinth", new Vector3(0f, .04f, 0f), new Vector3(1.74f, .08f, .54f), f.black);
            Part(it, PrimitiveType.Cube, "Island", new Vector3(0f, .48f, 0f), new Vector3(1.8f, .8f, .6f), f.paint);
            Part(it, PrimitiveType.Cube, "Counter", new Vector3(0f, .905f, 0f), new Vector3(1.9f, .05f, .7f), f.stone);
            foreach (float x in new[] { -.6f, 0f, .6f })
            {
                Part(it, PrimitiveType.Cube, "CabinetDoor", new Vector3(x, .48f, -.306f), new Vector3(.56f, .7f, .012f), f.paint);
                Part(it, PrimitiveType.Cube, "Handle", new Vector3(x + .2f, .62f, -.322f), new Vector3(.02f, .2f, .02f), f.metal);
            }
            Part(it, PrimitiveType.Sphere, "Bowl", new Vector3(.35f, .95f, .05f), new Vector3(.34f, .08f, .34f), f.woodLight);
            Part(it, PrimitiveType.Sphere, "Fruit", new Vector3(.3f, .99f, .02f), Vector3.one * .09f, f.fruit);
            Part(it, PrimitiveType.Sphere, "Fruit", new Vector3(.41f, .99f, .08f), Vector3.one * .09f, f.rug);
            Part(it, PrimitiveType.Sphere, "Fruit", new Vector3(.36f, 1.03f, .1f), Vector3.one * .08f, f.leaf);
        }

        // ---- along the walls ------------------------------------------------------------------------------------------------------
        /// <summary>The furnishing of one wall bay: `bay` is (its middle's x, the wall's side ±1, 1 when it has a window).</summary>
        void FurnishBay(Vector3 bay, System.Random rnd)
        {
            int side = bay.y > 0f ? 1 : -1;
            bool window = bay.z > 0f, sides = true;
            var it = Slot(bay.x, side);
            double r = rnd.NextDouble();
            if (window) { if (r < .45) Radiator(it); }
            else if (r < .35) Bookcase(it, rnd);
            else if (r < .7) Sideboard(it, rnd);
            else { WallPictures(it, rnd); sides = false; }   // (its own lamp and plant at its sides)
            // something either side of the window or the middle piece, now and then
            if (sides)
                foreach (float s in new[] { -1f, 1f })
                    if (rnd.NextDouble() < .65) SidePiece(Slot(bay.x + s * (window ? 1.6f : 1.75f), side), rnd);
        }

        /// <summary>A furnishing's origin on the wall of `side` (±1) at `x`, local -z out into the room.</summary>
        Transform Slot(float x, int side) =>
            Item("Furnishing", new Vector3(x, 0f, side * (HallHalfZ - .02f)), side > 0 ? 0f : 180f);

        /// <summary>A small piece beside a bigger one: a plant, a floor lamp, a picture or a side table with a lamp.</summary>
        void SidePiece(Transform it, System.Random rnd)
        {
            double r = rnd.NextDouble();
            if (r < .3) Plant(it, new Vector3(0f, 0f, -.3f));
            else if (r < .5) FloorLamp(it, new Vector3(0f, 0f, -.28f));
            else if (r < .8) Picture(it, new Vector2(0f, 1.6f), r < .65 ? new Vector2(.5f, .65f) : new Vector2(.6f, .45f), rnd);
            else
            {
                var table = Item("SideTable", Vector3.zero, 0f);
                table.SetParent(it, false);
                table.localPosition = new Vector3(0f, 0f, -.32f);
                SideTable(table);
            }
        }

        void Radiator(Transform it)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "Radiator", new Vector3(0f, .42f, -.07f), new Vector3(1f, .48f, .06f), f.paint);
            for (int i = 0; i < 7; i++)
                Part(it, PrimitiveType.Cube, "Fin", new Vector3(-.45f + i * .15f, .42f, -.09f), new Vector3(.05f, .54f, .08f), f.paint);
        }

        void Plant(Transform it, Vector3 at)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cylinder, "Pot", at + new Vector3(0f, .17f, 0f), new Vector3(.34f, .17f, .34f), f.pot);
            Part(it, PrimitiveType.Sphere, "Leaves", at + new Vector3(0f, .66f, 0f), new Vector3(.6f, .55f, .6f), f.leaf);
            Part(it, PrimitiveType.Sphere, "Leaves", at + new Vector3(.14f, .9f, .06f), Vector3.one * .42f, f.leafDark);
            Part(it, PrimitiveType.Sphere, "Leaves", at + new Vector3(-.12f, .97f, -.05f), Vector3.one * .38f, f.leaf);
        }

        void Bookcase(Transform it, System.Random rnd)
        {
            var f = Furn();
            const float w = 1.1f, h = 1.95f, d = .34f;
            Part(it, PrimitiveType.Cube, "CaseBack", new Vector3(0f, h / 2f, -.01f), new Vector3(w, h, .02f), f.woodDark);
            foreach (float s in new[] { -1f, 1f })
                Part(it, PrimitiveType.Cube, "CaseSide", new Vector3(s * (w / 2f - .02f), h / 2f, -d / 2f), new Vector3(.04f, h, d), f.woodDark);
            Part(it, PrimitiveType.Cube, "CaseTop", new Vector3(0f, h - .02f, -d / 2f), new Vector3(w, .04f, d), f.woodDark);
            for (int k = 0; k < 4; k++)
            {
                float y = .06f + k * .47f;
                Part(it, PrimitiveType.Cube, "Shelf", new Vector3(0f, y, -d / 2f), new Vector3(w - .06f, .03f, d - .02f), f.woodDark);
                // books in runs of one colour, a gap here and there
                float x = -w / 2f + .06f;
                while (true)
                {
                    float bw = .07f + (float)rnd.NextDouble() * .16f;
                    if (x + bw > w / 2f - .06f) break;
                    if (rnd.NextDouble() < .15) { x += bw * .6f; continue; }
                    float bh = .22f + (float)rnd.NextDouble() * .14f;
                    Part(it, PrimitiveType.Cube, "Books", new Vector3(x + bw / 2f, y + .015f + bh / 2f, -d / 2f + .02f),
                        new Vector3(bw - .008f, bh, .24f), f.books[rnd.Next(f.books.Length)]);
                    x += bw;
                }
            }
        }

        void Sideboard(Transform it, System.Random rnd)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "Plinth", new Vector3(0f, .03f, -.22f), new Vector3(1.42f, .06f, .4f), f.black);
            Part(it, PrimitiveType.Cube, "Sideboard", new Vector3(0f, .43f, -.23f), new Vector3(1.5f, .74f, .44f), f.woodDark);
            Part(it, PrimitiveType.Cube, "SideboardTop", new Vector3(0f, .815f, -.235f), new Vector3(1.56f, .03f, .48f), f.woodDark);
            foreach (float s in new[] { -1f, 1f })
            {
                Part(it, PrimitiveType.Cube, "SideboardDoor", new Vector3(s * .37f, .43f, -.456f), new Vector3(.7f, .66f, .012f), f.woodLight);
                Part(it, PrimitiveType.Sphere, "Knob", new Vector3(s * .06f, .45f, -.47f), Vector3.one * .035f, f.metal);
            }
            TableLamp(it, new Vector3(.5f, .83f, -.24f));
            Part(it, PrimitiveType.Cylinder, "Vase", new Vector3(-.45f, .93f, -.24f), new Vector3(.13f, .1f, .13f), f.fabricLight);
            Part(it, PrimitiveType.Sphere, "Flowers", new Vector3(-.45f, 1.1f, -.24f), new Vector3(.24f, .2f, .24f), f.leaf);
            Picture(it, new Vector2(0f, 1.62f), new Vector2(.95f, .65f), rnd);
        }

        void WallPictures(Transform it, System.Random rnd)
        {
            Picture(it, new Vector2(-.4f, 1.55f), new Vector2(.55f, .7f), rnd);
            if (rnd.NextDouble() < .5) Clock(it, new Vector2(.45f, 1.78f));
            else Picture(it, new Vector2(.45f, 1.75f), new Vector2(.6f, .45f), rnd);
            FloorLamp(it, new Vector3(1.4f, 0f, -.3f));
            if (rnd.NextDouble() < .5) Plant(it, new Vector3(-1.4f, 0f, -.32f));
        }

        /// <summary>A framed landscape on the wall: `at` its middle (x, height), `size` the frame.</summary>
        void Picture(Transform it, Vector2 at, Vector2 size, System.Random rnd)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cube, "Frame", new Vector3(at.x, at.y, -.015f), new Vector3(size.x, size.y, .03f), rnd.NextDouble() < .5 ? f.woodDark : f.black);
            float iw = size.x - .1f, ih = size.y - .1f, split = .4f + (float)rnd.NextDouble() * .25f;
            int a = rnd.Next(f.art.Length), b = (a + 1 + rnd.Next(f.art.Length - 1)) % f.art.Length;
            Part(it, PrimitiveType.Cube, "Canvas", new Vector3(at.x, at.y + ih / 2f - ih * split / 2f, -.032f), new Vector3(iw, ih * split, .006f), f.art[a]);
            Part(it, PrimitiveType.Cube, "Canvas", new Vector3(at.x, at.y - ih / 2f + ih * (1f - split) / 2f, -.032f), new Vector3(iw, ih * (1f - split), .006f), f.art[b]);
        }

        void Clock(Transform it, Vector2 at)
        {
            var f = Furn();
            var rim = Part(it, PrimitiveType.Cylinder, "Clock", new Vector3(at.x, at.y, -.02f), new Vector3(.42f, .02f, .42f), f.black);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var face = Part(it, PrimitiveType.Cylinder, "ClockFace", new Vector3(at.x, at.y, -.036f), new Vector3(.36f, .008f, .36f), f.paint);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(it, PrimitiveType.Cube, "Hand", new Vector3(at.x, at.y + .05f, -.046f), new Vector3(.018f, .11f, .006f), f.black);
            var hour = Part(it, PrimitiveType.Cube, "Hand", new Vector3(at.x + .039f, at.y - .0225f, -.046f), new Vector3(.02f, .09f, .006f), f.black);
            hour.transform.localRotation = Quaternion.Euler(0f, 0f, -120f);   // (pointing at four)
        }

        void FloorLamp(Transform it, Vector3 at)
        {
            var f = Furn();
            Part(it, PrimitiveType.Cylinder, "LampBase", at + new Vector3(0f, .015f, 0f), new Vector3(.3f, .015f, .3f), f.metal);
            Part(it, PrimitiveType.Cylinder, "LampPole", at + new Vector3(0f, .75f, 0f), new Vector3(.03f, .72f, .03f), f.metal);
            Glow(it, PrimitiveType.Cylinder, "LampShade", at + new Vector3(0f, 1.58f, 0f), new Vector3(.38f, .17f, .38f), f.shade);
        }
    }
}
