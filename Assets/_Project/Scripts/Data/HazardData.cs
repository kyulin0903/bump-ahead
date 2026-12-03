using UnityEngine;

namespace BumpAhead
{
    public enum HazardType { Bump, Brake, Uphill, Gravel }

    public class HazardData : ScriptableObject
    {
        public HazardType type;
        public string displayName;
        public float slowFactor = 0.6f;
        public Sprite icon;
        [TextArea] public string tutorial;
    }
}
