// The screen over the intro's hologram in its city look (IntroHologram.city): what a tactical "city viewer" shows round the picture.
//   chrome    top left the viewer's tabs (OVERVIEW lit, an accent rule under it), top right its mode tag, a small mark at the
//             middle of the top and the bottom edge; fades in once the wipe has covered the picture (ChromeAt)
//   facility  a yellow-outlined box on the left, tied by a leader line to the target building: 目標建物 and its facts, one row
//             each — label in the display font, value in the body font (the building's size, the armed group, the hostages)
//   target    a red-outlined box on the right, tied to the hostage's marker; comes in on the marker's impact (Info.hostageAt)
//   tags      small labels riding on a few blocks of the town (BLK / JCN numbers), following them as the camera moves
// Boxes come in as the M.I.A cards do: a flicker, a slide from their side, then the line drawn out to its point and a dot there.
// ITimedEffect: Evaluate(t) poses everything t seconds after the hologram began (Tick(t, cam) = the camera to project through,
// then Evaluate; the intro's own clock, as IntroMiaCards — the boxes are timed to the markers). Texts are set in Play; nothing
// is allocated per frame.
using TMPro;
using UnityEngine;
using Blindside.UI;

namespace Blindside.Cinematic
{
    public class IntroHoloHud : MonoBehaviour, ITimedEffect
    {
        public const float ChromeAt = .95f, ChromeIn = .35f, FacilityAt = 2.1f, TagsAt = 2.5f, TagGap = .18f;
        public const float FlickerTime = .3f, SlideTime = .35f, LineTime = .4f, FadeOut = .25f;
        public const float BoxW = 264f, HeadH = 32f, RowH = 21f, LabelW = 78f, SideX = 64f, FacilityTop = 150f, TargetTop = 230f;
        public const float TagW = 72f, TagH = 18f;
        static readonly string[] Tabs = { "OVERVIEW", "DATA FEED", "NETWORK", "HUBS" };
        static readonly float[] TabW = { 96f, 100f, 92f, 60f };
        static readonly string[] TagNames = { "BLK 204", "BLK 117", "JCN 034" };
        // where the tags ride, from the building's middle (m)
        static readonly Vector3[] TagAt = { new Vector3(-46f, 8f, 28f), new Vector3(44f, 8f, 42f), new Vector3(36f, 2f, -40f) };

        /// <summary>What the boxes say and point at.</summary>
        public struct Info
        {
            public Vector3 building, hostage;   // world: the building's top middle, the hostage marker's head
            public string size, threat, hostages, grid;
            public float hostageAt;             // when the hostage's box comes in (s after the hologram began)
        }

        sealed class Box
        {
            public RectTransform rt, line, dot;
            public CanvasGroup group;
            public TMP_Text[] values;
            public Vector2 pos, fallback;
            public Vector3 world;
            public float at, h;
            public bool right;
        }

        sealed class Tag
        {
            public RectTransform rt;
            public CanvasGroup group;
            public Vector3 world;
            public Vector2 fallback;
            public float at;
        }

        RectTransform root;
        CanvasGroup rootGroup, chrome;
        Box facility, target;
        Tag[] tags;
        Camera view;
        float hideAt = -1f;

        public float Duration => 6.8f;   // (the hologram shot: IntroCameraRig's HoloStart … CutAt)

