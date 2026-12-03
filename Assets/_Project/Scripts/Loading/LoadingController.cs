using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class LoadingController
    {
        const float NudgeLimit = 0.7f;

        readonly Transform root;
        readonly List<Contract> contracts;
        readonly System.Func<ItemData, Contract, Vector2, float, CargoItem> spawn;
        readonly TruckView truck;
        readonly StrapManager straps;
        readonly List<CargoItem> items;
        readonly Dictionary<(Contract, ItemData), int> yard = new Dictionary<(Contract, ItemData), int>();
        readonly List<SpriteRenderer> relationLines = new List<SpriteRenderer>();
        readonly Transform guides;
        readonly SpriteRenderer strapPreview;
        Vector2 grabOffset;
        bool physical;
        float strapRefresh;
        bool pressedShown;

        public CargoItem Carried { get; private set; }
        public bool StrapMode { get; private set; }
        public System.Action<string> Message;
        public System.Action Changed;

        public LoadingController(Transform parent, List<Contract> contracts, TruckView truck, StrapManager straps,
            List<CargoItem> items, System.Func<ItemData, Contract, Vector2, float, CargoItem> spawn)
        {
            root = parent;
            this.contracts = contracts;
            this.spawn = spawn;
            this.truck = truck;
            this.straps = straps;
            this.items = items;
            guides = new GameObject("LoadingGuides").transform;
            guides.SetParent(parent, false);
            strapPreview = Art.Make("StrapPreview", "white", guides, Vector2.zero, 41);
            strapPreview.enabled = false;
            ResetYard();
        }

        public void ResetYard()
        {
            yard.Clear();
            foreach (var contract in contracts)
                foreach (var entry in contract.Plan.items)
                    yard[(contract, entry.item)] = entry.count;
            foreach (var item in items)
                if (yard.ContainsKey((item.Owner, item.Data))) yard[(item.Owner, item.Data)]--;
        }

        public int YardCount(Contract owner, ItemData data) => yard.TryGetValue((owner, data), out var n) ? n : 0;

        public void ToggleStrapMode()
        {
            if (!StrapMode && straps.Used >= straps.Limit)
            {
                Message?.Invoke(straps.Limit == 0 ? "끈 없음 (상점에서 구매)" : "남은 끈 없음 (×로 회수)");
                return;
            }
            StrapMode = !StrapMode;
            Message?.Invoke(StrapMode ? "끈 위치 선택" : "끈 선택 취소");
            Changed?.Invoke();
        }

        public void BeginFromYard(Contract owner, ItemData data)
        {
            if (Carried != null || YardCount(owner, data) <= 0) return;
            StrapMode = false;
            yard[(owner, data)]--;
            var item = spawn(data, owner, GameInput.World, 0f);
            items.Add(item);
            grabOffset = Vector2.zero;
            Carry(item);
        }

        public void ResetAll()
        {
            Carried = null;
            physical = false;
            StrapMode = false;
            foreach (var item in items)
            {
                item.gameObject.SetActive(false);
                Object.Destroy(item.gameObject);
            }
            items.Clear();
            straps.Clear();
            pressedShown = false;
            ResetYard();
            Message?.Invoke("초기화");
            Changed?.Invoke();
        }

        // 설치된 짐은 물리로 끌어 위에 얹힌 짐도 함께 움직임
        void CarryPhysical(CargoItem item, Vector2 point)
        {
            Carried = item;
            physical = true;
            item.BeginDrag(point, 400f, 600f);
            Sfx.Play(Sound.Click);
            straps.Refresh(items);
            Changed?.Invoke();
        }

        void Carry(CargoItem item)
        {
            Carried = item;
            item.CarryInYard();
            Sfx.Play(Sound.Click);
            straps.Refresh(items);
            Changed?.Invoke();
        }

        // 적재 입력 처리
        public void Tick(float dt)
        {
            var point = GameInput.World;

            bool cancelled = Carried == null && !GameInput.OverUI && TryCancelStrap(point);
            if (!cancelled && Carried == null && !GameInput.OverUI && GameInput.RightDown) cancelled = RemovePlaced(point);

            if (Carried != null)
            {
                TickCarried(point);
            }
            else if (!cancelled && GameInput.Down && !GameInput.OverUI)
            {
                if (StrapMode) PlaceStrap(point.x);
                else PickUp(point);
            }

            ReturnFallen(dt);
            strapRefresh -= dt;
            if (strapRefresh <= 0f && Carried == null)
            {
                strapRefresh = 0.1f;
                straps.Refresh(items);
                if (straps.ReleaseEmpty(items) > 0)
                {
                    Message?.Invoke("끈 회수");
                    Changed?.Invoke();
                }
            }
            UpdateGuides(point);
            UpdatePressed();
        }

        bool TryCancelStrap(Vector2 point)
        {
            if ((GameInput.Down && straps.RemoveHandle(point, items))
                || (GameInput.RightDown && straps.RemoveNear(point, items)))
            {
                Sfx.Play(Sound.Strap);
                Message?.Invoke("끈 회수");
                Changed?.Invoke();
                return true;
            }
            if (!GameInput.RightDown || !StrapMode) return false;
            StrapMode = false;
            Message?.Invoke("끈 선택 취소");
            Changed?.Invoke();
            return true;
        }

        void UpdatePressed()
        {
            Contacts.UpdatePressed(items, truck);
            var pressed = items.Find(item => item.Pressed && item.Body.linearVelocity.magnitude < 0.25f);
            if (pressed != null && !pressedShown) Message?.Invoke($"{pressed.Data.displayName} 눌림");
            pressedShown = items.Exists(item => item.Pressed);
        }

        static CargoItem TopItemAt(Vector2 point)
        {
            CargoItem top = null;
            foreach (var col in Physics2D.OverlapPointAll(point))
            {
                var item = col.GetComponent<CargoItem>();
                if (item != null && (top == null || item.transform.position.y > top.transform.position.y)) top = item;
            }
            return top;
        }

        void PickUp(Vector2 point)
        {
            var item = TopItemAt(point);
            if (item != null) CarryPhysical(item, point);
        }

        // 설치된 짐을 오른쪽 클릭으로 창고에 되돌리기
        bool RemovePlaced(Vector2 point)
        {
            var item = TopItemAt(point);
            if (item == null) return false;
            Message?.Invoke($"{item.Data.displayName} 창고로");
            Sfx.Play(Sound.Place);
            ReturnToWarehouse(item);
            return true;
        }

        void TickCarried(Vector2 point)
        {
            // 세워 싣는 짐은 돌리지 않고 세운 각도로만 맞춤
            if (Mathf.Abs(GameInput.Wheel) > 0.01f || GameInput.RightDown)
            {
                if (Carried.Data.mustStandUpright) Carried.StandUp();
                else Carried.Rotate90();
                grabOffset = Vector2.zero;
                Sfx.Play(Sound.Click);
            }
            if (physical)
            {
                Carried.DragTo(new Vector2(Mathf.Clamp(point.x, -8f, 8f), Mathf.Min(point.y, 4.5f)));
                Carried.Renderer.color = new Color(0.85f, 1f, 0.88f, 0.95f);
            }
            else
            {
                var target = point + grabOffset;
                Carried.MoveTo(target);
                bool valid = TryFindDrop(Carried, target, out _);
                Carried.Renderer.color = valid ? new Color(0.85f, 1f, 0.88f, 0.92f) : new Color(1f, 0.62f, 0.58f, 0.85f);
            }

            if (!GameInput.Up && GameInput.Held) return;
            Drop(point + grabOffset, GameInput.OverUI);
        }

        public bool Drop(Vector2 target, bool overUi)
        {
            var item = Carried;
            if (item == null) return false;
            Carried = null;
            if (physical)
            {
                physical = false;
                if (overUi)
                {
                    ReturnToWarehouse(item);
                    return false;
                }
                item.SetFree();
                Sfx.Play(Sound.Place);
                Changed?.Invoke();
                return true;
            }
            if (!overUi && TryFindDrop(item, target, out var position))
            {
                item.MoveTo(position);
                item.SetFree();
                Sfx.Play(Sound.Place);
                Changed?.Invoke();
                return true;
            }
            ReturnToWarehouse(item);
            return false;
        }

        // 놓을 위치 탐색
        bool TryFindDrop(CargoItem item, Vector2 target, out Vector2 position)
        {
            Physics2D.SyncTransforms();
            var ext = item.WorldBounds.extents;
            position = target;
            if (target.x < truck.BedLeft - 0.5f || target.x > TruckView.BedRight + 0.2f) return false;
            if (target.y < TruckView.Floor - 0.3f || target.y > 4.3f) return false;
            // 앞뒤 가장자리 모두 놓은 자리 그대로 허용
            position.y = Mathf.Max(target.y, TruckView.Floor + ext.y + 0.01f);
            for (float lift = 0f; lift <= NudgeLimit; lift += 0.05f)
            {
                var p = position + Vector2.up * lift;
                bool blocked = false;
                var overlaps = item.Data.round
                    ? Physics2D.OverlapCircleAll(p, ext.x - 0.04f)
                    : Physics2D.OverlapBoxAll(p, new Vector2(ext.x * 2f - 0.06f, ext.y * 2f - 0.04f), 0f);
                foreach (var col in overlaps)
                {
                    if (col.gameObject == item.gameObject || col.GetComponent<CargoItem>() == null) continue;
                    blocked = true;
                    break;
                }
                if (blocked) continue;
                position = p;
                return true;
            }
            return false;
        }

        void ReturnToWarehouse(CargoItem item)
        {
            if (yard.ContainsKey((item.Owner, item.Data))) yard[(item.Owner, item.Data)]++;
            items.Remove(item);
            item.gameObject.SetActive(false);
            Object.Destroy(item.gameObject);
            straps.Refresh(items);
            Changed?.Invoke();
        }

        // 화면 밖에 머문 시간(초)과, 화면 안에 보이는 부분이 이 비율 미만이면 밖으로 봄
        const float OffscreenLimit = 4f;
        const float MinVisible = 0.2f;

        static bool Offscreen(CargoItem item)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var b = item.WorldBounds;
            var low = cam.WorldToViewportPoint(b.min);
            var high = cam.WorldToViewportPoint(b.max);
            float w = high.x - low.x, h = high.y - low.y;
            if (w <= 0f || h <= 0f) return false;
            float seenX = Mathf.Min(high.x, 1f) - Mathf.Max(low.x, 0f);
            float seenY = Mathf.Min(high.y, 1f) - Mathf.Max(low.y, 0f);
            if (seenX <= 0f || seenY <= 0f) return true;
            return Mathf.Min(seenX / w, seenY / h) < MinVisible;
        }

        void ReturnFallen(float dt)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var item = items[i];
                if (item == Carried) { item.OffscreenTime = 0f; continue; }
                var p = item.transform.position;
                item.OffscreenTime = Offscreen(item) ? item.OffscreenTime + dt : 0f;
                bool fell = p.y <= TruckView.Floor - 0.35f || p.x <= truck.BedLeft - 0.7f;
                if (!fell && item.OffscreenTime < OffscreenLimit) continue;
                Message?.Invoke($"{item.Data.displayName} 낙하, 창고로 회수");
                ReturnToWarehouse(item);
            }
        }

        public bool PlaceStrap(float x)
        {
            if (straps.Used >= straps.Limit)
            {
                Message?.Invoke("남은 끈 없음");
                return false;
            }
            if (x < truck.BedLeft - 0.1f || x > TruckView.BedRight || !straps.TryPlace(x, items)) return false;
            Sfx.Play(Sound.Strap);
            if (straps.Used >= straps.Limit) StrapMode = false;
            Changed?.Invoke();
            return true;
        }

        void UpdateGuides(Vector2 point)
        {
            strapPreview.enabled = StrapMode && point.x > truck.BedLeft && point.x < TruckView.BedRight && !GameInput.OverUI
                && straps.HandleAt(point) < 0;
            if (strapPreview.enabled)
            {
                Stretch(strapPreview, new Vector2(point.x, TruckView.Floor - 0.2f), new Vector2(point.x, 3.6f), 0.07f);
                strapPreview.color = new Color(1f, 0.75f, 0.25f, 0.65f);
            }
            UpdateRelationLines();
        }

        void UpdateRelationLines()
        {
            int used = 0;
            if (Carried != null)
            {
                var me = Carried.WorldBounds;
                me.Expand(1.3f);
                foreach (var other in items)
                {
                    if (other == Carried || !me.Intersects(other.WorldBounds)) continue;
                    int relation = Relations.Between(Carried.Data, other.Data);
                    if (relation == 0) continue;
                    if (used >= relationLines.Count)
                        relationLines.Add(Art.Make("Relation", "white", guides, Vector2.zero, 42));
                    var line = relationLines[used++];
                    line.enabled = true;
                    line.color = relation > 0 ? new Color(0.35f, 0.9f, 0.5f) : new Color(1f, 0.35f, 0.3f);
                    Stretch(line, Carried.transform.position, other.transform.position, 0.09f);
                }
            }
            for (int i = used; i < relationLines.Count; i++) relationLines[i].enabled = false;
        }

        static void Stretch(SpriteRenderer sr, Vector2 a, Vector2 b, float width)
        {
            var d = b - a;
            sr.transform.position = (a + b) / 2f;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            sr.transform.localScale = new Vector3(d.magnitude, width, 1f);
        }

        // 출발 조건 판정
        public bool CanDepart(out string reason)
        {
            reason = null;
            if (Carried != null) { reason = "손에 든 짐 있음"; return false; }
            foreach (var contract in contracts)
                foreach (var need in contract.Plan.requiredItems)
                {
                    int have = items.FindAll(i => i.Owner == contract && i.Data == need.item).Count;
                    if (have >= need.count) continue;
                    string mark = contracts.Count > 1 ? contract.Mark + " " : "";
                    reason = $"필수 짐 부족: {mark}{need.item.displayName} {need.count - have}개";
                    return false;
                }
            foreach (var item in items)
            {
                if (item.Body.linearVelocity.magnitude > 0.25f) { reason = "짐이 움직이는 중"; return false; }
                if (item.Data.mustStandUpright && Mathf.Abs(Mathf.DeltaAngle(item.transform.eulerAngles.z, 0f)) > 20f)
                {
                    reason = $"{item.Data.displayName}: 세워서 적재";
                    return false;
                }
            }
            Physics2D.SyncTransforms();
            Contacts.UpdatePressed(items, truck);
            var crushed = items.Find(item => item.Pressed);
            if (crushed != null) { reason = $"{crushed.Data.displayName} 눌림"; return false; }
            return true;
        }

        public void Dispose() => Object.Destroy(guides.gameObject);
    }

    public static class Relations
    {
        static readonly (string a, string b, int value)[] Table =
        {
            ("catbox", "fishbowl", -1), ("gymball", "tv", -1),
            ("catbox", "mattress", 1), ("alarm", "mattress", 1), ("fishbowl", "mattress", 1), ("tv", "mattress", 1),
        };

        public static int Between(ItemData a, ItemData b)
        {
            foreach (var r in Table)
                if ((r.a == a.id && r.b == b.id) || (r.a == b.id && r.b == a.id))
                    return r.value;
            return 0;
        }
    }
}
