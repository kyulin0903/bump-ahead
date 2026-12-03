using UnityEngine;

namespace BumpAhead
{
    public enum PersonalityType { None, Cat, Alarm, Quilt, Ball, Tv }

    public class ItemData : ScriptableObject
    {
        public string id;
        public string displayName;
        public Vector2 size = Vector2.one;
        public float mass = 1f;
        public float friction = 0.7f;
        public int price = 8000;
        public bool mustStandUpright;
        public bool isCushion;
        public bool fragile;
        public float crushLoad;
        public Sprite pressedSprite;
        public bool round;
        // 충돌 범위를 담은 프리팹(Scene 뷰에서 직접 조절)
        public GameObject hitPrefab;
        public float topHeavy;
        public PersonalityType personality = PersonalityType.None;
        public Sprite sprite;
        public Sprite excitedSprite;
        [TextArea] public string tutorial;
    }
}
