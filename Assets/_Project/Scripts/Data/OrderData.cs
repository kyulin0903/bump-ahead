using System;
using UnityEngine;

namespace BumpAhead
{
    public enum RequestType { FishTopFree, NoStartle, QuiltSmall, FishCatApart, NoAlarm, FishCushion, TvBallApart }

    [Serializable]
    public struct TimelineEvent
    {
        public float time;
        public HazardData hazard;
    }

    [Serializable]
    public struct ItemCount
    {
        public ItemData item;
        public int count;
    }

    [Serializable]
    public class OrderPlan
    {
        public VehicleType minVehicle;
        public int price;
        [TextArea] public string letter;
        // 배달 후 고객 반응(요청 성공, 요청 실패, 배송 실패)
        public string praise, regret, complaint;
        public ItemCount[] requiredItems;
        public ItemCount[] items;
        public RequestType[] requests;
        public int fee;
        public float duration = 30f;
        public TimelineEvent[] timeline;

        public int RequiredCount(ItemData item)
        {
            foreach (var r in requiredItems)
                if (r.item == item) return r.count;
            return 0;
        }

        public int ItemTotal
        {
            get
            {
                int total = 0;
                foreach (var entry in items) total += entry.count;
                return total;
            }
        }

        public int MaxPay(int requestBonus)
        {
            int pay = fee + requests.Length * requestBonus;
            foreach (var entry in items) pay += entry.item.price * (entry.count - RequiredCount(entry.item));
            return pay;
        }
    }

    public class OrderData : ScriptableObject
    {
        public int number = 1;
        public string title;
        public string skyName = "sky_morning";
        public float roughness = 1f;
        public OrderPlan[] levels;

        public int MaxLevel => levels.Length;

        public OrderPlan Plan(int level) => levels[Mathf.Clamp(level, 1, levels.Length) - 1];
    }
}
