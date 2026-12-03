using UnityEngine;

namespace BumpAhead
{
    public class FadeIn : MonoBehaviour
    {
        public float Duration = 1.8f;
        CanvasGroup group;
        float time;

        void Awake()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
        }

        // 서서히 나타나기
        void Update()
        {
            time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            group.alpha = Mathf.SmoothStep(0f, 1f, time / Duration);
            if (time >= Duration) Destroy(this);
        }
    }
}
