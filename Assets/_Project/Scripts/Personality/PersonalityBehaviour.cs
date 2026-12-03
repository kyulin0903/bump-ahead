using UnityEngine;

namespace BumpAhead
{
    public abstract class PersonalityBehaviour : MonoBehaviour
    {
        protected DriveController Drive;
        protected CargoItem Item;

        public virtual void Setup(DriveController drive, CargoItem item)
        {
            Drive = drive;
            Item = item;
        }

        public virtual void Tick(float dt) { }

        public virtual void OnHazard(HazardType type) { }

        public virtual void OnDelivered(System.Collections.Generic.List<CargoItem> leaving) { }

        public virtual void Cleanup()
        {
            if (Item != null)
            {
                Item.ShowExcited = false;
                Item.Ringing = false;
                Item.OverrideSprite = null;
            }
            Destroy(this);
        }

        public static void Kick(CargoItem item, float power)
        {
            if (item.State != CargoState.Free) return;
            var direction = new Vector2(Random.Range(-0.7f, 0.7f), 1f);
            item.Body.AddForce(direction * (power * Mathf.Pow(item.Body.mass, GameDatabase.Instance.balance.hopMassExponent)), ForceMode2D.Impulse);
        }
    }
}
