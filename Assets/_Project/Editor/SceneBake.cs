using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace BumpAhead.EditorTools
{
    // 고정된 화면 구성을 씬에 배치된 오브젝트로 만든다. 씬이 이미 있으면 다시 만들지 않으므로 Unity에서 고친 배치가 유지된다.
    public static class SceneBake
    {
        static void Noop() { }

        static Button Button(Transform parent, string name, string text, float x, float y, float w, float h, string sprite, int size,
            UnityEngine.Events.UnityAction click)
        {
            var button = UIKit.Button(parent, text, x, y, w, h, Noop, sprite, size);
            button.name = name;
            if (click != null) UnityEventTools.AddVoidPersistentListener(button.onClick, click);
            return button;
        }

        static void Link(Transform root, string path, UnityEngine.Events.UnityAction action) =>
            UnityEventTools.AddVoidPersistentListener(root.Find(path).GetComponent<Button>().onClick, action);

        // 주행 화면: 적재/주행 화면의 고정 구성과 짐 보관 위치를 배치
        public static void Game(GameFlow flow)
        {
            var canvas = UIKit.CreateCanvas();
            flow.canvasRoot = canvas;

            flow.loadingRoot = UIKit.Group(canvas, "LoadingHud");
            LoadingHud.BuildStatic(flow.loadingRoot);
            Link(flow.loadingRoot, "Right/Help", flow.PressHelp);
            Link(flow.loadingRoot, "Right/Reset", flow.PressReset);
            Link(flow.loadingRoot, "Right/Depart", flow.PressDepart);
            Link(flow.loadingRoot, "Right/Strap", flow.PressStrap);

            flow.driveRoot = UIKit.Group(canvas, "DriveHud");
            DriveHud.BuildStatic(flow.driveRoot);
            Link(flow.driveRoot, "Frame/Help", flow.PressHelp);
            Link(flow.driveRoot, "Frame/Pace", flow.PressPace);
            flow.driveRoot.Find("Frame/ForecastBack").GetComponent<Image>().enabled = false;

            flow.cargoRoot = new GameObject("Cargo").transform;
            flow.BuildMessages();
        }

        public static void Title(TitleScreen screen)
        {
            var db = GameDatabase.Instance;
            var root = UIKit.CreateCanvas();
            screen.canvasRoot = root;

            var panel = UIKit.Panel(root, 480, 48, 720, 144);
            panel.name = "TitlePanel";
            UIKit.Label(root, "방지턱 주의", 480, 70, 720, 100, 96, UIKit.Gold, TextAnchor.MiddleCenter).name = "GameTitle";

            var tag = UIKit.Group(root, "NameTag");
            UIKit.Icon(tag, Art.Get("name_strap"), 166, 0, 168, 342).name = "Strap";
            UIKit.Icon(tag, Art.Get("name_tag"), 40, 300, 420, 348).name = "Tag";
            UIKit.Label(tag, "이삿짐 기사", 40, 387, 420, 54, 32, null, TextAnchor.MiddleCenter).name = "Job";
            UIKit.Icon(tag, Art.Get("face_driver"), 85, 504, 90, 102).name = "Face";
            UIKit.Label(tag, db.playerName, 214, 490, 230, 62, 48, UIKit.Ink).name = "PlayerName";

            var cont = UIKit.Group(root, "ContinueGroup");
            screen.resumeGroup = cont.gameObject;
            var resume = Button(cont, "ResumeButton", "", 440, 790, 380, 100, "ui_green", 28, screen.Resume);
            UIKit.Label(resume.transform, "이어하기", 0, 12, 380, 50, 48, null, TextAnchor.MiddleCenter);
            screen.resumeInfo = UIKit.Label(resume.transform, "", 0, 64, 380, 28, 20, null, TextAnchor.MiddleCenter);
            screen.resumeInfo.name = "RecordInfo";
            Button(cont, "RestartButton", "새 게임", 860, 790, 380, 100, "ui_orange", 48, screen.AskRestart);

            screen.startButton = Button(root, "StartButton", "새 게임", 650, 790, 380, 100, "ui_green", 48, screen.StartFresh).gameObject;
            Button(root, "QuitButton", "게임 종료", 1440, 830, 190, 64, "ui_gray", 24, screen.Quit);

            VolumeRows(root, 40, 790);
        }

        public static void VolumeRows(Transform parent, float x, float y)
        {
            Volume(parent, "MusicVolume", "배경음", true, x, y);
            Volume(parent, "SoundVolume", "효과음", false, x, y + 66);
        }

        static void Volume(Transform parent, string name, string title, bool music, float x, float y)
        {
            var row = UIKit.Group(parent, name);
            var view = row.gameObject.AddComponent<VolumeRow>();
            view.music = music;
            view.title = title;
            view.label = UIKit.Label(row, "", x, y + 8, 176, 40, 24);
            view.label.name = "Value";
            Button(row, "Down", "-", x + 180, y, 64, 56, "ui_slot", 32, view.Down);
            Button(row, "Up", "+", x + 252, y, 64, 56, "ui_slot", 32, view.Up);
        }

        static Text L(Transform parent, string name, string text, float x, float y, float w, float h, int size,
            Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = UIKit.Label(parent, text, x, y, w, h, size, color, align);
            label.name = name;
            return label;
        }

        static Image P(Transform parent, string name, float x, float y, float w, float h, string sprite = "ui_panel")
        {
            var image = UIKit.Panel(parent, x, y, w, h, sprite);
            image.name = name;
            return image;
        }

        public static void StageSelect(StageSelectScreen screen)
        {
            var db = GameDatabase.Instance;
            var root = UIKit.CreateCanvas();
            screen.canvasRoot = root;
            var board = UIKit.Group(root, "Board");
            screen.board = board;

            var money = UIKit.Group(board, "MoneyPanel");
            P(money, "Frame", 40, 24, 400, 128);
            L(money, "Title", "보유 금액", 64, 38, 200, 28, 20, UIKit.Soft);
            screen.moneyText = L(money, "Money", "", 64, 68, 352, 44, 32, UIKit.Gold, TextAnchor.MiddleRight);
            screen.vehicleText = L(money, "Vehicle", "", 64, 112, 352, 28, 20, UIKit.Soft, TextAnchor.MiddleRight);

            var goal = UIKit.Group(board, "GoalPanel");
            P(goal, "Frame", 460, 24, 840, 128);
            var active = UIKit.Group(goal, "Goal");
            screen.goalGroup = active.gameObject;
            screen.goalTitle = L(active, "Title", "", 488, 40, 400, 32, 24, UIKit.Gold);
            screen.goalValue = L(active, "Value", "", 640, 40, 400, 32, 24, null, TextAnchor.MiddleRight);
            screen.goalBar = UIKit.Bar(active, 488, 96, 552, 24, UIKit.Mint);
            screen.goalBar.name = "BarFill";
            var action = Button(goal, "GoalButton", "", 1064, 52, 212, 72, "ui_green", 24, screen.OnGoal);
            screen.goalButton = action;
            screen.goalLabel = UIKit.Label(action.transform, "", 0, 0, 212, 72, 24, UIKit.Cream, TextAnchor.MiddleCenter);
            var done = UIKit.Group(goal, "Done");
            screen.doneGroup = done.gameObject;
            screen.doneTitle = L(done, "Title", "", 488, 50, 780, 40, 32, UIKit.Mint, TextAnchor.MiddleCenter);
            screen.doneJobs = L(done, "Jobs", "", 488, 96, 780, 32, 24, null, TextAnchor.MiddleCenter);

            var shop = UIKit.Group(board, "ShopPanel");
            P(shop, "Frame", 1320, 24, 320, 128);
            Button(shop, "ShopButton", "상점", 1344, 46, 272, 84, "ui_orange", 48, screen.OnShop);

            screen.cards = new JobCard[db.orders.Length];
            for (int i = 0; i < db.orders.Length; i++) screen.cards[i] = Card(board, screen, db.orders[i], 40 + i * 322);

            Button(board, "TitleButton", "타이틀", 40, 844, 220, 64, "ui_gray", 24, screen.OnTitle);
            Button(board, "QuitButton", "게임 종료", 280, 844, 220, 64, "ui_gray", 24, screen.OnQuit);

            var rank = UIKit.Group(board, "ReputationPanel");
            P(rank, "Frame", 1180, 808, 460, 120);
            screen.rankTitle = L(rank, "Title", "", 1200, 820, 420, 36, 24, UIKit.Gold, TextAnchor.MiddleCenter);
            screen.rankValue = L(rank, "Value", "", 1210, 856, 220, 28, 20, UIKit.Soft);
            screen.rankLimit = L(rank, "Limit", "", 1410, 856, 200, 28, 20, null, TextAnchor.MiddleRight);
            screen.rankBar = UIKit.Bar(rank, 1210, 894, 400, 16, UIKit.Gold);
            screen.rankBar.name = "BarFill";

            var start = Button(board, "Start", "", 590, 818, 500, 100, "ui_gray", 32, screen.OnStart);
            screen.startButton = start;
            screen.startLabel = UIKit.Label(start.transform, "", 0, 0, 500, 100, 32, UIKit.Cream, TextAnchor.MiddleCenter);
        }

        static JobCard Card(Transform parent, StageSelectScreen screen, OrderData order, float x)
        {
            var group = UIKit.Group(parent, $"JobCard{order.number}");
            var card = group.gameObject.AddComponent<JobCard>();
            card.number = order.number;
            card.highlight = UIKit.Box(group, x - 8, 170, 322, 626, Color.white);
            card.highlight.name = "Highlight";
            int number = order.number;
            card.button = Button(group, $"Job{number}", "", x, 178, 306, 610, "ui_panel", 28, null);
            UnityEventTools.AddIntPersistentListener(card.button.onClick, screen.Toggle, number);
            card.numberText = L(group, "Number", $"{number}번 의뢰", x, 198, 306, 30, 20, UIKit.Soft, TextAnchor.MiddleCenter);
            card.titleText = L(group, "Title", "", x, 232, 306, 44, 32, null, TextAnchor.MiddleCenter);
            card.levelBars = new Image[order.MaxLevel];
            for (int i = 0; i < order.MaxLevel; i++)
            {
                card.levelBars[i] = UIKit.Box(group, x + 66 + i * 36, 290, 30, 14, Color.white);
                card.levelBars[i].name = $"Level{i + 1}";
            }
            card.levelText = L(group, "LevelText", "", x + 180, 280, 100, 34, 24, UIKit.Gold);
            card.slots = UIKit.Group(group, "Items", x, 0);
            L(group, "PayLabel", "최대 보수", x + 26, 536, 130, 30, 20, UIKit.Soft);
            card.payText = L(group, "Pay", "", x + 106, 536, 174, 30, 24, UIKit.Gold, TextAnchor.MiddleRight);
            L(group, "ReputationLabel", "최대 평판", x + 26, 568, 130, 30, 20, UIKit.Soft);
            card.reputationText = L(group, "Reputation", "", x + 106, 568, 174, 30, 24, UIKit.Mint, TextAnchor.MiddleRight);
            L(group, "RequestLabel", "고객 요청", x + 26, 600, 130, 30, 20, UIKit.Soft);
            card.requestText = L(group, "Requests", "", x + 106, 600, 174, 30, 20, null, TextAnchor.MiddleRight);
            L(group, "VehicleLabel", "탈것", x + 26, 632, 130, 30, 20, UIKit.Soft);
            card.vehicleText = L(group, "Vehicle", "", x + 86, 632, 194, 30, 20, null, TextAnchor.MiddleRight);
            card.stars = new Image[3];
            for (int s = 0; s < 3; s++)
            {
                card.stars[s] = UIKit.Icon(group, Art.Get("icon_star_empty"), x + 63 + s * 62, 674, 56, 56);
                card.stars[s].name = $"Star{s + 1}";
            }
            card.selectText = L(group, "Selected", "", x, 734, 306, 40, 32, UIKit.Cream, TextAnchor.MiddleCenter);
            var locked = UIKit.Group(group, "Locked");
            card.lockLayer = locked.gameObject;
            UIKit.Box(locked, x + 6, 184, 294, 598, new Color(0.07f, 0.06f, 0.1f, 0.66f)).name = "Shade";
            P(locked, "Badge", x + 33, 400, 240, 58, "ui_red");
            card.lockText = L(locked, "Reason", "", x + 33, 400, 240, 58, 24, null, TextAnchor.MiddleCenter);
            return card;
        }
    }
}