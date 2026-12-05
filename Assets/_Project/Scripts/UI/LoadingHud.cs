using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    public class LoadingHud
    {
        class Card
        {
            public Contract Owner;
            public ItemCount Entry;
            public bool Required;
            public Image Back, Mark;
            public Text Count;
            public RectTransform View;
        }

        class Slot
        {
            public Contract Owner;
            public ItemData Data;
            public Image Back, Icon;
            public Text Count;
            public RectTransform View;
            public CanvasGroup Glow;
        }

        readonly GameFlow flow;
        readonly RectTransform root;
        RectTransform pages;
        int tab = -1;
        readonly List<Card> cards = new List<Card>();
        readonly List<Slot> slots = new List<Slot>();
        readonly List<(Contract owner, RequestType type, Image mark)> requests = new List<(Contract, RequestType, Image)>();
        readonly List<(Contract owner, Image mark)> loaded = new List<(Contract, Image)>();
        Text weightText, revenueText, strapText, tipName, tipPrice;
        RectTransform tip;
        Image weightBar;
        float refreshTimer;

        public LoadingHud(GameFlow flow, Transform canvas)
        {
            this.flow = flow;
            root = flow.loadingRoot != null ? flow.loadingRoot : UIKit.Group(canvas, "LoadingHud");
            // 씬에 배치되어 있지 않으면 같은 구성을 코드로 만듦
            if (root.Find("Right") == null) BuildStatic(root);
            root.gameObject.SetActive(true);
            BuildRight();
            BuildPages();
            BuildTip();
        }

        static void Noop() { }

        // 씬에 미리 배치하는 고정 구성(오른쪽 열과 창고 틀)
        public static void BuildStatic(Transform root)
        {
            UIKit.Panel(root, 18, 752, 1180, 176).name = "WarehouseFrame";
            var right = UIKit.Group(root, "Right");
            UIKit.Panel(right, 1426, 16, 236, 100).name = "LoadPanel";
            UIKit.Label(right, "적재", 1446, 28, 120, 30, 24).name = "LoadTitle";
            UIKit.Label(right, "", 1520, 28, 122, 30, 24, UIKit.Soft, TextAnchor.MiddleRight).name = "Weight";
            UIKit.Bar(right, 1446, 76, 196, 18, UIKit.Mint).name = "WeightBar";
            UIKit.Panel(right, 1426, 128, 236, 108).name = "RevenuePanel";
            UIKit.Label(right, "예상 수익", 1446, 140, 200, 30, 20, UIKit.Soft).name = "RevenueTitle";
            UIKit.Label(right, "", 1446, 178, 196, 42, 32, UIKit.Gold, TextAnchor.MiddleRight).name = "Revenue";
            UIKit.Panel(right, 1426, 248, 236, 150).name = "RoutePanel";
            UIKit.Label(right, "경로", 1484, 260, 160, 30, 24).name = "RouteTitle";
            UIKit.Panel(right, 1426, 410, 236, 64, "ui_slot", false).name = "SlowPanel";
            UIKit.Icon(right, Art.Get("icon_slow"), 1440, 422, 40, 40).name = "SlowIcon";
            UIKit.Label(right, "", 1492, 422, 160, 40, 24).name = "SlowText";
            UIKit.Button(right, "?", 1350, 16, 60, 60, Noop, "ui_gray", 32).name = "Help";
            UIKit.Button(right, "초기화", 1426, 664, 236, 74, Noop, "ui_gray", 32).name = "Reset";
            UIKit.Button(right, "출발", 1426, 752, 236, 176, Noop, "ui_green", 48).name = "Depart";
            var strap = UIKit.Button(right, "", 1212, 752, 202, 176, Noop, "ui_orange");
            strap.name = "Strap";
            UIKit.Label(strap.transform, "끈", 0, 12, 202, 36, 32, null, TextAnchor.MiddleCenter).name = "StrapTitle";
            UIKit.Icon(strap.transform, Art.Get("icon_strap"), 60, 54, 82, 66).name = "StrapIcon";
            UIKit.Label(strap.transform, "", 0, 126, 202, 36, 32, null, TextAnchor.MiddleCenter).name = "StrapText";
        }

        void BuildTip()
        {
            tip = UIKit.Group(root, "PriceTip", 0, 0, 330, 80);
            UIKit.Panel(tip, 0, 0, 330, 80, "ui_panel", false);
            tipName = UIKit.Label(tip, "", 16, 8, 300, 32, 24);
            tipPrice = UIKit.Label(tip, "", 16, 42, 300, 28, 20, UIKit.Gold);
            tip.gameObject.SetActive(false);
        }

        // 마우스를 올린 짐의 가격 표시
        void TickTip()
        {
            var pointer = GameInput.Pointer;
            Contract owner = null;
            ItemData data = null;
            bool Within(RectTransform rect) => RectTransformUtility.RectangleContainsScreenPoint(rect, pointer, null);
            bool Over(Image image, RectTransform view) => (view == null || Within(view)) && Within(image.rectTransform);
            if (!flow.TutorialOpen && flow.Loading.Carried == null)
            {
                foreach (var slot in slots)
                    if (Over(slot.Back, slot.View)) (owner, data) = (slot.Owner, slot.Data);
                foreach (var card in cards)
                    if (Over(card.Back, card.View)) (owner, data) = (card.Owner, card.Entry.item);
                if (data == null && !GameInput.OverUI)
                    foreach (var col in Physics2D.OverlapPointAll(GameInput.World))
                    {
                        var item = col.GetComponent<CargoItem>();
                        if (item != null) (owner, data) = (item.Owner, item.Data);
                    }
            }
            tip.gameObject.SetActive(data != null);
            if (data == null) return;

            int need = owner.Plan.RequiredCount(data);
            int total = 0;
            foreach (var entry in owner.Plan.items)
                if (entry.item == data) total = entry.count;
            tipName.text = data.displayName;
            tipPrice.text = need == 0 ? $"추가 요금 {data.price:N0}원"
                : total > need ? $"필수 {need}개 초과분 개당 {data.price:N0}원" : "필수 짐 (운송비 포함)";
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pointer, null, out var local);
            tip.anchoredPosition = new Vector2(Mathf.Clamp(local.x + 18f, 0f, ScreenLayout.UiWidth - 330f),
                Mathf.Min(0f, local.y + 96f));
        }

        bool Tabbed => flow.Contracts.Count > 2;

        // 탭이 있을 때 -1은 전체 보기
        bool Single => Tabbed && tab >= 0;

        List<Contract> Visible => Single ? new List<Contract> { flow.Contracts[tab] } : flow.Contracts;

        bool CarryingNow() => flow.Loading != null && flow.Loading.Carried != null;

        // 의뢰서와 창고 구성
        void BuildPages()
        {
            if (pages != null)
            {
                pages.gameObject.SetActive(false);
                Object.Destroy(pages.gameObject);
            }
            cards.Clear();
            slots.Clear();
            requests.Clear();
            loaded.Clear();
            pages = UIKit.Group(root, "Pages");
            var frame = root.Find("WarehouseFrame");
            pages.SetSiblingIndex(frame != null ? frame.GetSiblingIndex() + 1 : 0);
            BuildSheet();
            BuildWarehouse();
            Refresh();
        }

        void BuildTabs()
        {
            if (tab < 0) UIKit.Box(pages, 41, 67, 60, 56, UIKit.Gold);
            var all = UIKit.Button(pages, "전체", 44, 70, 54, 50, () => { tab = -1; BuildPages(); },
                tab < 0 ? "ui_slot" : "ui_gray", 24);
            all.name = "TabAll";
            for (int i = 0; i < flow.Contracts.Count; i++)
            {
                var contract = flow.Contracts[i];
                int index = i;
                float x = 104 + i * 49;
                if (i == tab) UIKit.Box(pages, x - 3, 67, 53, 56, contract.Color);
                var button = UIKit.Button(pages, "", x, 70, 47, 50, () => { tab = index; BuildPages(); },
                    i == tab ? "ui_slot" : "ui_gray");
                button.name = $"Tab{i}";
                UIKit.Box(button.transform, 6, 38, 35, 6, contract.Color);
                UIKit.Label(button.transform, contract.Mark, 0, 4, 47, 34, 30, null, TextAnchor.MiddleCenter);
                var done = Paper.CheckBox(pages, x + 27, 100, 22, RequestState.Met);
                loaded.Add((contract, done));
            }
        }

        // 의뢰서 첫 줄의 시작 높이(종이 모서리 접힌 곳과 겹치지 않도록)
        const float SheetStart = 20f;

        static float SheetHeight(List<Contract> shown)
        {
            float y = SheetStart;
            foreach (var contract in shown)
                y += 50 + (contract.Plan.items.Length + 4) / 5 * 64 + 8 + contract.Plan.requests.Length * 36 + 26;
            return y;
        }

        void BuildSheet()
        {
            Paper.Sheet(pages, 14, 12, 366, 730);
            float top = 56;
            if (Tabbed)
            {
                BuildTabs();
                top = 134;
            }
            // 의뢰가 많아도 휠로 넘겨 보도록 스크롤 영역에 구성
            var shown = Visible;
            var host = UIKit.Scroll(pages, "SheetScroll", 0, top, 394, 724 - top, SheetHeight(shown), CarryingNow,
                368, new Color(0.45f, 0.34f, 0.3f, 0.9f));
            var view = (RectTransform)host.parent;
            float y = SheetStart;
            foreach (var contract in shown)
            {
                var plan = contract.Plan;
                UIKit.Box(host, 44, y + 5, 10, 24, contract.Color);
                UIKit.Label(host, contract.Title, 64, y, 220, 34, 24, Paper.Title);
                UIKit.Label(host, $"{contract.Level}단계", 250, y, 100, 34, 20, Paper.Faded, TextAnchor.MiddleRight);
                Paper.Rule(host, 44, y + 38, 306);
                y += 50;

                int i = 0;
                foreach (var entry in Dialogs.Ordered(plan))
                {
                    float x = 44 + (i % 5) * 62;
                    float cy = y + (i / 5) * 64;
                    var card = new Card { Owner = contract, Entry = entry, View = view, Required = plan.RequiredCount(entry.item) > 0 };
                    card.Back = UIKit.Panel(host, x, cy, 58, 56, card.Required ? "ui_card_need" : "ui_card", false);
                    UIKit.CenteredIcon(host, entry.item.sprite, x + 7, cy + 6, 44, 42);
                    card.Count = UIKit.Label(host, "", x, cy + 34, 56, 22, 16, UIKit.Ink, TextAnchor.MiddleRight);
                    card.Mark = Paper.CheckBox(host, x - 4, cy + 32, 28, RequestState.Met);
                    cards.Add(card);
                    i++;
                }
                y += ((i + 4) / 5) * 64 + 8;

                foreach (var request in plan.requests)
                {
                    var mark = Paper.CheckBox(host, 44, y, 30, RequestState.Pending);
                    UIKit.Label(host, RequestEvaluator.Text(request), 82, y, 276, 30, 20, UIKit.Ink);
                    requests.Add((contract, request, mark));
                    y += 36;
                }
                y += 26;
            }
        }

        // 씬의 요소를 찾아 잇고, 의뢰마다 달라지는 부분만 만듦
        void BuildRight()
        {
            weightText = UIKit.Get<Text>(root, "Right/Weight");
            weightBar = UIKit.Get<Image>(root, "Right/WeightBar");
            revenueText = UIKit.Get<Text>(root, "Right/Revenue");
            strapText = UIKit.Get<Text>(root, "Right/Strap/StrapText");
            var strapButton = UIKit.Get<Button>(root, "Right/Strap");
            strapButton.GetComponent<Image>().sprite = Art.Get(flow.Straps.Limit > 0 ? "ui_orange" : "ui_gray");
            UIKit.Wire(UIKit.Get<Button>(root, "Right/Help"), flow.ShowHelp);
            UIKit.Wire(UIKit.Get<Button>(root, "Right/Reset"), () => flow.Loading.ResetAll());
            UIKit.Wire(UIKit.Get<Button>(root, "Right/Depart"), flow.Depart);
            UIKit.Wire(strapButton, () => flow.Loading.ToggleStrapMode());

            int slows = flow.Loadout.Slows;
            UIKit.Get<Text>(root, "Right/SlowText").text = slows > 0 ? $"감속 {slows}회" : "감속 없음";

            bool navigation = flow.Loadout.Navigation;
            var route = UIKit.Group(root, "Route");
            Paper.NavBadge(route, 1438, 256, 42, navigation);
            if (!navigation) return;
            var counts = new Dictionary<Sprite, int>();
            foreach (var contract in flow.Contracts)
                foreach (var e in contract.Plan.timeline)
                {
                    counts.TryGetValue(e.hazard.icon, out int n);
                    counts[e.hazard.icon] = n + 1;
                }
            int k = 0;
            foreach (var pair in counts)
            {
                float x = 1442 + (k % 3) * 74;
                float y = 296 + (k / 3) * 50;
                UIKit.Icon(route, pair.Key, x, y, 36, 36);
                UIKit.Label(route, "×" + pair.Value, x + 38, y + 4, 40, 30, 20);
                k++;
            }
        }

        void BuildWarehouse()
        {
            var shown = Visible;
            bool two = shown.Count > 1;
            if (!two) UIKit.Label(pages, Single ? $"창고 {shown[0].Mark}" : "창고", 44, 764, 220, 34, 24);
            // 의뢰가 3건 이상이면 창고도 휠로 넘겨 봄
            RectTransform host = pages, view = null;
            float shift = 0f;
            if (shown.Count > 2)
            {
                shift = 758f;
                host = UIKit.Scroll(pages, "WarehouseScroll", 0, shift, 1198, 164, shown.Count * 80 + 8, CarryingNow,
                    1186, new Color(0.78f, 0.86f, 0.9f, 0.8f));
                view = (RectTransform)host.parent;
            }
            for (int c = 0; c < shown.Count; c++)
            {
                var contract = shown[c];
                var entries = Dialogs.Ordered(contract.Plan);
                int n = entries.Count;
                float left = two ? 82 : 36;
                float width = Mathf.Min(two ? 108f : 130f, (1182f - left - (n - 1) * 6f) / n);
                float top = (two ? 764 + c * 80 : 802) - shift;
                float height = two ? 72 : 116;
                if (two)
                {
                    UIKit.Box(host, 34, top + 4, 10, height - 8, contract.Color);
                    UIKit.Label(host, contract.Mark, 48, top, 36, height, 32, null, TextAnchor.MiddleLeft);
                }
                for (int i = 0; i < n; i++)
                {
                    var data = entries[i].item;
                    float x = left + i * (width + 6f);
                    var slot = new Slot { Owner = contract, Data = data, View = view };
                    slot.Back = UIKit.Panel(host, x, top, width, height, "ui_slot");
                    if (two)
                    {
                        slot.Icon = UIKit.CenteredIcon(host, data.sprite, x + 8, top + 8, width - 38, height - 16);
                        slot.Count = UIKit.Label(host, "", x, top + height - 28, width - 6, 24, 16, UIKit.Mint, TextAnchor.MiddleRight);
                    }
                    else
                    {
                        slot.Icon = UIKit.CenteredIcon(host, data.sprite, x + 10, top + 4, width - 20, 62);
                        UIKit.Label(host, data.displayName, x - 4, top + 66, width + 8, 24, width >= 100 ? 20 : 16, null, TextAnchor.MiddleCenter);
                        slot.Count = UIKit.Label(host, "", x, top + 90, width, 22, 20, UIKit.Mint, TextAnchor.MiddleCenter);
                    }
                    // 그림과 글자 위에 그려야 이름표가 가려지지 않음
                    if (contract.Plan.RequiredCount(data) > 0) slot.Glow = BuildRequiredMark(host, x, top, width, height);
                    var owner = contract;
                    slot.Back.gameObject.name = $"Slot{contract.Index}_{data.id}";
                    slot.Back.gameObject.AddComponent<PressHandler>().Pressed = () => flow.Loading.BeginFromYard(owner, data);
                    slots.Add(slot);
                }
            }

        }

        // 꼭 실어야 하는 짐: 칸에 은은한 금빛 테두리를 두르고 주황색 '필수' 이름표를 붙임(그림 위에 겹쳐 그림)
        static CanvasGroup BuildRequiredMark(Transform host, float x, float y, float width, float height)
        {
            var frame = UIKit.Group(host, "Required", x, y, width, height);
            var edge = new Color(1f, 0.82f, 0.32f, 1f);
            UIKit.Box(frame, 0, 0, width, 4, edge);
            UIKit.Box(frame, 0, height - 4, width, 4, edge);
            UIKit.Box(frame, 0, 0, 4, height, edge);
            UIKit.Box(frame, width - 4, 0, 4, height, edge);
            // 오른쪽 위 모서리 안쪽
            float tagX = width - 40;
            float tagY = 4;
            var tag = UIKit.Panel(frame, tagX, tagY, 36, 20, "ui_orange", false);
            UIKit.Label(tag.transform, "필수", 0, 0, 36, 20, 16, UIKit.Cream, TextAnchor.MiddleCenter);
            return frame.gameObject.AddComponent<CanvasGroup>();
        }

        public void Tick(float dt)
        {
            TickTip();
            refreshTimer -= dt;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.15f;
            Refresh();
        }

        public void Refresh()
        {
            var items = flow.Items;
            var loading = flow.Loading;
            if (loading == null) return;

            foreach (var slot in slots)
            {
                int left = loading.YardCount(slot.Owner, slot.Data);
                slot.Count.text = left > 0 ? $"×{left}" : "완료";
                slot.Icon.color = left > 0 ? Color.white : new Color(1f, 1f, 1f, 0.25f);
                slot.Back.color = left > 0 ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            }
            var placed = items.FindAll(i => i != loading.Carried);
            int Have(Contract owner, ItemData data) => placed.FindAll(i => i.Owner == owner && i.Data == data).Count;
            // 필수 짐을 다 실으면 강조 해제
            foreach (var slot in slots)
                if (slot.Glow != null) slot.Glow.gameObject.SetActive(Have(slot.Owner, slot.Data) < slot.Owner.Plan.RequiredCount(slot.Data));
            int revenue = 0;
            foreach (var contract in flow.Contracts)
            {
                revenue += contract.Plan.fee;
                foreach (var entry in contract.Plan.items)
                    revenue += Mathf.Max(0, Have(contract, entry.item) - contract.Plan.RequiredCount(entry.item)) * entry.item.price;
            }
            foreach (var (owner, mark) in loaded)
                mark.enabled = System.Array.TrueForAll(owner.Plan.requiredItems, need => Have(owner, need.item) >= need.count);
            foreach (var card in cards)
            {
                int have = Have(card.Owner, card.Entry.item);
                int need = card.Owner.Plan.RequiredCount(card.Entry.item);
                card.Count.text = card.Entry.count > 1 ? $"{have}/{card.Entry.count}" : "";
                card.Mark.enabled = have >= (card.Required ? need : card.Entry.count);
                if (!card.Required) card.Back.sprite = Art.Get(have > 0 ? "ui_card_on" : "ui_card");
            }
            foreach (var (owner, type, mark) in requests)
                Paper.Set(mark, RequestEvaluator.LoadingState(type, owner, placed));

            int total = 0;
            foreach (var contract in flow.Contracts) total += contract.Plan.ItemTotal;
            UIKit.SetBar(weightBar, 196f, (float)items.Count / total);
            weightText.text = $"{items.Count}/{total}";
            revenueText.text = $"{revenue:N0}원";
            int limit = flow.Straps.Limit;
            strapText.text = limit == 0 ? "없음" : loading.StrapMode ? "취소" : $"{limit - flow.Straps.Used}/{limit}";
        }

        // 씬에 둔 고정 구성은 남기고 이번 운행에서 만든 부분만 제거
        public void Destroy()
        {
            foreach (var name in new[] { "Pages", "Route", "PriceTip" })
            {
                var part = root.Find(name);
                if (part == null) continue;
                part.gameObject.SetActive(false);
                Object.Destroy(part.gameObject);
            }
            if (flow.loadingRoot != null) root.gameObject.SetActive(false);
            else Object.Destroy(root.gameObject);
        }
    }
}