        public static IntroHoloHud Build(Transform canvas)
        {
            var theme = UITheme.Current;
            var r = HudKit.NewRect("IntroHoloHud", canvas);
            HudKit.Stretch(r);
            var h = r.gameObject.AddComponent<IntroHoloHud>();
            h.root = r;
            h.rootGroup = r.gameObject.AddComponent<CanvasGroup>();
            h.rootGroup.blocksRaycasts = false; h.rootGroup.interactable = false;

            // ---- chrome ----
            var ch = HudKit.NewRect("Chrome", r);
            HudKit.Stretch(ch);
            h.chrome = ch.gameObject.AddComponent<CanvasGroup>();
            float x = 48f;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var c = i == 0 ? Color.white : new Color(theme.paper2.r, theme.paper2.g, theme.paper2.b, .62f);
                var t = HudKit.AddText(ch, Tabs[i], 12f, c, false, TextAlignmentOptions.MidlineLeft, "Tab_" + i, UITheme.TextRole.Display);
                t.textWrappingMode = TextWrappingModes.NoWrap; t.characterSpacing = 6f;
                UILayout.Place(t.rectTransform, x, 34f, TabW[i] - 14f, 18f);
                if (i == 0)
                {
                    var rule = HudKit.NewRect("DecoTabRule", ch);
                    UILayout.Place(rule, x, 54f, TabW[i] - 22f, 2f);
                    HudKit.AddImage(rule, theme.acc);
                }
                x += TabW[i];
                if (i < Tabs.Length - 1)
                {
                    var sep = HudKit.NewRect("DecoTabSep" + i, ch);
                    UILayout.Place(sep, x - 12f, 37f, 1f, 12f);
                    HudKit.AddImage(sep, new Color(1f, 1f, 1f, .35f));
                }
            }
            var mode = HudKit.AddText(ch, "PWR - 3D", 12f, Color.white, false, TextAlignmentOptions.MidlineRight, "Mode", UITheme.TextRole.Display);
            mode.textWrappingMode = TextWrappingModes.NoWrap; mode.characterSpacing = 6f;
            var mr = mode.rectTransform;
            mr.anchorMin = mr.anchorMax = mr.pivot = new Vector2(1f, 1f);
            mr.anchoredPosition = new Vector2(-48f, -34f); mr.sizeDelta = new Vector2(110f, 18f);
            var pip = HudKit.NewRect("DecoModePip", ch);
            pip.anchorMin = pip.anchorMax = pip.pivot = new Vector2(1f, 1f);
            pip.anchoredPosition = new Vector2(-48f - 74f, -39f); pip.sizeDelta = new Vector2(8f, 8f);
            HudKit.AddImage(pip, theme.acc);
            Mark(ch, "DecoMarkTop", 1f, -30f);
            Mark(ch, "DecoMarkBottom", 0f, 30f);

            // ---- the boxes ----
            h.facility = MakeBox(r, "FacilityBox", theme.acc, false, FacilityTop, "目標建物", "FACILITY 01",
                new[] { "SIZE", "THREAT", "HOSTAGE" }, new[] { UITheme.TextRole.Body, UITheme.TextRole.Body, UITheme.TextRole.Body });
            h.facility.fallback = new Vector2(-60f, -20f);
            h.target = MakeBox(r, "TargetBox", theme.foe, true, TargetTop, "人質", "TARGET 01",
                new[] { "GRID", "STATUS", "TRACKING" }, new[] { UITheme.TextRole.Body, UITheme.TextRole.Body, UITheme.TextRole.Display });
            h.target.fallback = new Vector2(150f, 40f);

            // ---- the tags ----
            h.tags = new Tag[TagNames.Length];
            var tagEdge = Color.Lerp(theme.blue, Color.white, .35f);
            for (int i = 0; i < TagNames.Length; i++)
            {
                var g = new Tag { at = TagsAt + i * TagGap };
                g.rt = HudKit.NewRect("BlockTag_" + i, r);
                g.rt.anchorMin = g.rt.anchorMax = new Vector2(.5f, .5f); g.rt.pivot = new Vector2(0f, 0f);
                g.rt.sizeDelta = new Vector2(TagW, TagH);
                g.group = g.rt.gameObject.AddComponent<CanvasGroup>();
                HudKit.AddImage(g.rt, new Color(theme.ink.r, theme.ink.g, theme.ink.b, .82f));
                var edge = HudKit.NewRect("DecoTagEdge", g.rt);
                UILayout.Place(edge, 0f, 0f, 2f, TagH);
                HudKit.AddImage(edge, tagEdge);
                var t = HudKit.AddText(g.rt, TagNames[i], 11f, Color.white, false, TextAlignmentOptions.Midline, "Text", UITheme.TextRole.Display);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                UILayout.Place(t.rectTransform, 4f, 0f, TagW - 6f, TagH);
                g.fallback = new Vector2(-330f + i * 300f, i == 1 ? 150f : -120f);
                h.tags[i] = g;
            }

            r.gameObject.SetActive(false);
            return h;
        }

        /// <summary>A small square stood on its corner, in the middle of the top (anchorY 1) or the bottom (0) edge.</summary>
        static void Mark(RectTransform parent, string name, float anchorY, float y)
        {
            var m = HudKit.NewRect(name, parent);
            m.anchorMin = m.anchorMax = new Vector2(.5f, anchorY); m.pivot = new Vector2(.5f, .5f);
            m.anchoredPosition = new Vector2(0f, y); m.sizeDelta = new Vector2(8f, 8f);
            m.localRotation = Quaternion.Euler(0f, 0f, 45f);
            HudKit.AddImage(m, new Color(1f, 1f, 1f, .8f));
        }

