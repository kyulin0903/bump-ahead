#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BumpAhead
{
    public class AutoTest : MonoBehaviour
    {
        string folder;
        readonly StringBuilder log = new StringBuilder();
        int errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-autotest");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("AutoTest");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoTest>().folder = args[i + 1];
        }

        // 자동 시험(-autotest 폴더, -only 항목)
        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += OnLog;
            var keys = new List<string>(Career.Keys);
            for (int n = 1; n <= 5; n++) keys.Add(SaveService.StarKey(n));
            foreach (var key in Career.TutorialKeys()) keys.Add(Career.TutorialKey(key));
            var saved = new Dictionary<string, int>();
            foreach (var key in keys)
                if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetInt(key);
            void Restore()
            {
                foreach (var key in keys) PlayerPrefs.DeleteKey(key);
                foreach (var pair in saved) PlayerPrefs.SetInt(pair.Key, pair.Value);
                PlayerPrefs.Save();
            }
            Application.quitting += Restore;
            foreach (var key in keys) PlayerPrefs.DeleteKey(key);

            var args = System.Environment.GetCommandLineArgs();
            int only = System.Array.IndexOf(args, "-only");
            string parts = only >= 0 ? args[only + 1] : "career,units,features,fit,trips";

            SceneManager.LoadScene(SceneNames.Title);
            yield return Wait(1.5f);
            yield return Shot("title");
            if (parts.Contains("career")) yield return CareerTest();
            if (parts.Contains("units"))
            {
                yield return StrapTest();
                yield return CrushTest("box_s", false);
                yield return CrushTest("box_l", false);
                yield return CrushTest("box_l", true);
                yield return SettleTest();
                yield return QuiltTest(false);
                yield return QuiltTest(true);
                yield return TvTest();
            }
            if (parts.Contains("update")) yield return UpdateTest();
            if (parts.Contains("tune")) yield return TuneTest();
            if (parts.Contains("fall")) yield return FallTest();
            if (parts.Contains("grace")) yield return GraceTest();
            if (parts.Contains("hover")) yield return HoverTest();
            if (parts.Contains("gravel")) yield return GravelTest();
            if (parts.Contains("five")) yield return FiveTest();
            if (parts.Contains("screens")) yield return ScreenTest();
            if (parts.Contains("shop")) yield return ShopTest();
            if (parts.Contains("multi")) yield return MultiTest();
            if (parts.Contains("story")) yield return StoryTest();
            if (parts.Contains("carry")) yield return CarryTest();
            if (parts.Contains("fix")) yield return FixTest();
            if (parts.Contains("speed")) yield return SpeedTest();
            if (parts.Contains("hop")) yield return HopTest();
            if (parts.Contains("place")) yield return PlaceTest();
            if (parts.Contains("room"))
            {
                yield return Fit(new[] { 1, 2, 3, 4, 5 }, new[] { 1, 1, 1, 1, 1 }, VehicleType.WideTruck, true);
                yield return Fit(new[] { 1, 2, 3, 4, 5 }, new[] { 2, 2, 2, 2, 2 }, VehicleType.WideTruck, true);
                yield return Fit(new[] { 1, 2, 3, 4, 5 }, new[] { 3, 3, 3, 3, 3 }, VehicleType.WideTruck, true);
                yield return Fit(new[] { 1, 2, 3, 4 }, new[] { 3, 3, 3, 3 }, VehicleType.WideTruck, true);
                yield return Fit(new[] { 1, 2, 3 }, new[] { 3, 3, 3 }, VehicleType.WideTruck, true);
            }
            if (parts.Contains("features")) yield return FeatureTest();
            if (parts.Contains("fit")) yield return FitTest();
            if (parts.Contains("trips"))
            {
                yield return Trip("a_first", new[] { 1 }, new[] { 1 }, VehicleType.Cart, 0, 0, false);
                yield return Trip("b_merge", new[] { 1, 2 }, new[] { 1, 1 }, VehicleType.Cart, 1, 1, false);
                yield return Trip("c_level2", new[] { 2 }, new[] { 2 }, VehicleType.Cart, 1, 1, true);
                yield return Trip("d_small", new[] { 3, 4 }, new[] { 1, 1 }, VehicleType.SmallTruck, 2, 1, true);
                yield return Trip("e_level3", new[] { 1 }, new[] { 3 }, VehicleType.SmallTruck, 2, 1, true);
                yield return Trip("f_wide", new[] { 4, 5 }, new[] { 2, 2 }, VehicleType.WideTruck, 4, 2, true);
                yield return Trip("g_last", new[] { 5 }, new[] { 3 }, VehicleType.WideTruck, 4, 2, true);
            }

            if (parts.Contains("look"))
            {
                yield return Trip("h_cart", new[] { 1, 2 }, new[] { 1, 1 }, VehicleType.Cart, 1, 1, false);
                yield return Trip("i_truck", new[] { 3, 4 }, new[] { 1, 1 }, VehicleType.SmallTruck, 2, 1, true);
            }
            if (parts.Contains("layout")) yield return Layout();

            Restore();

            log.AppendLine($"errors={errors}");
            Flush();
            Application.Quit();
        }

        void Flush() => File.WriteAllText(Path.Combine(folder, "report.txt"), log.ToString());

        static void Setup(VehicleType vehicle, int straps, int slows, bool nav, bool pad = false)
        {
            PlayerPrefs.SetInt("career_vehicle", (int)vehicle);
            PlayerPrefs.SetInt("career_strap", straps);
            PlayerPrefs.SetInt("career_slow", slows);
            PlayerPrefs.SetInt("career_nav", nav ? 1 : 0);
            PlayerPrefs.SetInt("career_pad", pad ? 1 : 0);
        }

        IEnumerator Open(int[] orders, int[] levels, bool briefingShot = false, string name = "")
        {
            Time.timeScale = 1f;
            SceneNames.SelectedOrders.Clear();
            // 여러 건 시험은 적재 제한 해제
            if (orders.Length > 1) PlayerPrefs.SetInt("career_reputation", 400);
            for (int i = 0; i < orders.Length; i++)
            {
                SceneNames.SelectedOrders.Add(orders[i]);
                PlayerPrefs.SetInt($"career_order{orders[i]}", levels[i] - 1);
            }
            SceneManager.LoadScene(SceneNames.Game);
            yield return Wait(0.6f);
            GameInput.Scripted = true;
            GameInput.ScriptedHeld = GameInput.ScriptedDown = GameInput.ScriptedUp = false;
            if (briefingShot) yield return Shot($"{name}_briefing");
        }

        static ItemData Item(string id) => System.Array.Find(GameDatabase.Instance.items, i => i.id == id);

        IEnumerator Place(GameFlow flow, int contract, string id, float dx, float bottom)
        {
            var data = Item(id);
            flow.Loading.BeginFromYard(flow.Contracts[contract], data);
            bool placed = flow.Loading.Drop(new Vector2(TruckView.BedRight - dx, TruckView.Floor + bottom + data.size.y / 2f + 0.04f), false);
            if (!placed) log.AppendLine($"  drop rejected {id}");
            yield return Wait(0.6f);
        }

        IEnumerator CareerTest()
        {
            var balance = GameDatabase.Instance.balance;
            yield return Shot("00_title_new");
            float volume = SaveService.MusicVolume, sound = SaveService.SoundVolume, output = Music.OutputVolume;
            bool down = ClickName("MusicDown");
            log.AppendLine($"music: playing={Music.Playing} click={down} setting={volume:F1}->{SaveService.MusicVolume:F1} " +
                $"output={output:F2}->{Music.OutputVolume:F2} sound={sound:F1}->{SaveService.SoundVolume:F1}");
            SaveService.MusicVolume = volume;
            log.AppendLine($"career: click new={Click("새 게임")}");
            yield return Wait(1f);
            yield return Shot("01_intro");
            Click("다음");
            yield return Wait(0.3f);
            Click("다음");
            yield return Wait(0.3f);
            log.AppendLine($"career: click sign={Click("외상으로 받기")} debt={Career.Debt}");
            yield return Wait(0.4f);
            yield return Shot("02_board_first");
            var db = GameDatabase.Instance;
            log.AppendLine($"career: locks 1={Career.Locked(db.Order(1)) ?? "open"} 2={Career.Locked(db.Order(2))} 3={Career.Locked(db.Order(3))}");
            Click("상점");
            yield return Wait(0.3f);
            yield return Shot("03_shop_locked");
            Click("닫기");

            Career.Earn(balance.startDebt + 1200000, 0);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            log.AppendLine($"career: click repay={Click("빚 갚기")} debt={Career.Debt} money={Career.Money}");
            yield return Wait(0.3f);
            Click("확인");
            yield return Wait(0.3f);
            Click("상점");
            yield return Wait(0.3f);
            yield return Shot("04_shop_gear");
            for (int i = 0; i < 4; i++)
            {
                Click("구매");
                yield return Wait(0.3f);
            }
            log.AppendLine($"career: bought vehicle={Career.Vehicle} strap={Career.Count(UpgradeType.Strap)} slow={Career.Count(UpgradeType.Slow)} money={Career.Money}");
            Click("의뢰 단계");
            yield return Wait(0.3f);
            Click("구매");
            yield return Wait(0.3f);
            Click("구매");
            yield return Wait(0.3f);
            log.AppendLine($"career: order1 level={Career.Level(db.Order(1))} money={Career.Money}");
            yield return Shot("05_shop_orders");
            Click("닫기");

            for (int n = 1; n <= 4; n++) PlayerPrefs.SetInt(SaveService.StarKey(n), n % 3 + 1);
            PlayerPrefs.SetInt("career_reputation", 50);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            bool one = ClickName("Job1");
            yield return Wait(0.3f);
            bool two = ClickName("Job3");
            yield return Wait(0.3f);
            ClickName("Job2");
            yield return Wait(0.3f);
            log.AppendLine($"career: select job1={one} job3={two} selected={string.Join(",", SceneNames.SelectedOrders)}");
            yield return Shot("06_board_selected");
            log.AppendLine($"career: click start={ClickName("Start")}");
            yield return Wait(0.8f);
            var flow = GameFlow.Current;
            log.AppendLine($"career: game contracts={flow.Contracts.Count} levels={flow.Contracts[0].Level},{flow.Contracts[1].Level} vehicle={flow.Loadout.Vehicle.type}");
            yield return Shot("07_briefing_two");

            Career.Earn(balance.hospitalBill, 0);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            log.AppendLine($"career: click hospital={Click("병원비 내기")} paid={Career.HospitalPaid}");
            yield return Wait(0.3f);
            yield return Shot("08_ending");
            Click("계속 일하기");
            SceneManager.LoadScene(SceneNames.Title);
            yield return Wait(1f);
            yield return Shot("09_title_truck");
            foreach (var key in Career.Keys) PlayerPrefs.DeleteKey(key);
            Career.NewGame();
            Career.SignDebt();
        }

        IEnumerator StrapTest()
        {
            Setup(VehicleType.Cart, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 2 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            flow.Loading.ToggleStrapMode();
            log.AppendLine($"strap: none owned mode={flow.Loading.StrapMode}");

            Setup(VehicleType.Cart, 1, 0, false);
            yield return Open(new[] { 1 }, new[] { 2 });
            flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            float middle = TruckView.BedRight - flow.Loadout.Vehicle.bedWidth / 2f;
            yield return Place(flow, 0, "box_l", TruckView.BedRight - middle, 0f);
            flow.Loading.PlaceStrap(middle);
            yield return Wait(0.3f);
            GameInput.ScriptedWorld = flow.Straps.Straps[0].Cancel.transform.position;
            GameInput.ScriptedDown = true;
            yield return null;
            GameInput.ScriptedDown = false;
            yield return Wait(0.2f);
            log.AppendLine($"strap: after cancel click used={flow.Straps.Used}");
            flow.Loading.PlaceStrap(middle);
            yield return Wait(0.3f);
            flow.Loading.ResetAll();
            yield return Wait(0.3f);
            log.AppendLine($"reset: items={flow.Items.Count} straps={flow.Straps.Used} yard={flow.Loading.YardCount(flow.Contracts[0], Item("box_l"))}");
            GameInput.Scripted = false;
        }

        IEnumerator CrushTest(string upper, bool pad)
        {
            Setup(VehicleType.Cart, 0, 0, false, pad);
            yield return Open(new[] { 1 }, new[] { 2 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "fishbowl", 1.8f, 0f);
            yield return Place(flow, 0, upper, 1.8f, 1.12f);
            yield return Wait(0.8f);
            var bowl = flow.Items.Find(i => i.Data.id == "fishbowl");
            log.AppendLine($"crush {upper} padding={pad}: pressed={bowl.Pressed}");
            GameInput.Scripted = false;
        }

        IEnumerator SettleTest()
        {
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 1, 2 }, new[] { 1, 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "box_l", 1.0f, 0f);
            yield return Place(flow, 1, "catbox", 2.9f, 0f);
            yield return Place(flow, 1, "box_l", 1.0f, 1.02f);
            yield return Place(flow, 1, "box_s", 1.0f, 2.05f);
            yield return Place(flow, 0, "fishbowl", 4.6f, 0f);
            yield return Shot("settle_loading");
            flow.Depart();
            log.AppendLine($"settle: departed={flow.State == GameState.Driving} tags={flow.Items.Count}");
            if (flow.State != GameState.Driving) yield break;
            Time.timeScale = 3f;
            var drive = flow.Drive;
            while (flow.State == GameState.Driving && !drive.Unloading) yield return null;
            var top = flow.Items.Find(i => i.Owner.Index == 1 && i.Data.id == "box_l");
            Vector2 before = top != null ? (Vector2)top.transform.position : Vector2.zero;
            while (flow.State == GameState.Driving && drive.ResultOf(flow.Contracts[0]) == null) yield return null;
            Time.timeScale = 0.6f;
            yield return Wait(0.35f);
            yield return Shot("settle_poof");
            Time.timeScale = 3f;
            while (flow.State == GameState.Driving && drive.Unloading) yield return null;
            var result = drive.ResultOf(flow.Contracts[0]);
            if (result == null)
            {
                log.AppendLine($"settle: ended before delivery {flow.LastFailure}");
                yield break;
            }
            log.AppendLine($"settle: first result failed={result.Failed} pay={result.Pay} stars={result.Stars}");
            bool alive = top != null && top.State != CargoState.Lost;
            log.AppendLine($"settle: remaining={flow.Items.Count} otherOwner={flow.Items.TrueForAll(i => i.Owner.Index == 1)} " +
                $"topAlive={alive} dx={(alive ? top.transform.position.x - before.x : 0f):F2} dy={(alive ? top.transform.position.y - before.y : 0f):F2} leg={drive.Leg}");
            yield return Wait(0.2f);
            yield return Shot("settle_after");
            while (flow.State == GameState.Driving) yield return null;
            Time.timeScale = 1f;
            yield return Wait(0.5f);
            yield return Shot("settle_result");
            Report(flow, "settle");
            log.AppendLine($"settle: money={Career.Money}");
            GameInput.Scripted = false;
        }

        IEnumerator QuiltTest(bool covered)
        {
            Setup(VehicleType.SmallTruck, 0, 0, false);
            yield return Open(new[] { 4 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "quilt", 1.2f, 0f);
            if (covered) yield return Place(flow, 0, "box_l", 1.2f, 0.7f);
            flow.Depart();
            Time.timeScale = 4f;
            var quilt = flow.Items.Find(i => i.Data.id == "quilt");
            while (flow.State == GameState.Driving && flow.Drive.Elapsed < 24f) yield return null;
            log.AppendLine($"quilt covered={covered}: scale={quilt.Scale:F2} load={quilt.Load:F2}");
            Time.timeScale = 1f;
            GameInput.Scripted = false;
        }

        IEnumerator TvTest()
        {
            Setup(VehicleType.SmallTruck, 0, 0, false);
            yield return Open(new[] { 5 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "tv", 2.4f, 0f);
            yield return Place(flow, 0, "box_s", 2.4f, 1.2f);
            yield return Wait(0.6f);
            bool can = flow.Loading.CanDepart(out var reason);
            log.AppendLine($"tv: pressed depart={can} reason={reason}");
            flow.Loading.ResetAll();
            yield return Place(flow, 0, "tv", 2.4f, 0f);
            flow.Depart();
            yield return Wait(1f);
            var tv = flow.Items.Find(i => i.Data.id == "tv");
            tv.Body.rotation = 80f;
            tv.Body.position += Vector2.up * 0.3f;
            yield return Wait(1.5f);
            log.AppendLine($"tv: toppled cause={tv.LastCause} state={flow.State}");
            yield return Shot("tv_failed");
            GameInput.Scripted = false;
        }

        IEnumerator FitTest()
        {
            var db = GameDatabase.Instance;
            foreach (var order in db.orders)
                for (int level = 1; level <= order.MaxLevel; level++)
                    yield return Fit(new[] { order.number }, new[] { level }, order.Plan(level).minVehicle);
            yield return Fit(new[] { 1, 2 }, new[] { 1, 1 }, VehicleType.Cart);
            yield return Fit(new[] { 1, 2 }, new[] { 2, 1 }, VehicleType.Cart);
            yield return Fit(new[] { 3, 4 }, new[] { 2, 1 }, VehicleType.SmallTruck);
            yield return Fit(new[] { 3, 4 }, new[] { 2, 2 }, VehicleType.WideTruck);
            yield return Fit(new[] { 3, 1 }, new[] { 3, 1 }, VehicleType.WideTruck);
        }

        IEnumerator Fit(int[] orders, int[] levels, VehicleType vehicle, bool requiredOnly = false)
        {
            Setup(vehicle, 0, 0, false);
            yield return Open(orders, levels);
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            int total = 0;
            foreach (var c in flow.Contracts) total += c.Plan.ItemTotal;
            yield return Pack(flow, 0.35f, requiredOnly);
            yield return Wait(1.5f);
            bool can = flow.Loading.CanDepart(out var reason);
            string id = $"{string.Join("+", orders)}_L{string.Join("+", levels)}{(requiredOnly ? "_need" : "")}";
            log.AppendLine($"fit {id} {vehicle}: placed={flow.Items.Count}/{total} depart={can} {reason}");
            yield return Shot($"fit_{id}");
            Flush();
            GameInput.Scripted = false;
        }

        // 끈 아래 받침이 사라질 때의 낙하 확인
        IEnumerator FallTest()
        {
            foreach (bool tip in new[] { false, true })
            {
                Setup(VehicleType.WideTruck, 4, 0, false);
                yield return Open(new[] { 1 }, new[] { 3 });
                var flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Place(flow, 0, "fridge", 3.6f, 0f);
                yield return Place(flow, 0, "fishbowl", 5.2f, 0f);
                CargoItem gone, top;
                if (tip)
                {
                    yield return Place(flow, 0, "box_s", 0.4f, 0f);
                    yield return Place(flow, 0, "box_s", 1.55f, 0f);
                    gone = flow.Items[flow.Items.Count - 1];
                    yield return Place(flow, 0, "box_l", 0.95f, 0.72f);
                }
                else
                {
                    yield return Place(flow, 0, "box_l", 1.0f, 0f);
                    yield return Place(flow, 0, "box_s", 1.0f, 1.02f);
                    gone = flow.Items[flow.Items.Count - 1];
                    yield return Place(flow, 0, "box_l", 1.0f, 1.74f);
                }
                top = flow.Items[flow.Items.Count - 1];
                yield return Wait(0.6f);
                flow.Loading.PlaceStrap(top.transform.position.x);
                yield return Wait(0.4f);
                flow.Depart();
                if (flow.State != GameState.Driving)
                {
                    flow.Loading.CanDepart(out var why);
                    log.AppendLine($"fall tip={tip}: not departed {why}");
                    continue;
                }
                yield return Wait(1f);
                float y = top.transform.position.y, angle = top.transform.eulerAngles.z;
                log.AppendLine($"fall tip={tip}: strapped={top.IsStrapped}");
                flow.Drive.Lose(gone, "시험");
                yield return Wait(0.35f);
                yield return Shot($"fall_{tip}_mid");
                yield return Wait(1.65f);
                log.AppendLine($"fall tip={tip}: drop={y - top.transform.position.y:F2} " +
                    $"turn={Mathf.Abs(Mathf.DeltaAngle(angle, top.transform.eulerAngles.z)):F0} state={top.State}");
                yield return Shot($"fall_{tip}_after");
            }
            Flush();
            GameInput.Scripted = false;
        }

        // 접촉 요청의 여유 시간 확인
        IEnumerator GraceTest()
        {
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 2 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "mattress", 1.5f, 0f);
            yield return Place(flow, 0, "fishbowl", 1.5f, 0.62f);
            yield return Place(flow, 0, "box_l", 4.0f, 0f);
            flow.Depart();
            yield return Wait(1.2f);
            var drive = flow.Drive;
            var notes = new List<string>();
            drive.Noted += (text, kind, x, size) => notes.Add(text);
            var contract = flow.Contracts[0];
            var bowl = flow.Items.Find(i => i.Data.id == "fishbowl");
            var home = (Vector2)bowl.transform.position;
            var away = new Vector2(TruckView.BedRight - 5.3f, TruckView.Floor + 0.6f);
            bool Met() => drive.Meets(contract, RequestType.FishCushion);
            log.AppendLine($"grace: on mattress={Met()}");
            foreach (float time in new[] { 0.6f, 1.1f })
            {
                bowl.MoveTo(away);
                bowl.Body.linearVelocity = Vector2.zero;
                yield return Wait(time);
                bool during = Met();
                bowl.MoveTo(home);
                bowl.Body.linearVelocity = Vector2.zero;
                yield return Wait(0.5f);
                log.AppendLine($"grace: away {time}s shown={during} after return={Met()}");
            }
            log.AppendLine($"grace: notes={string.Join(" / ", notes)}");
            Flush();
            GameInput.Scripted = false;
        }

        Vector2 WorldOf(string objectName)
        {
            var rect = (RectTransform)GameObject.Find(objectName).transform;
            var screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            return GameInput.Camera.ScreenToWorldPoint(screen);
        }

        // 마우스를 올린 짐의 가격 표시 확인
        IEnumerator HoverTest()
        {
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 2 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "box_l", 1.5f, 0f);
            yield return Wait(0.3f);
            foreach (var id in new[] { "box_l", "mattress", "fishbowl" })
            {
                GameInput.ScriptedWorld = WorldOf($"Slot0_{id}");
                yield return Wait(0.3f);
                yield return Shot($"hover_{id}");
            }
            GameInput.ScriptedWorld = flow.Items[0].transform.position;
            yield return Wait(0.3f);
            yield return Shot("hover_placed");
            GameInput.ScriptedWorld = new Vector2(0f, 3f);
            yield return Wait(0.3f);
            yield return Shot("hover_none");
            GameInput.Scripted = false;
        }

        // 자갈길 예고와 덜컹임 확인
        IEnumerator GravelTest()
        {
            foreach (bool nav in new[] { false, true })
            {
                Setup(VehicleType.WideTruck, 4, 2, nav);
                yield return Open(new[] { 5 }, new[] { 2 });
                var flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Pack(flow, 0.35f);
                yield return Wait(0.8f);
                Strap(flow);
                yield return Wait(0.5f);
                flow.Depart();
                if (flow.State != GameState.Driving)
                {
                    flow.Loading.CanDepart(out var why);
                    log.AppendLine($"gravel: not departed {why}");
                    continue;
                }
                var drive = flow.Drive;
                float at = 0f;
                foreach (var e in drive.Route)
                    if (e.hazard.type == HazardType.Gravel) at = e.time;
                var warned = false;
                var inside = false;
                int before = 0;
                Time.timeScale = 2f;
                float guard = 0f;
                while (flow.State == GameState.Driving && drive.Elapsed < at + 5f && guard < 60f)
                {
                    guard += Time.unscaledDeltaTime;
                    if (!warned && drive.Elapsed > at - 1.4f)
                    {
                        warned = true;
                        before = drive.LostCount;
                        yield return Shot($"gravel_{nav}_warn");
                    }
                    if (!inside && drive.Elapsed > at + 1.6f)
                    {
                        inside = true;
                        yield return Shot($"gravel_{nav}_inside");
                    }
                    yield return null;
                }
                Time.timeScale = 1f;
                log.AppendLine($"gravel nav={nav}: at={at} lost before={before} on gravel={drive.LostCount - before} state={flow.State}");
                Flush();
            }
            GameInput.Scripted = false;
        }

        // 의뢰 5건의 선택, 화면, 적재 공간 확인
        IEnumerator FiveTest()
        {
            foreach (int rep in new[] { 0, 50, 130, 250, 400 })
            {
                PlayerPrefs.SetInt("career_reputation", rep);
                log.AppendLine($"limit rep={rep}: {Career.MaxOrders}");
            }
            Setup(VehicleType.WideTruck, 4, 2, true);
            Career.DevClearDebt();
            for (int n = 1; n <= 5; n++) PlayerPrefs.SetInt(SaveService.StarKey(n), 1);
            for (int n = 1; n <= 5; n++) PlayerPrefs.SetInt($"career_order{n}", 0);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            for (int n = 1; n <= 5; n++)
            {
                ClickName($"Job{n}");
                yield return Wait(0.2f);
            }
            log.AppendLine($"five: selected={string.Join(",", SceneNames.SelectedOrders)}");
            yield return Shot("five_board");

            var all = new[] { 1, 2, 3, 4, 5 };
            yield return Open(new[] { 1, 2, 3 }, new[] { 2, 2, 2 }, true, "three");
            yield return Open(all, new[] { 1, 1, 1, 1, 1 }, true, "five");
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Wait(0.3f);
            yield return Shot("five_tab0");
            log.AppendLine($"five: tab click={ClickName("Tab3")}");
            yield return Wait(0.3f);
            yield return Shot("five_tab3");
            yield return Pack(flow, 0.35f);
            yield return Wait(1.2f);
            yield return Shot("five_packed");
            flow.Depart();
            log.AppendLine($"five L1: departed={flow.State == GameState.Driving} items={flow.Items.Count}");
            if (flow.State == GameState.Driving)
            {
                yield return Wait(1f);
                yield return Shot("five_drive");
                float guard = 0f;
                Time.timeScale = 3f;
                while (flow.State == GameState.Driving && guard < 60f)
                {
                    if (!flow.Drive.Unloading) flow.Drive.DevSkip();
                    guard += Time.unscaledDeltaTime;
                    yield return null;
                }
                Time.timeScale = 1f;
                yield return Wait(0.5f);
                Report(flow, "five L1");
                yield return Shot("five_result");
            }
            Flush();
            yield return Fit(all, new[] { 2, 2, 2, 2, 2 }, VehicleType.WideTruck);
            yield return Fit(all, new[] { 3, 3, 3, 3, 3 }, VehicleType.WideTruck);
            yield return Fit(new[] { 1, 2, 3 }, new[] { 3, 3, 3 }, VehicleType.WideTruck);
        }

        // 상점, 장면, 일시정지 화면 확인
        IEnumerator ScreenTest()
        {
            Career.NewGame();
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            yield return Shot("screen_intro");
            Click("다음");
            yield return Wait(0.2f);
            Click("다음");
            yield return Wait(0.2f);
            Click("외상으로 받기");
            yield return Wait(0.3f);
            Career.DevClearDebt();
            Career.Earn(GameDatabase.Instance.balance.hospitalBill + 76075, 13);
            Career.AddReputation(150);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            yield return Shot("screen_board");
            Click("상점");
            yield return Wait(0.3f);
            yield return Shot("screen_shop_gear");
            Click("의뢰 단계");
            yield return Wait(0.3f);
            yield return Shot("screen_shop_orders");
            Click("닫기");
            yield return Wait(0.3f);
            log.AppendLine($"screens: hospital={Click("병원비 내기")}");
            yield return Wait(0.5f);
            yield return Shot("screen_ending_fade");
            yield return Wait(2f);
            yield return Shot("screen_ending");
            log.AppendLine($"screens: to title={Click("타이틀로")}");
            yield return Wait(0.8f);
            yield return Shot("screen_title");
            Setup(VehicleType.SmallTruck, 2, 1, false);
            yield return Open(new[] { 1 }, new[] { 1 }, true, "screen");
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            flow.TogglePause();
            yield return Wait(0.3f);
            yield return Shot("screen_pause");
            flow.TogglePause();
            Flush();
            GameInput.Scripted = false;
        }

        IEnumerator Escape()
        {
            GameInput.Scripted = GameInput.ScriptedEscape = true;
            yield return null;
            GameInput.ScriptedEscape = false;
            yield return Wait(0.2f);
        }

        IEnumerator Accept()
        {
            GameInput.Scripted = GameInput.ScriptedAccept = true;
            yield return null;
            GameInput.ScriptedAccept = false;
            yield return Wait(0.2f);
        }

        // 적재 제한 2건 안내: 칭호 장면 다음에 한 번만 표시
        IEnumerator MultiTest()
        {
            Career.NewGame();
            Career.DevClearDebt();
            Career.AddReputation(60);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            log.AppendLine($"multi: title story={Shown("Town")} guide={Shown("MultiGuide")}");
            yield return Accept();
            yield return Wait(0.3f);
            log.AppendLine($"multi: after title guide={Shown("MultiGuide")}");
            yield return Shot("multi_guide");
            yield return Accept();
            log.AppendLine($"multi: after enter guide={Shown("MultiGuide")} seen={PlayerPrefs.GetInt(Career.TutorialKey("multi"), 0)}");
            // 두 자리 숫자에서도 테두리가 글자에 맞는지 확인
            var screen = FindFirstObjectByType<StageSelectScreen>();
            screen.startLabel.text = "창고에서 적재  10/12";
            BoardDialogs.MultiGuide(screen.canvasRoot, screen.startLabel, () => { });
            yield return Wait(0.3f);
            yield return Shot("multi_guide_wide");
            Flush();
        }

        static bool Shown(string name) => GameObject.Find(name) != null;

        // 상점 안내, ESC 닫기, 구매 결과 확인
        IEnumerator ShopTest()
        {
            Career.NewGame();
            Career.DevClearDebt();
            Career.Earn(900000, 0);
            Career.ReadLetter();
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            Click("상점");
            yield return Wait(0.3f);
            yield return Shot("shop_guide");
            yield return Accept();
            yield return Shot("shop_guide_orders");
            log.AppendLine($"shop: guide step2 guide={Shown("ShopGuide")} shop={Shown("Shop")}");
            yield return Accept();
            log.AppendLine($"shop: enter guide={Shown("ShopGuide")} seen={PlayerPrefs.GetInt(Career.TutorialKey("shop"), 0)}");
            Click("탈것과 장비");
            yield return Wait(0.3f);
            log.AppendLine($"shop: after esc guide={Shown("ShopGuide")} shop={Shown("Shop")}");
            Click("구매");
            yield return Wait(0.45f);
            yield return Shot("shop_vehicle_early");
            yield return Wait(1.4f);
            yield return Shot("shop_vehicle");
            yield return Escape();
            log.AppendLine($"shop: after esc popup={Shown("Upgrade")} shop={Shown("Shop")} vehicle={Career.Vehicle}");
            Click("의뢰 단계");
            yield return Wait(0.3f);
            Click("구매");
            yield return Wait(2f);
            yield return Shot("shop_order2");
            log.AppendLine($"shop: ok button={ClickName("UpgradeOk")}");
            yield return Wait(0.3f);
            Click("구매");
            yield return Wait(2f);
            yield return Shot("shop_order3");
            yield return Escape();
            Click("탈것과 장비");
            yield return Wait(0.3f);
            Click("구매");
            yield return Wait(2f);
            yield return Shot("shop_truck2");
            yield return Escape();
            Click("구매");
            yield return Wait(2f);
            yield return Shot("shop_gear");
            yield return Escape();
            yield return Escape();
            log.AppendLine($"shop: after two esc popup={Shown("Upgrade")} shop={Shown("Shop")}");
            Click("상점");
            yield return Wait(0.3f);
            log.AppendLine($"shop: reopen guide={Shown("ShopGuide")}");
            yield return Escape();

            Setup(VehicleType.Cart, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            log.AppendLine($"shop: game tutorial={flow.TutorialOpen}");
            yield return Escape();
            log.AppendLine($"shop: after esc tutorial={flow.TutorialOpen} paused={flow.Paused}");
            yield return Escape();
            yield return Shot("shop_pause");
            log.AppendLine($"shop: second esc paused={flow.Paused}");
            yield return Escape();
            log.AppendLine($"shop: third esc paused={flow.Paused}");
            Flush();
            GameInput.Scripted = false;
        }

        // 칭호 장면, 편지, 상환 알림, 고객 반응 확인
        IEnumerator StoryTest()
        {
            var balance = GameDatabase.Instance.balance;
            Career.NewGame();
            Career.SignDebt();
            Career.Earn(60000, 0);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            log.AppendLine($"story: new game town={Shown("Town")} letter={Shown("Letter")} repay={Click("빚 갚기")}");
            yield return Wait(0.35f);
            yield return Shot("story_repay");

            Career.DevClearDebt();
            Career.AddReputation(60);
            Career.Earn(balance.hospitalBill / 2, 0);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(2.6f);
            yield return Shot("story_town");
            log.AppendLine($"story: town={Shown("Town")} ok={ClickName("StoryOk")}");
            yield return Wait(2.2f);
            yield return Shot("story_letter");
            log.AppendLine($"story: letter={Shown("Letter")}");
            yield return Escape();
            log.AppendLine($"story: after esc letter={Shown("Letter")} due={Career.LetterDue} title={Career.TitleDue}");
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            log.AppendLine($"story: revisit town={Shown("Town")} letter={Shown("Letter")}");
            Career.AddReputation(400);
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(2.4f);
            yield return Shot("story_town_top");
            log.AppendLine($"story: top ok={ClickName("StoryOk")} limit={Career.MaxOrders}");

            foreach (var orders in new[] { new[] { 1 }, new[] { 1, 2 } })
            {
                Setup(VehicleType.WideTruck, 0, 0, false);
                var levels = orders.Length == 1 ? new[] { 1 } : new[] { 2, 2 };
                yield return Open(orders, levels);
                var flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Pack(flow, 0.35f, true);
                yield return Wait(0.8f);
                flow.Depart();
                yield return SkipToEnd(flow);
                Report(flow, $"story {orders.Length}");
                yield return Shot($"story_result{orders.Length}");
                if (flow.LastResult != null)
                    foreach (var one in flow.LastResult.Deliveries) log.AppendLine($"  reply: {one.Reply}");
            }
            Flush();
            GameInput.Scripted = false;
        }

        // 적재 중 물리 끌기, 가장자리 놓기, 회전 각도, 우클릭 빼기 확인
        IEnumerator CarryTest()
        {
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 3 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "box_l", 1.0f, 0f);
            yield return Place(flow, 0, "box_s", 1.0f, 1.02f);
            var bottom = flow.Items[0];
            var top = flow.Items[1];
            float bottomY = bottom.transform.position.y, topY = top.transform.position.y;
            GameInput.ScriptedWorld = bottom.WorldBounds.center;
            GameInput.ScriptedDown = GameInput.ScriptedHeld = true;
            yield return null;
            GameInput.ScriptedDown = false;
            log.AppendLine($"carry: picked={flow.Loading.Carried == bottom}");
            for (int i = 0; i < 40; i++)
            {
                GameInput.ScriptedWorld += Vector2.up * 0.03f;
                yield return null;
            }
            yield return Wait(0.4f);
            log.AppendLine($"carry: bottom up={bottom.transform.position.y - bottomY:F2} top up={top.transform.position.y - topY:F2}");
            yield return Shot("carry_lift");
            GameInput.ScriptedHeld = false;
            GameInput.ScriptedUp = true;
            yield return null;
            GameInput.ScriptedUp = false;
            yield return Wait(1f);
            log.AppendLine($"carry: released state={bottom.State} carried={flow.Loading.Carried != null}");

            bottom.Body.rotation = 7f;
            bottom.Rotate90();
            log.AppendLine($"carry: rotate from 7 -> {bottom.Body.rotation:F0}");

            var left = TruckView.BedRight - flow.Loadout.Vehicle.bedWidth;
            flow.Loading.BeginFromYard(flow.Contracts[0], Item("box_s"));
            bool placed = flow.Loading.Drop(new Vector2(left + 0.1f, TruckView.Floor + 1.6f), false);
            yield return Wait(0.5f);
            var edge = flow.Items[flow.Items.Count - 1];
            log.AppendLine($"carry: edge placed={placed} x={edge.transform.position.x - left:F2}");
            yield return Shot("carry_edge");

            var cat = CargoItem.Create(Item("catbox"), new Vector2(0f, 6f), 0f, flow.transform);
            var boxes = cat.GetComponents<BoxCollider2D>();
            foreach (var b in boxes) log.AppendLine($"carry: cat collider size={b.size} offset={b.offset}");
            Object.Destroy(cat.gameObject);

            int before = flow.Items.Count;
            GameInput.ScriptedWorld = top.WorldBounds.center;
            GameInput.ScriptedRightDown = true;
            yield return null;
            GameInput.ScriptedRightDown = false;
            yield return Wait(0.2f);
            log.AppendLine($"carry: right click items {before} -> {flow.Items.Count}");
            flow.Loading.BeginFromYard(flow.Contracts[0], Item("box_s"));
            bool front = flow.Loading.Drop(new Vector2(TruckView.BedRight + 0.1f, TruckView.Floor + 1.6f), false);
            yield return Wait(0.5f);
            var frontItem = flow.Items[flow.Items.Count - 1];
            log.AppendLine($"carry: front placed={front} x={frontItem.transform.position.x - TruckView.BedRight:F2} count={flow.Items.Count}");
            yield return Shot("carry_front");
            log.AppendLine($"carry: fishbowl upright={Item("fishbowl").mustStandUpright}");
            Flush();
            GameInput.Scripted = false;
        }

        // 배속: 단계별 도착 시간과 위험 통과 시 짐 상태 확인
        IEnumerator SpeedTest()
        {
            foreach (int level in new[] { 0, 1, 2 })
            {
                Setup(VehicleType.SmallTruck, 0, 0, false);
                PlayerPrefs.SetInt("career_speed", 2);
                PlayerPrefs.SetInt("career_pace", level);
                yield return Open(new[] { 1 }, new[] { 2 });
                var flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Place(flow, 0, "fishbowl", 1.0f, 0f);
                yield return Place(flow, 0, "box_l", 3.0f, 0f);
                flow.Depart();
                var drive = flow.Drive;
                if (drive == null) { flow.Loading.CanDepart(out var why); log.AppendLine($"speed {level}: depart failed {why}"); continue; }
                Time.timeScale = 4f;
                float start = Time.realtimeSinceStartup, top = 0f;
                while (flow.State == GameState.Driving && Time.realtimeSinceStartup - start < 120f)
                {
                    top = Mathf.Max(top, drive.Truck.ScrollSpeed);
                    yield return null;
                }
                Time.timeScale = 1f;
                log.AppendLine($"speed {level}: multiplier={Career.PaceMultiplier(GameDatabase.Instance.balance):F1} topScroll={top:F2} realTime={(Time.realtimeSinceStartup - start) * 4f:F1} route={drive.TotalTime:F1} state={flow.State} lost={flow.Items.FindAll(i => i.State == CargoState.Lost).Count}");
            }
            PlayerPrefs.DeleteKey("career_speed");
            PlayerPrefs.DeleteKey("career_pace");
            Flush();
            GameInput.Scripted = false;
        }

        // 어항 위 적재, 중간 하차 뒤 끈, 알람 차단, 화면 밖 회수 확인
        IEnumerator FixTest()
        {
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            var owner = flow.Contracts[0];
            yield return Place(flow, 0, "fishbowl", 2.4f, 0f);
            log.AppendLine($"fix: fish top free, empty={RequestEvaluator.IsMet(RequestType.FishTopFree, owner, flow.Items, 0, 0)}");
            yield return Place(flow, 0, "box_s", 2.4f, 1.6f);
            yield return Wait(1.2f);
            var fish = flow.Items.Find(i => i.Data.id == "fishbowl");
            var box = flow.Items.Find(i => i.Data.id == "box_s");
            log.AppendLine($"fix: fish top free, covered={RequestEvaluator.IsMet(RequestType.FishTopFree, owner, flow.Items, 0, 0)} boxY={box.transform.position.y:F2} fishY={fish.transform.position.y:F2}");
            yield return Shot("fix_fish");

            flow.Loading.ResetAll();
            Setup(VehicleType.WideTruck, 1, 0, false);
            yield return Open(new[] { 1, 2 }, new[] { 1, 1 });
            flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "box_l", 1.0f, 0f);
            yield return Place(flow, 1, "box_s", 1.0f, 1.6f);
            yield return Wait(0.8f);
            var low = flow.Items[0];
            flow.Loading.PlaceStrap(low.WorldBounds.center.x);
            flow.Straps.Tighten(flow.Items);
            var strap = flow.Straps.Straps[0];
            log.AppendLine($"fix: strap covers={strap.Covered.Count}");
            var leaving = flow.Items.FindAll(i => i.Owner == flow.Contracts[1]);
            flow.Straps.Forget(leaving);
            foreach (var item in leaving)
            {
                flow.Items.Remove(item);
                Object.Destroy(item.gameObject);
            }
            flow.Straps.Retighten(flow.Items);
            flow.Straps.UpdateView(true);
            log.AppendLine($"fix: after delivery covers={strap.Covered.Count} ties={strap.Ties.Count} visible={strap.Root.gameObject.activeSelf} strapped={low.IsStrapped}");

            Setup(VehicleType.SmallTruck, 0, 0, false);
            yield return Open(new[] { 3 }, new[] { 1 });
            flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "mattress", 2.4f, 0f);
            yield return Place(flow, 0, "alarm", 2.4f, 0.4f);
            var alarm = flow.Items.Find(i => i.Data.id == "alarm");
            log.AppendLine($"fix: alarm on mattress={Contacts.TouchesCushion(alarm, flow.Items)}");
            flow.Depart();
            Time.timeScale = 4f;
            bool shook = false;
            while (flow.State == GameState.Driving && flow.Drive.Elapsed < 17f)
            {
                shook |= alarm.Ringing;
                yield return null;
            }
            log.AppendLine($"fix: alarm shook={shook} elapsed={flow.Drive.Elapsed:F1}");
            Time.timeScale = 1f;

            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 1 });
            flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "box_s", 1.0f, 0f);
            var far = flow.Items[0];
            far.Body.gravityScale = 0f;
            far.Body.linearVelocity = Vector2.zero;
            far.Body.position = new Vector2(0f, 40f);
            yield return Wait(4f);
            log.AppendLine($"fix: offscreen 4s kept={flow.Items.Contains(far)}");
            yield return Wait(1.6f);
            log.AppendLine($"fix: offscreen 5.6s kept={flow.Items.Contains(far)} count={flow.Items.Count}");
            foreach (float seen in new[] { 0.1f, 0.5f })
            {
                yield return Place(flow, 0, "box_s", 1.0f, 0f);
                var edge = flow.Items[flow.Items.Count - 1];
                var cam = Camera.main;
                float right = cam.ViewportToWorldPoint(new Vector3(1f, 0.5f, 10f)).x;
                edge.Body.gravityScale = 0f;
                edge.Body.linearVelocity = Vector2.zero;
                var half = edge.WorldBounds.size.x / 2f;
                edge.Body.position = new Vector2(right + half - edge.WorldBounds.size.x * seen, 1f);
                yield return Wait(4.6f);
                log.AppendLine($"fix: visible {seen:P0} kept={flow.Items.Contains(edge)}");
                if (flow.Items.Contains(edge)) flow.Loading.ResetAll();
            }
            Flush();
            GameInput.Scripted = false;
        }

        // 같은 충격에 대한 짐별 튀는 속도 확인
        IEnumerator HopTest()
        {
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 5 }, new[] { 3 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            foreach (var id in new[] { "gymball", "box_s", "catbox", "mattress", "wardrobe", "fridge" })
            {
                flow.Loading.ResetAll();
                yield return Wait(0.2f);
                yield return Place(flow, 0, id, 3.0f, 0f);
                yield return Wait(0.8f);
                var item = flow.Items[0];
                float start = item.transform.position.y, peak = start;
                Random.InitState(3);
                PersonalityBehaviour.Kick(item, 2f);
                for (int i = 0; i < 70; i++)
                {
                    yield return new WaitForFixedUpdate();
                    peak = Mathf.Max(peak, item.transform.position.y);
                }
                log.AppendLine($"hop {id} mass={item.Data.mass}: peak rise={peak - start:F2}");
            }
            Flush();
            GameInput.Scripted = false;
        }

        IEnumerator SkipToEnd(GameFlow flow)
        {
            float guard = 0f;
            Time.timeScale = 3f;
            while (flow.State == GameState.Driving && guard < 60f)
            {
                if (!flow.Drive.Unloading) flow.Drive.DevSkip();
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            yield return Wait(0.5f);
        }

        // 의뢰별 배경, 도착 집, 배경 전환 확인
        IEnumerator PlaceTest()
        {
            for (int n = 1; n <= 5; n++)
            {
                Setup(VehicleType.WideTruck, 0, 0, false);
                yield return Open(new[] { n }, new[] { 1 });
                var flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Pack(flow, 0.3f);
                yield return Wait(0.8f);
                yield return Shot($"place{n}_loading");
                flow.Depart();
                if (flow.State != GameState.Driving) continue;
                yield return Wait(0.3f);
                flow.Drive.DevSkip();
                yield return Wait(1.9f);
                yield return Shot($"place{n}_house");
            }
            Setup(VehicleType.WideTruck, 0, 0, false);
            yield return Open(new[] { 3, 5, 4 }, new[] { 1, 1, 1 });
            var trip = GameFlow.Current;
            trip.BeginLoading();
            trip.CloseTutorial();
            yield return Pack(trip, 0.3f);
            yield return Wait(0.8f);
            trip.Depart();
            for (int leg = 0; leg < 2 && trip.State == GameState.Driving; leg++)
            {
                trip.Drive.DevSkip();
                float guard = 0f;
                while (trip.State == GameState.Driving && trip.Drive.Leg == leg && guard < 20f)
                {
                    guard += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return Wait(0.75f);
                yield return Shot($"place_change{leg}_mid");
                yield return Wait(2.2f);
                yield return Shot($"place_change{leg}_done");
            }
            log.AppendLine($"place: leg={trip.Drive.Leg} layers={FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Length}");
            trip.Retry();
            yield return Wait(2.2f);
            yield return Shot("place_retry");
            log.AppendLine($"place: retry leg={trip.Drive.Leg}");
            Flush();
            GameInput.Scripted = false;
        }

        // 명찰, 고양이 설명, 손힘 확인
        IEnumerator TuneTest()
        {
            Career.NewGame();
            Career.SignDebt();
            Career.AddReputation(250);
            SceneManager.LoadScene(SceneNames.Title);
            yield return Wait(0.8f);
            yield return Shot("tune_title");
            Setup(VehicleType.Cart, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 1 });
            var first = GameFlow.Current;
            first.BeginLoading();
            first.CloseTutorial();
            yield return Pack(first, 0.35f);
            yield return Wait(0.8f);
            first.Depart();
            float guard = 0f;
            while (first.State == GameState.Driving && guard < 30f)
            {
                if (!first.Drive.Unloading) first.Drive.DevSkip();
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Wait(0.4f);
            yield return Shot("tune_result");

            Setup(VehicleType.Cart, 0, 0, false);
            yield return Open(new[] { 2 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            for (int i = 0; i < flow.Pages.Count; i++)
            {
                if (flow.Pages[i].key != "catbox") continue;
                flow.ShowTutorial(i);
                yield return Wait(0.2f);
                yield return Shot($"tune_cat{i}");
                log.AppendLine($"cat page {i + 1}/{flow.Pages.Count}: {flow.Pages[i].text.Replace((char)10, ' ')}");
            }
            flow.CloseTutorial();

            foreach (var id in new[] { "box_s", "box_l", "fridge", "wardrobe" })
            {
                Setup(VehicleType.WideTruck, 0, 0, false);
                yield return Open(new[] { 1 }, new[] { 3 });
                flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Place(flow, 0, "fishbowl", 0.8f, 0f);
                yield return Place(flow, 0, "box_l", 2.4f, 0f);
                yield return Place(flow, 0, "fridge", 3.9f, 0f);
                if (id == "box_s") yield return Place(flow, 0, "box_s", 5.2f, 0f);
                if (id == "wardrobe") yield return Place(flow, 0, "wardrobe", 5.2f, 0f);
                // 출발 조건과 무관한 손힘 확인
                foreach (var contract in flow.Contracts)
                    foreach (var need in contract.Plan.requiredItems)
                        if (flow.Items.FindAll(i => i.Data == need.item).Count < need.count)
                            yield return Place(flow, 0, need.item.id, 5.2f, 1.3f);
                flow.Depart();
                if (flow.State != GameState.Driving) { flow.Loading.CanDepart(out var why); log.AppendLine($"hand {id}: not departed {why}"); continue; }
                yield return Wait(1.2f);
                var item = flow.Items.Find(i => i.Data.id == id);
                float from = item.transform.position.y;
                GameInput.ScriptedWorld = item.WorldBounds.center;
                GameInput.ScriptedDown = GameInput.ScriptedHeld = true;
                yield return null;
                GameInput.ScriptedDown = false;
                GameInput.ScriptedWorld += Vector2.up * 2f;
                yield return Wait(0.8f);
                float early = item.transform.position.y - from;
                yield return Wait(1.2f);
                log.AppendLine($"hand {id} mass={item.Data.mass}: lifted 0.8s={early:F2} 2s={item.transform.position.y - from:F2}");
                GameInput.ScriptedHeld = false;
                GameInput.ScriptedUp = true;
                yield return null;
                GameInput.ScriptedUp = false;
            }
            Flush();
            GameInput.Scripted = false;
        }

        IEnumerator UpdateTest()
        {
            log.AppendLine($"volume: setting={SaveService.MusicVolume:F1}/{SaveService.SoundVolume:F1} music={Music.OutputVolume:F3}");
            Career.NewGame();
            Career.SignDebt();
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            yield return Shot("up_board_start");

            foreach (var orders in new[] { new[] { 1 }, new[] { 1, 2 } })
            {
                Setup(VehicleType.Cart, 0, 0, false);
                yield return Open(orders, orders.Length > 1 ? new[] { 1, 1 } : new[] { 1 });
                var trip = GameFlow.Current;
                yield return Shot($"up_briefing{orders.Length}");
                trip.BeginLoading();
                trip.CloseTutorial();
                yield return Pack(trip, 0.35f);
                yield return Wait(0.8f);
                trip.Depart();
                int before = Career.Reputation;
                bool shot = false;
                float guard = 0f;
                while (trip.State == GameState.Driving && guard < 40f)
                {
                    if (!trip.Drive.Unloading) trip.Drive.DevSkip();
                    else if (!shot && trip.Drive.ResultOf(trip.Contracts[0]) != null)
                    {
                        shot = true;
                        yield return Wait(0.15f);
                        yield return Shot($"up_delivery{orders.Length}");
                    }
                    guard += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return Wait(0.4f);
                Report(trip, $"result{orders.Length}");
                var parts = new List<string>();
                if (trip.State == GameState.Result)
                    foreach (var one in trip.LastResult.Deliveries) parts.Add($"{one.Reputation}({one.Stars})");
                log.AppendLine($"reputation: {before}->{Career.Reputation} each={string.Join(",", parts)} title={ReputationRank.Title(Career.Reputation)}");
                yield return Shot($"up_result{orders.Length}");
                if (orders.Length == 1) Career.AddReputation(20);
            }

            Setup(VehicleType.Cart, 0, 0, false);
            yield return Open(new[] { 1 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Pack(flow, 0.35f);
            yield return Wait(0.8f);
            flow.Depart();
            int had = Career.Reputation;
            flow.Drive.Lose(flow.Items.Find(i => i.Data.id == "fishbowl"), "시험");
            yield return Wait(0.4f);
            log.AppendLine($"fail: state={flow.State} reputation {had}->{Career.Reputation}");
            yield return Shot("up_fail");
            SceneManager.LoadScene(SceneNames.StageSelect);
            yield return Wait(0.8f);
            yield return Shot("up_board_after");
            SceneManager.LoadScene(SceneNames.Title);
            yield return Wait(0.8f);
            yield return Shot("up_title");
            Flush();
            GameInput.Scripted = false;
        }

        IEnumerator FeatureTest()
        {
            Setup(VehicleType.Cart, 0, 1, false);
            yield return Open(new[] { 1 }, new[] { 1 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Place(flow, 0, "fishbowl", 0.8f, 0f);
            yield return Place(flow, 0, "box_s", 0.8f, 1.12f);
            yield return Place(flow, 0, "box_l", 2.6f, 0f);
            bool help = ClickName("Help");
            yield return Wait(0.2f);
            log.AppendLine($"help loading: click={help} open={flow.TutorialOpen}");
            yield return Shot("feat_help");
            flow.CloseTutorial();
            yield return Shot("feat_loading_cart");
            flow.Depart();
            var drive = flow.Drive;
            var contract = flow.Contracts[0];
            var request = contract.Plan.requests[0];
            while (flow.State == GameState.Driving && drive.Clock < 1.6f) yield return null;
            log.AppendLine($"latch: violated meets={drive.Meets(contract, request)}");
            yield return Shot("feat_latch");
            var box = flow.Items.Find(i => i.Data.id == "box_s");
            box.Body.position = new Vector2(TruckView.BedRight - 3.0f, TruckView.Floor + 1.45f);
            box.Body.linearVelocity = Vector2.zero;
            yield return Wait(1.2f);
            log.AppendLine($"latch: fixed now={RequestEvaluator.IsMet(request, contract, flow.Items, 0, 0)} meets={drive.Meets(contract, request)}");
            help = ClickName("Help");
            yield return Wait(0.2f);
            log.AppendLine($"help drive: click={help} open={flow.TutorialOpen} timeScale={Time.timeScale}");
            flow.CloseTutorial();
            log.AppendLine($"help drive: closed timeScale={Time.timeScale}");
            flow.TogglePause();
            yield return Wait(0.2f);
            yield return Shot("feat_pause");
            flow.TogglePause();
            while (flow.State == GameState.Driving && !drive.IsFired(0)) yield return null;
            yield return Wait(0.1f);
            var bump = GameObject.Find("Bump");
            log.AppendLine($"bump: wheelX={drive.Truck.WheelX:F2} bumpX={(bump != null ? bump.transform.position.x : 99f):F2} driverX={drive.Truck.DriverX:F2} speed={drive.Truck.ScrollSpeed:F2}");
            yield return Shot("feat_bump");
            drive.DevSkip();
            float guard = 0f;
            while (flow.State == GameState.Driving && guard < 30f) { guard += Time.unscaledDeltaTime; yield return null; }
            Report(flow, "skip");

            Setup(VehicleType.Cart, 0, 1, false);
            yield return Open(new[] { 2 }, new[] { 1 });
            flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            yield return Pack(flow, 0.35f);
            yield return Wait(0.8f);
            flow.Depart();
            drive = flow.Drive;
            Time.timeScale = 3f;
            while (flow.State == GameState.Driving && GameObject.Find("BrakeCue") == null) yield return null;
            Time.timeScale = 1f;
            int brake = drive.Route.FindIndex(e => e.hazard.type == HazardType.Brake);
            log.AppendLine($"cue cart: shown remaining={drive.Route[brake].time - drive.Elapsed:F2}");
            yield return Wait(0.15f);
            yield return Shot("feat_cue_cart");
            log.AppendLine($"cue cart: slow click={ClickName("Slow")}");
            yield return Wait(0.6f);
            log.AppendLine($"cue cart: active={drive.Slower.Active} speed={drive.Truck.ScrollSpeed:F2}/{drive.Truck.Vehicle.speed}");
            yield return Shot("feat_slow");
            while (flow.State == GameState.Driving && !drive.IsFired(brake)) yield return null;
            yield return Wait(0.2f);
            log.AppendLine($"cue cart: after brake shown={GameObject.Find("BrakeCue") != null} slowActive={drive.Slower.Active}");
            yield return Shot("feat_brake");
            Time.timeScale = 3f;
            guard = 0f;
            while (flow.State == GameState.Driving && guard < 30f) { guard += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 1f;
            Report(flow, "cue cart");
            log.AppendLine($"cart trip: clock={drive.Clock:F1} route={drive.TotalTime:F1}");

            foreach (bool nav in new[] { false, true })
            {
                Setup(VehicleType.SmallTruck, 4, 0, nav);
                yield return Open(new[] { 3 }, new[] { 1 });
                flow = GameFlow.Current;
                flow.BeginLoading();
                flow.CloseTutorial();
                yield return Pack(flow, 0.35f);
                yield return Wait(0.8f);
                Strap(flow);
                yield return Wait(0.5f);
                flow.Depart();
                drive = flow.Drive;
                int hill = drive.Route.FindIndex(e => e.hazard.type == HazardType.Uphill);
                brake = drive.Route.FindIndex(e => e.hazard.type == HazardType.Brake);
                Time.timeScale = 3f;
                while (flow.State == GameState.Driving && !drive.IsFired(hill)) yield return null;
                Time.timeScale = 1f;
                yield return Wait(2.4f);
                log.AppendLine($"uphill: road angle={drive.Truck.Road.localEulerAngles.z:F1} bed angle={drive.Truck.Angle:F1}");
                yield return Shot($"feat_uphill_nav{(nav ? 1 : 0)}");
                Time.timeScale = 3f;
                while (flow.State == GameState.Driving && drive.Route[brake].time - drive.Elapsed > 1f) yield return null;
                Time.timeScale = 1f;
                yield return Wait(0.2f);
                log.AppendLine($"cue truck nav={nav}: shown={GameObject.Find("BrakeCue") != null} state={flow.State}");
                if (flow.State == GameState.Failed) Report(flow, "cue truck");
                yield return Shot($"feat_cue_truck_nav{(nav ? 1 : 0)}");
            }
            Flush();
            GameInput.Scripted = false;
        }


        bool ClickIn(string canvasName, string name)
        {
            var canvas = GameObject.Find(canvasName);
            if (canvas == null) return false;
            foreach (var button in canvas.GetComponentsInChildren<Button>())
            {
                if (button.name != name || !Hit(button.transform, out var data)) continue;
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
                return true;
            }
            return false;
        }

        IEnumerator Trip(string name, int[] orders, int[] levels, VehicleType vehicle, int straps, int slows, bool nav)
        {
            Setup(vehicle, straps, slows, nav);
            yield return Open(orders, levels, true, name);
            var flow = GameFlow.Current;
            log.AppendLine($"{name}: click start={Click("적재 시작")}");
            yield return Wait(0.2f);
            int pages = 0;
            if (flow.TutorialOpen) yield return Shot($"{name}_tutorial");
            while (flow.TutorialOpen && pages < 16)
            {
                if (!Click("다음") && !Click("시작")) break;
                pages++;
                yield return Wait(0.2f);
            }
            log.AppendLine($"{name}: tutorial pages={pages} closed={!flow.TutorialOpen}");
            flow.CloseTutorial();
            log.AppendLine($"{name}: yard press={PressYard(flow)}");
            yield return Wait(0.3f);
            yield return Shot($"{name}_empty");
            yield return Pack(flow, 0.5f);
            yield return Wait(1.5f);
            Strap(flow);
            yield return Wait(0.6f);
            yield return Shot($"{name}_loading");
            int total = 0;
            foreach (var c in flow.Contracts) total += c.Plan.ItemTotal;
            log.AppendLine($"{name}: click depart={Click("출발")} items={flow.Items.Count}/{total} straps={flow.Straps.Used}/{flow.Straps.Limit}");
            if (flow.State != GameState.Driving)
            {
                flow.Loading.CanDepart(out var reason);
                log.AppendLine($"{name}: depart blocked: {reason}");
                yield break;
            }
            if (slows > 0)
            {
                yield return Wait(0.4f);
                log.AppendLine($"{name}: slow button={ClickName("Slow")}");
            }
            yield return Drive(flow, name, true);
            yield return Wait(0.6f);
            yield return Shot($"{name}_end");
            Report(flow, name + " hand");
            flow.Retry();
            yield return Wait(0.3f);
            yield return Drive(flow, name, false);
            Report(flow, name + " nohand");
            Flush();
            GameInput.Scripted = false;
        }

        IEnumerator Layout()
        {
            Setup(VehicleType.WideTruck, 4, 2, true);
            yield return Open(new[] { 5 }, new[] { 3 });
            var flow = GameFlow.Current;
            flow.BeginLoading();
            flow.CloseTutorial();
            foreach (var (id, dx, bottom) in new[]
            {
                ("wardrobe", 0.82f, 0f), ("fridge", 2.15f, 0f), ("mattress", 4.05f, 0f), ("box_s", 5.7f, 0f),
                ("tv", 3.38f, 0.62f), ("quilt", 4.85f, 0.62f), ("fishbowl", 4.85f, 1.34f),
            })
                yield return Place(flow, 0, id, dx, bottom);
            yield return Wait(1f);
            foreach (var id in new[] { "tv", "fishbowl", "fridge", "wardrobe" })
            {
                var item = flow.Items.Find(i => i.Data.id == id);
                if (item != null && !item.IsStrapped) flow.Loading.PlaceStrap(item.transform.position.x);
                yield return Wait(0.2f);
            }
            yield return Shot("layout_loading");
            flow.Depart();
            log.AppendLine($"layout: departed={flow.State == GameState.Driving} straps={flow.Straps.Used}");
            if (flow.State != GameState.Driving) yield break;
            for (int run = 1; run <= 4; run++)
            {
                yield return Drive(flow, "layout" + run, run <= 2);
                yield return Wait(0.5f);
                Report(flow, run <= 2 ? $"layout hand{run}" : $"layout nohand{run}");
                if (run == 4) break;
                flow.Retry();
                yield return Wait(0.3f);
            }
            GameInput.Scripted = false;
        }

        void Report(GameFlow flow, string label)
        {
            if (flow.State == GameState.Result)
            {
                var r = flow.LastResult;
                var parts = new List<string>();
                foreach (var one in r.Deliveries)
                    parts.Add($"[{one.Contract.Data.number} L{one.Contract.Level} failed={one.Failed} pay={one.Pay}/{one.Contract.Plan.MaxPay(flow.Db.balance.requestBonus)} stars={one.Stars}]");
                log.AppendLine($"{label}: ARRIVED total={r.Total} lost={flow.Drive.LostCount} {string.Join(" ", parts)}");
            }
            else if (flow.State == GameState.Failed)
                log.AppendLine($"{label}: FAILED t={flow.Drive.Elapsed:F1} {flow.LastFailure.Replace('\n', ' ')}");
            else log.AppendLine($"{label}: TIMEOUT state={flow.State}");
        }

        void Strap(GameFlow flow)
        {
            int count = flow.Straps.Limit;
            float width = flow.Loadout.Vehicle.bedWidth;
            float left = TruckView.BedRight - width;
            foreach (var id in new[] { "fishbowl", "tv", "gymball" })
            {
                var weak = flow.Items.Find(item => item.Data.id == id);
                if (weak != null && !weak.IsStrapped && count > 0 && flow.Loading.PlaceStrap(weak.transform.position.x)) count--;
            }
            for (int i = 0; i < count; i++) flow.Loading.PlaceStrap(left + width * (i + 1f) / (count + 1f));
        }

        IEnumerator Pack(GameFlow flow, float wait, bool requiredOnly = false)
        {
            var order = new[] { "wardrobe", "fridge", "mattress", "box_l", "quilt", "catbox", "box_s", "alarm", "gymball", "fishbowl", "tv" };
            float width = flow.Loadout.Vehicle.bedWidth;
            float left = TruckView.BedRight - width;
            foreach (var id in order)
                foreach (var contract in flow.Contracts)
                    foreach (var entry in contract.Plan.items)
                    {
                        if (entry.item.id != id) continue;
                        int copies = requiredOnly ? contract.Plan.RequiredCount(entry.item) : entry.count;
                        for (int c = 0; c < copies; c++)
                        {
                            var size = entry.item.size;
                            float bestY = float.MaxValue, bestX = 0f, surfaceAt = 0f;
                            Physics2D.SyncTransforms();
                            for (float x = left + size.x / 2f + 0.02f; x <= TruckView.BedRight - size.x / 2f - 0.02f; x += 0.05f)
                            {
                                float top = TruckView.Floor, surface = TruckView.Floor;
                                foreach (var item in flow.Items)
                                {
                                    var b = item.WorldBounds;
                                    if (Mathf.Min(x + size.x / 2f, b.max.x) - Mathf.Max(x - size.x / 2f, b.min.x) <= 0.02f) continue;
                                    surface = Mathf.Max(surface, b.max.y);
                                    top = Mathf.Max(top, b.max.y + (item.Data.crushLoad > 0f || item.Data.round ? 2f : 0f));
                                }
                                if (top < bestY - 0.01f) { bestY = top; bestX = x; surfaceAt = surface; }
                            }
                            float y = surfaceAt + size.y / 2f + 0.04f;
                            if (bestY == float.MaxValue || y + size.y / 2f > 4.4f) { log.AppendLine($"  skip {id} (no room)"); continue; }
                            flow.Loading.BeginFromYard(contract, entry.item);
                            if (!flow.Loading.Drop(new Vector2(bestX, y), false)) log.AppendLine($"  drop rejected {id}");
                            yield return Wait(wait);
                        }
                    }
        }

        IEnumerator Drive(GameFlow flow, string name, bool useHand)
        {
            var drive = flow.Drive;
            var homes = new Dictionary<CargoItem, Vector2>();
            foreach (var item in flow.Items) homes[item] = item.transform.position;
            var gone = new HashSet<CargoItem>();
            Time.timeScale = 3f;
            float guard = 0f;
            bool early = false, unloading = false;
            int slowed = -1, caught = 0;
            while (flow.State == GameState.Driving && guard < 90f)
            {
                guard += Time.unscaledDeltaTime;
                foreach (var item in new List<CargoItem>(flow.Items))
                    if (item != null && item.State == CargoState.Lost && gone.Add(item))
                        log.AppendLine($"  lost {item.Data.id} t={drive.Elapsed:F1} {item.LastCause}");
                if (useHand && !early && drive.Elapsed > 6.5f) { early = true; yield return Shot($"{name}_drive"); }
                if (useHand && drive.Unloading && !unloading && drive.ResultOf(flow.Contracts[drive.Leg]) != null)
                {
                    unloading = true;
                    yield return Wait(0.1f);
                    yield return Shot($"{name}_poof");
                }
                if (useHand && !drive.Unloading)
                {
                    if (drive.TryNextEvent(out var next, out float remain) && next.hazard.type == HazardType.Brake
                        && remain < 1.2f && slowed != (int)next.time)
                    {
                        slowed = (int)next.time;
                        drive.SlowDown();
                    }
                    var falling = flow.Items.Find(i => i.State == CargoState.Free && !drive.OnBed(i));
                    if (falling != null && !drive.Hand.Locked && drive.Hand.Grip > 20f && homes.ContainsKey(falling))
                    {
                        GameInput.ScriptedWorld = falling.WorldBounds.center;
                        GameInput.ScriptedDown = GameInput.ScriptedHeld = true;
                        yield return null;
                        GameInput.ScriptedDown = false;
                        GameInput.ScriptedWorld = homes[falling] + Vector2.up * 0.2f;
                        yield return Wait(0.3f);
                        GameInput.ScriptedHeld = false;
                        GameInput.ScriptedUp = true;
                        yield return null;
                        GameInput.ScriptedUp = false;
                        if (falling != null && falling.State != CargoState.Lost && drive.OnBed(falling)) caught++;
                    }
                }
                yield return null;
            }
            if (useHand) log.AppendLine($"{name}: caught={caught} slowUsed={drive.Slower.Used} clock={drive.Clock:F1}/{drive.TotalTime:F1}");
            GameInput.ScriptedHeld = GameInput.ScriptedDown = false;
            Time.timeScale = 1f;
        }

        bool Click(string label)
        {
            foreach (var text in GameObject.Find("Canvas").GetComponentsInChildren<Text>())
            {
                if (text.text != label) continue;
                var button = text.GetComponentInParent<Button>();
                if (button == null || !button.interactable || !Hit(button.transform, out var data)) continue;
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
                return true;
            }
            return false;
        }

        bool ClickName(string name)
        {
            foreach (var button in GameObject.Find("Canvas").GetComponentsInChildren<Button>())
            {
                if (button.name != name || !button.interactable || !Hit(button.transform, out var data)) continue;
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
                return true;
            }
            return false;
        }

        static bool Hit(Transform target, out PointerEventData data)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)target;
            data = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left,
            };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, results);
            return results.Count > 0 && results[0].gameObject.transform.IsChildOf(target);
        }

        bool PressYard(GameFlow flow)
        {
            foreach (var handler in GameObject.Find("Canvas").GetComponentsInChildren<PressHandler>())
            {
                if (!Hit(handler.transform, out var data)) return false;
                ExecuteEvents.Execute(handler.gameObject, data, ExecuteEvents.pointerDownHandler);
                bool carried = flow.Loading.Carried != null;
                flow.Loading.Drop(Vector2.zero, true);
                return carried && flow.Items.Count == 0;
            }
            return false;
        }

        IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors++;
            if (errors < 30) log.AppendLine($"ERROR: {message}\n{stack}");
        }
    }
}
#endif
