using UnityEngine;

namespace BumpAhead
{
    public class RiseText : MonoBehaviour
    {
        const float Life = 1.8f;
        CanvasGroup group;
        float age;

        void Awake()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
        }

        // 위로 떠오르며 사라지는 알림
        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            age += dt;
            ((RectTransform)transform).anchoredPosition += new Vector2(0f, 14f * dt);
            group.alpha = Mathf.Clamp01((Life - age) / 0.6f);
            if (age >= Life) Destroy(gameObject);
        }
    }
}
