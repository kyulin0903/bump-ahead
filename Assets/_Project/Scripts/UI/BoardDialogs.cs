using System;
using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    public static class BoardDialogs
    {
        public static GameObject Scene(Transform canvas, string art, string text, string button, Action onClick) =>
            Scene(canvas, art, text, (button, "ui_green", onClick));

        static GameObject Scene(Transform canvas, string art, string text,
            params (string label, string sprite, Action click)[] buttons)
        {
            var root = Dialogs.Shade(canvas, "Scene", 0.85f);
            UIKit.Panel(root, 392, 32, 896, 880);
            UIKit.Icon(root, Art.Get(art), 420, 58, 840, 474);
            UIKit.Label(root, text, 420, 566, 840, 170, 32, null, TextAnchor.MiddleCenter);
            float width = buttons.Length > 1 ? 250f : 300f;
            float x = 840f - (buttons.Length * width + (buttons.Length - 1) * 24f) / 2f;
            foreach (var (label, sprite, click) in buttons)
            {
                UIKit.Button(root, label, x, 794, width, 80, () =>
                {
                    Close(root.gameObject);
                    click();
                }, sprite, 32);
                x += width + 24f;
            }
            return root.gameObject;
        }

        public static void Intro(Transform canvas, int page, Action done)
        {
            var b = GameDatabase.Instance.balance;
            if (page == 0)
                Scene(canvas, "cut_hospital", "병원에서 또 고지서가 왔습니다.\n아내: \"너무 무리하지 마요.\"", "다음",
                    () => Intro(canvas, 1, done));
            else if (page == 1)
                Scene(canvas, "cut_shop", $"지갑에는 0원뿐입니다.\n고물상: \"손수레는 {b.startDebt:N0}원. 벌어서 갚게.\"", "다음",
                    () => Intro(canvas, 2, done));
            else
                Scene(canvas, "cut_shop", $"이제부터 이 수레가 일터입니다.\n첫 목표: 빚 {b.startDebt:N0}원 갚기", "외상으로 받기", () =>
                {
                    Career.SignDebt();
                    Sfx.Play(Sound.Strap);
                    done();
                });
        }

        public static void DebtCleared(Transform canvas, Action done)
        {
            var root = Scene(canvas, "cut_hospital",
                $"빚을 모두 갚았습니다. 상점이 열렸습니다.\n다음 목표: 아내의 병원비 {GameDatabase.Instance.balance.hospitalBill:N0}원",
                "확인", done);
            Action ok = () =>
            {
                Close(root);
                done();
            };
            EscClose.Add(root.transform, ok, ok);
        }

        public static void Ending(Transform canvas, Action done)
        {
            var db = GameDatabase.Instance;
            var root = Scene(canvas, "cut_home", "병원비를 모두 냈습니다.\n아내: \"이제 같이 집에 가요.\"",
                ("계속 일하기", "ui_green", done),
                ("타이틀로", "ui_orange", () => UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.Title)),
                ("종료하기", "ui_gray", Dialogs.Quit)).transform;
            UIKit.Label(root, $"{ReputationRank.Title(Career.Reputation)} / 배송 {Career.Jobs}건 / 담당 기사 {db.playerName}",
                400, 748, 880, 32, 24, UIKit.Soft, TextAnchor.MiddleCenter);
            root.gameObject.AddComponent<FadeIn>();
        }

        delegate void BuyRow(float x, float y, string blocked, Func<bool> buy, Func<Action<Transform>> result);

        static bool orderTab;
        static bool guideOrders;

        public static GameObject Shop(Transform canvas, Action changed)
        {
            var db = GameDatabase.Instance;
            // 첫 방문 안내는 두 탭을 차례로 보여 주므로 안내 중에는 탭을 직접 바꾼다
            bool guide = PlayerPrefs.GetInt(Career.TutorialKey("shop"), 0) == 0;
            int step = guideOrders ? 1 : 0;
            if (guide) orderTab = guideOrders;
            guideOrders = false;
            var root = Dialogs.Shade(canvas, "Shop", 0.7f);
            UIKit.Panel(root, 330, 24, 1020, 896);
            UIKit.Label(root, "상점", 360, 40, 240, 60, 48, UIKit.Gold);
            UIKit.Label(root, $"보유 {Career.Money:N0}원", 900, 50, 420, 40, 32, null, TextAnchor.MiddleRight);

            void Reopen()
            {
                Close(root.gameObject);
                Shop(canvas, changed);
            }
            void Tab(string text, bool orders, float x)
            {
                UIKit.Button(root, text, x, 112, 475, 62, () => { orderTab = orders; Reopen(); },
                    orderTab == orders ? "ui_orange" : "ui_gray", 32);
            }
            Tab("탈것과 장비", false, 360);
            Tab("의뢰 단계", true, 845);

            // 구매 후 상점을 다시 열고 변경 사항 표시
            Transform buttonParent = root;
            void BuyButton(float x, float y, string blocked, Func<bool> buy, Func<Action<Transform>> result)
            {
                var button = UIKit.Button(buttonParent, blocked ?? "구매", x, y, 190, 56, () =>
                {
                    var show = result();
                    if (!buy()) return;
                    Sfx.Play(Sound.Success);
                    changed();
                    Reopen();
                    show(canvas);
                }, blocked == null ? "ui_green" : "ui_gray", blocked != null && blocked.Length > 6 ? 20 : 24);
                button.interactable = blocked == null;
            }

            if (orderTab) OrderRows(db, root, BuyButton);
            else
            {
                // 장비가 늘어도 휠로 넘겨 볼 수 있게 스크롤 영역에 배치
                int cards = db.upgrades.Length;
                foreach (var vehicle in db.vehicles) if (!vehicle.IsCart) cards++;
                var host = UIKit.Scroll(root, "GearScroll", 0, 188, 1680, 642, (cards + 1) / 2 * 162, null,
                    1334, new Color(0.78f, 0.86f, 0.9f, 0.8f));
                buttonParent = host;
                GearCards(db, host, BuyButton);
            }
            UIKit.Button(root, "닫기", 720, 842, 240, 62, () => Close(root.gameObject), "ui_orange", 32);
            EscClose.Add(root, () => Close(root.gameObject));
            if (guide) ShopGuide(root, step, changed);
            return root.gameObject;
        }

        // 상점 첫 방문 안내: 탈것과 장비 탭, 의뢰 단계 탭을 차례로 보여 줌
        static void ShopGuide(Transform shop, int step, Action changed)
        {
            var root = Dialogs.Shade(shop, "ShopGuide", 0.25f);
            float x = step == 0 ? 360f : 845f;
            UIKit.Box(root, x - 6, 106, 487, 6, UIKit.Gold);
            UIKit.Box(root, x - 6, 174, 487, 6, UIKit.Gold);
            UIKit.Box(root, x - 6, 106, 6, 74, UIKit.Gold);
            UIKit.Box(root, x + 475, 106, 6, 74, UIKit.Gold);
            UIKit.Panel(root, 440, 214, 800, 232, "ui_paper");
            string text = step == 0
                ? "'탈것과 장비'\n트럭으로 바꾸면 짐칸이 넓어지고,\n끈과 감속 같은 장비는 주행에 도움이 됩니다."
                : "'의뢰 단계'\n의뢰의 단계를 올리면 짐이 늘고 보수가 커집니다.\n더 많이 벌려면 이 탭에서 단계를 올립니다.";
            UIKit.Label(root, text, 470, 234, 740, 120, 28, UIKit.Ink, TextAnchor.MiddleCenter);
            void Done()
            {
                PlayerPrefs.SetInt(Career.TutorialKey("shop"), 1);
                PlayerPrefs.Save();
                Close(root.gameObject);
            }
            void Next()
            {
                guideOrders = true;
                Close(shop.gameObject);
                Shop(shop.parent, changed);
            }
            if (step == 0) UIKit.Button(root, "다음", 740, 364, 200, 60, Next, "ui_green", 32);
            else UIKit.Button(root, "확인", 740, 364, 200, 60, Done, "ui_green", 32);
            EscClose.Add(root, Done, step == 0 ? Next : Done);
        }

        // 적재 제한이 2건 이상이 되면 한 번 안내
        public static void MultiGuide(Transform canvas, Text startLabel, Action done)
        {
            var root = Dialogs.Shade(canvas, "MultiGuide", 0.25f);
            // 창고에서 적재 버튼 안의 '0/2' 부분만 감싸는 테두리
            // 글자 폭을 재서 자리를 정하므로 숫자가 두 자리가 되어도 맞음
            var generator = startLabel.cachedTextGeneratorForLayout;
            var settings = startLabel.GetGenerationSettings(Vector2.zero);
            float Width(string value) => generator.GetPreferredWidth(value, settings) / startLabel.pixelsPerUnit;
            string full = startLabel.text;
            float end = 840f + Width(full) / 2f + 8f;
            float start = end - Width(full.Substring(full.LastIndexOf(' ') + 1)) - 16f;
            UIKit.Box(root, start, 842, end - start, 4, UIKit.Gold);
            UIKit.Box(root, start, 890, end - start, 4, UIKit.Gold);
            UIKit.Box(root, start, 842, 4, 52, UIKit.Gold);
            UIKit.Box(root, end - 4, 842, 4, 52, UIKit.Gold);
            UIKit.Panel(root, 440, 300, 800, 232, "ui_paper");
            string text = Array.Find(GameDatabase.Instance.tutorials, page => page.key == "multi").text;
            UIKit.Label(root, text, 470, 320, 740, 120, 32, UIKit.Ink, TextAnchor.MiddleCenter);
            void Done()
            {
                PlayerPrefs.SetInt(Career.TutorialKey("multi"), 1);
                PlayerPrefs.Save();
                Close(root.gameObject);
                done();
            }
            UIKit.Button(root, "확인", 740, 450, 200, 60, Done, "ui_green", 32);
            EscClose.Add(root, Done, Done);
        }

        static void GearCards(GameDatabase db, Transform root, BuyRow buyButton)
        {
            int n = 0;
            void Card(Sprite icon, string name, string description, int price, string blocked, Func<bool> buy,
                Func<Action<Transform>> result)
            {
                float x = 360 + (n % 2) * 485;
                float y = (n / 2) * 162;
                UIKit.Panel(root, x, y, 475, 152, "ui_slot", false);
                UIKit.Icon(root, icon, x + 14, y + 14, 90, 72);
                UIKit.Label(root, name, x + 118, y + 12, 350, 36, 32);
                UIKit.Label(root, description, x + 118, y + 50, 340, 46, 20, UIKit.Soft);
                UIKit.Label(root, $"{price:N0}원", x + 20, y + 100, 220, 40, 32, UIKit.Gold);
                buyButton(x + 270, y + 88, blocked, buy, result);
                n++;
            }
            foreach (var vehicle in db.vehicles)
            {
                if (vehicle.IsCart) continue;
                var v = vehicle;
                Card(v.icon, v.displayName, v.description, v.price, Career.Blocked(v), () => Career.Buy(v),
                    () => UpgradePopup.Vehicle(db.Vehicle(Career.Vehicle), v));
            }
            foreach (var upgrade in db.upgrades)
            {
                var u = upgrade;
                string name = u.max > 1 ? $"{u.displayName} ({Career.Count(u.type)}/{u.max})" : u.displayName;
                Card(u.icon, name, u.description, u.price, Career.Blocked(u), () => Career.Buy(u),
                    () => UpgradePopup.Gear(u, Career.Count(u.type)));
            }
        }

        static void OrderRows(GameDatabase db, Transform root, BuyRow buyButton)
        {
            float y = 188;
            int bonus = db.balance.requestBonus;
            foreach (var order in db.orders)
            {
                var o = order;
                int level = Career.Level(o);
                var now = o.Plan(level);
                bool top = level >= o.MaxLevel;
                var next = top ? now : o.Plan(level + 1);
                UIKit.Panel(root, 360, y, 960, 120, "ui_slot", false);
                UIKit.Label(root, $"{o.number}. {o.title}", 380, y + 12, 400, 36, 32);
                UIKit.Label(root, top ? $"{level}단계" : $"{level}단계 → {level + 1}단계", 780, y + 12, 330, 36, 24, UIKit.Gold);
                string detail = top
                    ? $"짐 {now.ItemTotal}개 / 최대 보수 {now.MaxPay(bonus):N0}원"
                    : $"짐 {now.ItemTotal} → {next.ItemTotal}개 / 보수 {now.MaxPay(bonus):N0} → {next.MaxPay(bonus):N0}원";
                UIKit.Label(root, detail, 380, y + 50, 700, 28, 20, UIKit.Soft);
                if (!top) UIKit.Label(root, $"{next.price:N0}원", 780, y + 70, 300, 40, 32, UIKit.Gold);
                buyButton(1114, y + 54, Career.Blocked(o), () => Career.Buy(o),
                    () => UpgradePopup.Order(o, Career.Level(o)));
                y += 130;
            }
        }

        public static void Close(GameObject dialog)
        {
            dialog.SetActive(false);
            UnityEngine.Object.Destroy(dialog);
        }
    }
}
