using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public static class Contacts
    {
        const float TouchDistance = 0.12f;

        // 여러 충돌 범위 가운데 가장 가까운 한 쌍
        static bool Closest(CargoItem a, CargoItem b, out ColliderDistance2D best)
        {
            best = default;
            bool found = false;
            foreach (var x in a.Shapes)
                foreach (var y in b.Shapes)
                {
                    var d = x.Distance(y);
                    if (!d.isValid || (found && d.distance >= best.distance)) continue;
                    best = d;
                    found = true;
                }
            return found;
        }

        public static bool Touching(CargoItem a, CargoItem b)
        {
            if (a == b || a.State == CargoState.Lost || b.State == CargoState.Lost) return false;
            return Closest(a, b, out var d) && d.distance <= TouchDistance;
        }

        public static List<CargoItem> Neighbors(CargoItem item, List<CargoItem> items)
        {
            var result = new List<CargoItem>();
            foreach (var other in items)
                if (Touching(item, other)) result.Add(other);
            return result;
        }

        public static bool TouchesCushion(CargoItem item, List<CargoItem> items)
        {
            foreach (var other in items)
                if (other.Data.isCushion && Touching(item, other)) return true;
            return false;
        }

        // 짐의 무게 적용 함수
        public static void UpdatePressed(List<CargoItem> items, TruckView truck)
        {
            var resting = items.FindAll(i => i.State == CargoState.Free || i.State == CargoState.Held);
            resting.Sort((a, b) => b.WorldBounds.center.y.CompareTo(a.WorldBounds.center.y));
            var load = new Dictionary<CargoItem, float>();
            var below = new List<CargoItem>();
            foreach (var item in resting)
            {
                if (item.State == CargoState.Held) continue;
                load.TryGetValue(item, out var received);
                float weight = item.Data.mass * Mathf.Max(0f, item.Body.gravityScale) + received;
                below.Clear();
                foreach (var other in resting)
                    if (Supports(other, item)) below.Add(other);
                if (below.Count == 0) continue;
                var bounds = item.WorldBounds;
                bool onFloor = truck.ToLocal(new Vector2(bounds.center.x, bounds.min.y)).y < 0.15f;
                float share = weight / (below.Count + (onFloor ? 1 : 0));
                foreach (var support in below)
                {
                    load.TryGetValue(support, out var sum);
                    load[support] = sum + share;
                }
            }
            foreach (var item in items)
            {
                load.TryGetValue(item, out var total);
                item.Load = total;
                item.Pressed = item.Data.crushLoad > 0f && total > item.Data.crushLoad * item.CrushFactor;
            }
        }

        // 지정한 짐 위에 얹힌 짐 목록
        public static List<CargoItem> Above(List<CargoItem> bases, List<CargoItem> items)
        {
            var chain = new List<CargoItem>(bases);
            var found = new List<CargoItem>();
            for (int i = 0; i < chain.Count; i++)
                foreach (var other in items)
                {
                    if (chain.Contains(other) || !Supports(chain[i], other)) continue;
                    chain.Add(other);
                    found.Add(other);
                }
            return found;
        }

        // 받침 판정(옆면 접촉 제외)
        static bool Supports(CargoItem under, CargoItem over)
        {
            if (!Touching(under, over)) return false;
            var a = under.WorldBounds;
            var b = over.WorldBounds;
            float overlap = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            if (overlap <= 0.15f || b.center.y <= a.center.y) return false;
            if (!Closest(under, over, out var contact)) return false;
            return contact.pointA.y > a.center.y && Mathf.Abs(contact.normal.y) > 0.6f;
        }

        public static bool TopFree(CargoItem item, List<CargoItem> items)
        {
            var me = item.WorldBounds;
            foreach (var other in items)
            {
                if (other == item || other.State == CargoState.Lost) continue;
                var b = other.WorldBounds;
                float overlap = Mathf.Min(me.max.x, b.max.x) - Mathf.Max(me.min.x, b.min.x);
                if (overlap > 0.15f && b.center.y > me.center.y && Touching(item, other)
                    && b.min.y > me.max.y - 0.35f)
                    return false;
            }
            return true;
        }
    }
}
