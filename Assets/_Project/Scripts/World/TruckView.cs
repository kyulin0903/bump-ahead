using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class TruckView : MonoBehaviour
    {
        public const float Floor = -1.15f;
        public const float BedRight = 2.3f;
        public const float GroundY = -2.7f;
        const float PullerY = -1.464f;

        public VehicleData Vehicle { get; private set; }
        public float BedLeft { get; private set; }
        public float BedWidth => BedRight - BedLeft;
        public float ScrollSpeed;
        public Vector2 RestPivot { get; private set; }
        public float Angle => body.rotation;
        public Transform Road { get; private set; }
        public float Slope { get; private set; }
        public float WheelX { get; private set; }
        public float DriverX { get; private set; }

        struct Layer { public Transform t; public float factor, span, minX; }

        class Place
        {
            public string Far, Near, Prop, Fence;
            public int Props, Trees;
            public Color Under;
        }

        // 의뢰 번호별 장소: 주택가, 골목, 시내, 비탈길, 강변 야경
        static readonly Place[] Places =
        {
            new Place { Far = "hills_far", Near = "bg_homes", Trees = 7, Fence = "fence", Under = new Color(0.66f, 0.84f, 0.64f) },
            new Place { Far = "hills_far", Near = "bg_alley", Prop = "pole", Props = 3, Under = new Color(0.66f, 0.84f, 0.64f) },
            new Place { Far = "bg_city", Near = "bg_shops", Prop = "lamp", Props = 4, Fence = "rail", Under = new Color(0.62f, 0.66f, 0.7f) },
            new Place { Far = "bg_slope", Near = "bg_stonewall", Prop = "pole", Props = 2, Trees = 3, Under = new Color(0.5f, 0.62f, 0.55f) },
            new Place { Far = "bg_night", Near = "bg_river", Prop = "lamp_night", Props = 4, Fence = "rail", Under = new Color(0.16f, 0.2f, 0.36f) },
        };
        const float FadeTime = 1.6f;

        class Motion
        {
            public float Time, Delay, Duration, Height, Tilt;
            public bool Hold;
            public bool Slope;
        }

        readonly List<Layer> layers = new List<Layer>();
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<Transform> rain = new List<Transform>();
        readonly List<Motion> motions = new List<Motion>();
        List<(SpriteRenderer view, Color color)> scene = new List<(SpriteRenderer, Color)>();
        List<(SpriteRenderer view, Color color)> leaving = new List<(SpriteRenderer, Color)>();
        readonly List<(SpriteRenderer view, Color color)> painted = new List<(SpriteRenderer, Color)>();
        Color paint = Color.white, paintFrom;
        float fade = FadeTime;
        int place;
        Rigidbody2D body;
        Transform visuals;
        SpriteRenderer driver;
        float driverTimer, stride, wheelTurn = 90f;

        public static TruckView Create(Transform parent, VehicleData vehicle, string sky, int place = 1,
            float bedFriction = 0.8f, bool mat = false)
        {
            var go = new GameObject("TruckView");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<TruckView>();
            view.Build(vehicle, sky, place, bedFriction, mat);
            return view;
        }

        public Vector2 ToWorld(Vector2 local) => body.position + (Vector2)(Quaternion.Euler(0f, 0f, body.rotation) * local);
        public Vector2 ToLocal(Vector2 world) => Quaternion.Euler(0f, 0f, -body.rotation) * (world - body.position);
        public Vector2 PointVelocity(Vector2 world) => body.GetPointVelocity(world);

        // 배경과 탈것 생성
        void Build(VehicleData vehicle, string sky, int number, float bedFriction, bool mat)
        {
            Vehicle = vehicle;
            BedLeft = BedRight - vehicle.bedWidth;
            RestPivot = new Vector2((BedLeft + BedRight) / 2f, Floor);
            Road = new GameObject("Road").transform;
            Road.SetParent(transform, false);
            BuildPlace(number, sky);

            paint = VehicleTint(sky);
            BuildBody();
            if (vehicle.IsCart) BuildCart(paint);
            else BuildTruck(paint);
            if (mat) Strip("Mat", "bed_mat", new Vector2(RestPivot.x, Floor - 0.0625f), new Vector2(BedWidth, 0.125f), 3, paint);
            foreach (var sr in visuals.GetComponentsInChildren<SpriteRenderer>()) Remember(sr);
            foreach (var wheel in wheels) Remember(wheel.GetComponent<SpriteRenderer>());
            if (vehicle.IsCart) Remember(driver);

            AddWall("FloorCollider", new Vector2(RestPivot.x, Floor - 0.25f), new Vector2(BedWidth + 0.3f, 0.5f), bedFriction);
            AddWall("TailCollider", new Vector2(BedLeft - 0.11f, Floor + 0.1f), new Vector2(0.18f, 0.2f), bedFriction);
            AddWall("WallCollider", new Vector2(BedRight + 0.125f, Floor - 0.25f + vehicle.frontWall / 2f),
                new Vector2(0.25f, vehicle.frontWall), bedFriction);
        }

        static Color VehicleTint(string sky) => sky == "sky_night" ? new Color(0.72f, 0.74f, 0.9f) : Color.white;

        // 원래 색 비율 저장(밤낮 전환용)
        void Remember(SpriteRenderer sr) => painted.Add((sr, new Color(sr.color.r / paint.r, sr.color.g / paint.g,
            sr.color.b / paint.b, sr.color.a)));

        void BuildPlace(int number, string sky)
        {
            place = number;
            var theme = Places[Mathf.Clamp(number, 1, Places.Length) - 1];
            bool night = sky == "sky_night";
            Color tint = night ? new Color(0.45f, 0.48f, 0.72f) : sky == "sky_rain" ? new Color(0.68f, 0.74f, 0.84f) : Color.white;
            // 야경 그림은 밤 색으로 그려 덧칠하지 않음
            Color own = night ? Color.white : tint;

            var back = Keep(Art.Make("Sky", sky, transform, Vector2.zero, -100), Color.white);
            back.transform.localScale = new Vector3(1.01f, 1.01f, 1f);
            for (int i = 0; i < 5; i++)
                Scroll("Cloud", i % 2 == 0 ? "cloud_a" : "cloud_b", new Vector2(-9f + i * 4.3f, 2.6f + (i % 3) * 0.55f), -90, 0.05f, 21.5f, tint);
            for (int i = 0; i < 3; i++)
                Stand("Far", theme.Far, -8.75f + i * 17.5f, -2.07f, -80, 0.12f, 52.5f, own);
            var under = Keep(Art.Make("HillBase", "white", transform, new Vector2(0f, -3.5f), -79), own * theme.Under);
            under.transform.localScale = new Vector3(18f, 3f, 1f);
            for (int i = 0; i < 3; i++)
                Stand("Near", theme.Near, -8.75f + i * 17.5f, -2.45f, -70, 0.25f, 52.5f, own);
            for (int i = 0; i < theme.Trees; i++)
                Scroll("Tree", "tree_a", new Vector2(-7.5f + i * 25.9f / theme.Trees + (i % 2), -1.05f), -62, 0.5f, 25.9f, tint);
            for (int i = 0; i < theme.Props; i++)
                Stand("Prop", theme.Prop, -7f + i * 25.9f / theme.Props, -1.95f, -61, 0.5f, 25.9f, own);
            if (theme.Fence != null)
                for (int i = 0; i < 22; i++)
                    Scroll("Fence", theme.Fence, new Vector2(-10f + i * 1f, -1.65f), -58, 0.7f, 22f, tint);
            var soil = Keep(Art.Make("Soil", "white", Road, new Vector2(0f, -7f), -51), tint * new Color(0.76f, 0.62f, 0.4f, 1f));
            soil.transform.localScale = new Vector3(24f, 6f, 1f);
            for (int i = 0; i < 6; i++)
                Scroll("Ground", "ground", new Vector2(-10f + i * 4f, -3.09f), -50, 1f, 24f, tint);
            for (int i = 0; i < 7; i++)
                Scroll("Bush", "bush", new Vector2(-9f + i * 3.4f, -4.45f), 60, 1.4f, 23.8f, tint * new Color(0.8f, 0.85f, 0.8f, 1f));
            if (sky != "sky_rain") return;
            for (int i = 0; i < 110; i++)
            {
                var drop = Keep(Art.Make("Rain", "rain", transform, new Vector2(Random.Range(-9f, 9f), Random.Range(-4f, 5f)), 70), Color.white);
                rain.Add(drop.transform);
            }
        }

        // 다음 의뢰의 장소로 서서히 전환
        public void ChangePlace(int number, string sky)
        {
            if (number == place) return;
            FinishFade();
            leaving = scene;
            scene = new List<(SpriteRenderer, Color)>();
            rain.Clear();
            foreach (var (view, _) in leaving)
                if (view.sortingOrder == -100) view.sortingOrder = -101;
            paintFrom = paint;
            paint = VehicleTint(sky);
            BuildPlace(number, sky);
            fade = 0f;
            ApplyFade();
        }

        void ApplyFade()
        {
            float t = Mathf.Clamp01(fade / FadeTime);
            foreach (var (view, color) in scene) view.color = new Color(color.r, color.g, color.b, color.a * t);
            foreach (var (view, color) in leaving)
                view.color = new Color(color.r, color.g, color.b, color.a * (view.sortingOrder == -101 ? 1f : 1f - t));
            var tone = Color.Lerp(paintFrom, paint, t);
            foreach (var (view, color) in painted) view.color = color * tone;
        }

        void FinishFade()
        {
            foreach (var (view, _) in leaving)
            {
                layers.RemoveAll(layer => layer.t == view.transform);
                Destroy(view.gameObject);
            }
            leaving.Clear();
        }

        SpriteRenderer Keep(SpriteRenderer sr, Color color)
        {
            sr.color = color;
            scene.Add((sr, color));
            return sr;
        }

        void Scroll(string name, string sprite, Vector2 pos, int order, float factor, float span, Color tint)
        {
            var sr = Keep(Art.Make(name, sprite, factor > 0.2f ? Road : transform, pos, order), tint);
            layers.Add(new Layer { t = sr.transform, factor = factor, span = span, minX = -span / 2f - 1f });
        }

        // 바닥 높이를 기준으로 놓는 배경
        void Stand(string name, string sprite, float x, float bottom, int order, float factor, float span, Color tint) =>
            Scroll(name, sprite, new Vector2(x, bottom + Art.Get(sprite).bounds.extents.y), order, factor, span, tint);

        void BuildBody()
        {
            var bodyObject = new GameObject("TruckBody");
            bodyObject.transform.SetParent(transform, false);
            bodyObject.transform.position = RestPivot;
            body = bodyObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            visuals = new GameObject("Visuals").transform;
            visuals.SetParent(bodyObject.transform, false);
            visuals.position = Vector3.zero;
        }

        SpriteRenderer Strip(string name, string sprite, Vector2 center, Vector2 size, int order, Color tint)
        {
            var sr = Art.Make(name, sprite, visuals, center, order);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.color = tint;
            return sr;
        }

        void BuildCart(Color tint)
        {
            float axle = RestPivot.x - 0.3f;
            Strip("SideBoard", "cart_side", new Vector2(RestPivot.x, Floor + 0.2812f), new Vector2(BedWidth, 0.5625f), 1, tint);
            Strip("Bed", "cart_bed", new Vector2(RestPivot.x, Floor - 0.125f), new Vector2(BedWidth + 0.3f, 0.25f), 2, tint);
            Art.Make("Tail", "cart_tail", visuals, new Vector2(BedLeft - 0.11f, Floor - 0.02f), 3).color = tint;
            Art.Make("FrontRail", "cart_rail", visuals, new Vector2(BedRight + 0.125f, Floor - 0.25f + Vehicle.frontWall / 2f), 3).color = tint;

            DriverX = BedRight + 1.75f;
            var from = new Vector2(BedRight - 0.05f, Floor - 0.2f);
            var to = new Vector2(DriverX - 0.42f, -1.6f);
            Pole(from + new Vector2(0.1f, 0.14f), to + new Vector2(0.2f, 0.1f), 0, tint * new Color(0.68f, 0.64f, 0.62f, 1f));
            Pole(from, to, 4, tint);

            driver = Art.Make("Puller", "puller_a", Road, new Vector2(DriverX, PullerY), 7);
            driver.color = tint;
            wheelTurn = 83f;
            WheelX = axle;
            var back = Art.Make("FarWheel", "cart_wheel_far", Road, new Vector2(axle + 0.5f, Floor - 0.68f), 0);
            back.color = tint;
            wheels.Add(back.transform);
            var wheel = Art.Make("Wheel", "cart_wheel", Road, new Vector2(axle, Floor - 0.78f), 6);
            wheel.color = tint;
            wheels.Add(wheel.transform);
        }

        void Pole(Vector2 from, Vector2 to, int order, Color tint)
        {
            var d = to - from;
            var pole = Strip("Pole", "cart_handle", (from + to) / 2f, new Vector2(d.magnitude, 0.15625f), order, tint);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void BuildTruck(Color tint)
        {
            string paint = Vehicle.cabSprite.Substring("truck_cab".Length);
            Strip("Bed", "truck_bed" + paint, new Vector2(RestPivot.x, Floor - 0.25f), new Vector2(BedWidth + 0.3f, 0.5f), 2, tint);
            Art.Make("Tail", "truck_tail" + paint, visuals, new Vector2(BedLeft - 0.11f, Floor + 0.12f), 3).color = tint;
            Art.Make("FrontWall", "truck_wall" + paint, visuals, new Vector2(BedRight + 0.125f, Floor + 1.0f), 3).color = tint;

            float cabLeft = BedRight + 0.24f;
            float cabWidth = 98f / 32f;
            float cabBottom = Floor - 0.68f;
            float cabTop = cabBottom + cabWidth;
            Art.Make("Cab", Vehicle.cabSprite, visuals, new Vector2(cabLeft + cabWidth / 2f, cabBottom + cabWidth / 2f), 4).color = tint;
            DriverX = cabLeft + 38f / 32f;
            driver = Art.Make("Driver", "driver_calm", visuals, new Vector2(DriverX, cabTop - 26f / 32f), 5);
            driver.color = tint;

            float wheelY = Floor - 0.85f;
            WheelX = cabLeft + 2.15f;
            var xs = new List<float> { BedLeft + 0.75f, cabLeft + 2.15f };
            if (Vehicle.type == VehicleType.WideTruck) xs.Add(BedLeft + 2.1f);
            foreach (var x in xs)
            {
                var w = Art.Make("Wheel", "truck_wheel", Road, new Vector2(x, wheelY), 6);
                w.color = tint;
                wheels.Add(w.transform);
            }
        }

        void AddWall(string name, Vector2 center, Vector2 size, float friction)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body.transform, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.sharedMaterial = new PhysicsMaterial2D("bed") { friction = friction, bounciness = 0f };
        }

        // 방지턱 흔들림
        public void Bump(float height, float tilt, float duration)
        {
            motions.Add(new Motion { Duration = duration, Height = height, Tilt = tilt });
            motions.Add(new Motion { Delay = duration * 1.1f, Duration = duration, Height = height * 0.75f, Tilt = -tilt });
        }

        public void Jostle(float height) => motions.Add(new Motion { Duration = 0.18f, Height = height, Tilt = Random.Range(-0.8f, 0.8f) });

        public void Rattle(float height, float tilt) =>
            motions.Add(new Motion { Duration = 0.16f, Height = height, Tilt = tilt });

        // 바퀴에서 튀는 자갈
        public void Spray(Transform parent)
        {
            foreach (var wheel in wheels)
                Pebble.Throw(parent, new Vector2(wheel.position.x - 0.3f, GroundY + 0.15f));
        }

        // 급제동 숙임
        public void Dip(float tilt, float duration) => motions.Add(new Motion { Duration = duration, Tilt = -tilt, Hold = true });

        // 오르막 기울기
        public void Climb(float angle, float duration) =>
            motions.Add(new Motion { Duration = duration, Tilt = angle, Hold = true, Slope = true });

        public void DriverMood(string mood, float seconds)
        {
            driver.sprite = Art.Get(Vehicle.IsCart ? "puller_stop" : "driver_" + mood);
            driverTimer = seconds;
        }

        // 차체와 길의 기울기 적용
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float height = 0f, angle = 0f, slope = 0f;
            for (int i = motions.Count - 1; i >= 0; i--)
            {
                var m = motions[i];
                m.Time += dt;
                float t = (m.Time - m.Delay) / m.Duration;
                if (t < 0f) continue;
                if (t >= 1f) { motions.RemoveAt(i); continue; }
                float wave = m.Hold
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) * 4f)
                    : Mathf.Sin(t * Mathf.PI);
                height += m.Height * wave;
                angle += m.Tilt * wave;
                if (m.Slope) slope += m.Tilt * wave;
            }
            body.MovePositionAndRotation(RestPivot + new Vector2(0f, height), angle);
            Slope = slope;
            var turn = Quaternion.Euler(0f, 0f, slope);
            var pivot = (Vector3)RestPivot;
            Road.localPosition = pivot - turn * pivot;
            Road.localRotation = turn;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (fade < FadeTime)
            {
                fade += dt;
                ApplyFade();
                if (fade >= FadeTime) FinishFade();
            }
            if (driverTimer > 0f) driverTimer -= dt;
            if (driverTimer <= 0f)
            {
                stride += ScrollSpeed * dt;
                driver.sprite = Art.Get(!Vehicle.IsCart ? "driver_calm" : (int)(stride * 2.6f) % 2 == 0 ? "puller_a" : "puller_b");
            }
            foreach (var layer in layers)
            {
                var p = layer.t.localPosition;
                p.x -= ScrollSpeed * layer.factor * dt;
                if (p.x < layer.minX) p.x += layer.span;
                layer.t.localPosition = p;
            }
            foreach (var wheel in wheels)
                wheel.Rotate(0f, 0f, -ScrollSpeed * wheelTurn * dt);
            foreach (var drop in rain)
            {
                var p = drop.localPosition + new Vector3(-2.2f - ScrollSpeed * 0.3f, -9f, 0f) * dt;
                if (p.y < -4.8f) p = new Vector3(Random.Range(-7f, 11f), 5f, 0f);
                drop.localPosition = p;
            }
        }
    }
}
