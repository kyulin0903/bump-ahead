using UnityEngine;

namespace BumpAhead
{
    public static class Music
    {
        const float Mix = 0.28f;
        static AudioSource source;

        public static bool Playing => source != null && source.isPlaying;
        public static float OutputVolume => source != null ? source.volume : 0f;

        [RuntimeInitializeOnLoadMethod]
        static void Begin()
        {
            var go = new GameObject("Music");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>("Audio/bgm");
            source.loop = true;
            Apply();
            source.Play();
        }

        public static void Apply()
        {
            if (source != null) source.volume = SaveService.MusicVolume * Mix;
        }
    }
}
