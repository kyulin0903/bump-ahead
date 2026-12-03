using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    // 음량 조절 줄: 버튼이 씬에 배치되어 있고 이 컴포넌트의 메서드를 호출
    public class VolumeRow : MonoBehaviour
    {
        public bool music;
        public string title;
        public Text label;

        void Start() => Show();

        public void Up() => Step(0.1f);

        public void Down() => Step(-0.1f);

        void Step(float delta)
        {
            Sfx.Play(Sound.Click);
            if (music) SaveService.MusicVolume += delta;
            else SaveService.SoundVolume += delta;
            Show();
        }

        void Show() => label.text = $"{title} {Mathf.RoundToInt((music ? SaveService.MusicVolume : SaveService.SoundVolume) * 100)}%";
    }
}
