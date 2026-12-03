using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    public enum NoteKind { Good, Warn, Bad }

    public class FloatingNotes : MonoBehaviour
    {
        const float Life = 3f;
        const float FadeStart = 2.2f;
        const float Drop = 46f;
        const float EdgeAlpha = 0.8f;
        const float BaseY = 262f;
        const float Width = 520f;

        class Note
        {
            public Text Label;
            public Outline Outline;
            public Color Color;
            public float Age, X, Y;
        }

        readonly List<Note> notes = new List<Note>();

        public static FloatingNotes Create(Transform parent)
        {
            var root = UIKit.Group(parent, "FloatingNotes");
            return root.gameObject.AddComponent<FloatingNotes>();
        }

        // 주행 알림 표시
        public void Show(string text, NoteKind kind, float worldX, int size)
        {
            float x = Mathf.Clamp(ScreenLayout.UiWidth / 2f + worldX * 100f, 150f, ScreenLayout.UiWidth - 150f);
            float y = BaseY;
            for (int i = notes.Count - 1; i >= 0; i--)
                if (Mathf.Abs(notes[i].X - x) < 220f && notes[i].Age < 1.4f && Mathf.Abs(notes[i].Y - y) < 38f)
                {
                    y -= 40f;
                    i = notes.Count;
                }
            var color = kind == NoteKind.Good ? new Color(0.55f, 1f, 0.75f)
                : kind == NoteKind.Warn ? new Color(1f, 0.85f, 0.25f) : new Color(1f, 0.45f, 0.38f);
            var label = UIKit.Label(transform, text, x - Width / 2f, y, Width, 40, size, color, TextAnchor.MiddleCenter);
            foreach (var shadow in label.GetComponents<Shadow>()) DestroyImmediate(shadow);
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0.08f, 0.14f, EdgeAlpha);
            outline.effectDistance = new Vector2(1.5f, 1.5f);
            notes.Add(new Note { Label = label, Outline = outline, Color = color, X = x, Y = y });
        }

        public void Clear()
        {
            foreach (var note in notes) Destroy(note.Label.gameObject);
            notes.Clear();
        }

        void Update()
        {
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var note = notes[i];
                note.Age += Time.deltaTime;
                if (note.Age >= Life)
                {
                    Destroy(note.Label.gameObject);
                    notes.RemoveAt(i);
                    continue;
                }
                float alpha = 1f - Mathf.Clamp01((note.Age - FadeStart) / (Life - FadeStart));
                note.Label.rectTransform.anchoredPosition = new Vector2(note.X - Width / 2f, -(note.Y + Drop * note.Age / Life));
                note.Label.color = new Color(note.Color.r, note.Color.g, note.Color.b, alpha);
                note.Outline.effectColor = new Color(0.12f, 0.08f, 0.14f, EdgeAlpha * alpha);
            }
        }
    }
}
