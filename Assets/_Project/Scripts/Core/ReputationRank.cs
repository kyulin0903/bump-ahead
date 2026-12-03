using UnityEngine;

namespace BumpAhead
{
    public static class ReputationRank
    {
        const int DeliveryPoint = 10;
        const int RequestPoint = 4;
        const int ExtraPoint = 6;
        const int LossPoint = 3;
        const float LevelStep = 0.5f;
        const float TwoStarRatio = 0.7f, ThreeStarRatio = 0.95f;

        static readonly (int need, string title)[] Titles =
        {
            (0, "신생 이삿짐 센터"),
            (50, "동네 주민은 알아주는"),
            (130, "입소문 난 이삿짐 센터"),
            (250, "시내에서 손꼽히는"),
            (400, "전설의 이삿짐 센터"),
        };

        static int Scale(float point, int level) => Mathf.RoundToInt(point * (1f + (level - 1) * LevelStep));

        public static int Max(OrderPlan plan, int level) =>
            Scale(DeliveryPoint + plan.requests.Length * RequestPoint + ExtraPoint, level);

        // 배달 성공 시 획득 평판 계산(최소 1)
        public static int Gain(int level, int metRequests, int extras, int extraTotal, int lost)
        {
            float extra = extraTotal > 0 ? ExtraPoint * (float)extras / extraTotal : ExtraPoint;
            return Mathf.Max(1, Scale(DeliveryPoint + metRequests * RequestPoint + extra - lost * LossPoint, level));
        }

        public static int Penalty(int level) => Scale(DeliveryPoint, level);

        public static int Stars(int gain, int max) =>
            gain <= 0 ? 0 : gain >= max * ThreeStarRatio ? 3 : gain >= max * TwoStarRatio ? 2 : 1;

        // 칭호 단계(0부터)
        public static int Tier(int reputation)
        {
            int tier = 0;
            for (int i = 0; i < Titles.Length; i++)
                if (reputation >= Titles[i].need) tier = i;
            return tier;
        }

        // 평판별 칭호
        public static string Title(int reputation)
        {
            string title = Titles[0].title;
            foreach (var rank in Titles)
                if (reputation >= rank.need) title = rank.title;
            return $"[{title}]";
        }

        public static bool TryNext(int reputation, out int from, out int to)
        {
            from = to = 0;
            foreach (var rank in Titles)
            {
                if (reputation < rank.need)
                {
                    to = rank.need;
                    return true;
                }
                from = rank.need;
            }
            return false;
        }

        public static string Signed(int value) => value >= 0 ? $"+{value}" : value.ToString();
    }
}
