using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BumpAhead.EditorTools
{
    public static class ProjectSetup
    {
        const string Root = "Assets/_Project";
        const string ArtPath = Root + "/Resources/Art";
        const string DataPath = Root + "/Resources/Data";

        static readonly Dictionary<string, ItemData> Items = new Dictionary<string, ItemData>();
        static readonly Dictionary<HazardType, HazardData> Hazards = new Dictionary<HazardType, HazardData>();

        // 데이터 에셋과 씬 생성
        public static void Run()
        {
            AssetDatabase.Refresh();
            ImportArt();
            ImportFont();
            ImportMusic();
            CreateData();
            CreateScenes();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[CargoSetup] 완료");
        }

        static void ImportArt()
        {
            foreach (var file in Directory.GetFiles(ArtPath, "*.png"))
            {
                var path = file.Replace('\\', '/');
                var name = Path.GetFileNameWithoutExtension(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = name.StartsWith("ui_") ? 100 : name == "white" ? 4 : 32;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                if (name.StartsWith("ui_"))
                {
                    float b = name == "ui_order" ? 9f : name == "ui_bubble" || name == "ui_board" ? 7f : 5f;
                    settings.spriteBorder = new Vector4(b, b, b, b);
                }
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        static void ImportMusic()
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(Root + "/Resources/Audio/bgm.mp3");
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        static void ImportFont()
        {
            var importer = AssetImporter.GetAtPath(Root + "/Resources/Fonts/neodgm.ttf") as TrueTypeFontImporter;
            if (importer == null) return;
            importer.fontTextureCase = FontTextureCase.Dynamic;
            importer.fontSize = 16;
            importer.fontRenderingMode = FontRenderingMode.Smooth;
            importer.includeFontData = true;
            importer.SaveAndReimport();
        }

        static Sprite Art(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtPath}/{name}.png");

        static T Asset<T>(string folder, string name) where T : ScriptableObject
        {
            Directory.CreateDirectory($"{DataPath}/{folder}");
            AssetDatabase.Refresh();
            var path = string.IsNullOrEmpty(folder) ? $"{DataPath}/{name}.asset" : $"{DataPath}/{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        static void Item(string id, string name, float w, float h, float mass, int price,
            PersonalityType personality = PersonalityType.None, string excited = null, float friction = 0.7f,
            bool upright = false, bool cushion = false, bool fragile = false,
            float crush = 0f, string pressed = null, bool round = false, float topHeavy = 0f, string tutorial = null)
        {
            var d = Asset<ItemData>("Items", id);
            d.id = id;
            d.displayName = name;
            d.size = new Vector2(Mathf.Round(w * 32f) / 32f, Mathf.Round(h * 32f) / 32f);
            d.mass = mass;
            d.friction = friction;
            d.price = price;
            d.personality = personality;
            d.sprite = Art(id);
            d.excitedSprite = excited == null ? null : Art(excited);
            d.mustStandUpright = upright;
            d.isCushion = cushion;
            d.fragile = fragile;
            d.crushLoad = crush;
            d.round = round;
            d.topHeavy = topHeavy;
            d.tutorial = tutorial;
            d.pressedSprite = pressed == null ? null : Art(pressed);
            EditorUtility.SetDirty(d);
            Items[id] = d;
        }

        // 짐별 충돌 범위 프리팹(이미 있으면 사용자가 고친 값을 유지)
        static void HitPrefabs()
        {
            const string folder = "Assets/_Project/Prefabs/Items";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            foreach (var pair in Items)
            {
                var d = pair.Value;
                string path = $"{folder}/{pair.Key}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                {
                    var go = new GameObject(pair.Key);
                    var preview = new GameObject("Preview");
                    preview.transform.SetParent(go.transform, false);
                    preview.AddComponent<SpriteRenderer>().sprite = d.sprite;
                    var s = d.size;
                    if (d.round) go.AddComponent<CircleCollider2D>().radius = (s.x - 0.02f) / 2f;
                    else if (pair.Key == "catbox" || pair.Key == "fishbowl")
                    {
                        // 몸통과 머리 두 칸: 윗부분이 좁은 윤곽에 맞춤
                        float bodyRatio = pair.Key == "catbox" ? 0.6f : 0.77f;
                        var head = pair.Key == "catbox" ? new Vector2(0.66f, 0.26f) : new Vector2(0.68f, 0.23f);
                        float bodyH = s.y * bodyRatio;
                        var body = go.AddComponent<BoxCollider2D>();
                        body.size = new Vector2(s.x - 0.03f, bodyH - 0.02f);
                        body.offset = new Vector2(0f, -s.y / 2f + bodyH / 2f);
                        var top = go.AddComponent<BoxCollider2D>();
                        top.size = new Vector2(s.x * head.x, s.y * head.y);
                        top.offset = new Vector2(0f, -s.y / 2f + bodyH + top.size.y / 2f - 0.01f);
                    }
                    else
                    {
                        var box = go.AddComponent<BoxCollider2D>();
                        box.size = new Vector2(s.x - 0.03f, s.y - 0.02f);
                    }
                    PrefabUtility.SaveAsPrefabAsset(go, path);
                    Object.DestroyImmediate(go);
                }
                d.hitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                EditorUtility.SetDirty(d);
            }
        }

        static TutorialPage Page(string key, string text) => new TutorialPage { key = key, text = text };

        static void Hazard(HazardType type, string name, float slow, string icon, string tutorial = null)
        {
            var d = Asset<HazardData>("Hazards", type.ToString());
            d.type = type;
            d.displayName = name;
            d.slowFactor = slow;
            d.icon = Art(icon);
            d.tutorial = tutorial;
            EditorUtility.SetDirty(d);
            Hazards[type] = d;
        }

        static VehicleData Vehicle(VehicleType type, string name, string description, int price, float bed,
            float frontWall, float speed, string icon, string cab, float routeScale = 1f)
        {
            var v = Asset<VehicleData>("Vehicles", type.ToString());
            v.type = type;
            v.displayName = name;
            v.description = description;
            v.price = price;
            v.bedWidth = bed;
            v.frontWall = frontWall;
            v.speed = speed;
            v.slowSpeed = speed * 0.44f;
            v.routeScale = routeScale;
            v.icon = Art(icon);
            v.cabSprite = cab;
            EditorUtility.SetDirty(v);
            return v;
        }

        static UpgradeData Upgrade(UpgradeType type, string name, string description, int price, int max, string icon)
        {
            var u = Asset<UpgradeData>("Upgrades", type.ToString());
            u.type = type;
            u.displayName = name;
            u.description = description;
            u.price = price;
            u.max = max;
            u.icon = Art(icon);
            EditorUtility.SetDirty(u);
            return u;
        }

        static OrderData Order(int number, string title, string sky, float roughness, params OrderPlan[] levels)
        {
            var order = Asset<OrderData>("Orders", $"Order{number}");
            order.number = number;
            order.title = title;
            order.skyName = sky;
            order.roughness = roughness;
            order.levels = levels;
            EditorUtility.SetDirty(order);
            return order;
        }

        // 경로 형식: 시각:종류(B 방지턱, S 급제동, U 오르막, G 자갈길)
        static OrderPlan Plan(VehicleType vehicle, int price, int fee, float duration, string letter,
            string need, string extra, string route, params RequestType[] requests)
        {
            var required = new List<ItemCount>();
            var all = new List<ItemCount>();
            foreach (var (id, n) in Parse(need))
            {
                required.Add(new ItemCount { item = Items[id], count = n });
                all.Add(new ItemCount { item = Items[id], count = n });
            }
            foreach (var (id, n) in Parse(extra))
            {
                int found = all.FindIndex(e => e.item == Items[id]);
                if (found < 0) all.Add(new ItemCount { item = Items[id], count = n });
                else all[found] = new ItemCount { item = Items[id], count = all[found].count + n };
            }
            var timeline = new List<TimelineEvent>();
            foreach (var part in route.Split(' '))
            {
                var pair = part.Split(':');
                var type = pair[1] == "B" ? HazardType.Bump : pair[1] == "S" ? HazardType.Brake
                    : pair[1] == "U" ? HazardType.Uphill : HazardType.Gravel;
                timeline.Add(new TimelineEvent { time = float.Parse(pair[0]), hazard = Hazards[type] });
            }
            return new OrderPlan
            {
                minVehicle = vehicle, price = price, fee = fee, duration = duration, letter = letter,
                requiredItems = required.ToArray(), items = all.ToArray(), timeline = timeline.ToArray(), requests = requests,
            };
        }

        // 단계마다 성공, 아쉬움, 실패 순서의 고객 반응
        static void Replies(OrderData order, params string[] lines)
        {
            for (int i = 0; i < order.levels.Length; i++)
            {
                order.levels[i].praise = lines[i * 3];
                order.levels[i].regret = lines[i * 3 + 1];
                order.levels[i].complaint = lines[i * 3 + 2];
            }
            EditorUtility.SetDirty(order);
        }

        static IEnumerable<(string id, int n)> Parse(string list)
        {
            foreach (var part in list.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split('*');
                yield return (pair[0], pair.Length > 1 ? int.Parse(pair[1]) : 1);
            }
        }

        static void CreateData()
        {
            Item("box_s", "상자(소)", 0.7f, 0.7f, 0.8f, 8000);
            Item("box_l", "상자(대)", 1.5f, 1.0f, 1.6f, 8000);
            Item("mattress", "매트리스", 2.7f, 0.6f, 2.0f, 12000, friction: 0.95f, cushion: true);
            Item("wardrobe", "옷장", 1.6f, 2.5f, 4.0f, 30000);
            Item("fridge", "냉장고", 1.0f, 2.2f, 4.5f, 25000, upright: true);
            Item("fishbowl", "어항", 1.2f, 1.1f, 1.4f, 15000, excited: "fishbowl_scared", upright: true, fragile: true,
                crush: 1.5f, pressed: "fishbowl_cracked",
                tutorial: "어항은 눌리거나 세게 부딪히면 깨집니다.\n금이 가면 위의 짐을 치웁니다.\n\n" +
                    "매트리스에 놓으면 충격을 덜 받습니다.\n흔들리는 자리는 끈으로 고정합니다.");
            Item("catbox", "고양이", 1.0f, 1.1f, 1.0f, 20000, PersonalityType.Cat, "catbox_startled",
                tutorial: "고양이는 급제동과 알람에 놀랍니다.\n매트리스에 닿게 실으면 놀라지 않습니다.\n\n" +
                    "급제동 직전에 감속해도 놀라지 않습니다.\n놀란 고양이는 끌어서 상자에 돌려놓습니다.");
            Item("alarm", "알람", 0.6f, 0.7f, 0.5f, 10000, PersonalityType.Alarm, "alarm_ring",
                tutorial: "알람은 흔들린 뒤 울립니다.\n누르고 있거나 매트리스에 닿게 합니다.");
            Item("quilt", "압축 이불", 1.5f, 0.7f, 0.9f, 15000, PersonalityType.Quilt, "quilt_big", friction: 0.85f,
                tutorial: "압축 이불은 달리면 부풀며 짐을 밀어냅니다.\n위에 짐을 얹으면 멈춥니다.");
            Item("gymball", "짐볼", 1.0f, 1.0f, 0.35f, 12000, PersonalityType.Ball, friction: 0.6f, round: true,
                tutorial: "짐볼은 구르고 튑니다.\n짐 사이에 끼웁니다.");
            Item("tv", "TV", 1.3125f, 1.1875f, 1.0f, 25000, PersonalityType.Tv, friction: 0.9f, upright: true,
                crush: 0.3f, pressed: "tv_cracked", topHeavy: 0.22f,
                tutorial: "TV는 넘어지거나 눌리면 깨집니다.\n위에는 짐을 올리지 않습니다.\n\n" +
                    "세워서 싣고 끈으로 고정하면\n넘어지지 않게 지킬 수 있습니다.");

            HitPrefabs();
            Hazard(HazardType.Bump, "방지턱", 0.55f, "icon_bump");
            Hazard(HazardType.Brake, "급제동", 0.55f, "icon_brake");
            Hazard(HazardType.Uphill, "오르막", 1.4f, "icon_uphill");
            Hazard(HazardType.Gravel, "자갈길", 0.55f, "icon_gravel",
                "자갈길에서는 짐이 계속 덜컹거립니다.\n감속하면 덜 흔들립니다.");

            var balance = Asset<BalanceData>("", "Balance");
            var defaults = ScriptableObject.CreateInstance<BalanceData>();
            EditorUtility.CopySerialized(defaults, balance);
            balance.name = "Balance";
            Object.DestroyImmediate(defaults);
            EditorUtility.SetDirty(balance);

            var vehicles = new[] {
                Vehicle(VehicleType.Cart, "손수레", "좁은 짐칸", 150000, 3.6f, 1.1f, 1.7f, "icon_cart", "", routeScale: 0.8f),
                Vehicle(VehicleType.SmallTruck, "작은 트럭", "넓은 짐칸", 120000, 4.8f, 2.5f, 5f, "truck_cab_blue", "truck_cab_blue"),
                Vehicle(VehicleType.WideTruck, "넓은 트럭", "가장 넓은 짐칸", 280000, 6.0f, 2.5f, 5f, "truck_cab", "truck_cab") };
            var upgrades = new[] {
                Upgrade(UpgradeType.Strap, "끈", "끈 1개 추가", 30000, 4, "icon_strap"),
                Upgrade(UpgradeType.Slow, "감속", "감속 1회 추가", 30000, 2, "icon_slow"),
                Upgrade(UpgradeType.Speed, "배속", "최대 배속 +1(위험은 그대로)", 60000, 2, "icon_speed"),
                Upgrade(UpgradeType.Navigation, "내비게이션", "경로 위험 표시", 40000, 1, "icon_nav"),
                Upgrade(UpgradeType.Gloves, "작업 장갑", "손힘 소모 감소", 40000, 1, "icon_gloves"),
                Upgrade(UpgradeType.Mat, "미끄럼 방지 매트", "짐 밀림 감소", 50000, 1, "icon_mat"),
                Upgrade(UpgradeType.Padding, "완충재", "충격과 눌림 보호", 50000, 1, "icon_padding") };

            const VehicleType Cart = VehicleType.Cart, Small = VehicleType.SmallTruck, Wide = VehicleType.WideTruck;

            var o1 = Order(1, "금붕어 집", "sky_morning", 0.8f,
                Plan(Cart, 0, 30000, 15, "금붕어만 무사히\n부탁드립니다.",
                    "fishbowl", "box_s*2 box_l mattress", "4:B 8:B 12:B", RequestType.FishTopFree),
                Plan(Cart, 30000, 70000, 33, "금붕어 용품도\n함께 옮겨 주세요.",
                    "fishbowl box_l", "box_l box_s*2 mattress box_s", "6:B 14:B 21:B 29:B",
                    RequestType.FishTopFree, RequestType.FishCushion),
                Plan(Small, 70000, 180000, 52, "이번에는 집을\n통째로 옮깁니다.",
                    "fishbowl box_l fridge", "wardrobe box_l box_s*2 mattress box_s", "8:B 17:S 27:B 36:U 46:B",
                    RequestType.FishTopFree, RequestType.FishCushion));
            var o2 = Order(2, "고양이 집", "sky_noon", 0.85f,
                Plan(Cart, 0, 36000, 16, "고양이가 겁이 많습니다.\n조심히 부탁드립니다.",
                    "catbox", "box_s*2 box_l mattress", "4:B 9:S 13:B", RequestType.NoStartle),
                Plan(Cart, 30000, 76000, 35, "금붕어도 키웁니다.\n고양이와 떨어뜨려 주세요.",
                    "catbox fishbowl", "box_s*2 box_l mattress box_s", "6:B 13:S 20:B 28:S",
                    RequestType.NoStartle, RequestType.FishCatApart),
                Plan(Small, 70000, 190000, 54, "큰 가구가 많습니다.\n고양이를 부탁드립니다.",
                    "catbox fishbowl wardrobe", "fridge mattress box_s*2 box_l box_s", "8:B 17:S 27:B 36:U 44:S 48:B",
                    RequestType.NoStartle, RequestType.FishCatApart));
            var o3 = Order(3, "아침형 하숙생", "sky_day", 1f,
                Plan(Small, 0, 50000, 17, "알람이 자주 울립니다.\n조심히 부탁드립니다.",
                    "alarm", "box_l mattress box_s*2", "4:B 8:U 14:S", RequestType.NoAlarm),
                Plan(Small, 45000, 95000, 36, "냉장고와 금붕어도\n부탁드립니다.",
                    "alarm fridge", "fishbowl mattress box_s*2 box_l box_s", "5:B 11:U 20:S 26:U 32:B",
                    RequestType.NoAlarm, RequestType.FishTopFree),
                Plan(Wide, 90000, 250000, 56, "하숙집 짐을 전부\n옮겨 주세요.",
                    "alarm fridge wardrobe", "fishbowl catbox mattress box_s*2 box_l*2 box_s", "7:B 15:U 25:S 33:U 42:B 50:S",
                    RequestType.NoAlarm, RequestType.FishTopFree));
            var o4 = Order(4, "겨울 이불", "sky_rain", 1f,
                Plan(Small, 0, 54000, 17, "겨울 이불을 압축해 두었습니다.\n부풀지 않게 부탁드립니다.",
                    "quilt", "box_s*2 box_l mattress", "4:S 8:B 12:U", RequestType.QuiltSmall),
                Plan(Small, 45000, 100000, 36, "고양이가 아끼는 이불입니다.\n냉장고도 부탁드립니다.",
                    "quilt fridge", "catbox mattress box_s*2 box_l box_s", "5:S 11:B 18:U 25:S 32:B",
                    RequestType.QuiltSmall, RequestType.NoStartle),
                Plan(Wide, 90000, 260000, 56, "겨울 살림 전부입니다.\n잘 부탁드립니다.",
                    "quilt fridge wardrobe", "catbox alarm fishbowl mattress box_s*2 box_l box_s", "7:S 14:B 23:U 31:B 33:S 41:U 49:B",
                    RequestType.QuiltSmall, RequestType.NoStartle));
            var o5 = Order(5, "신혼집 이사", "sky_night", 1f,
                Plan(Small, 0, 70000, 18, "신혼집에 TV를 보냅니다.\n특히 조심해 주세요.",
                    "tv", "gymball box_s*2 box_l", "4:B 9:S 14:U", RequestType.TvBallApart),
                Plan(Wide, 60000, 120000, 38, "금붕어도 같이 갑니다.\n자갈길 주의 바랍니다.",
                    "tv fishbowl", "gymball mattress quilt box_s*2 box_s", "5:B 14:S 22:G 29:B 34:S",
                    RequestType.TvBallApart, RequestType.FishTopFree),
                Plan(Wide, 110000, 250000, 60, "살림을 모두 옮깁니다.\nTV는 꼭 부탁드립니다.",
                    "tv fishbowl wardrobe", "gymball catbox alarm quilt mattress fridge box_s*2 box_s", "7:B 18:S 28:U 40:G 48:B 52:S",
                    RequestType.TvBallApart, RequestType.FishTopFree));

            Replies(o1,
                "금붕어가 잘 왔습니다. 용품도 맡기겠습니다.",
                "금붕어는 왔는데 위에 짐이 얹혀 있었습니다.",
                "금붕어를 기다렸는데 받지 못했습니다.",
                "어항을 새로 꾸몄습니다. 다음은 집 전체입니다.",
                "짐은 받았습니다. 어항은 더 조심해 주세요.",
                "빠진 짐이 있어 어항을 놓지 못했습니다.",
                "새집 정리가 끝났습니다. 금붕어도 편해 보입니다.",
                "이사는 마쳤지만 어항이 계속 걱정이었습니다.",
                "중요한 짐이 빠졌습니다. 다시 알아보겠습니다.");
            Replies(o2,
                "고양이가 얌전히 왔습니다. 정말 고맙습니다.",
                "고양이가 놀랐는지 상자에서 나오지 않습니다.",
                "고양이를 받지 못했습니다. 연락 부탁드립니다.",
                "둘 다 편안합니다. 큰 짐도 맡기고 싶습니다.",
                "도착은 했는데 고양이가 많이 예민해졌습니다.",
                "짐이 빠졌습니다. 아이들이 걱정입니다.",
                "고양이가 새집 창가에 자리를 잡았습니다.",
                "가구는 왔습니다. 고양이는 달래는 중입니다.",
                "이사를 마치지 못해 곤란합니다.");
            Replies(o3,
                "알람이 조용히 왔습니다. 덕분에 푹 잤습니다.",
                "길에서 알람이 울렸다고 들었습니다.",
                "알람이 오지 않아 늦잠을 잤습니다.",
                "아침 준비가 편해졌습니다. 고맙습니다.",
                "짐은 왔는데 부탁드린 점이 아쉽습니다.",
                "짐이 덜 와서 아침을 걸렀습니다.",
                "하숙생들이 모두 만족합니다. 또 맡기겠습니다.",
                "짐은 다 왔지만 아침부터 소란스러웠습니다.",
                "하숙생 짐이 빠졌습니다. 곤란합니다.");
            Replies(o4,
                "이불이 납작하게 잘 왔습니다. 오늘 덮겠습니다.",
                "이불이 부풀어 와서 방에 겨우 넣었습니다.",
                "이불이 오지 않았습니다. 밤이 춥습니다.",
                "고양이가 벌써 이불 위에 누웠습니다.",
                "짐은 받았습니다. 고양이 기분이 별로입니다.",
                "빠진 짐이 있어 겨울 준비가 늦어집니다.",
                "겨울 준비를 마쳤습니다. 덕분에 따뜻합니다.",
                "살림은 왔지만 정리할 일이 늘었습니다.",
                "살림이 빠졌습니다. 다시 연락드리겠습니다.");
            Replies(o5,
                "TV가 잘 나옵니다. 둘이 첫 영화를 봤습니다.",
                "TV 옆에 짐볼이 붙어 있어 놀랐습니다.",
                "신혼 첫 TV를 받지 못했습니다.",
                "TV 옆에 어항을 놓았습니다. 마음에 듭니다.",
                "짐은 받았지만 부탁은 지켜지지 않았습니다.",
                "빠진 짐이 있어 집이 허전합니다.",
                "신혼살림이 모두 왔습니다. 잘 살겠습니다.",
                "살림은 다 받았지만 조금 아쉽습니다.",
                "첫 살림이 빠졌습니다. 속상합니다.");

            var tutorials = new[] {
                Page("load", "창고의 짐을 끌어 쌓습니다. 휠로 돌립니다.\n필수 짐을 모두 실으면 출발합니다."),
                Page("load", "의뢰서의 고객 요청을 지키면\n추가 요금을 받습니다."),
                Page("relation", "초록 선의 짐은 맞닿게 놓고,\n빨간 선의 짐은 떨어뜨려 놓습니다."),
                Page("hand", "주행 중 짐을 누르면 붙잡고,\n누른 채 움직이면 끕니다."),
                Page("merge", "여러 의뢰의 짐은 짐표 색으로 구분합니다.\n집에 도착하면 그 짐만 내려집니다."),
                Page("strap", "'끈'을 누르고 묶을 위치를 클릭합니다.\n끈 위의 ×를 누르면 회수합니다."),
                Page("slow", "감속 버튼을 누르면 잠시 천천히 달립니다.\n버튼 하나가 한 번입니다."),
                Page("shop", "'탈것과 장비'에서 운행 장비를 삽니다.\n'의뢰 단계'에서 의뢰의 짐과 보수를 올립니다."),
                Page("multi", "돈을 더 벌려면\n의뢰를 두 개 이상 함께 실으세요.") };

            var db = Asset<GameDatabase>("", "GameDatabase");
            if (string.IsNullOrEmpty(db.playerName))
            {
                db.playerName = "김규린";
            }
            db.items = new List<ItemData>(Items.Values).ToArray();
            db.hazards = new List<HazardData>(Hazards.Values).ToArray();
            db.orders = new[] { o1, o2, o3, o4, o5 };
            db.tutorials = tutorials;
            db.vehicles = vehicles;
            db.upgrades = upgrades;
            db.balance = balance;
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
        }

        static void CreateScenes()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            var list = new List<EditorBuildSettingsScene>
            {
                CreateScene<TitleScreen>(SceneNames.Title, SceneBake.Title),
                CreateScene<StageSelectScreen>(SceneNames.StageSelect, SceneBake.StageSelect),
                CreateScene<GameFlow>(SceneNames.Game, SceneBake.Game),
            };
            EditorBuildSettings.scenes = list.ToArray();
        }

        static EditorBuildSettingsScene CreateScene<T>(string name, System.Action<T> bake = null) where T : MonoBehaviour
        {
            var scenePath = $"{Root}/Scenes/{name}.unity";
            // 화면을 배치해 둔 씬은 이미 있으면 그대로 둠
            if (bake != null && File.Exists(scenePath)) return new EditorBuildSettingsScene(scenePath, true);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var cam = cameraObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = ScreenLayout.OrthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.07f, 0.12f);
            cameraObject.AddComponent<AudioListener>();
            var back = new GameObject("Backdrop Camera").AddComponent<Camera>();
            back.depth = -10;
            back.clearFlags = CameraClearFlags.SolidColor;
            back.backgroundColor = new Color(0.09f, 0.07f, 0.12f);
            back.cullingMask = 0;
            var component = new GameObject(typeof(T).Name).AddComponent<T>();
            bake?.Invoke(component);
            var path = $"{Root}/Scenes/{name}.unity";
            EditorSceneManager.SaveScene(scene, path);
            return new EditorBuildSettingsScene(path, true);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "BumpAhead";
            PlayerSettings.companyName = "Student";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
        }
    }
}
