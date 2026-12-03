using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public static class Dialogs
    {
        public static RectTransform Shade(Transform canvas, string name, float alpha = 0.45f)
        {
            var group = UIKit.Group(canvas, name);
            UIKit.Box(group, -600, -400, 2880, 1744, new Color(0.08f, 0.06f, 0.12f, alpha), true);
            return group;
        }

        // 게임 종료(에디터에서는 재생 중지)
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public static GameObject Briefing(GameFlow flow, Transform canvas)
        {
            var root = Shade(canvas, "Briefing", 0.55f);
            root.gameObject.AddComponent<FadeIn>().Duration = 0.25f;
            Paper.Sheet(root, 440, 18, 800, 908);
            UIKit.Label(root, "이삿짐 운송 의뢰서", 440, 66, 800, 56, 48, Paper.Title, TextAnchor.MiddleCenter);
            Paper.Rule(root, 496, 132, 688, 4);
            Paper.Rule(root, 496, 140, 688, 2);

            int count = flow.Contracts.Count;
            bool compact = count > 2;
            float y = count == 1 ? 220 : compact ? 152 + (5 - count) * 40 : 152;
            foreach (var contract in flow.Contracts)
            {
                if (compact) Summary(root, flow, contract, y);
                else Block(root, flow, contract, y);
                y += compact ? 114 : 288;
            }
            if (flow.Contracts.Count == 1) Paper.Stamp(root, "접수", 1054, 520, 112, 12f);

            var load = flow.Loadout;
            Paper.Rule(root, 500, 734, 680);
            Paper.NavBadge(root, 500, 742, 32, load.Navigation);
            UIKit.Label(root, "경로", 540, 744, 60, 30, 20, Paper.Faded);
            if (load.Navigation)
            {
                var counts = new Dictionary<HazardData, int>();
                foreach (var contract in flow.Contracts)
                    foreach (var e in contract.Plan.timeline)
                    {
                        counts.TryGetValue(e.hazard, out int n);
                        counts[e.hazard] = n + 1;
                    }
                float x = 606;
                foreach (var pair in counts)
                {
                    UIKit.Icon(root, pair.Key.icon, x, 744, 30, 30);
                    UIKit.Label(root, $"{pair.Key.displayName} {pair.Value}", x + 36, 744, 120, 30, 20, UIKit.Ink);
                    x += 144;
                }
            }
            UIKit.Label(root, $"{load.Vehicle.displayName} / 끈 {load.Straps} / 감속 {load.Slows}", 500, 778, 400, 30, 20, UIKit.Ink);

            UIKit.Button(root, "적재 시작", 690, 822, 300, 68, flow.BeginLoading, "ui_green", 32);
            UIKit.Button(root, "뒤로", 490, 828, 150, 56, flow.ToStageSelect, "ui_gray", 24);
            return root.gameObject;
        }

        static void Block(Transform root, GameFlow flow, Contract contract, float y)
        {
            var plan = contract.Plan;
            int bonus = flow.Db.balance.requestBonus;
            UIKit.Box(root, 500, y + 4, 12, 30, contract.Color);
            UIKit.Label(root, $"{contract.Title}  {contract.Level}단계", 524, y, 440, 38, 32, UIKit.Ink);
            UIKit.Label(root, $"최대 {plan.MaxPay(bonus):N0}원", 920, y + 2, 260, 34, 24, Paper.Reward, TextAnchor.MiddleRight);
            UIKit.Label(root, plan.letter, 524, y + 42, 656, 60, 24, Paper.Faded);
            UIKit.Label(root, $"평판 최대 +{ReputationRank.Max(plan, contract.Level)}", 920, y + 42, 260, 28, 20,
                Paper.Reward, TextAnchor.MiddleRight);

            float x = 500;
            foreach (var entry in Ordered(plan))
            {
                bool need = plan.RequiredCount(entry.item) > 0;
                UIKit.Panel(root, x, y + 108, 62, 62, need ? "ui_card_need" : "ui_card", false);
                UIKit.Icon(root, entry.item.sprite, x + 7, y + 115, 48, 48);
                if (entry.count > 1) UIKit.Label(root, $"×{entry.count}", x, y + 146, 60, 24, 20, UIKit.Ink, TextAnchor.MiddleRight);
                if (need) UIKit.Label(root, "필수", x - 4, y + 170, 70, 22, 16, Paper.Red, TextAnchor.MiddleCenter);
                x += 68;
            }

            float row = y + 200;
            foreach (var request in plan.requests)
            {
                Paper.CheckBox(root, 506, row, 32, RequestState.Pending);
                UIKit.Label(root, RequestEvaluator.Text(request), 552, row, 430, 32, 24, UIKit.Ink);
                UIKit.Label(root, $"+{bonus:N0}원", 980, row, 200, 32, 24, Paper.Reward, TextAnchor.MiddleRight);
                row += 38;
            }
        }

        static void Summary(Transform root, GameFlow flow, Contract contract, float y)
        {
            var plan = contract.Plan;
            UIKit.Box(root, 500, y + 3, 12, 26, contract.Color);
            UIKit.Label(root, $"{contract.Title}  {contract.Level}단계", 524, y, 360, 32, 24, UIKit.Ink);
            UIKit.Label(root, $"최대 {plan.MaxPay(flow.Db.balance.requestBonus):N0}원", 860, y, 190, 32, 20, Paper.Reward,
                TextAnchor.MiddleRight);
            UIKit.Label(root, $"평판 +{ReputationRank.Max(plan, contract.Level)}", 1060, y, 120, 32, 20, Paper.Reward,
                TextAnchor.MiddleRight);

            float x = 524;
            foreach (var entry in Ordered(plan))
            {
                UIKit.Panel(root, x, y + 36, 44, 44, plan.RequiredCount(entry.item) > 0 ? "ui_card_need" : "ui_card", false);
                UIKit.Icon(root, entry.item.sprite, x + 5, y + 41, 34, 34);
                if (entry.count > 1) UIKit.Label(root, $"×{entry.count}", x, y + 60, 42, 20, 16, UIKit.Ink, TextAnchor.MiddleRight);
                x += 48;
            }

            var texts = new List<string>();
            foreach (var request in plan.requests) texts.Add(RequestEvaluator.Text(request));
            UIKit.Label(root, string.Join(",  ", texts), 524, y + 82, 656, 26, 20, Paper.Faded);
        }

        public static List<ItemCount> Ordered(OrderPlan plan)
        {
            var list = new List<ItemCount>();
            foreach (var entry in plan.items)
                if (plan.RequiredCount(entry.item) > 0) list.Add(entry);
            foreach (var entry in plan.items)
                if (plan.RequiredCount(entry.item) == 0) list.Add(entry);
            return list;
        }

        public static GameObject Tutorial(GameFlow flow, Transform canvas, int page)
        {
            var root = Shade(canvas, "Tutorial", 0.3f);
            UIKit.Panel(root, 400, 470, 880, 250, "ui_paper");
            UIKit.Label(root, $"튜토리얼 {page + 1}/{flow.Pages.Count}", 440, 488, 400, 32, 24, new Color(0.6f, 0.3f, 0.2f));
            UIKit.Label(root, flow.Pages[page].text, 440, 530, 800, 100, 32, UIKit.Ink, TextAnchor.MiddleCenter);
            bool last = page >= flow.Pages.Count - 1;
            UIKit.Button(root, last ? "시작" : "다음", 1040, 640, 200, 60, () =>
            {
                if (last) flow.CloseTutorial();
                else flow.ShowTutorial(page + 1);
            }, "ui_green", 32);
            if (!last) UIKit.Button(root, "건너뛰기", 440, 644, 180, 52, flow.CloseTutorial, "ui_gray", 24);
            return root.gameObject;
        }

        public static GameObject Result(GameFlow flow, Transform canvas, TripResult result)
        {
            var db = flow.Db;
            var root = Shade(canvas, "Result", 0.55f);
            root.gameObject.AddComponent<FadeIn>().Duration = 0.25f;
            Paper.Sheet(root, 440, 18, 800, 908);
            UIKit.Label(root, "이사 견적서", 440, 66, 800, 56, 48, Paper.Title, TextAnchor.MiddleCenter);
            Paper.Rule(root, 496, 132, 688, 4);
            Paper.Rule(root, 496, 140, 688, 2);

            bool compact = result.Deliveries.Count > 2;
            float y = result.Deliveries.Count == 1 ? 200 : compact ? 150 : 154;
            int order = 0;
            float starsEnd = 0.5f + result.Deliveries.Count * 0.55f;
            foreach (var one in result.Deliveries)
            {
                float starTime = 0.5f + order++ * 0.55f;
                if (compact)
                {
                    Row(root, one, y, starTime);
                    y += 80;
                    continue;
                }
                UIKit.Box(root, 500, y + 5, 12, 28, one.Contract.Color);
                UIKit.Label(root, one.Contract.Title, 524, y, 340, 38, 32, UIKit.Ink);
                UIKit.Label(root, $"평판 {ReputationRank.Signed(one.Reputation)}", 840, y, 196, 38, 24,
                    one.Failed ? Paper.Red : Paper.Reward, TextAnchor.MiddleRight);
                for (int i = 0; i < 3; i++)
                {
                    var star = UIKit.Icon(root, Art.Get(i < one.Stars ? "icon_star" : "icon_star_empty"), 1052 + i * 44, y, 38, 38);
                    if (i < one.Stars) Reveal.Pop(star, starTime + i * 0.18f, false, Sound.Pop);
                }
                y += 40;
                UIKit.Label(root, $"\"{one.Reply}\"", 524, y, 656, 28, 20, Paper.Faded);
                y += 32;
                if (one.Failed)
                {
                    UIKit.Label(root, "배송 실패", 524, y, 400, 28, 24, Paper.Red);
                    UIKit.Label(root, "0원", 970, y, 210, 28, 24, Paper.Red, TextAnchor.MiddleRight);
                    y += 28;
                }
                foreach (var (label, amount) in one.Lines)
                {
                    UIKit.Label(root, label, 524, y, 450, 28, 24, UIKit.Ink);
                    UIKit.Label(root, $"{amount:N0}원", 970, y, 210, 28, 24, UIKit.Ink, TextAnchor.MiddleRight);
                    y += 28;
                }
                Paper.Rule(root, 500, y + 6, 680, 2);
                y += 18;
            }
            foreach (var (label, amount) in result.Bonus)
            {
                UIKit.Label(root, label, 524, y, 450, 28, 24, UIKit.Ink);
                UIKit.Label(root, $"{amount:N0}원", 970, y, 210, 28, 24, UIKit.Ink, TextAnchor.MiddleRight);
                y += 28;
            }
            Paper.Rule(root, 500, y + 6, 680, 4);
            UIKit.Label(root, "합계", 506, y + 18, 200, 48, 32, UIKit.Ink);
            var total = UIKit.Label(root, "", 860, y + 18, 320, 48, 48, Paper.Red, TextAnchor.MiddleRight);
            Reveal.Count(total, result.Total, "{0:N0}원", starsEnd, 1.1f);
            UIKit.Label(root, $"보유 금액 {Career.Money:N0}원", 760, y + 68, 420, 30, 24, Paper.Faded, TextAnchor.MiddleRight);

            int now = result.ReputationBefore + result.Reputation;
            now = Mathf.Max(0, now);
            string title = ReputationRank.Title(now);
            bool promoted = title != ReputationRank.Title(result.ReputationBefore) && now > result.ReputationBefore;
            UIKit.Label(root, $"{title} / 평판 {now}", 506, y + 104, 520, 32, 24, UIKit.Ink);
            if (promoted) Reveal.Pop(UIKit.Label(root, "새 칭호", 960, y + 104, 220, 32, 24, Paper.Red, TextAnchor.MiddleRight),
                starsEnd + 1.6f, true, Sound.Pop);

            UIKit.Label(root, $"담당 기사  {db.playerName}", 506, 760, 520, 36, 24, UIKit.Ink);
            Reveal.Slam(Paper.Stamp(root, "배송\n완료", 1056, 712, 112, 10f), starsEnd + 1.2f, Sound.Place);

            UIKit.Button(root, "의뢰 목록", 690, 822, 300, 68, flow.ToStageSelect, "ui_green", 32);
            return root.gameObject;
        }

        // 견적서의 의뢰 한 줄 요약
        static void Row(Transform root, DeliveryResult one, float y, float starTime)
        {
            var color = one.Failed ? Paper.Red : UIKit.Ink;
            UIKit.Box(root, 500, y + 4, 12, 26, one.Contract.Color);
            UIKit.Label(root, one.Contract.Title, 524, y, 420, 34, 24, UIKit.Ink);
            UIKit.Label(root, $"{one.Pay:N0}원", 940, y, 240, 34, 24, color, TextAnchor.MiddleRight);

            string detail = "배송 실패";
            if (!one.Failed)
            {
                int met = 0, total = one.Lines.Count - 2;
                for (int i = 2; i < one.Lines.Count; i++)
                    if (one.Lines[i].amount > 0) met++;
                detail = $"{one.Lines[1].label} / 요청 성공 {met}/{total}";
            }
            UIKit.Label(root, detail, 524, y + 28, 380, 24, 20, one.Failed ? Paper.Red : UIKit.Ink);
            UIKit.Label(root, $"평판 {ReputationRank.Signed(one.Reputation)}", 860, y + 28, 176, 24, 20,
                one.Failed ? Paper.Red : Paper.Reward, TextAnchor.MiddleRight);
            for (int i = 0; i < 3; i++)
            {
                var star = UIKit.Icon(root, Art.Get(i < one.Stars ? "icon_star" : "icon_star_empty"), 1084 + i * 33, y + 27, 26, 26);
                if (i < one.Stars) Reveal.Pop(star, starTime + i * 0.18f, false, Sound.Pop);
            }
            UIKit.Label(root, $"\"{one.Reply}\"", 524, y + 52, 656, 24, 20, Paper.Faded);
            Paper.Rule(root, 500, y + 77, 680, 2);
        }

        public static GameObject Fail(GameFlow flow, Transform canvas, string cause, int reputation)
        {
            var root = Shade(canvas, "Fail", 0.35f);
            root.gameObject.AddComponent<FadeIn>().Duration = 0.25f;
            UIKit.Panel(root, 510, 240, 660, 440, "ui_paper");
            UIKit.Label(root, "배송 실패", 510, 268, 660, 64, 48, new Color(0.7f, 0.25f, 0.2f), TextAnchor.MiddleCenter);
            UIKit.Label(root, cause, 540, 340, 600, 100, 32, UIKit.Ink, TextAnchor.MiddleCenter);
            if (reputation < 0)
                UIKit.Label(root, $"평판 {reputation}", 540, 440, 600, 32, 24, Paper.Red, TextAnchor.MiddleCenter);
            UIKit.Button(root, "같은 적재로 재출발", 540, 490, 320, 76, flow.Retry, "ui_green", 24);
            UIKit.Button(root, "다시 적재", 880, 490, 260, 76, flow.Rebuild, "ui_orange", 32);
            UIKit.Button(root, "의뢰 목록", 700, 580, 280, 68, flow.ToStageSelect, "ui_gray", 24);
            return root.gameObject;
        }

        public static GameObject Pause(GameFlow flow, Transform canvas)
        {
            var root = Shade(canvas, "Pause", 0.6f);
            root.gameObject.AddComponent<FadeIn>().Duration = 0.18f;
            UIKit.Panel(root, 610, 170, 460, 580);
            UIKit.Label(root, "일시정지", 610, 190, 460, 60, 48, null, TextAnchor.MiddleCenter);
            UIKit.Button(root, "계속", 680, 266, 320, 70, flow.TogglePause, "ui_green", 32);
            UIKit.Button(root, "다시 적재", 680, 348, 320, 70, flow.Rebuild, "ui_orange", 32);
            UIKit.Button(root, "의뢰 목록", 680, 430, 320, 70, flow.ToStageSelect, "ui_gray", 32);
            UIKit.Button(root, "게임 종료", 680, 512, 320, 70, Quit, "ui_red", 32);
            VolumeRows(root, 682, 608);
            return root.gameObject;
        }

        public static void VolumeRows(Transform parent, float x, float y)
        {
            VolumeRow(parent, "Music", "배경음", x, y, () => SaveService.MusicVolume, v => SaveService.MusicVolume = v);
            VolumeRow(parent, "Sound", "효과음", x, y + 66, () => SaveService.SoundVolume, v => SaveService.SoundVolume = v);
        }

        static void VolumeRow(Transform parent, string id, string name, float x, float y,
            System.Func<float> get, System.Action<float> set)
        {
            var label = UIKit.Label(parent, "", x, y + 8, 176, 40, 24);
            void Show() => label.text = $"{name} {Mathf.RoundToInt(get() * 100)}%";
            UIKit.Button(parent, "-", x + 180, y, 64, 56, () => { set(get() - 0.1f); Show(); }, "ui_slot", 32).name = id + "Down";
            UIKit.Button(parent, "+", x + 252, y, 64, 56, () => { set(get() + 0.1f); Show(); }, "ui_slot", 32).name = id + "Up";
            Show();
        }
    }
}
