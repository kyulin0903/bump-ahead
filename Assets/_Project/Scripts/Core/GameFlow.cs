using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BumpAhead
{
    public enum GameState { Briefing, Loading, Driving, Failed, Result }

    public class GameFlow : MonoBehaviour
    {
        public GameDatabase Db { get; private set; }
        public List<Contract> Contracts { get; private set; }
        public Loadout Loadout { get; private set; }
        public FloatingNotes Notes => notes;
        public GameState State { get; private set; }
        public bool Paused { get; private set; }
        public readonly List<CargoItem> Items = new List<CargoItem>();
        public StrapManager Straps { get; private set; }
        public LoadingController Loading { get; private set; }
        public DriveController Drive { get; private set; }
        public TripResult LastResult { get; private set; }
        public string LastFailure { get; private set; }
        public static GameFlow Current { get; private set; }

        public List<TutorialPage> Pages { get; private set; } = new List<TutorialPage>();

        TruckView truck;
        // 씬에 배치해 둔 화면 틀과 짐 보관 위치
        public RectTransform canvasRoot, loadingRoot, driveRoot;
        public Transform cargoRoot;
        Transform canvas;
        LoadingHud loadingHud;
        DriveHud driveHud;
        GameObject dialog, pauseDialog, tutorialDialog;
        LoadSnapshot snapshot;
        [SerializeField] Text toast;
        [SerializeField] GameObject toastBox, messages;
        [SerializeField] FloatingNotes notes;
        float toastTime;

        public bool TutorialOpen => tutorialDialog != null;

        void Awake()
        {
            Current = this;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.0125f;
            Db = GameDatabase.Instance;
            Contracts = Contract.FromSelection();
            var cam = Camera.main;
            ScreenLayout.Apply(cam);
            GameInput.Camera = cam;

            Loadout = Career.LoadoutFor(Contracts);
            truck = TruckView.Create(transform, Loadout.Vehicle, Contracts[0].Data.skyName, Contracts[0].Data.number,
                Loadout.BedFriction, Loadout.Mat);
            if (cargoRoot == null) cargoRoot = new GameObject("Cargo").transform;
            Straps = new StrapManager(transform, truck, Loadout.Straps);
            canvas = canvasRoot != null ? canvasRoot : UIKit.CreateCanvas();
            if (loadingRoot != null) loadingRoot.gameObject.SetActive(false);
            if (driveRoot != null) driveRoot.gameObject.SetActive(false);
            if (messages == null) BuildMessages();
        }

        void Start()
        {
            State = GameState.Briefing;
            dialog = Dialogs.Briefing(this, canvas);
        }

        public CargoItem Spawn(ItemData data, Contract owner, Vector2 position, float angle)
        {
            var item = CargoItem.Create(data, position, angle, cargoRoot);
            item.Assign(owner, Contracts.Count > 1);
            item.ImpactFactor = Loadout.ImpactFactor;
            item.CrushFactor = Loadout.CrushFactor;
            return item;
        }

        public void BuildMessages()
        {
            var layer = new GameObject("MessageCanvas").AddComponent<Canvas>();
            messages = layer.gameObject;
            layer.renderMode = RenderMode.ScreenSpaceOverlay;
            layer.sortingOrder = 10;
            var scaler = layer.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ScreenLayout.UiWidth, ScreenLayout.UiHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var root = UIKit.Group(layer.transform, "Messages");
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;

            var t = UIKit.Group(root, "Toast", 470, 692, 740, 50);
            UIKit.Panel(t, 0, 0, 740, 50, "ui_panel", false);
            toast = UIKit.Label(t, "", 0, 0, 740, 50, 22, null, TextAnchor.MiddleCenter);
            toastBox = t.gameObject;
            toastBox.SetActive(false);
            notes = FloatingNotes.Create(root);
        }

        // 씬의 버튼에서 호출
        public void PressHelp()
        {
            Sfx.Play(Sound.Click);
            ShowHelp();
        }

        public void PressDepart()
        {
            Sfx.Play(Sound.Click);
            Depart();
        }

        public void PressReset()
        {
            Sfx.Play(Sound.Click);
            Loading?.ResetAll();
        }

        public void PressPace()
        {
            Sfx.Play(Sound.Click);
            Career.CyclePace();
        }

        public void PressStrap()
        {
            Sfx.Play(Sound.Click);
            Loading?.ToggleStrapMode();
        }

        public void Toast(string text)
        {
            toast.text = text;
            toastTime = 2.4f;
            toastBox.SetActive(true);
        }

        void HideMessages()
        {
            toastTime = 0f;
            toastBox.SetActive(false);
            Notes.Clear();
        }

        // 이번 운행의 튜토리얼 목록
        List<TutorialPage> RelevantPages()
        {
            var keys = new List<string> { "load", "relation", "hand" };
            if (Contracts.Count > 1) keys.Add("merge");
            if (Loadout.Straps > 0) keys.Add("strap");
            if (Loadout.Slows > 0) keys.Add("slow");

            var pages = new List<TutorialPage>();
            foreach (var key in keys)
                foreach (var page in Db.tutorials)
                    if (page.key == key) pages.Add(page);

            void Add(string key, string text)
            {
                if (string.IsNullOrEmpty(text) || pages.Exists(p => p.key == key)) return;
                // 빈 줄로 나눈 설명은 여러 장으로 표시
                foreach (var part in text.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries))
                    pages.Add(new TutorialPage { key = key, text = part });
            }
            foreach (var contract in Contracts)
                foreach (var entry in contract.Plan.items)
                    Add(entry.item.id, entry.item.tutorial);
            foreach (var contract in Contracts)
                foreach (var e in contract.Plan.timeline)
                    Add(e.hazard.type.ToString(), e.hazard.tutorial);
            return pages;
        }

        public void ShowHelp()
        {
            Pages = RelevantPages();
            ShowTutorial(0);
        }

        public void ShowTutorial(int page)
        {
            Dismiss();
            if (page >= Pages.Count) return;
            tutorialDialog = Dialogs.Tutorial(this, canvas, page);
            ApplyTimeScale();
        }

        void Dismiss()
        {
            if (tutorialDialog == null) return;
            tutorialDialog.SetActive(false);
            Destroy(tutorialDialog);
            tutorialDialog = null;
        }

        public void CloseTutorial()
        {
            if (tutorialDialog == null) return;
            Dismiss();
            foreach (var page in Pages) PlayerPrefs.SetInt(Career.TutorialKey(page.key), 1);
            ApplyTimeScale();
        }

        // 적재 시작
        public void BeginLoading()
        {
            CloseDialog();
            State = GameState.Loading;
            Loading = new LoadingController(cargoRoot, Contracts, truck, Straps, Items, Spawn);
            Loading.Message = Toast;
            loadingHud = new LoadingHud(this, canvas);
            Loading.Changed = () => loadingHud?.Refresh();
            Pages = RelevantPages();
            Pages.RemoveAll(p => PlayerPrefs.GetInt(Career.TutorialKey(p.key), 0) == 1);
            if (Pages.Count > 0) ShowTutorial(0);
        }

        public void Depart()
        {
            if (State != GameState.Loading) return;
            if (!Loading.CanDepart(out var reason))
            {
                Toast(reason);
                Sfx.Play(Sound.Fail);
                return;
            }
            snapshot = LoadSnapshot.Capture(Items, Straps);
            EndLoading();
            StartDrive();
        }

        // 주행 시작
        void StartDrive()
        {
            State = GameState.Driving;
            HideMessages();
            Drive = new DriveController(transform, Contracts, Db.balance, truck, Straps, Items, Loadout);
            Drive.Noted += Notes.Show;
            Drive.Failed += OnFailed;
            Drive.Arrived += OnArrived;
            Drive.Begin();
            driveHud = new DriveHud(this, canvas);
        }

        // 도착 정산
        void OnArrived()
        {
            State = GameState.Result;
            LastResult = Settlement.Trip(Drive);
            int delivered = 0;
            foreach (var one in LastResult.Deliveries)
            {
                if (one.Failed) continue;
                delivered++;
                SaveService.SaveStars(one.Contract.Data.number, one.Stars);
            }
            Career.Earn(LastResult.Total, delivered);
            LastResult.ReputationBefore = Career.Reputation;
            Career.AddReputation(LastResult.Reputation);
            Sfx.Play(Sound.Success);
            HideMessages();
            dialog = Dialogs.Result(this, canvas, LastResult);
        }

        // 운행 실패 처리
        void OnFailed(string cause)
        {
            State = GameState.Failed;
            LastFailure = cause;
            Sfx.Play(Sound.Fail);
            HideMessages();
            int before = Career.Reputation;
            foreach (var contract in Contracts) Career.AddReputation(-ReputationRank.Penalty(contract.Level));
            dialog = Dialogs.Fail(this, canvas, cause, Career.Reputation - before);
        }

        public void Retry()
        {
            if (snapshot == null) return;
            ResetWorld();
            snapshot.Restore(Spawn, Items, Straps);
            StartDrive();
        }

        public void Rebuild()
        {
            bool restore = State != GameState.Loading;
            ResetWorld();
            if (restore && snapshot != null) snapshot.Restore(Spawn, Items, Straps);
            BeginLoading();
        }

        public void ToStageSelect() => Load(SceneNames.StageSelect);

        static void Load(string scene)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }

        public void TogglePause()
        {
            if (State != GameState.Loading && State != GameState.Driving) return;
            Paused = !Paused;
            ApplyTimeScale();
            messages.SetActive(!Paused);
            if (Paused) pauseDialog = Dialogs.Pause(this, canvas);
            else Destroy(pauseDialog);
        }

        void ApplyTimeScale() =>
            Time.timeScale = Paused || (TutorialOpen && State == GameState.Driving) ? 0f : 1f;

        void CloseDialog()
        {
            if (dialog != null)
            {
                dialog.SetActive(false);
                Destroy(dialog);
            }
        }

        void EndLoading()
        {
            Loading?.Dispose();
            Loading = null;
            loadingHud?.Destroy();
            loadingHud = null;
        }

        // 화면과 짐 초기화
        void ResetWorld()
        {
            if (Paused) TogglePause();
            CloseTutorial();
            CloseDialog();
            HideMessages();
            EndLoading();
            Drive?.Dispose();
            Drive = null;
            driveHud?.Destroy();
            driveHud = null;
            truck.ScrollSpeed = 0f;
            truck.ChangePlace(Contracts[0].Data.number, Contracts[0].Data.skyName);
            foreach (var item in Items)
            {
                if (item == null) continue;
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
            Items.Clear();
            Straps.Clear();
        }

        void Update()
        {
            ScreenLayout.Apply(Camera.main);
            if (GameInput.Escape)
            {
                if (TutorialOpen && !Paused) CloseTutorial();
                else TogglePause();
            }
            if (Paused) return;
            float dt = Time.deltaTime;

            if (State == GameState.Loading)
            {
                Loading.Tick(dt);
                loadingHud.Tick(dt);
            }
            else if (State == GameState.Driving)
            {
                Drive.Tick(dt);
                if (State == GameState.Driving) driveHud.Tick(dt);
            }

            if (toastTime > 0f && (toastTime -= dt) <= 0f) toastBox.SetActive(false);
        }

        void FixedUpdate()
        {
            if (State == GameState.Driving) Drive.FixedTick(Time.fixedDeltaTime);
        }

        void LateUpdate()
        {
            foreach (var item in Items)
            {
                if (item == null || item.State == CargoState.Lost) continue;
                if (State == GameState.Loading && Loading.Carried == item) continue;
                item.UpdateVisual();
            }
            Straps.UpdateView(State != GameState.Briefing && State != GameState.Loading);
        }
    }
}