        static Box MakeBox(RectTransform root, string name, Color color, bool right, float top, string title, string code, string[] labels, UITheme.TextRole[] roles)
        {
            var theme = UITheme.Current;
            var k = new Box { right = right, h = HeadH + RowH * labels.Length + 12f };

            // the leader line and its dot (under the box)
            k.line = HudKit.NewRect("DecoLine" + name, root);
            k.line.anchorMin = k.line.anchorMax = new Vector2(.5f, .5f); k.line.pivot = new Vector2(0f, .5f);
            HudKit.AddImage(k.line, new Color(color.r, color.g, color.b, .9f));
            k.dot = HudKit.NewRect("DecoDot" + name, root);
            k.dot.anchorMin = k.dot.anchorMax = k.dot.pivot = new Vector2(.5f, .5f);
            k.dot.sizeDelta = new Vector2(8f, 8f);
            HudKit.AddImage(k.dot, color);

            k.rt = HudKit.NewRect(name, root);
            k.rt.anchorMin = k.rt.anchorMax = k.rt.pivot = new Vector2(right ? 1f : 0f, 1f);
            k.pos = new Vector2(right ? -SideX : SideX, -top);
            k.rt.anchoredPosition = k.pos; k.rt.sizeDelta = new Vector2(BoxW, k.h);
            k.group = k.rt.gameObject.AddComponent<CanvasGroup>();
            HudKit.AddImage(k.rt, new Color(theme.ink.r, theme.ink.g, theme.ink.b, .86f));
            // the outline: four 2 px strokes
            Stroke(k.rt, "DecoEdgeTop", 0f, 0f, BoxW, 2f, color);
            Stroke(k.rt, "DecoEdgeBottom", 0f, k.h - 2f, BoxW, 2f, color);
            Stroke(k.rt, "DecoEdgeLeft", 0f, 0f, 2f, k.h, color);
            Stroke(k.rt, "DecoEdgeRight", BoxW - 2f, 0f, 2f, k.h, color);

            var head = HudKit.AddText(k.rt, title, 15f, color, true, TextAlignmentOptions.MidlineLeft, "Title", UITheme.TextRole.Title);
            head.textWrappingMode = TextWrappingModes.NoWrap;
            UILayout.Place(head.rectTransform, 14f, 6f, 120f, HeadH - 8f);
            var tag = HudKit.AddText(k.rt, code, 11f, color, false, TextAlignmentOptions.MidlineRight, "Code", UITheme.TextRole.Display);
            tag.textWrappingMode = TextWrappingModes.NoWrap; tag.characterSpacing = 6f;
            UILayout.Place(tag.rectTransform, BoxW - 14f - 110f, 6f, 110f, HeadH - 8f);
            Stroke(k.rt, "DecoHeadRule", 14f, HeadH, BoxW - 28f, 1f, new Color(color.r, color.g, color.b, .55f));

            k.values = new TMP_Text[labels.Length];
            var dim = Color.Lerp(color, theme.paper2, .45f);
            for (int i = 0; i < labels.Length; i++)
            {
                float y = HeadH + 5f + i * RowH;
                var label = HudKit.AddText(k.rt, labels[i], 11f, dim, false, TextAlignmentOptions.MidlineLeft, "Label_" + labels[i], UITheme.TextRole.Display);
                label.textWrappingMode = TextWrappingModes.NoWrap; label.characterSpacing = 6f;
                UILayout.Place(label.rectTransform, 14f, y, LabelW, RowH);
                var value = HudKit.AddText(k.rt, "", 12.5f, Color.white, false, TextAlignmentOptions.MidlineLeft, "Value_" + labels[i], roles[i]);
                value.textWrappingMode = TextWrappingModes.NoWrap;
                UILayout.Place(value.rectTransform, 14f + LabelW, y, BoxW - 28f - LabelW, RowH);
                k.values[i] = value;
            }
            return k;
        }

        static void Stroke(RectTransform parent, string name, float x, float y, float w, float h, Color c)
        {
            var s = HudKit.NewRect(name, parent);
            UILayout.Place(s, x, y, w, h);
            HudKit.AddImage(s, c);
        }

