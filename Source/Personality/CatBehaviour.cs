using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class CatBehaviour : PersonalityBehaviour
    {
        const float JumpDelay = 1.5f;
        const float HopInterval = 1.1f;
        const float HopPower = 2.4f;
        const float FishInterval = 10f;
        const float EmptyBoxHeight = 0.52f;

        SpriteRenderer loose;
        CargoItem host;
        float jumpTimer, hopTimer, fishTimer = FishInterval;
        bool dragging;

        public bool Away => host != null;

        // 고양이 놀람
        public void Startle()
        {
            if (Item.State == CargoState.Lost || Away || jumpTimer > 0f) return;
            if (Contacts.TouchesCushion(Item, Drive.Items)) return;
            Drive.CountStartle(Item);
            jumpTimer = JumpDelay;
            Item.ShowExcited = true;
            Sfx.Play(Sound.Meow);
            Drive.Notify("고양이 놀람", NoteKind.Warn, Item);
        }

        // 고양이 이동
        public override void Tick(float dt)
        {
            if (Item.State == CargoState.Lost) return;

            if (jumpTimer > 0f)
            {
                jumpTimer -= dt;
                if (jumpTimer > 0f) return;
                Item.ShowExcited = false;
                var next = PickNeighbor();
                if (next != null) JumpTo(next);
                else Kick(Item, HopPower);
                return;
            }

            if (!Away)
            {
                var fish = FindFishNeighbor();
                if (fish == null || Contacts.TouchesCushion(Item, Drive.Items)) return;
                fishTimer -= dt;
                if (fishTimer > 0f) return;
                fishTimer = FishInterval;
                Sfx.Play(Sound.Meow);
                Drive.Notify("고양이 어항 접근", NoteKind.Warn, Item);
                JumpTo(fish);
                return;
            }

            if (dragging) return;
            if (host.State == CargoState.Lost)
            {
                ReturnHome();
                return;
            }
            var top = host.WorldBounds;
            loose.transform.position = new Vector3(top.center.x, top.max.y + 0.3f + Mathf.Abs(Mathf.Sin(Time.time * 6f)) * 0.12f, 0f);
            hopTimer -= dt;
            if (hopTimer > 0f) return;
            hopTimer = HopInterval;
            Kick(host, HopPower);
        }

        CargoItem PickNeighbor()
        {
            var list = new List<CargoItem>();
            foreach (var n in Contacts.Neighbors(Item, Drive.Items))
                if (!n.Data.isCushion) list.Add(n);
            return list.Count == 0 ? null : list[Random.Range(0, list.Count)];
        }

        CargoItem FindFishNeighbor()
        {
            foreach (var n in Contacts.Neighbors(Item, Drive.Items))
                if (n.Data.id == "fishbowl") return n;
            return null;
        }

        void JumpTo(CargoItem target)
        {
            host = target;
            hopTimer = 0.5f;
            Item.OverrideSprite = Art.Get("catbox_empty");
            Item.SetHeight(EmptyBoxHeight);
            if (loose == null) loose = Art.Make("LooseCat", "cat_loose", null, Vector2.zero, 38);
            loose.gameObject.SetActive(true);
            var b = target.WorldBounds;
            loose.transform.position = new Vector3(b.center.x, b.max.y + 0.3f, 0f);
        }

        public bool Contains(Vector2 point) =>
            Away && Vector2.Distance(point, loose.transform.position) < 0.6f;

        public void BeginDrag() => dragging = true;

        public void DragTo(Vector2 point)
        {
            if (loose != null) loose.transform.position = point;
        }

        public void EndDrag()
        {
            dragging = false;
            if (!Away || loose == null) return;
            if (Item.State != CargoState.Lost && Vector2.Distance(loose.transform.position, Item.transform.position) < 1.2f)
            {
                ReturnHome();
                Drive.Notify("고양이 복귀", NoteKind.Good, Item);
                Sfx.Play(Sound.Place);
            }
        }

        void ReturnHome()
        {
            host = null;
            dragging = false;
            fishTimer = FishInterval;
            Item.OverrideSprite = null;
            Item.SetHeight(1f);
            if (loose != null) loose.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (loose != null) loose.gameObject.SetActive(false);
        }

        public override void OnDelivered(List<CargoItem> leaving)
        {
            if (Away && leaving.Contains(host) && !leaving.Contains(Item)) ReturnHome();
        }

        public override void Cleanup()
        {
            if (loose != null) Destroy(loose.gameObject);
            if (Item != null) Item.SetHeight(1f);
            base.Cleanup();
        }
    }
}
