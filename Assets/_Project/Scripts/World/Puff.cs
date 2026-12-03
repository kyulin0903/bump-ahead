using UnityEngine;

namespace BumpAhead
{
    public class Puff : MonoBehaviour
    {
        const float Life = 0.9f;

        SpriteRenderer view;
        Vector2 velocity;
        float age, size;

        public static void Poof(Transform parent, Bounds area)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(area.size.x * area.size.y * 2f) + 4, 5, 12);
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector2(Random.Range(-0.5f, 0.5f) * area.size.x, Random.Range(-0.5f, 0.5f) * area.size.y);
                var sr = Art.Make("Puff", "puff", parent, (Vector2)area.center + offset, 45 + i % 3);
                var puff = sr.gameObject.AddComponent<Puff>();
                puff.view = sr;
                puff.velocity = offset * Random.Range(0.8f, 1.6f) + new Vector2(0f, Random.Range(0.2f, 0.7f));
                puff.size = Random.Range(0.7f, 1.15f);
                sr.transform.localScale = Vector3.one * (puff.size * 0.4f);
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Life)
            {
                Destroy(gameObject);
                return;
            }
            float t = age / Life;
            transform.position += (Vector3)(velocity * (Time.deltaTime * (1f - t)));
            transform.localScale = Vector3.one * (size * Mathf.Lerp(0.4f, 1.25f, Mathf.Sqrt(t)));
            view.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((t - 0.45f) / 0.55f));
        }
    }
}
