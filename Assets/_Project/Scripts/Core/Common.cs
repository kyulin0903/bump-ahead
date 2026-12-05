using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public static class Art
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (!Cache.TryGetValue(name, out var sprite) || sprite == null)
            {
                sprite = Resources.Load<Sprite>("Art/" + name);
                if (sprite == null) Debug.LogError("스프라이트 없음: " + name);
                Cache[name] = sprite;
            }
            return sprite;
        }

        public static SpriteRenderer Make(string objectName, string spriteName, Transform parent, Vector2 position, int order)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Get(spriteName);
            sr.sortingOrder = order;
            return sr;
        }
    }

    public static class ScreenLayout
    {
        public const float OrthoSize = 4.72f;
        public const float Width = 16.8f;
        public const float UiWidth = 1680f;
        public const float UiHeight = 944f;

        public static void Apply(Camera cam)
        {
            cam.orthographic = true;
            cam.orthographicSize = OrthoSize;
            float target = UiWidth / UiHeight;
            float window = (float)Screen.width / Mathf.Max(1, Screen.height);
            cam.rect = window > target
                ? new Rect((1f - target / window) / 2f, 0f, target / window, 1f)
                : new Rect(0f, (1f - window / target) / 2f, 1f, window / target);
        }
    }

    public static class SaveService
    {
        public static int LoadStars(int order) => PlayerPrefs.GetInt(StarKey(order), 0);

        public static string StarKey(int order) => $"stage{order}_stars";

        public static void SaveStars(int order, int stars)
        {
            if (stars <= LoadStars(order)) return;
            PlayerPrefs.SetInt(StarKey(order), stars);
            PlayerPrefs.Save();
        }

        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat("music_level", DefaultVolume);
            set
            {
                SaveVolume("music_level", value);
                Music.Apply();
            }
        }

        public static float SoundVolume
        {
            get => PlayerPrefs.GetFloat("sound_level", DefaultVolume);
            set
            {
                SaveVolume("sound_level", value);
                Sfx.Apply();
            }
        }

        const float DefaultVolume = 0.7f;

        static void SaveVolume(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Round(Mathf.Clamp01(value) * 10f) / 10f);
            PlayerPrefs.Save();
        }
    }

    public static class GameInput
    {
        public static bool Scripted;
        public static Vector2 ScriptedWorld;
        public static bool ScriptedDown, ScriptedHeld, ScriptedUp, ScriptedOverUI;
        public static Camera Camera;

        public static Vector2 World
        {
            get
            {
                if (Scripted) return ScriptedWorld;
                return Camera != null ? (Vector2)Camera.ScreenToWorldPoint(Input.mousePosition) : Vector2.zero;
            }
        }

        public static Vector2 Pointer => Scripted && Camera != null
            ? (Vector2)Camera.WorldToScreenPoint(ScriptedWorld) : (Vector2)Input.mousePosition;

        public static bool ScriptedEscape;
        public static bool Escape => Scripted ? ScriptedEscape : Input.GetKeyDown(KeyCode.Escape);

        public static bool ScriptedAccept;
        public static bool Accept => Scripted ? ScriptedAccept
            : Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);

        public static bool Down => Scripted ? ScriptedDown : Input.GetMouseButtonDown(0);
        public static bool Held => Scripted ? ScriptedHeld : Input.GetMouseButton(0);
        public static bool Up => Scripted ? ScriptedUp : Input.GetMouseButtonUp(0);
        public static bool ScriptedRightDown;
        public static bool RightDown => Scripted ? ScriptedRightDown : Input.GetMouseButtonDown(1);
        public static float Wheel => Scripted ? 0f : Input.mouseScrollDelta.y;
        public static bool OverUI => Scripted
            ? ScriptedOverUI
            : UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
    }

    public static class SceneNames
    {
        public const string Title = "Title";
        public const string StageSelect = "StageSelect";
        public const string Game = "Game";
        public static readonly List<int> SelectedOrders = new List<int>();
    }
}
