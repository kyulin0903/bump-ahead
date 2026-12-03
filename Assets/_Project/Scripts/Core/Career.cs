using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public struct Loadout
    {
        public VehicleData Vehicle;
        public int Straps, Slows;
        public bool Navigation;
        public float GripDrain;
        public float BedFriction;
        public bool Mat;
        public float ImpactFactor, CrushFactor;
    }

    public static class Career
    {
        // 칭호 단계에 따른 의뢰 적재 제한(1~5건)
        public static int MaxOrders => ReputationRank.Tier(Reputation) + 1;

        public static readonly string[] Keys =
        {
            "career_started", "career_signed", "career_money", "career_debt", "career_vehicle",
            "career_strap", "career_slow", "career_nav", "career_gloves", "career_mat", "career_pad", "career_speed", "career_pace",
            "career_paid", "career_jobs", "career_reputation", "career_letter", "career_title",
            "career_order1", "career_order2", "career_order3", "career_order4", "career_order5",
        };

        static GameDatabase Db => GameDatabase.Instance;
        static int Get(string key) => PlayerPrefs.GetInt(key, 0);

        static void Set(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        public static bool Started => Get("career_started") == 1;
        public static bool Signed => Get("career_signed") == 1;
        public static int Money => Get("career_money");
        public static int Debt => Get("career_debt");
        public static VehicleType Vehicle => (VehicleType)Get("career_vehicle");
        public static bool HospitalPaid => Get("career_paid") == 1;
        public static int Jobs => Get("career_jobs");
        public static bool DebtCleared => Signed && Debt <= 0;
        public static int Reputation => Get("career_reputation");

        public static void AddReputation(int amount) => Set("career_reputation", Mathf.Max(0, Reputation + amount));

        public static string TutorialKey(string key) => $"tut_{key}";

        public static IEnumerable<string> TutorialKeys()
        {
            foreach (var page in Db.tutorials) yield return page.key;
            foreach (var item in Db.items) yield return item.id;
            foreach (var hazard in Db.hazards) yield return hazard.type.ToString();
        }

        // 제출 빌드 최초 실행 시 이전 버전의 저장 기록 삭제
        const int SaveVersion = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ClearOldSave()
        {
            if (PlayerPrefs.GetInt("save_version", 0) == SaveVersion) return;
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            for (int n = 1; n <= Db.orders.Length; n++) PlayerPrefs.DeleteKey(SaveService.StarKey(n));
            foreach (var key in TutorialKeys()) PlayerPrefs.DeleteKey(TutorialKey(key));
            PlayerPrefs.SetInt("save_version", SaveVersion);
            PlayerPrefs.Save();
        }

        // 새 게임 기록 초기화
        public static void NewGame()
        {
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            for (int n = 1; n <= Db.orders.Length; n++) PlayerPrefs.DeleteKey(SaveService.StarKey(n));
            foreach (var key in TutorialKeys()) PlayerPrefs.DeleteKey(TutorialKey(key));
            SceneNames.SelectedOrders.Clear();
            Set("career_started", 1);
        }

        public static void SignDebt()
        {
            if (Signed) return;
            Set("career_signed", 1);
            Set("career_debt", Db.balance.startDebt);
        }

        public static void Earn(int amount, int deliveries)
        {
            Set("career_money", Money + amount);
            Set("career_jobs", Jobs + deliveries);
        }

        // 빚 상환 처리
        public static bool Repay()
        {
            int amount = Mathf.Min(Money, Debt);
            if (amount <= 0) return false;
            Set("career_money", Money - amount);
            Set("career_debt", Debt - amount);
            return Debt <= 0;
        }

        public static bool CanPayHospital => DebtCleared && !HospitalPaid && Money >= Db.balance.hospitalBill;

        public static bool PayHospital()
        {
            if (!CanPayHospital) return false;
            Set("career_money", Money - Db.balance.hospitalBill);
            Set("career_paid", 1);
            return true;
        }

        // 병원비 절반의 편지와 새 칭호 장면
        public static bool LetterDue => DebtCleared && !HospitalPaid && Get("career_letter") == 0
            && Money >= Db.balance.hospitalBill / 2;

        public static void ReadLetter() => Set("career_letter", 1);

        public static bool TitleDue => ReputationRank.Tier(Reputation) > Get("career_title");

        public static void SeeTitle() => Set("career_title", ReputationRank.Tier(Reputation));

        // 상점 구매 처리
        static string Key(UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.Strap: return "career_strap";
                case UpgradeType.Slow: return "career_slow";
                case UpgradeType.Navigation: return "career_nav";
                case UpgradeType.Gloves: return "career_gloves";
                case UpgradeType.Mat: return "career_mat";
                case UpgradeType.Speed: return "career_speed";
                default: return "career_pad";
            }
        }

        public static int Count(UpgradeType type) => Get(Key(type));

        // 배속: 산 단계 안에서 고른 단계(0은 기본)
        public static int PaceOwned => Count(UpgradeType.Speed);
        public static int PaceLevel => Mathf.Min(Get("career_pace"), PaceOwned);
        public static float PaceMultiplier(BalanceData b) => 1f + b.paceStep * PaceLevel;

        public static void CyclePace()
        {
            int owned = PaceOwned;
            Set("career_pace", owned == 0 ? 0 : (PaceLevel + 1) % (owned + 1));
        }

        public static string PaceText => $"x{PaceLevel + 1}";

        public static int Level(OrderData order) => Mathf.Clamp(Get($"career_order{order.number}") + 1, 1, order.MaxLevel);

        public static OrderPlan Plan(OrderData order) => order.Plan(Level(order));

        public static string Blocked(VehicleData vehicle)
        {
            if (vehicle.type <= Vehicle) return "보유";
            if (!DebtCleared) return "빚 상환 필요";
            if (vehicle.type > Vehicle + 1) return "작은 트럭 필요";
            return Money < vehicle.price ? "돈 부족" : null;
        }

        public static string Blocked(UpgradeData upgrade)
        {
            if (Count(upgrade.type) >= upgrade.max) return "보유";
            if (!DebtCleared) return "빚 상환 필요";
            return Money < upgrade.price ? "돈 부족" : null;
        }

        public static string Blocked(OrderData order)
        {
            int level = Level(order);
            if (level >= order.MaxLevel) return "최고 단계";
            if (!DebtCleared) return "빚 상환 필요";
            var next = order.Plan(level + 1);
            if (Vehicle < next.minVehicle) return $"{Db.Vehicle(next.minVehicle).displayName} 필요";
            return Money < next.price ? "돈 부족" : null;
        }

        public static bool Buy(VehicleData vehicle)
        {
            if (Blocked(vehicle) != null) return false;
            Set("career_money", Money - vehicle.price);
            Set("career_vehicle", (int)vehicle.type);
            return true;
        }

        public static bool Buy(UpgradeData upgrade)
        {
            if (Blocked(upgrade) != null) return false;
            Set("career_money", Money - upgrade.price);
            Set(Key(upgrade.type), Count(upgrade.type) + 1);
            return true;
        }

        public static bool Buy(OrderData order)
        {
            if (Blocked(order) != null) return false;
            int level = Level(order);
            Set("career_money", Money - order.Plan(level + 1).price);
            Set($"career_order{order.number}", level);
            return true;
        }

        // 의뢰 잠금 판정
        public static string Locked(OrderData order)
        {
            var need = Plan(order).minVehicle;
            if (Vehicle < need) return $"{Db.Vehicle(need).displayName} 필요";
            if (order.number > 1 && SaveService.LoadStars(order.number - 1) == 0) return $"{order.number - 1}번 의뢰 완료 필요";
            return null;
        }

        // 시험용
        public static void DevClearDebt()
        {
            Set("career_started", 1);
            Set("career_signed", 1);
            Set("career_debt", 0);
        }

        // 탈것과 장비 효과 계산
        public static Loadout LoadoutFor(IEnumerable<Contract> contracts)
        {
            int type = (int)Vehicle;
            foreach (var contract in contracts) type = Mathf.Max(type, (int)contract.Plan.minVehicle);
            var b = Db.balance;
            bool mat = Count(UpgradeType.Mat) > 0;
            bool pad = Count(UpgradeType.Padding) > 0;
            return new Loadout
            {
                Vehicle = Db.Vehicle((VehicleType)type),
                Straps = Count(UpgradeType.Strap),
                Slows = Count(UpgradeType.Slow),
                Navigation = Count(UpgradeType.Navigation) > 0,
                GripDrain = Count(UpgradeType.Gloves) > 0 ? b.gloveDrain : 1f,
                BedFriction = mat ? b.matFriction : b.bedFriction,
                Mat = mat,
                ImpactFactor = pad ? b.paddingImpact : 1f,
                CrushFactor = pad ? b.paddingCrush : 1f,
            };
        }
    }
}
