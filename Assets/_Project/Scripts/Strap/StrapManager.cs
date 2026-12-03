using System;
using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class Strap
    {
        public class Tie
        {
            public CargoItem Item;
            public Vector2 LocalPosition;
            public float LocalAngle;
            public float Wait;
        }

        public float X;
        public Vector2 LocalHook;
        public readonly List<CargoItem> Covered = new List<CargoItem>();
        public readonly List<Tie> Ties = new List<Tie>();
        public bool Loose;

        public Transform Root;
        public SpriteRenderer BeltLow, BeltHigh, Guard, Buckle, HookRing, Cancel;
        public Vector2 Top;
    }

    public class StrapManager
    {
        const float HookSpacing = 0.5f;
        const float CancelHeight = 0.34f;
        const float DropLimit = 0.2f;
        const float RetieDelay = 1f;
        const float RestSpeed = 0.5f;

        readonly List<Strap> straps = new List<Strap>();
        readonly Transform root;
        readonly TruckView truck;
        readonly int limit;

        public int Used => straps.Count;
        public int Limit => limit;
        public IReadOnlyList<Strap> Straps => straps;

        public StrapManager(Transform parent, TruckView truck, int limit)
        {
            root = new GameObject("Straps").transform;
            root.SetParent(parent, false);
            this.truck = truck;
            this.limit = limit;
        }

        // 끈 설치
        public bool TryPlace(float x, IEnumerable<CargoItem> items)
        {
            if (straps.Count >= limit) return false;
            Physics2D.SyncTransforms();
            if (!FindTop(x, out _)) return false;
            var strap = new Strap { X = x, LocalHook = FindHook(x) };
            CreateView(strap);
            straps.Add(strap);
            Refresh(items);
            return true;
        }

        static bool FindTop(float x, out Vector2 top)
        {
            top = default;
            var hits = Physics2D.RaycastAll(new Vector2(x, 5f), Vector2.down, 8f);
            foreach (var hit in hits)
            {
                var item = hit.collider.GetComponent<CargoItem>();
                if (item == null || item.State == CargoState.Dragged) continue;
                top = hit.point;
                return true;
            }
            return false;
        }

        Vector2 FindHook(float x)
        {
            float best = x;
            float bestCost = float.MaxValue;
            for (float hx = truck.BedLeft + 0.2f; hx <= TruckView.BedRight - 0.1f; hx += HookSpacing)
            {
                bool used = false;
                foreach (var s in straps) used |= Mathf.Abs(truck.ToWorld(s.LocalHook).x - hx) < 0.05f;
                if (used) continue;
                float cost = Mathf.Abs(Mathf.Abs(hx - x) - 0.28f);
                if (cost < bestCost) { bestCost = cost; best = hx; }
            }
            return truck.ToLocal(new Vector2(best, TruckView.Floor - 0.22f));
        }

        void CreateView(Strap s)
        {
            s.Root = new GameObject("Strap").transform;
            s.Root.SetParent(root, false);
            s.BeltLow = Belt(s.Root);
            s.BeltHigh = Belt(s.Root);
            s.Guard = Art.Make("Guard", "strap_guard", s.Root, Vector2.zero, 31);
            s.Buckle = Art.Make("Buckle", "strap_buckle", s.Root, Vector2.zero, 32);
            s.HookRing = Art.Make("Hook", "strap_hook", s.Root, Vector2.zero, 32);
            s.Cancel = Art.Make("Cancel", "strap_cancel", s.Root, Vector2.zero, 33);
        }

        static SpriteRenderer Belt(Transform parent)
        {
            var sr = Art.Make("Belt", "strap_tile", parent, Vector2.zero, 30);
            sr.drawMode = SpriteDrawMode.Tiled;
            return sr;
        }

        public void Forget(List<CargoItem> removed)
        {
            foreach (var s in straps)
            {
                s.Covered.RemoveAll(removed.Contains);
                s.Ties.RemoveAll(t => removed.Contains(t.Item));
            }
        }

        public void Refresh(IEnumerable<CargoItem> items)
        {
            Physics2D.SyncTransforms();
            foreach (var item in items) item.IsStrapped = false;
            foreach (var s in straps)
            {
                s.Covered.Clear();
                bool found = FindTop(s.X, out var top);
                s.Top = found ? top : new Vector2(s.X, TruckView.Floor);
                s.Root.gameObject.SetActive(found);
                if (!found) continue;
                var hits = Physics2D.LinecastAll(s.Top + Vector2.down * 0.03f, truck.ToWorld(s.LocalHook));
                foreach (var hit in hits)
                {
                    var item = hit.collider.GetComponent<CargoItem>();
                    if (item == null || item.State == CargoState.Dragged) continue;
                    if (!s.Covered.Contains(item)) s.Covered.Add(item);
                    item.IsStrapped = true;
                }
            }
        }

        // 출발 시 묶인 위치 저장
        public void Tighten(IEnumerable<CargoItem> items)
        {
            Refresh(items);
            Bind();
        }

        // 중간 하차 뒤에는 위치를 다시 찾지 않고 남은 짐만 다시 묶음
        public void Retighten(IEnumerable<CargoItem> items)
        {
            foreach (var item in items) item.IsStrapped = false;
            foreach (var s in straps) s.Covered.RemoveAll(item => item == null || item.State == CargoState.Lost);
            Bind();
        }

        void Bind()
        {
            foreach (var s in straps)
            {
                s.Ties.Clear();
                s.Loose = false;
                foreach (var item in s.Covered)
                {
                    item.IsStrapped = true;
                    s.Ties.Add(new Strap.Tie
                    {
                        Item = item,
                        LocalPosition = truck.ToLocal(item.Body.position),
                        LocalAngle = Mathf.DeltaAngle(truck.Angle, item.Body.rotation),
                    });
                }
            }
        }

        // 받침이 사라질 짐의 끈 풀기
        public void Loosen(List<CargoItem> loosened)
        {
            foreach (var s in straps)
                foreach (var tie in s.Ties)
                    if (loosened.Contains(tie.Item)) tie.Wait = RetieDelay;
        }

        // 짐이 멈추면 현재 자세로 다시 묶기
        void Retie(Strap.Tie tie, float dt)
        {
            tie.Wait -= dt;
            if (tie.Wait > 0f) return;
            var body = tie.Item.Body;
            if (body.linearVelocity.magnitude > RestSpeed)
            {
                tie.Wait = 0.2f;
                return;
            }
            tie.Wait = 0f;
            tie.LocalPosition = truck.ToLocal(body.position);
            tie.LocalAngle = Mathf.DeltaAngle(truck.Angle, body.rotation);
        }

        // 끈의 당기는 힘 적용
        public void ApplyForces(BalanceData b, float dt, Action<CargoItem> slipped)
        {
            foreach (var s in straps)
            {
                float stretch = 0f;
                for (int i = s.Ties.Count - 1; i >= 0; i--)
                {
                    var tie = s.Ties[i];
                    var item = tie.Item;
                    if (item.State == CargoState.Lost) { s.Ties.RemoveAt(i); s.Covered.Remove(item); continue; }
                    if (item.State == CargoState.Dragged) continue;
                    var body = item.Body;
                    if (tie.Wait > 0f)
                    {
                        Retie(tie, dt);
                        continue;
                    }
                    var local = truck.ToLocal(body.position);
                    float drop = tie.LocalPosition.y - local.y;
                    bool sideways = Mathf.Abs(local.x - tie.LocalPosition.x) > b.strapSlipDistance;
                    if (drop > DropLimit && !sideways)
                    {
                        tie.Wait = RetieDelay;
                        continue;
                    }
                    Vector2 target = truck.ToWorld(tie.LocalPosition);
                    Vector2 error = target - body.position;
                    float distance = error.magnitude;
                    if (distance > b.strapSlipDistance)
                    {
                        s.Ties.RemoveAt(i);
                        s.Covered.Remove(item);
                        item.IsStrapped = straps.Exists(o => o.Ties.Exists(t => t.Item == item));
                        slipped?.Invoke(item);
                        continue;
                    }
                    stretch = Mathf.Max(stretch, distance);
                    Vector2 accel = error * b.strapStiffness - (body.linearVelocity - truck.PointVelocity(target)) * b.strapDamping;
                    // 끈은 짐을 들어 올리지 않음
                    Vector2 up = Quaternion.Euler(0f, 0f, truck.Angle) * Vector2.up;
                    if (drop > 0f) accel -= up * Mathf.Max(0f, Vector2.Dot(accel, up));
                    body.AddForce(Vector2.ClampMagnitude(accel, b.strapMaxAccel) * body.mass);
                    float angleError = Mathf.DeltaAngle(body.rotation, truck.Angle + tie.LocalAngle) * Mathf.Deg2Rad;
                    float angular = angleError * b.strapStiffness - body.angularVelocity * Mathf.Deg2Rad * b.strapDamping;
                    body.AddTorque(Mathf.Clamp(angular, -b.strapMaxAccel * 2f, b.strapMaxAccel * 2f) * body.inertia);
                }
                s.Loose = stretch > b.strapSlipDistance * 0.3f || (s.Ties.Count == 0 && s.Covered.Count == 0);
            }
        }

        // 끈 그림 갱신
        public void UpdateView(bool driving)
        {
            foreach (var s in straps)
            {
                if (driving)
                {
                    float x = truck.ToWorld(new Vector2(s.X - truck.RestPivot.x, s.LocalHook.y)).x;
                    float top = float.MinValue;
                    foreach (var item in s.Covered)
                        if (item.State != CargoState.Lost) top = Mathf.Max(top, item.WorldBounds.max.y);
                    bool visible = top > float.MinValue;
                    s.Root.gameObject.SetActive(visible);
                    if (!visible) continue;
                    s.Top = Vector2.Lerp(s.Top, new Vector2(x, top), 0.35f);
                }
                Vector2 hook = truck.ToWorld(s.LocalHook);
                Vector2 mid = Vector2.Lerp(hook, s.Top, 0.5f);
                if (s.Loose) mid += new Vector2(-0.22f + Mathf.Sin(Time.time * 9f) * 0.05f, -0.05f);
                var sprite = Art.Get(s.Loose ? "strap_loose" : "strap_tile");
                Place(s.BeltLow, sprite, hook, mid);
                Place(s.BeltHigh, sprite, mid, s.Top);
                s.Guard.transform.position = s.Top + new Vector2(0.06f, -0.04f);
                s.Buckle.transform.position = Vector2.Lerp(hook, mid, 0.62f);
                var dir = mid - hook;
                s.Buckle.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                s.HookRing.transform.position = hook;
                s.Cancel.enabled = !driving;
                s.Cancel.transform.position = s.Top + Vector2.up * CancelHeight;
            }
        }

        static void Place(SpriteRenderer belt, Sprite sprite, Vector2 a, Vector2 b)
        {
            belt.sprite = sprite;
            var d = b - a;
            belt.size = new Vector2(d.magnitude + 0.03f, 9f / 32f);
            belt.transform.position = (a + b) / 2f;
            belt.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        public int HandleAt(Vector2 point)
        {
            for (int i = straps.Count - 1; i >= 0; i--)
            {
                var s = straps[i];
                if (!s.Root.gameObject.activeSelf) continue;
                if (Vector2.Distance(point, s.Top + Vector2.up * CancelHeight) < 0.3f) return i;
                if (Vector2.Distance(point, s.Buckle.transform.position) < 0.25f) return i;
            }
            return -1;
        }

        public bool RemoveHandle(Vector2 point, IEnumerable<CargoItem> items)
        {
            int index = HandleAt(point);
            if (index < 0) return false;
            Remove(index, items);
            return true;
        }

        public int ReleaseEmpty(IEnumerable<CargoItem> items)
        {
            int released = 0;
            for (int i = straps.Count - 1; i >= 0; i--)
            {
                if (straps[i].Covered.Count > 0) continue;
                Remove(i, items);
                released++;
            }
            return released;
        }

        void Remove(int index, IEnumerable<CargoItem> items)
        {
            straps[index].Root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(straps[index].Root.gameObject);
            straps.RemoveAt(index);
            Refresh(items);
        }

        public bool RemoveNear(Vector2 point, IEnumerable<CargoItem> items)
        {
            for (int i = straps.Count - 1; i >= 0; i--)
            {
                var s = straps[i];
                Vector2 hook = truck.ToWorld(s.LocalHook);
                var ab = s.Top - hook;
                float t = Mathf.Clamp01(Vector2.Dot(point - hook, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                if (Vector2.Distance(point, hook + ab * t) > 0.25f) continue;
                Remove(i, items);
                return true;
            }
            return false;
        }

        public float[] Positions()
        {
            var result = new float[straps.Count];
            for (int i = 0; i < straps.Count; i++) result[i] = straps[i].X;
            return result;
        }

        public void Clear()
        {
            foreach (var s in straps) UnityEngine.Object.Destroy(s.Root.gameObject);
            straps.Clear();
        }
    }
}
