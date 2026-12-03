using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BumpAhead
{
    public class TitleScreen : MonoBehaviour
    {
        public RectTransform canvasRoot;
        public GameObject resumeGroup, startButton;
        public Text resumeInfo;

        void Awake()
        {
            Time.timeScale = 1f;
            var db = GameDatabase.Instance;
            var cam = Camera.main;
            ScreenLayout.Apply(cam);
            GameInput.Camera = cam;

            var truck = TruckView.Create(transform, db.Vehicle(Career.Started ? Career.Vehicle : VehicleType.Cart), "sky_morning");
            truck.ScrollSpeed = truck.Vehicle.speed * 0.6f;
            Decorate(db, truck);

            // 화면 구성은 씬에 배치되어 있고, 저장 기록에 따라 켜고 끄기만 함
            resumeGroup.SetActive(Career.Started);
            startButton.SetActive(!Career.Started);
            resumeInfo.text = $"{ReputationRank.Title(Career.Reputation)} / 평판 {Career.Reputation}";
        }

        public void Resume()
        {
            Sfx.Play(Sound.Click);
            SceneManager.LoadScene(SceneNames.StageSelect);
        }

        public void StartFresh()
        {
            Sfx.Play(Sound.Click);
            Career.NewGame();
            SceneManager.LoadScene(SceneNames.StageSelect);
        }

        public void AskRestart()
        {
            Sfx.Play(Sound.Click);
            Confirm(canvasRoot, () =>
            {
                Career.NewGame();
                SceneManager.LoadScene(SceneNames.StageSelect);
            });
        }

        public void Quit()
        {
            Sfx.Play(Sound.Click);
            Dialogs.Quit();
        }

        static void Confirm(Transform canvas, System.Action begin)
        {
            var root = Dialogs.Shade(canvas, "Confirm", 0.6f);
            UIKit.Panel(root, 540, 320, 600, 300);
            UIKit.Label(root, "기록을 지우고\n처음부터 시작합니다.", 540, 350, 600, 130, 32, null, TextAnchor.MiddleCenter);
            UIKit.Button(root, "시작", 590, 510, 230, 76, () => begin(), "ui_orange", 32);
            UIKit.Button(root, "취소", 860, 510, 230, 76, () => BoardDialogs.Close(root.gameObject), "ui_gray", 32);
            EscClose.Add(root, () => BoardDialogs.Close(root.gameObject));
        }

        void Decorate(GameDatabase db, TruckView truck)
        {
            float x = truck.BedLeft + 0.1f;
            var ids = truck.Vehicle.IsCart ? new[] { "box_l", "fishbowl" } : new[] { "wardrobe", "box_l", "fridge" };
            foreach (var id in ids)
            {
                var data = System.Array.Find(db.items, i => i.id == id);
                if (data == null) continue;
                var sr = Art.Make(id, id, transform, new Vector2(x + data.size.x / 2f, TruckView.Floor + data.size.y / 2f), 12);
                if (id == "box_l")
                {
                    var cat = System.Array.Find(db.items, i => i.id == "catbox");
                    Art.Make("cat", "catbox", transform,
                        new Vector2(sr.transform.position.x, TruckView.Floor + data.size.y + cat.size.y / 2f), 13);
                }
                x += data.size.x + 0.06f;
            }
        }
    }
}
