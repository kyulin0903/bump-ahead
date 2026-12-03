namespace BumpAhead
{
    public class GymballBehaviour : PersonalityBehaviour
    {
        const float HopPower = 2.0f;

        // 방지턱에서 튐
        public override void OnHazard(HazardType type)
        {
            if (type != HazardType.Bump || Item.IsStrapped) return;
            Kick(Item, Drive.Slower.Active ? HopPower * 0.5f : HopPower);
        }
    }
}
