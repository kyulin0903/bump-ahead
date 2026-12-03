using UnityEngine;

namespace BumpAhead
{
    public enum UpgradeType { Strap, Slow, Navigation, Gloves, Mat, Padding, Speed }

    public class UpgradeData : ScriptableObject
    {
        public UpgradeType type;
        public string displayName;
        public string description;
        public int price;
        public int max = 1;
        public Sprite icon;
    }
}
