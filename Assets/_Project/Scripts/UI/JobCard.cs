using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead
{
    // 의뢰 목록의 카드 한 장: 틀은 씬에 배치되어 있고 값만 채움
    public class JobCard : MonoBehaviour
    {
        public int number;
        public Image highlight;
        public Button button;
        public Text numberText, titleText, levelText, payText, reputationText, requestText, vehicleText, selectText, lockText;
        public Image[] levelBars, stars;
        public RectTransform slots;
        public GameObject lockLayer;

        static readonly Color Empty = new Color(0.15f, 0.18f, 0.22f);

        public void Refresh(GameDatabase db, OrderData order, int mark)
        {
            string locked = Career.Locked(order);
            var plan = Career.Plan(order);
            int level = Career.Level(order);
            var contract = new Contract(order, level, Mathf.Max(0, mark));

            highlight.gameObject.SetActive(mark >= 0);
            highlight.color = contract.Color;
            button.interactable = locked == null;
            titleText.text = order.title;
            for (int i = 0; i < levelBars.Length; i++) levelBars[i].color = i < level ? UIKit.Gold : Empty;
            levelText.text = $"{level}단계";

            for (int i = slots.childCount - 1; i >= 0; i--)
            {
                slots.GetChild(i).gameObject.SetActive(false);
                Destroy(slots.GetChild(i).gameObject);
            }
            int k = 0;
            foreach (var entry in Dialogs.Ordered(plan))
            {
                float ix = 18 + (k % 4) * 69;
                float iy = 326 + (k / 4) * 68;
                UIKit.Panel(slots, ix, iy, 63, 62, plan.RequiredCount(entry.item) > 0 ? "ui_card_need" : "ui_slot", false);
                UIKit.Icon(slots, entry.item.sprite, ix + 7, iy + 7, 49, 48);
                if (entry.count > 1) UIKit.Label(slots, $"×{entry.count}", ix, iy + 38, 61, 22, 16, null, TextAnchor.MiddleRight);
                k++;
            }

            payText.text = $"{plan.MaxPay(db.balance.requestBonus):N0}원";
            reputationText.text = $"+{ReputationRank.Max(plan, level)}";
            requestText.text = $"{plan.requests.Length}개";
            vehicleText.text = $"{db.Vehicle(plan.minVehicle).displayName} 이상";
            int starCount = SaveService.LoadStars(order.number);
            for (int s = 0; s < stars.Length; s++) stars[s].sprite = Art.Get(s < starCount ? "icon_star" : "icon_star_empty");

            selectText.gameObject.SetActive(mark >= 0);
            selectText.text = $"{contract.Mark} 선택";
            selectText.color = contract.Color;
            lockLayer.SetActive(locked != null);
            if (locked != null) lockText.text = locked;
        }
    }
}
