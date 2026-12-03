using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    public class DriveHud
    {
        const float BarLeft = 450f;
        const float BarWidth = 1160f;
        const float SlowSize = 112f;

        readonly GameFlow flow;
        readonly RectTransform root;
        readonly RectTransform run;
        readonly List<(RectTransform chip, Image back, int index)> chips = new List<(RectTransform, Image, int)>();
        readonly List<(Image flag, Text mark, Contract owner)> homes = new List<(Image, Text, Contract)>();
        readonly List<(Contract owner, int index, Image mark, Text text)> requests = new List<(Contract, int, Image, Text)>();
        readonly List<(Button button, Image back, Image icon, Text label)> slows = new List<(Button, Image, Image, Text)>();
        readonly float span;
        Text revenueText, forecastText, slowText;
        Image gripBar, forecastBack;
        RectTransform truckIcon, brakeCue;
        Button paceButton;
        Text paceLabel;
        int cuedBrake = -1;
        float refreshTimer;

        public DriveHud(GameFlow flow, Transform canvas)
        {
            this.flow = flow;
            root = flow.driveRoot != null ? flow.driveRoot : UIKit.Group(canvas, "DriveHud");
            // 씬에 배치되어 있지 않으면 같은 구성을 코드로 만듦
            if (root.Find("Frame") == null) BuildStatic(root);
            root.gameObject.SetActive(true);
            run = UIKit.Group(root, "Run");
            var drive = flow.Drive;
            span = drive.TotalTime + 4f;

            revenueText = UIKit.Get<Text>(root, "Frame/Revenue");
            gripBar = UIKit.Get<Image>(root, "Frame/Grip");
            truckIcon = UIKit.Get<Image>(root, "Frame/TruckIcon").rectTransform;
            truckIcon.GetComponent<Image>().sprite = flow.Loadout.Vehicle.icon;
            forecastBack = UIKit.Get<Image>(root, "Frame/ForecastBack");
            forecastText = UIKit.Get<Text>(root, "Frame/Forecast");
            forecastBack.enabled = forecastText.enabled = false;
            UIKit.Wire(UIKit.Get<Button>(root, "Frame/Help"), flow.ShowHelp);
            paceButton = UIKit.Get<Button>(root, "Frame/Pace");
            paceLabel = paceButton.GetComponentInChildren<Text>();
            UIKit.Wire(paceButton, Career.CyclePace);

            Paper.NavBadge(run, 346, 24, 42, flow.Loadout.Navigation);
            if (flow.Loadout.Navigation)
            {
                float gap = 40f;
                for (int i = 1; i < drive.Route.Count; i++)
                    gap = Mathf.Min(gap, BarWidth * (drive.Route[i].time - drive.Route[i - 1].time) / span);
                float size = Mathf.Max(24f, gap - 2f);
                for (int i = 0; i < drive.Route.Count; i++)
                {
                    var e = drive.Route[i];
                    var chip = UIKit.Group(run, "Chip", BarLeft + BarWidth * e.time / span - size / 2f, 32, size, size);
                    var back = UIKit.Panel(chip, 0, 0, size, size, "ui_slot", false);
                    UIKit.Icon(chip, e.hazard.icon, size * 0.12f, size * 0.12f, size * 0.76f, size * 0.76f);
                    chips.Add((chip, back, i));
                }
            }
            foreach (var contract in flow.Contracts)
            {
                float x = BarLeft + BarWidth * drive.HouseTime(contract.Index) / span;
                var flag = UIKit.Icon(run, Art.Get("flag"), x - 8, 58, 36, 44);
                flag.color = contract.Color;
                var mark = UIKit.Label(run, contract.Mark, x + 22, 82, 36, 30, 24);
                homes.Add((flag, mark, contract));
            }

            int rows = 0;
            foreach (var contract in flow.Contracts) rows += contract.Plan.requests.Length;
            UIKit.Panel(run, 18, 130, 356, 28 + rows * 40, "ui_order", false);
            float y = 144;
            foreach (var contract in flow.Contracts)
                for (int i = 0; i < contract.Plan.requests.Length; i++)
                {
                    UIKit.Box(run, 32, y + 4, 8, 24, contract.Color);
                    var mark = Paper.CheckBox(run, 48, y, 30, RequestState.Met);
                    var text = UIKit.Label(run, RequestEvaluator.Text(contract.Plan.requests[i]), 86, y + 1, 256, 28, 20, UIKit.Ink);
                    requests.Add((contract, i, mark, text));
                    y += 40;
                }

            BuildSlows(drive.Slower.Remaining);
            if (!flow.Loadout.Navigation) BuildBrakeCue();
            Refresh();
        }

        void BuildSlows(int count)
        {
            if (count <= 0) return;
            float left = 1662 - count * (SlowSize + 12f) + 12f;
            for (int i = 0; i < count; i++)
            {
                var button = UIKit.Button(run, "", left + i * (SlowSize + 12f), 816, SlowSize, SlowSize,
                    () => flow.Drive?.SlowDown(), "ui_orange");
                button.name = "Slow";
                var colors = button.colors;
                colors.disabledColor = Color.white;
                button.colors = colors;
                var icon = UIKit.Icon(button.transform, Art.Get("icon_slow"), 24, 8, 64, 64);
                var label = UIKit.Label(button.transform, "감속", 0, 72, SlowSize, 30, 24, UIKit.Cream, TextAnchor.MiddleCenter);
                slows.Add((button, (Image)button.targetGraphic, icon, label));
            }
            slowText = UIKit.Label(run, "", 1262, 776, 400, 34, 24, null, TextAnchor.MiddleRight);
        }

        void BuildBrakeCue()
        {
            var truck = flow.Drive.Truck;
            Sprite icon = null;
            foreach (var hazard in flow.Db.hazards)
                if (hazard.type == HazardType.Brake) icon = hazard.icon;
            float x = ScreenLayout.UiWidth / 2f + truck.DriverX * 100f;
            float y = truck.Vehicle.IsCart ? 344 : 196;
            brakeCue = UIKit.Group(run, "BrakeCue", x - 70, y, 140, 140);
            brakeCue.pivot = new Vector2(0.5f, 0.5f);
            brakeCue.anchoredPosition = new Vector2(x, -(y + 70));
            UIKit.Icon(brakeCue, icon, 22, 0, 96, 96);
            UIKit.Label(brakeCue, "급제동", 0, 100, 140, 36, 32, null, TextAnchor.MiddleCenter);
            brakeCue.gameObject.SetActive(false);
        }

        // 급제동 예고 표시
        void TickBrakeCue()
        {
            if (brakeCue == null) return;
            var drive = flow.Drive;
            int coming = -1;
            for (int i = 0; i < drive.Route.Count && !drive.Unloading; i++)
            {
                if (drive.Route[i].hazard.type != HazardType.Brake || drive.IsFired(i)) continue;
                float remaining = drive.Route[i].time - drive.Elapsed;
                if (remaining <= flow.Db.balance.brakeCue) coming = i;
                break;
            }
            brakeCue.gameObject.SetActive(coming >= 0);
            if (coming < 0) return;
            if (coming != cuedBrake) Sfx.Play(Sound.Cue);
            cuedBrake = coming;
            brakeCue.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 9f)));
        }

        public void Tick(float dt)
        {
            var drive = flow.Drive;
            if (drive == null) return;

            truckIcon.anchoredPosition = new Vector2(BarLeft - 20 + BarWidth * Mathf.Clamp01(drive.Elapsed / span), -76);

            foreach (var (flag, mark, owner) in homes)
            {
                float x = BarLeft + BarWidth * Mathf.Clamp01(drive.HouseTime(owner.Index) / span);
                flag.rectTransform.anchoredPosition = new Vector2(x - 8, -58);
                mark.rectTransform.anchoredPosition = new Vector2(x + 22, -82);
                flag.color = drive.ResultOf(owner) != null ? new Color(0.6f, 0.62f, 0.66f, 0.7f) : owner.Color;
            }

            // 자갈길은 내비게이션 없이도 미리 안내
            bool navigation = flow.Loadout.Navigation;
            bool pending = drive.TryNextEvent(out var next, out float left) && !drive.Unloading;
            bool soon = pending && (navigation ? left <= flow.Db.balance.forecastTime
                : next.hazard.type == HazardType.Gravel && left <= flow.Db.balance.gravelCue);
            forecastBack.enabled = soon;
            forecastText.enabled = soon;
            if (soon)
            {
                forecastText.text = navigation ? $"{next.hazard.displayName} {Mathf.Max(1, Mathf.CeilToInt(left))}"
                    : $"{next.hazard.displayName} 주의";
                forecastBack.color = Mathf.Sin(Time.time * 10f) > 0f ? Color.white : new Color(1f, 0.85f, 0.85f);
            }
            foreach (var (chip, back, index) in chips)
            {
                bool fired = drive.IsFired(index);
                chip.localScale = Vector3.one * (!fired && drive.Route[index].time - drive.Elapsed <= 3f ? 1.25f : 1f);
                back.color = fired ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            }

            var hand = drive.Hand;
            UIKit.SetBar(gripBar, 368f, hand.Grip / flow.Db.balance.gripMax);
            gripBar.color = hand.Locked || hand.Grip < flow.Db.balance.gripMax * 0.25f ? UIKit.Coral : UIKit.Mint;

            TickBrakeCue();

            // 배속 버튼: 산 단계가 없으면 누를 수 없음
            paceLabel.text = Career.PaceText;
            paceButton.interactable = Career.PaceOwned > 0;
            paceButton.targetGraphic.color = Career.PaceLevel > 0 ? new Color(1f, 0.86f, 0.5f) : Color.white;

            var slower = drive.Slower;
            if (slowText != null) slowText.text = slower.Active ? "감속 중" : "";
            for (int i = 0; i < slows.Count; i++)
            {
                var (button, back, icon, label) = slows[i];
                bool used = i < slower.Used;
                button.interactable = !used && !slower.Busy && !drive.Unloading;
                back.sprite = Art.Get(used ? "ui_gray" : "ui_orange");
                var tone = used ? new Color(0.45f, 0.45f, 0.48f, 0.8f) : button.interactable ? Color.white : new Color(1f, 1f, 1f, 0.6f);
                icon.color = tone;
                label.color = UIKit.Cream * tone;
            }

            refreshTimer -= dt;
            if (refreshTimer <= 0f || drive.Unloading)
            {
                refreshTimer = 0.25f;
                Refresh();
            }
        }

        void Refresh()
        {
            var drive = flow.Drive;
            if (drive == null) return;
            revenueText.text = $"{Settlement.Trip(drive).Total:N0}원";
            foreach (var (owner, index, mark, text) in requests)
            {
                var result = drive.ResultOf(owner);
                bool met;
                if (result != null) met = !result.Failed && result.Lines[index + 2].amount > 0;
                else met = !drive.IsFailed(owner) && drive.Meets(owner, owner.Plan.requests[index]);
                Paper.Set(mark, met ? RequestState.Met : RequestState.Failed);
                text.color = result != null ? Paper.Faded : UIKit.Ink;
            }
        }

        // 씬에 둔 고정 구성은 남기고 이번 운행에서 만든 부분만 제거
        public void Destroy()
        {
            run.gameObject.SetActive(false);
            Object.Destroy(run.gameObject);
            if (flow.driveRoot != null) root.gameObject.SetActive(false);
            else Object.Destroy(root.gameObject);
        }

        static void Noop() { }

        // 씬에 미리 배치하는 고정 구성(수익, 경로 막대, 손힘)
        public static void BuildStatic(Transform root)
        {
            var frame = UIKit.Group(root, "Frame");
            UIKit.Panel(frame, 18, 16, 300, 100).name = "RevenuePanel";
            UIKit.Icon(frame, Art.Get("icon_coin"), 36, 38, 56, 56).name = "Coin";
            UIKit.Label(frame, "수익", 108, 28, 190, 30, 20, UIKit.Soft).name = "RevenueTitle";
            UIKit.Label(frame, "", 108, 62, 196, 42, 32).name = "Revenue";
            UIKit.Panel(frame, 332, 16, 1330, 100).name = "RoutePanel";
            UIKit.Label(frame, "경로", 354, 66, 70, 36, 24, UIKit.Soft).name = "RouteTitle";
            UIKit.Box(frame, BarLeft, 82, BarWidth, 12, new Color(0.25f, 0.36f, 0.38f)).name = "RouteBar";
            UIKit.Icon(frame, Art.Get("icon_cart"), BarLeft - 20, 76, 34, 34).name = "TruckIcon";
            UIKit.Panel(frame, 700, 128, 280, 62, "ui_red", false).name = "ForecastBack";
            UIKit.Label(frame, "", 700, 128, 280, 62, 32, null, TextAnchor.MiddleCenter).name = "Forecast";
            UIKit.Panel(frame, 18, 836, 420, 92).name = "GripPanel";
            UIKit.Label(frame, "손힘", 44, 846, 100, 34, 24).name = "GripTitle";
            UIKit.Bar(frame, 44, 888, 368, 22, UIKit.Mint).name = "Grip";
            UIKit.Button(frame, "?", 1602, 128, 60, 60, Noop, "ui_gray", 32).name = "Help";
            UIKit.Button(frame, "x1", 1486, 128, 108, 60, Noop, "ui_gray", 28).name = "Pace";
        }
    }
}
