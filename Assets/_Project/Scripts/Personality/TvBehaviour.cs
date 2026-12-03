using UnityEngine;

namespace BumpAhead
{
    public class TvBehaviour : PersonalityBehaviour
    {
        const float WarnAngle = 20f;
        const float FallAngle = 60f;
        const float FallDelay = 0.5f;

        float fallen;

        // TV 넘어짐 판정
        public override void Tick(float dt)
        {
            if (Item.State == CargoState.Lost) return;
            float tilt = Mathf.Abs(Mathf.DeltaAngle(Item.Body.rotation, Drive.Truck.Angle));
            Item.Tilting = tilt > WarnAngle;
            if (Item.State != CargoState.Free || tilt < FallAngle)
            {
                fallen = 0f;
                return;
            }
            fallen += dt;
            if (fallen < FallDelay) return;
            Sfx.Play(Sound.Pop);
            Drive.Lose(Item, "넘어져 파손");
        }

        public override void Cleanup()
        {
            if (Item != null) Item.Tilting = false;
            base.Cleanup();
        }
    }
}
