using System;
using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class LoadSnapshot
    {
        struct Entry
        {
            public ItemData Data;
            public Contract Owner;
            public Vector2 Position;
            public float Angle;
        }

        readonly List<Entry> entries = new List<Entry>();
        float[] straps = new float[0];

        // 출발 직전 적재 상태 저장
        public static LoadSnapshot Capture(List<CargoItem> items, StrapManager strapManager)
        {
            var snapshot = new LoadSnapshot { straps = strapManager.Positions() };
            foreach (var item in items)
                snapshot.entries.Add(new Entry
                {
                    Data = item.Data, Owner = item.Owner,
                    Position = item.transform.position, Angle = item.transform.eulerAngles.z,
                });
            return snapshot;
        }

        public void Restore(Func<ItemData, Contract, Vector2, float, CargoItem> spawn, List<CargoItem> items, StrapManager strapManager)
        {
            foreach (var e in entries)
                items.Add(spawn(e.Data, e.Owner, e.Position, e.Angle));
            Physics2D.SyncTransforms();
            foreach (var x in straps) strapManager.TryPlace(x, items);
        }
    }
}
