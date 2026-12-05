using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BumpAhead
{
    public class StageSelectScreen : MonoBehaviour
    {
        public RectTransform canvasRoot, board;
        public Text moneyText, vehicleText, goalTitle, goalValue, doneTitle, doneJobs, goalLabel;
        public GameObject goalGroup, doneGroup;
        public Image goalBar;
        public Button goalButton, startButton;
        public Text startLabel, rankTitle, rankValue, rankLimit;
        public Image rankBar;
        public JobCard[] cards;

        RectTransform canvas;
        TruckView truck;
        System.Action goalAction;

        void Awake()
        {
            Time.timeScale = 1f;
            if (!Career.Started) Career.NewGame();
            var cam = Camera.main;
            ScreenLayout.Apply(cam);
            GameInput.Camera = cam;
            canvas = canvasRoot;
            SceneNames.SelectedOrders.Clear();
            Build();
            if (Career.Signed) ShowStory();
            else BoardDialogs.Intro(canvas, 0, Build);
        }

        // 새 칭호와 편지 장면을 차례로 표시
        void ShowStory()
        {
            if (Career.TitleDue)
                StoryDialogs.Town(canvas, () =>
                {
                    Career.SeeTitle();
                    ShowStory();
                });
            else if (Career.MaxOrders >= 2 && PlayerPrefs.GetInt(Career.TutorialKey("multi"), 0) == 0)
                BoardDialogs.MultiGuide(canvas, startLabel, ShowStory);
            else if (Career.LetterDue)
                StoryDialogs.Letter(canvas, () =>
                {
                    Career.ReadLetter();
                    ShowStory();
                });
        }

        // 씬에 배치된 화면에 현재 기록을 채움
        void Build()
        {
            var db = GameDatabase.Instance;
            var vehicle = db.Vehicle(Career.Vehicle);
            if (truck == null || truck.Vehicle != vehicle)
            {
                if (truck != null)
                {
                    truck.gameObject.SetActive(false);
                    Destroy(truck.gameObject);
                }
                truck = TruckView.Create(transform, vehicle, "sky_noon");
                truck.ScrollSpeed = vehicle.speed * 0.5f;
            }
            var selected = SceneNames.SelectedOrders;
            selected.RemoveAll(n => Career.Locked(db.Order(n)) != null);
            if (selected.Count > Career.MaxOrders) selected.RemoveRange(Career.MaxOrders, selected.Count - Career.MaxOrders);

            RefreshHeader(db, vehicle);
            for (int i = 0; i < cards.Length; i++)
            {
                var order = db.orders[i];
                cards[i].Refresh(db, order, selected.IndexOf(order.number));
            }
            RefreshReputation();

            int count = selected.Count;
            startLabel.text = $"창고에서 적재  {count}/{Career.MaxOrders}";
            startButton.image.sprite = Art.Get(count > 0 ? "ui_green" : "ui_gray");
            startButton.interactable = count > 0;
        }

        void RefreshHeader(GameDatabase db, VehicleData vehicle)
        {
            moneyText.text = $"{Career.Money:N0}원";
            vehicleText.text = vehicle.displayName;
            var b = db.balance;
            goalGroup.SetActive(Career.Debt > 0 || !Career.HospitalPaid);
            doneGroup.SetActive(Career.Debt <= 0 && Career.HospitalPaid);
            goalButton.gameObject.SetActive(goalGroup.activeSelf);
            if (Career.Debt > 0)
            {
                goalTitle.text = "첫 목표  빚 갚기";
                goalValue.text = $"남은 빚 {Career.Debt:N0}원";
                goalBar.color = UIKit.Mint;
                UIKit.SetBar(goalBar, 552f, 1f - (float)Career.Debt / b.startDebt);
                SetAction("빚 갚기", Career.Money > 0, () =>
                {
                    int before = Career.Debt;
                    bool cleared = Career.Repay();
                    Sfx.Play(Sound.Rescue);
                    Build();
                    var note = UIKit.Panel(canvas, 710, 176, 340, 60, "ui_green", false);
                    UIKit.Label(note.transform, $"{before - Career.Debt:N0}원 상환", 0, 0, 340, 60, 32, null, TextAnchor.MiddleCenter);
                    note.gameObject.AddComponent<RiseText>();
                    if (cleared) BoardDialogs.DebtCleared(canvas, ShowStory);
                });
            }
            else if (!Career.HospitalPaid)
            {
                goalTitle.text = "최종 목표  아내의 병원비";
                goalValue.text = $"{Mathf.Min(Career.Money, b.hospitalBill):N0} / {b.hospitalBill:N0}원";
                goalBar.color = UIKit.Coral;
                UIKit.SetBar(goalBar, 552f, (float)Career.Money / b.hospitalBill);
                SetAction("병원비 내기", Career.CanPayHospital, () =>
                {
                    if (!Career.PayHospital()) return;
                    Sfx.Play(Sound.Success);
                    Build();
                    BoardDialogs.Ending(canvas, () => { });
                });
            }
            else
            {
                doneTitle.text = "병원비 완납";
                doneJobs.text = $"배송 {Career.Jobs}건";
            }
        }

        void SetAction(string text, bool enabled, System.Action onClick)
        {
            goalAction = onClick;
            goalLabel.text = text;
            goalButton.image.sprite = Art.Get(enabled ? "ui_green" : "ui_gray");
            goalButton.interactable = enabled;
        }

        void RefreshReputation()
        {
            int value = Career.Reputation;
            rankTitle.text = ReputationRank.Title(value);
            bool next = ReputationRank.TryNext(value, out int from, out int to);
            rankValue.text = next ? $"평판 {value} / {to}" : $"평판 {value}";
            rankLimit.text = $"적재 제한 {Career.MaxOrders}건";
            UIKit.SetBar(rankBar, 400f, next ? (float)(value - from) / (to - from) : 1f);
        }

        // 씬의 버튼에서 호출
        public void OnGoal()
        {
            Sfx.Play(Sound.Click);
            goalAction?.Invoke();
        }

        public void OnShop()
        {
            Sfx.Play(Sound.Click);
            BoardDialogs.Shop(canvas, Build);
        }

        public void OnTitle()
        {
            Sfx.Play(Sound.Click);
            SceneManager.LoadScene(SceneNames.Title);
        }

        public void OnQuit()
        {
            Sfx.Play(Sound.Click);
            Dialogs.Quit();
        }

        public void OnStart()
        {
            Sfx.Play(Sound.Click);
            SceneManager.LoadScene(SceneNames.Game);
        }

        public void Toggle(int number)
        {
            Sfx.Play(Sound.Click);
            var selected = SceneNames.SelectedOrders;
            if (!selected.Remove(number))
            {
                // 제한이 1건이면 선택을 교체
                if (Career.MaxOrders == 1) selected.Clear();
                if (selected.Count >= Career.MaxOrders)
                {
                    Sfx.Play(Sound.Fail);
                    return;
                }
                selected.Add(number);
            }
            Build();
        }
    }
}
