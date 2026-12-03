using System;
using UnityEngine;

namespace BumpAhead
{
    [Serializable]
    public struct TutorialPage
    {
        public string key;
        [TextArea] public string text;
    }

    public class GameDatabase : ScriptableObject
    {
        [Header("이름")]
        public string playerName;

        public ItemData[] items;
        public HazardData[] hazards;
        public OrderData[] orders;
        public VehicleData[] vehicles;
        public UpgradeData[] upgrades;
        public TutorialPage[] tutorials;
        public BalanceData balance;

        static GameDatabase cached;

        public static GameDatabase Instance
        {
            get
            {
                if (cached == null) cached = Resources.Load<GameDatabase>("Data/GameDatabase");
                return cached;
            }
        }

        public VehicleData Vehicle(VehicleType type) => vehicles[(int)type];

        public OrderData Order(int number) => orders[Mathf.Clamp(number, 1, orders.Length) - 1];
    }
}