        /// <summary>A new run: the boxes' texts and what they point at; shown just over `under` (the hologram's picture).</summary>
        public void Play(Info info, Transform under)
        {
            gameObject.SetActive(true);
            if (under != null && under.parent == transform.parent) transform.SetSiblingIndex(under.GetSiblingIndex() + 1);
            facility.world = info.building; facility.at = FacilityAt;
            facility.values[0].text = info.size ?? ""; facility.values[1].text = info.threat ?? ""; facility.values[2].text = info.hostages ?? "";
            target.world = info.hostage; target.at = info.hostageAt;
            target.values[0].text = info.grid ?? ""; target.values[1].text = "拘束中 · 位置特定"; target.values[2].text = "ON";
            for (int i = 0; i < tags.Length; i++) tags[i].world = info.building + TagAt[i];
            hideAt = -1f; view = null;
            Evaluate(0f);
        }

        /// <summary>Starts the fade-out at `t`.</summary>
        public void Hide(float t) { if (hideAt < 0f) hideAt = t; }

        public void Stop() { gameObject.SetActive(false); view = null; }

        /// <summary>Poses everything at `t` (s after the hologram began), the points projected through `cam`.</summary>
        public void Tick(float t, Camera cam)
        {
            if (!gameObject.activeSelf) return;
            view = cam;
            Evaluate(t);
        }

        public void Evaluate(float t)
        {
            bool reduce = UIMotionSettings.reduceMotion;
            rootGroup.alpha = hideAt >= 0f ? Mathf.Clamp01(1f - (t - hideAt) / FadeOut) : 1f;
            chrome.alpha = Mathf.Clamp01((t - ChromeAt) / ChromeIn);
            Pose(facility, t - facility.at, reduce);
            Pose(target, t - target.at, reduce);
            var rect = root.rect;
            for (int i = 0; i < tags.Length; i++)
            {
                var g = tags[i];
                Vector2 p; bool on = Project(g.world, g.fallback, out p);
                // (only while its block is in the picture, clear of the edges)
                on &= Mathf.Abs(p.x) < rect.width * .5f - 90f && Mathf.Abs(p.y) < rect.height * .5f - 110f;
                float s = t - g.at;
                float a = !on || s < 0f ? 0f : s < FlickerTime && !reduce ? (((int)(s / .05f)) % 2 == 0 ? 1f : .25f) : 1f;
                if (g.group.alpha != a) g.group.alpha = a;
                if (on) g.rt.anchoredPosition = p + new Vector2(6f, 6f);
            }
        }

        /// <summary>`world` on the canvas (root's local point); `fallback` when there is no camera (a preview).</summary>
        bool Project(Vector3 world, Vector2 fallback, out Vector2 local)
        {
            local = fallback;
            if (view == null) return true;
            var sp = view.WorldToScreenPoint(world);
            return sp.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out local);
        }

        void Pose(Box k, float s, bool reduce)
        {
            // the box: flickers in (on / off in steps), sliding in from its side
            float a = s < 0f ? 0f : s < FlickerTime && !reduce ? (((int)(s / .05f)) % 2 == 0 ? 1f : .25f) : 1f;
            k.group.alpha = a;
            float slide = s < 0f ? 1f : 1f - UIEase.Tactical(Mathf.Clamp01(s / SlideTime));
            k.rt.anchoredPosition = k.pos + new Vector2((k.right ? 60f : -60f) * (reduce ? 0f : slide), 0f);

            // the leader line: from the box's inner edge (its vertical middle) out to its point
            Vector2 point; bool pointOn = Project(k.world, k.fallback, out point);
            var rect = root.rect;
            float edgeX = k.right ? rect.width * .5f + k.rt.anchoredPosition.x - BoxW : -rect.width * .5f + k.rt.anchoredPosition.x + BoxW;
            var from = new Vector2(edgeX, rect.height * .5f + k.rt.anchoredPosition.y - k.h * .5f);
            float lp = s < .1f ? 0f : UIEase.Tactical(Mathf.Clamp01((s - .1f) / LineTime));
            bool lineOn = pointOn && lp > 0f;
            if (k.line.gameObject.activeSelf != lineOn) k.line.gameObject.SetActive(lineOn);
            if (k.dot.gameObject.activeSelf != (lineOn && lp >= 1f)) k.dot.gameObject.SetActive(lineOn && lp >= 1f);
            if (!lineOn) return;
            var d = point - from;
            k.line.anchoredPosition = from;
            k.line.sizeDelta = new Vector2(d.magnitude * lp, 2f);
            k.line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            k.dot.anchoredPosition = point;
        }
    }
}
