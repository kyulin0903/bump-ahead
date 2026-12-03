using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class Contract
    {
        public OrderData Data { get; }
        public OrderPlan Plan { get; }
        public int Level { get; }
        public int Index { get; }

        public Contract(OrderData data, int level, int index)
        {
            Data = data;
            Level = level;
            Plan = data.Plan(level);
            Index = index;
        }

        static readonly Color[] Colors =
        {
            new Color(0.96f, 0.68f, 0.14f), new Color(0.28f, 0.62f, 0.95f), new Color(0.34f, 0.72f, 0.38f),
            new Color(0.93f, 0.43f, 0.65f), new Color(0.62f, 0.48f, 0.9f),
        };
        static readonly string[] Marks = { "①", "②", "③", "④", "⑤" };

        public Color Color => Colors[Index];
        public string Mark => Marks[Index];
        public string Title => $"{Mark} {Data.title}";

        public static List<Contract> FromSelection()
        {
            var db = GameDatabase.Instance;
            var result = new List<Contract>();
            foreach (var number in SceneNames.SelectedOrders)
            {
                if (result.Count >= Career.MaxOrders) break;
                var order = db.Order(number);
                result.Add(new Contract(order, Career.Level(order), result.Count));
            }
            if (result.Count == 0) result.Add(new Contract(db.Order(1), Career.Level(db.Order(1)), 0));
            return result;
        }
    }
}
