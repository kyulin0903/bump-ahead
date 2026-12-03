using UnityEngine;

namespace BumpAhead
{
    public class Pebble : MonoBehaviour
    {
        const float Life = 0.55f;

        Vector2 velocity;
        float age;

        public static void Throw(Transform parent, Vector2 position)
        {
            for (int i = 0; i < 3; i++)
            {
                var sr = Art.Make("Pebble", "pebble", parent, position, 59);
                sr.transform.localScale = Vector3.one * Random.Range(0.7f, 1.4f);
                sr.gameObject.AddComponent<Pebble>().velocity = new Vector2(Random.Range(-4f, -1f), Random.Range(1f, 3.2f));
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
            velocity.y -= 11f * Time.deltaTime;
            transform.position += (Vector3)(velocity * Time.deltaTime);
        }
    }
}
