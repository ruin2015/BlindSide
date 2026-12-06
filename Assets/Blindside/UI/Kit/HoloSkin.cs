// The holographic skin of the HUD's tactical buttons (KitEndButton, EscHoldSkip, TutorialSkipButton): dark see-through glass, a hex
// lattice and scan lines drifting inside it (RawImage layers tiled in canvas pixels, HoloTextures), thin cyan edge lines. Colours and
// the small builders they share; the scroll is set through uvRect (a struct: nothing allocated per frame).
using Blindside.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace Blindside.UI
{
    public static class HoloSkin
    {
        public static readonly Color Cyan = new Color32(0x3c, 0xe6, 0xff, 0xff);
        public static readonly Color Glass = new Color(.02f, .07f, .11f, .84f);
        public static readonly Color TextWhite = new Color32(0xe8, 0xfb, 0xff, 0xff);
        /// <summary>One hex tile (two cells across) and one scan period, in canvas units; their drift (tiles per second).</summary>
        public const float HexTileW = 48f, ScanPx = 4f, HexDrift = .05f, ScanDrift = -1.5f;
        public const float HexA = .1f, ScanA = .08f;

        /// <summary>A patterned layer filling `parent` (raycast off), tinted `c`.</summary>
        public static RawImage Pattern(RectTransform parent, string name, Texture tex, Color c)
        {
            var rt = HudKit.NewRect(name, parent);
            HudKit.Stretch(rt);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex; img.color = c; img.raycastTarget = false;
            return img;
        }

        /// <summary>The hex lattice layer.</summary>
        public static RawImage Hex(RectTransform parent, string name = "DecoHex") => Pattern(parent, name, HoloTextures.Hex, Alpha(Cyan, HexA));
        /// <summary>The scan-line layer.</summary>
        public static RawImage Scan(RectTransform parent, string name = "DecoScan") => Pattern(parent, name, HoloTextures.Scan, Alpha(Cyan, ScanA));

        /// <summary>Tiles `img`'s texture at `tileW`×`tileH` canvas units, shifted by (u, v) tiles.</summary>
        public static void Tile(RawImage img, float tileW, float tileH, float u, float v)
        {
            if (img == null) return;
            var r = img.rectTransform.rect;
            var want = new Rect(u, v, Mathf.Max(r.width, 1f) / tileW, Mathf.Max(r.height, 1f) / tileH);
            if (img.uvRect != want) img.uvRect = want;
        }

        /// <summary>The hex layer at drift time `t` (seconds).</summary>
        public static void PoseHex(RawImage img, float t) => Tile(img, HexTileW, HexTileW * (74f / 128f), Mathf.Repeat(t * HexDrift, 1f), 0f);
        /// <summary>The scan layer at drift time `t` (seconds).</summary>
        public static void PoseScan(RawImage img, float t) => Tile(img, 2f, ScanPx, 0f, Mathf.Repeat(t * ScanDrift, 1f));

        /// <summary>A line `thick` units high along the top (top) or bottom of `parent`, from `left` to `right` units in from its sides.</summary>
        public static Image EdgeLine(RectTransform parent, string name, bool top, float thick, float left, float right, Color c)
        {
            var rt = HudKit.NewRect(name, parent);
            float y = top ? 1f : 0f;
            rt.anchorMin = new Vector2(0f, y); rt.anchorMax = new Vector2(1f, y); rt.pivot = new Vector2(.5f, y);
            rt.offsetMin = new Vector2(left, top ? -thick : 0f); rt.offsetMax = new Vector2(-right, top ? 0f : thick);
            return HudKit.AddImage(rt, c);
        }

        public static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
