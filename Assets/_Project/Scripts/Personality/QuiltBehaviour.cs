using UnityEngine;

namespace BumpAhead
{
    public class QuiltBehaviour : PersonalityBehaviour
    {
        const float GrowPerSecond = 0.015f;
        const float HoldDownLoad = 0.45f;
        const float Step = 0.25f;
        public const float MaxScale = 1.55f;
        public const float SwollenScale = 1.25f;

        float scale = 1f, timer;
        bool warned;

        // 이불 부풂
        public override void Tick(float dt)
        {
            if (Item.State == CargoState.Lost) return;
            timer += dt;
            if (timer < Step) return;
            float step = timer;
            timer = 0f;
            if (Item.State != CargoState.Free || Item.Load >= HoldDownLoad) return;
            scale = Mathf.Min(MaxScale, scale + GrowPerSecond * step);
            Item.SetScale(scale);
            if (scale < SwollenScale) return;
            Item.ShowExcited = true;
            if (warned) return;
            warned = true;
            Drive.Notify("이불 부풂", NoteKind.Warn, Item);
        }

        public override void Cleanup() => Destroy(this);
    }
}
