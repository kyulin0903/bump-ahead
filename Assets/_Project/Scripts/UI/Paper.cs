using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    public static class Paper
    {
        public static readonly Color Title = new Color(0.45f, 0.22f, 0.16f);
        public static readonly Color Faded = new Color(0.52f, 0.42f, 0.36f);
        public static readonly Color Reward = new Color(0.12f, 0.42f, 0.28f);
        public static readonly Color Red = new Color(0.72f, 0.22f, 0.18f);
        static readonly Color Line = new Color(0.45f, 0.32f, 0.26f, 0.55f);

        public static void Sheet(Transform parent, float x, float y, float w, float h)
        {
            UIKit.Panel(parent, x, y, w, h, "ui_board");
            UIKit.Panel(parent, x + 14, y + 26, w - 28, h - 40, "ui_order", false);
            UIKit.Icon(parent, Art.Get("paper_clip"), x + w / 2f - 70, y - 8, 140, 60);
        }

        public static void Rule(Transform parent, float x, float y, float w, float thickness = 3f) =>
            UIKit.Box(parent, x, y, w, thickness, Line);

        public static Image CheckBox(Transform parent, float x, float y, float size, RequestState state)
        {
            var image = UIKit.Icon(parent, null, x, y, size, size);
            Set(image, state);
            return image;
        }

        public static void Set(Image box, RequestState state) =>
            box.sprite = Art.Get(state == RequestState.Met ? "check_on" : state == RequestState.Failed ? "check_fail" : "check_empty");

        public static void NavBadge(Transform parent, float x, float y, float size, bool owned)
        {
            var icon = UIKit.Icon(parent, Art.Get("icon_nav"), x, y, size, size);
            if (owned) return;
            icon.color = new Color(1f, 1f, 1f, 0.45f);
            UIKit.Icon(parent, Art.Get("mark_x"), x + size * 0.46f, y + size * 0.42f, size * 0.58f, size * 0.58f);
        }

        public static Image Stamp(Transform parent, string text, float x, float y, float size, float angle)
        {
            var ring = UIKit.Icon(parent, Art.Get("stamp_ring"), x, y, size, size);
            var rt = ring.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + size / 2f, -(y + size / 2f));
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            UIKit.Label(ring.transform, text, 0, 0, size, size, Mathf.RoundToInt(size / 4f / 8f) * 8, Red, TextAnchor.MiddleCenter);
            return ring;
        }
    }
}
