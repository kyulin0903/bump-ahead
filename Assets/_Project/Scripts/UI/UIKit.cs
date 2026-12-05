using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BumpAhead
{
    public static class UIKit
    {
        public static readonly Color Cream = new Color(1f, 0.98f, 0.93f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.32f);
        public static readonly Color Mint = new Color(0.62f, 0.93f, 0.78f);
        public static readonly Color Soft = new Color(0.78f, 0.86f, 0.9f);
        public static readonly Color Ink = new Color(0.23f, 0.17f, 0.2f);
        public static readonly Color Coral = new Color(0.94f, 0.45f, 0.38f);

        static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("Fonts/neodgm");
                if (font == null)
                    font = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Arial" }, 32);
                return font;
            }
        }

        public static RectTransform CreateCanvas()
        {
            var go = new GameObject("Canvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ScreenLayout.UiWidth, ScreenLayout.UiHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var root = Node("Root", go.transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(ScreenLayout.UiWidth, ScreenLayout.UiHeight);
            return root;
        }

        static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static RectTransform Group(Transform parent, string name, float x = 0, float y = 0,
            float w = ScreenLayout.UiWidth, float h = ScreenLayout.UiHeight) => Place(Node(name, parent), x, y, w, h);

        // 씬에 배치된 오브젝트를 경로로 찾음
        public static T Get<T>(Transform root, string path) where T : Component
        {
            var found = root.Find(path);
            if (found == null) Debug.LogError("화면 요소 없음: " + path);
            return found != null ? found.GetComponent<T>() : null;
        }

        // 씬에서 연결한 클릭 이벤트가 없을 때만 코드로 연결
        public static void Wire(Button button, Action action)
        {
            if (button.onClick.GetPersistentEventCount() == 0) button.onClick.AddListener(() => action());
        }

        // 휠로 세로 스크롤하는 영역: 반환한 내용 영역은 영역 왼쪽 위가 기준
        public static RectTransform Scroll(Transform parent, string name, float x, float y, float w, float h,
            float contentHeight, Func<bool> locked, float thumbX, Color thumbColor)
        {
            var view = Group(parent, name, x, y, w, h);
            view.gameObject.AddComponent<RectMask2D>();
            var catcher = view.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            var content = Place(Node("Content", view), 0, 0, w, Mathf.Max(h, contentHeight));
            var scroll = view.gameObject.AddComponent<WheelScroll>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.vertical = contentHeight > h;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
            scroll.inertia = false;
            scroll.Locked = locked;
            var thumb = Box(view, thumbX, 0, 5, 24, thumbColor);
            thumb.name = "Thumb";
            scroll.Thumb = thumb;
            scroll.Setup(h, 5f);
            return content;
        }

        public static Image Panel(Transform parent, float x, float y, float w, float h, string sprite = "ui_panel", bool blocks = true)
        {
            var rt = Place(Node(sprite, parent), x, y, w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Art.Get(sprite);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.22f;
            image.raycastTarget = blocks;
            return image;
        }

        public static Image Box(Transform parent, float x, float y, float w, float h, Color color, bool blocks = false)
        {
            var rt = Place(Node("Box", parent), x, y, w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocks;
            return image;
        }

        public static Image Icon(Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            var rt = Place(Node("Icon", parent), x, y, w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        // 칸 가운데에 맞춘 그림(기본 Icon은 왼쪽 위 기준이라 비율을 지키면 한쪽으로 쏠림)
        public static Image CenteredIcon(Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            var image = Icon(parent, sprite, x, y, w, h);
            var rt = image.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + w / 2f, -(y + h / 2f));
            return image;
        }

        public static Text Label(Transform parent, string text, float x, float y, float w, float h, int size,
            Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rt = Place(Node("Label", parent), x, y, w, h);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color ?? Cream;
            label.alignment = align;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (label.color.grayscale > 0.6f)
            {
                var shadow = rt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.1f, 0.07f, 0.12f, 0.7f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }
            return label;
        }

        public static Button Button(Transform parent, string text, float x, float y, float w, float h, Action onClick,
            string sprite = "ui_green", int size = 28)
        {
            var image = Panel(parent, x, y, w, h, sprite);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(() =>
            {
                Sfx.Play(Sound.Click);
                // 눌린 버튼이 선택으로 남으면 Enter, Space가 같은 버튼을 다시 누름
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            if (!string.IsNullOrEmpty(text))
                Label(image.transform, text, 0, 0, w, h, size, Cream, TextAnchor.MiddleCenter);
            return button;
        }

        public static Image Bar(Transform parent, float x, float y, float w, float h, Color fill)
        {
            Box(parent, x - 3, y - 3, w + 6, h + 6, new Color(0.1f, 0.12f, 0.16f, 0.9f));
            Box(parent, x, y, w, h, new Color(0.22f, 0.3f, 0.37f));
            var bar = Box(parent, x, y, w, h, fill);
            return bar;
        }

        public static void SetBar(Image bar, float fullWidth, float ratio)
        {
            var size = bar.rectTransform.sizeDelta;
            size.x = fullWidth * Mathf.Clamp01(ratio);
            bar.rectTransform.sizeDelta = size;
        }
    }
}
