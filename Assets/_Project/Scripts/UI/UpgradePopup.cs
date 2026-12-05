using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    public class UpgradePopup : MonoBehaviour
    {
        const float PopTime = 0.45f;
        const float CountTime = 0.9f;

        RectTransform window, panel, ok;
        readonly List<(RectTransform spark, Vector2 velocity)> sparks = new List<(RectTransform, Vector2)>();
        readonly List<(RectTransform rt, float delay)> reveals = new List<(RectTransform, float)>();
        Text counter;
        string format;
        int from, to;
        float time;

        // 의뢰 단계 상승 결과
        public static Action<Transform> Order(OrderData order, int level)
        {
            return canvas =>
            {
                var db = GameDatabase.Instance;
                int bonus = db.balance.requestBonus;
                var before = order.Plan(level);
                var after = order.Plan(level + 1);
                var popup = Open(canvas, "의뢰 단계 상승", out var root);
                UIKit.Label(root, order.title, 440, 178, 800, 44, 32, null, TextAnchor.MiddleCenter);
                for (int i = 0; i < order.MaxLevel; i++)
                {
                    var box = UIKit.Box(root, 712 + i * 56, 234, 46, 20,
                        i <= level ? UIKit.Gold : new Color(0.15f, 0.18f, 0.22f));
                    if (i == level) popup.Reveal(box.rectTransform, 0.5f);
                }
                UIKit.Label(root, $"{level}단계 → {level + 1}단계", 440, 264, 800, 40, 32, UIKit.Gold, TextAnchor.MiddleCenter);
                UIKit.Label(root, $"\"{after.letter.Replace('\n', ' ')}\"", 440, 308, 800, 32, 20, UIKit.Soft,
                    TextAnchor.MiddleCenter);

                UIKit.Label(root, $"짐 {before.ItemTotal}개 → {after.ItemTotal}개", 480, 356, 720, 34, 24);
                var entries = Dialogs.Ordered(after);
                float x = 480;
                float delay = 0.6f;
                foreach (var entry in entries)
                {
                    int old = 0;
                    foreach (var other in before.items)
                        if (other.item == entry.item) old = other.count;
                    int added = entry.count - old;
                    var group = UIKit.Group(root, "Item", x, 394, 68, 92);
                    UIKit.Panel(group, 0, 0, 64, 64, added > 0 ? "ui_orange" : "ui_slot", false);
                    UIKit.Icon(group, entry.item.sprite, 7, 7, 50, 50);
                    if (entry.count > 1) UIKit.Label(group, $"×{entry.count}", 0, 40, 62, 22, 16, null, TextAnchor.MiddleRight);
                    if (added > 0)
                    {
                        UIKit.Label(group, $"+{added}", 0, 66, 64, 24, 20, UIKit.Gold, TextAnchor.MiddleCenter);
                        popup.Reveal(group, delay);
                        delay += 0.08f;
                    }
                    x += 72;
                }

                UIKit.Label(root, "최대 보수", 480, 502, 200, 40, 24);
                var pay = UIKit.Label(root, "", 640, 500, 560, 44, 32, UIKit.Gold, TextAnchor.MiddleRight);
                popup.Count(pay, before.MaxPay(bonus), after.MaxPay(bonus), $"{before.MaxPay(bonus):N0}원 → {{0:N0}}원");
                UIKit.Label(root, "최대 평판", 480, 548, 200, 34, 24);
                UIKit.Label(root, $"+{ReputationRank.Max(before, level)} → +{ReputationRank.Max(after, level + 1)}", 640, 548, 560, 34, 24,
                    UIKit.Mint, TextAnchor.MiddleRight);

                float y = 592;
                foreach (var request in after.requests)
                {
                    if (Array.IndexOf(before.requests, request) >= 0) continue;
                    UIKit.Label(root, "새 요청", 480, y, 200, 32, 24, UIKit.Gold);
                    UIKit.Label(root, RequestEvaluator.Text(request), 640, y, 560, 32, 24, null, TextAnchor.MiddleRight);
                    y += 36;
                }
                var hazards = new List<HazardData>();
                foreach (var e in after.timeline)
                    if (!hazards.Contains(e.hazard) && !Array.Exists(before.timeline, old => old.hazard == e.hazard)) hazards.Add(e.hazard);
                if (hazards.Count > 0)
                {
                    var names = hazards.ConvertAll(h => h.displayName);
                    UIKit.Label(root, "새 위험", 480, y, 200, 32, 24, UIKit.Gold);
                    UIKit.Label(root, string.Join(", ", names), 640, y, 560, 32, 24, null, TextAnchor.MiddleRight);
                    y += 36;
                }
                bool vehicle = after.minVehicle != before.minVehicle;
                if (vehicle)
                {
                    UIKit.Label(root, "필요 탈것", 480, y, 200, 32, 24, UIKit.Gold);
                    UIKit.Label(root, $"{db.Vehicle(after.minVehicle).displayName} 이상", 640, y, 560, 32, 24, null, TextAnchor.MiddleRight);
                }
                popup.Fit(vehicle ? y + 32 : y - 4);
            };
        }

        // 탈것 구매 결과
        public static Action<Transform> Vehicle(VehicleData before, VehicleData after)
        {
            return canvas =>
            {
                var popup = Open(canvas, "새 탈것", out var root);
                UIKit.Icon(root, before.IsCart ? Art.Get("shop_cart") : before.icon, 520, 196, 224, 140);
                UIKit.Label(root, "→", 790, 240, 100, 56, 48, UIKit.Gold, TextAnchor.MiddleCenter);
                var icon = UIKit.Icon(root, after.icon, 960, 186, 200, 160);
                popup.Reveal(icon.rectTransform, 0.5f);
                UIKit.Label(root, $"{before.displayName} → {after.displayName}", 440, 356, 800, 44, 32, null, TextAnchor.MiddleCenter);
                popup.Change(root, 410, "짐칸 폭", $"{before.bedWidth:0.#}칸", $"{after.bedWidth:0.#}칸");
                if (before.IsCart) popup.Change(root, 458, "달리는 속도", "느림", "빠름");
                popup.Fit(before.IsCart ? 498 : 450);
            };
        }

        // 장비 구매 결과
        public static Action<Transform> Gear(UpgradeData upgrade, int count)
        {
            return canvas =>
            {
                var b = GameDatabase.Instance.balance;
                var popup = Open(canvas, "장비 구매", out var root);
                var icon = UIKit.Icon(root, upgrade.icon, 780, 186, 120, 120);
                popup.Reveal(icon.rectTransform, 0.35f);
                UIKit.Label(root, upgrade.displayName, 440, 318, 800, 48, 48, null, TextAnchor.MiddleCenter);
                float end = 444;
                switch (upgrade.type)
                {
                    case UpgradeType.Strap: popup.Change(root, 404, "끈", $"{count}개", $"{count + 1}개"); break;
                    case UpgradeType.Slow: popup.Change(root, 404, "감속", $"{count}회", $"{count + 1}회"); break;
                    case UpgradeType.Navigation: popup.Change(root, 404, "경로 위험 표시", "없음", "표시"); break;
                    case UpgradeType.Gloves: popup.Change(root, 404, "손힘 소모", "100%", $"{b.gloveDrain * 100f:0}%"); break;
                    case UpgradeType.Speed:
                        popup.Change(root, 404, "최대 배속", $"x{count + 1}", $"x{count + 2}");
                        break;
                    case UpgradeType.Mat: popup.Change(root, 404, "짐칸 바닥 마찰", "100%", $"{b.matFriction / b.bedFriction * 100f:0}%"); break;
                    default:
                        popup.Change(root, 392, "충격 한계", "100%", $"{b.paddingImpact * 100f:0}%");
                        popup.Change(root, 438, "눌림 한계", "100%", $"{b.paddingCrush * 100f:0}%");
                        end = 478;
                        break;
                }
                popup.Fit(end);
            };
        }

        static UpgradePopup Open(Transform canvas, string title, out RectTransform root)
        {
            var shade = Dialogs.Shade(canvas, "Upgrade", 0.6f);
            var popup = shade.gameObject.AddComponent<UpgradePopup>();
            root = UIKit.Group(shade, "Window");
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = new Vector2(ScreenLayout.UiWidth / 2f, -ScreenLayout.UiHeight / 2f);
            popup.window = root;
            popup.panel = UIKit.Panel(root, 440, 70, 800, 804).rectTransform;
            UIKit.Label(root, title, 440, 96, 800, 64, 48, UIKit.Gold, TextAnchor.MiddleCenter);
            void Close() => BoardDialogs.Close(shade.gameObject);
            var button = UIKit.Button(root, "확인", 720, 776, 240, 70, Close, "ui_green", 32);
            button.name = "UpgradeOk";
            popup.ok = (RectTransform)button.transform;
            EscClose.Add(shade, Close, Close);
            for (int i = 0; i < 26; i++)
            {
                var star = UIKit.Icon(shade, Art.Get("icon_star"), 820, 108, 34, 34).rectTransform;
                float angle = i * Mathf.PI * 2f / 26f;
                var direction = new Vector2(Mathf.Cos(angle) * 1.7f, Mathf.Sin(angle));
                popup.sparks.Add((star, direction * (i % 2 == 0 ? 520f : 360f)));
            }
            popup.window.localScale = Vector3.one * 0.5f;
            return popup;
        }

        // 내용 끝에 맞춰 창 크기를 줄이고 화면 가운데에 두기
        void Fit(float contentEnd)
        {
            float top = 70f, height = contentEnd + 54f;
            panel.sizeDelta = new Vector2(800f, height);
            ok.anchoredPosition = new Vector2(720f, -(contentEnd + 24f));
            float center = top + height / 2f;
            window.pivot = new Vector2(0.5f, 1f - center / ScreenLayout.UiHeight);
            window.anchoredPosition = new Vector2(ScreenLayout.UiWidth / 2f, -ScreenLayout.UiHeight / 2f);
            foreach (var (spark, _) in sparks)
                spark.anchoredPosition = new Vector2(ScreenLayout.UiWidth / 2f - 17f, -(ScreenLayout.UiHeight / 2f - 17f));
        }

        void Change(Transform root, float y, string name, string before, string after)
        {
            UIKit.Label(root, name, 565, y, 260, 40, 32);
            UIKit.Label(root, before, 805, y, 160, 40, 32, UIKit.Soft, TextAnchor.MiddleRight);
            UIKit.Label(root, "→", 975, y, 60, 40, 32, UIKit.Gold, TextAnchor.MiddleCenter);
            var label = UIKit.Label(root, after, 1045, y, 160, 40, 32, UIKit.Mint);
            Reveal(label.rectTransform, 0.6f);
        }

        // 바뀐 항목을 차례로 강조
        void Reveal(RectTransform rt, float delay)
        {
            var size = rt.sizeDelta;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += new Vector2(size.x / 2f, -size.y / 2f);
            rt.localScale = Vector3.zero;
            reveals.Add((rt, delay));
        }

        void Count(Text label, int start, int end, string text)
        {
            counter = label;
            from = start;
            to = end;
            format = text;
            counter.text = string.Format(format, from);
        }

        static float Pop(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * (2.7f * t + 1.7f);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += dt;
            window.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, Pop(time / PopTime));
            foreach (var (rt, delay) in reveals)
            {
                float t = (time - delay) / 0.35f;
                rt.localScale = Vector3.one * (t <= 0f ? 0f : Pop(t));
            }
            if (counter != null)
            {
                float t = Mathf.SmoothStep(0f, 1f, (time - 0.5f) / CountTime);
                counter.text = string.Format(format, Mathf.RoundToInt(Mathf.Lerp(from, to, t)));
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var (spark, velocity) = sparks[i];
                spark.anchoredPosition += velocity * (dt * Mathf.Max(0f, 1f - time));
                var image = spark.GetComponent<Image>();
                image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1.4f - time));
                if (time < 1.4f) continue;
                Destroy(spark.gameObject);
                sparks.RemoveAt(i);
            }
        }
    }
}
