using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    // 지연 후 나타나는 연출(팝, 도장, 숫자 올림)
    public class Reveal : MonoBehaviour
    {
        enum Kind { Pop, Slam, Count }

        Kind kind;
        float delay, duration, time;
        bool pulse, started;
        Sound? sound;
        CanvasGroup group;
        RectTransform rt;
        Text text;
        string format;
        int target;

        static RectTransform Centered(Component c)
        {
            var rect = (RectTransform)c.transform;
            var center = new Vector2(0.5f, 0.5f);
            if (rect.pivot != center)
            {
                var d = center - rect.pivot;
                rect.anchoredPosition += new Vector2(d.x * rect.sizeDelta.x, d.y * rect.sizeDelta.y);
                rect.pivot = center;
            }
            return rect;
        }

        static Reveal Make(Component c, Kind kind, float delay, float duration, Sound? sound)
        {
            var reveal = c.gameObject.AddComponent<Reveal>();
            reveal.kind = kind;
            reveal.delay = delay;
            reveal.duration = duration;
            reveal.sound = sound;
            return reveal;
        }

        // 작게 시작해 살짝 넘치며 나타남
        public static Reveal Pop(Component c, float delay, bool pulse = false, Sound? sound = null)
        {
            var reveal = Make(c, Kind.Pop, delay, 0.32f, sound);
            reveal.rt = Centered(c);
            reveal.pulse = pulse;
            reveal.Hide();
            return reveal;
        }

        // 크게 내려와 찍히는 도장
        public static Reveal Slam(Component c, float delay, Sound? sound = null)
        {
            var reveal = Make(c, Kind.Slam, delay, 0.24f, sound);
            reveal.rt = Centered(c);
            reveal.Hide();
            return reveal;
        }

        // 0에서 목표값까지 올라가는 금액
        public static Reveal Count(Text label, int value, string format, float delay, float duration)
        {
            var reveal = Make(label, Kind.Count, delay, duration, null);
            reveal.text = label;
            reveal.target = value;
            reveal.format = format;
            label.text = string.Format(format, 0);
            return reveal;
        }

        void Hide()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            rt.localScale = Vector3.zero;
        }

        void Update()
        {
            time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (time < delay) return;
            if (!started)
            {
                started = true;
                if (sound.HasValue) Sfx.Play(sound.Value);
            }
            float u = Mathf.Clamp01((time - delay) / duration);
            if (kind == Kind.Count)
            {
                float eased = 1f - (1f - u) * (1f - u);
                text.text = string.Format(format, Mathf.RoundToInt(target * eased));
                if (u >= 1f) Destroy(this);
                return;
            }
            if (kind == Kind.Pop)
            {
                float k = u - 1f;
                float s = 1f + 2.2f * k * k * k + 1.2f * k * k;
                float breathe = pulse && u >= 1f ? 1f + 0.05f * Mathf.Sin((time - delay - duration) * 4f) : 1f;
                rt.localScale = Vector3.one * (s * breathe);
                group.alpha = Mathf.Clamp01(u * 3f);
                if (u >= 1f && !pulse) Destroy(this);
                return;
            }
            rt.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, 1f - (1f - u) * (1f - u));
            group.alpha = u;
            if (u >= 1f) Destroy(this);
        }
    }
}
