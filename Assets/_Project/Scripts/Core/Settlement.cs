using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public enum RequestState { Pending, Met, Failed }

    public static class RequestEvaluator
    {
        public static string Text(RequestType type)
        {
            switch (type)
            {
                case RequestType.FishTopFree: return "어항 위 적재 금지";
                case RequestType.NoStartle: return "고양이 놀라지 않게 하기";
                case RequestType.QuiltSmall: return "이불 부풀지 않게 하기";
                case RequestType.FishCatApart: return "어항과 고양이 떨어뜨리기";
                case RequestType.NoAlarm: return "알람 울리지 않게 하기";
                case RequestType.FishCushion: return "어항 매트리스 위에 놓기";
                default: return "TV와 짐볼 떨어뜨리기";
            }
        }

        static bool DecidedOnRoad(RequestType type) =>
            type == RequestType.NoStartle || type == RequestType.NoAlarm || type == RequestType.QuiltSmall;

        public static RequestState LoadingState(RequestType type, Contract owner, List<CargoItem> items) =>
            !DecidedOnRoad(type) && IsMet(type, owner, items, 0, 0) ? RequestState.Met : RequestState.Pending;

        // 고객 요청 판정 함수
        public static bool IsMet(RequestType type, Contract owner, List<CargoItem> items, int startles, int alarms)
        {
            switch (type)
            {
                case RequestType.FishTopFree:
                    return All(items, owner, "fishbowl", item => Contacts.TopFree(item, items));
                case RequestType.NoStartle:
                    return startles == 0 && All(items, owner, "catbox", item => true);
                case RequestType.NoAlarm:
                    return alarms == 0 && All(items, owner, "alarm", item => true);
                case RequestType.QuiltSmall:
                    return All(items, owner, "quilt", item => item.Scale <= QuiltBehaviour.SwollenScale);
                case RequestType.FishCatApart:
                    return All(items, owner, "catbox", cat => All(items, owner, "fishbowl", fish => !Contacts.Touching(cat, fish)));
                case RequestType.FishCushion:
                    return All(items, owner, "fishbowl", fish => Contacts.TouchesCushion(fish, items));
                default:
                    return All(items, owner, "tv", tv => All(items, owner, "gymball", ball => !Contacts.Touching(tv, ball)));
            }
        }

        static bool All(List<CargoItem> items, Contract owner, string id, System.Predicate<CargoItem> condition)
        {
            bool found = false;
            foreach (var item in items)
            {
                if (item.Owner != owner || item.Data.id != id || item.State == CargoState.Lost) continue;
                found = true;
                if (!condition(item)) return false;
            }
            return found;
        }
    }

    public class DeliveryResult
    {
        public Contract Contract;
        public bool Failed;
        public readonly List<(string label, int amount)> Lines = new List<(string, int)>();
        public int Pay;
        public int Stars;
        public int Reputation;
        public string Reply;
    }

    public class TripResult
    {
        public readonly List<DeliveryResult> Deliveries = new List<DeliveryResult>();
        public readonly List<(string label, int amount)> Bonus = new List<(string, int)>();
        public int Total;
        public int Reputation;
        public int ReputationBefore;
    }

    public static class Settlement
    {
        // 의뢰 한 건 정산
        public static DeliveryResult Deliver(DriveController drive, Contract contract)
        {
            var b = drive.Balance;
            var plan = contract.Plan;
            var result = new DeliveryResult { Contract = contract, Failed = drive.IsFailed(contract) };
            if (result.Failed)
            {
                result.Reputation = -ReputationRank.Penalty(contract.Level);
                result.Reply = plan.complaint;
                return result;
            }
            result.Lines.Add(("운송비", plan.fee));

            var counted = new Dictionary<ItemData, int>();
            int bonus = 0, bonusCount = 0;
            foreach (var item in drive.Items)
            {
                if (item.Owner != contract || item.State == CargoState.Lost || !drive.OnBed(item)) continue;
                counted.TryGetValue(item.Data, out int n);
                counted[item.Data] = n + 1;
                if (n < plan.RequiredCount(item.Data)) continue;
                bonus += item.Data.price;
                bonusCount++;
            }
            result.Lines.Add(($"추가 짐 {bonusCount}개", bonus));

            int metCount = 0;
            foreach (var request in plan.requests)
            {
                bool met = drive.Meets(contract, request);
                if (met) metCount++;
                result.Lines.Add(($"{RequestEvaluator.Text(request)} ({(met ? "성공" : "실패")})", met ? b.requestBonus : 0));
            }
            result.Reply = metCount == plan.requests.Length ? plan.praise : plan.regret;
            foreach (var line in result.Lines) result.Pay += line.amount;
            int extraTotal = plan.ItemTotal;
            foreach (var need in plan.requiredItems) extraTotal -= need.count;
            result.Reputation = ReputationRank.Gain(contract.Level, metCount, bonusCount, extraTotal, drive.LostOf(contract));
            result.Stars = ReputationRank.Stars(result.Reputation, ReputationRank.Max(plan, contract.Level));
            return result;
        }

        // 운행 전체 정산
        public static TripResult Trip(DriveController drive)
        {
            var b = drive.Balance;
            var result = new TripResult();
            bool delivered = false;
            foreach (var contract in drive.Contracts)
            {
                var one = drive.ResultOf(contract) ?? Deliver(drive, contract);
                result.Deliveries.Add(one);
                result.Total += one.Pay;
                result.Reputation += one.Reputation;
                delivered |= !one.Failed;
            }
            if (delivered)
            {
                int time = Mathf.Max(0, b.timeBonusMax - Mathf.CeilToInt(drive.Slower.NetDelay) * b.timeBonusPerSecond);
                result.Bonus.Add(("시간 보너스", time));
            }
            if (drive.RescueCount > 0)
                result.Bonus.Add(($"구조 {drive.RescueCount}회", drive.RescueCount * b.rescueBonus));
            foreach (var line in result.Bonus) result.Total += line.amount;
            return result;
        }
    }
}
