using System;
using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public enum Sound { Click, Place, Strap, Slow, Cue, Bump, Brake, Meow, Alarm, Pop, Lost, Rescue, Success, Fail, Uphill, Gravel, Poof }

    public class Sfx : MonoBehaviour
    {
        const int Rate = 22050;
        const float Mix = 0.7f;
        static Sfx instance;
        readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        AudioSource source;

        public static void Play(Sound sound)
        {
            if (instance == null)
            {
                var go = new GameObject("Sfx");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Sfx>();
                instance.source = go.AddComponent<AudioSource>();
                Apply();
            }
            if (!instance.clips.TryGetValue(sound, out var clip))
            {
                clip = Build(sound);
                instance.clips[sound] = clip;
            }
            instance.source.PlayOneShot(clip);
        }

        public static void Apply()
        {
            if (instance != null) instance.source.volume = SaveService.SoundVolume * Mix;
        }

        static AudioClip Build(Sound sound)
        {
            switch (sound)
            {
                case Sound.Click: return Make(0.06f, t => Square(t, 660f) * 0.25f);
                case Sound.Place: return Make(0.12f, t => Sine(t, 180f - 500f * t) * 0.6f);
                case Sound.Strap: return Make(0.25f, t => (t % 0.06f < 0.02f ? Noise() * 0.4f : 0f));
                case Sound.Slow: return Make(0.35f, t => Sine(t, 520f - 620f * t) * 0.5f);
                case Sound.Cue: return Make(0.34f, t => (t < 0.1f || (t > 0.18f && t < 0.28f)) ? Square(t, 988f) * 0.2f : 0f);
                case Sound.Bump: return Make(0.28f, t => Sine(t, 110f - 160f * t) * 0.8f + Noise() * 0.15f);
                case Sound.Brake: return Make(0.5f, t => Square(t, 900f - 500f * t) * 0.12f + Noise() * 0.15f);
                case Sound.Meow: return Make(0.45f, t => Sine(t, 620f + 380f * Mathf.Sin(t * 7f)) * 0.45f);
                case Sound.Alarm: return Make(0.8f, t => (t % 0.12f < 0.07f) ? Square(t, 1150f) * 0.22f : 0f);
                case Sound.Pop: return Make(0.18f, t => Noise() * (t < 0.05f ? 0.9f : 0.2f));
                case Sound.Lost: return Make(0.5f, t => Square(t, 320f - 420f * t) * 0.22f);
                case Sound.Rescue: return Make(0.3f, t => Sine(t, t < 0.12f ? 660f : 990f) * 0.45f);
                case Sound.Success: return Make(0.7f, t => Square(t, t < 0.15f ? 523f : t < 0.3f ? 659f : 784f) * 0.2f);
                case Sound.Fail: return Make(0.7f, t => Square(t, t < 0.25f ? 330f : t < 0.45f ? 262f : 196f) * 0.2f);
                case Sound.Poof: return Make(0.4f, t => Noise() * 0.5f * Mathf.Exp(-t * 11f) + Sine(t, 320f + 900f * t) * 0.18f);
                case Sound.Uphill: return Make(0.6f, t => Square(t, 70f + 60f * t) * 0.18f);
                default: return Make(0.14f, t => Noise() * 0.3f + Sine(t, 90f - 200f * t) * 0.35f);
            }
        }

        static AudioClip Make(float length, Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(length * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fade = Mathf.Clamp01((length - t) / (length * 0.3f));
                data[i] = wave(t) * fade;
            }
            var clip = AudioClip.Create("sfx", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Square(float t, float f) => Mathf.Sign(Sine(t, f));
        static float Noise() => UnityEngine.Random.Range(-1f, 1f);
    }
}
