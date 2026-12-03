using UnityEngine;

namespace BumpAhead
{
    public enum VehicleType { Cart, SmallTruck, WideTruck }

    public class VehicleData : ScriptableObject
    {
        public VehicleType type;
        public string displayName;
        public string description;
        public int price;
        public float bedWidth = 4.8f;
        public float frontWall = 2.5f;
        public float speed = 5f;
        public float slowSpeed = 2.2f;
        public float routeScale = 1f;
        public Sprite icon;
        public string cabSprite;

        public bool IsCart => type == VehicleType.Cart;
    }
}
