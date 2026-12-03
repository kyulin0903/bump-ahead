using System;
using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class DriveController
    {
        const float PressStep = 0.1f;
        const float StopTime = 1.1f;
        const float ArriveEase = 0.6f;
        const float RequestPatience = 0.5f;
        const float ContactPatience = 0.8f;
        const float SpawnX = 12.5f;

        class Pending
        {
            public TimelineEvent Event;
            public bool Fired, Spawned;
            public SpriteRenderer View;
        }

        class RelationWatch
        {
            public bool Touching, Pending;
            public float Quiet;
        }

        class LegState
        {
            public float End;
            public int Startles, Alarms, Lost;
            public bool Failed;
            public DeliveryResult Result;
            public bool[] Broken, Seen;
            public float[] Wrong;
            public bool HouseSpawned;
            public Transform House;
        }

        readonly Transform root, scenery;
        readonly List<Pending> events = new List<Pending>();
        readonly List<PersonalityBehaviour> personalities = new List<PersonalityBehaviour>();
        readonly Dictionary<object, float> noiseCooldown = new Dictionary<object, float>();
        readonly Dictionary<CargoItem, float> rescues = new Dictionary<CargoItem, float>();
        readonly LegState[] legs;
        readonly Dictionary<(CargoItem, CargoItem), RelationWatch> watches = new Dictionary<(CargoItem, CargoItem), RelationWatch>();
        float watchTimer;
        HazardData gravel;
        float gravelEnd, nextRattle, rattleSide = 1f;
        bool noisePending, finished, unloaded;
        float restartDelay, restartTime, restartAccel;
        float pressTimer, graceUntil, requestsFrom;
        float brakeTime, brakeAccel, uphillTime, uphillAccel, uphillAngle, jostleTime, stopTimer;
        string lastHazard = "";

        public List<Contract> Contracts { get; }
        public BalanceData Balance { get; }
        public TruckView Truck { get; }
        public StrapManager Straps { get; }
        public List<CargoItem> Items { get; }
        public SlowController Slower { get; }
        public HandController Hand { get; }
        public List<TimelineEvent> Route { get; } = new List<TimelineEvent>();

        public float Elapsed { get; private set; }
        public float Clock { get; private set; }
        public int Leg { get; private set; }
        public bool Unloading { get; private set; }
        public float TotalTime => HouseTime(Contracts.Count - 1);
        public int RescueCount { get; private set; }
        public int LostCount { get; private set; }

        public event Action<string, NoteKind, float, int> Noted;
        public event Action<string> Failed;
        public event Action Arrived;

        public DriveController(Transform parent, List<Contract> contracts, BalanceData balance, TruckView truck,
            StrapManager straps, List<CargoItem> items, Loadout loadout)
        {
            root = new GameObject("DriveObjects").transform;
            root.SetParent(parent, false);
            scenery = new GameObject("DriveScenery").transform;
            scenery.SetParent(truck.Road, false);
            Contracts = contracts;
            Balance = balance;
            Truck = truck;
            Straps = straps;
            Items = items;
            Slower = new SlowController(balance, loadout.Slows);
            Hand = new HandController(this, balance, loadout.GripDrain);

            float scale = loadout.Vehicle.routeScale;
            legs = new LegState[contracts.Count];
            float offset = 0f;
            for (int i = 0; i < contracts.Count; i++)
            {
                var plan = contracts[i].Plan;
                foreach (var e in plan.timeline)
                {
                    var moved = new TimelineEvent { time = offset + e.time * scale, hazard = e.hazard };
                    Route.Add(moved);
                    events.Add(new Pending { Event = moved });
                }
                offset += plan.duration * scale;
                legs[i] = new LegState { End = offset, Broken = new bool[plan.requests.Length],
                    Seen = new bool[plan.requests.Length], Wrong = new float[plan.requests.Length] };
            }
        }

        // 배속: 감속 아이템, 하차, 손 작업 중에만 1배, 그 외에는 고른 배속 유지

        float PaceTarget()
        {
            float want = Career.PaceMultiplier(Balance);
            // 감속 아이템 사용, 하차, 손 작업 중에만 1배
            return Slower.Active || Unloading || Hand.Busy ? 1f : want;
        }

        public float HouseTime(int index) => legs[index].End;
        public bool IsFailed(Contract contract) => legs[contract.Index].Failed;
        public int LostOf(Contract contract) => legs[contract.Index].Lost;
        public DeliveryResult ResultOf(Contract contract) => legs[contract.Index].Result;
        float Roughness => Contracts[Leg].Data.roughness;

        public void Begin()
        {
            Straps.Tighten(Items);
            foreach (var item in Items)
            {
                item.BeginDriving();
                item.Broke += OnBroke;
                AddPersonality(item);
            }
            Truck.ScrollSpeed = Truck.Vehicle.speed;
            requestsFrom = 0.6f;
            jostleTime = Balance.jostleInterval;
        }

        void AddPersonality(CargoItem item)
        {
            PersonalityBehaviour behaviour = null;
            switch (item.Data.personality)
            {
                case PersonalityType.Cat: behaviour = item.gameObject.AddComponent<CatBehaviour>(); break;
                case PersonalityType.Alarm: behaviour = item.gameObject.AddComponent<AlarmBehaviour>(); break;
                case PersonalityType.Quilt: behaviour = item.gameObject.AddComponent<QuiltBehaviour>(); break;
                case PersonalityType.Ball: behaviour = item.gameObject.AddComponent<GymballBehaviour>(); break;
                case PersonalityType.Tv: behaviour = item.gameObject.AddComponent<TvBehaviour>(); break;
            }
            if (behaviour == null) return;
            behaviour.Setup(this, item);
            personalities.Add(behaviour);
        }

        // 주행 갱신
        public void Tick(float dt)
        {
            if (finished) return;
            if (Unloading)
            {
                TickDelivery(dt);
                MoveHouses();
                return;
            }
            if (Slower.Tick(dt)) Notify("감속", NoteKind.Good);
            Clock += dt;
            Advance(dt);

            Hand.Tick(dt);
            UpdateEvents();
            TickGravel();
            MoveHouses();
            if (finished) return;
            foreach (var p in personalities)
                if (p != null && p.isActiveAndEnabled) p.Tick(dt);
            if (finished) return;
            ProcessNoise();
            CheckFallen();
            if (finished) return;
            CheckPressure(dt);
            if (finished) return;
            UpdateRescues(dt);
            UpdateRequests(dt);
            TickRelations(dt);

            jostleTime -= dt;
            if (jostleTime <= 0f)
            {
                jostleTime = Balance.jostleInterval * UnityEngine.Random.Range(0.7f, 1.3f);
                Truck.Jostle(Balance.jostleHeight * Roughness * (Slower.Active ? 0.5f : 1f));
            }

            if (Elapsed < HouseTime(Leg) || Hand.Busy) return;
            Unloading = true;
            unloaded = false;
            stopTimer = 0f;
            brakeTime = restartTime = uphillTime = gravelEnd = 0f;
            Hand.Release();
        }

        // 속도와 이동 거리 계산
        void Advance(float dt)
        {
            var vehicle = Truck.Vehicle;
            float goal = (Slower.Active ? vehicle.slowSpeed : vehicle.speed) * PaceTarget();
            float ahead = HouseTime(Leg) - Elapsed;
            if (ahead < ArriveEase)
                goal = ahead <= 0f ? 0f : Mathf.Min(goal, vehicle.speed * Mathf.Max(0.25f, ahead / ArriveEase));
            // 배속 구간의 속도 변화는 위험 앞에서 늦지 않도록 빠르게 맞춤
            float accel = Mathf.Max(Truck.ScrollSpeed, goal) > vehicle.speed * 1.01f ? 40f : 10f;
            Truck.ScrollSpeed = Mathf.MoveTowards(Truck.ScrollSpeed, goal, dt * accel);
            Elapsed = Mathf.Min(HouseTime(Leg), Elapsed + dt * Truck.ScrollSpeed / vehicle.speed);
        }

        // 집 앞 하차 처리
        void TickDelivery(float dt)
        {
            stopTimer += dt;
            Truck.ScrollSpeed = Mathf.MoveTowards(Truck.ScrollSpeed, 0f, dt * 12f);
            CheckFallen();
            if (finished) return;
            if (!unloaded)
            {
                if (stopTimer >= StopTime) Unload();
                return;
            }
            if (stopTimer < StopTime + Balance.houseSettle) return;

            if (Leg >= Contracts.Count - 1)
            {
                finished = true;
                Truck.ScrollSpeed = 0f;
                Arrived?.Invoke();
                return;
            }
            foreach (var item in Items)
                if (item.State != CargoState.Lost) item.Settle(false);
            Straps.Retighten(Items);
            graceUntil = Clock + Balance.pressureGrace;
            requestsFrom = Clock + 1f;
            Leg++;
            Unloading = false;
            Truck.ChangePlace(Contracts[Leg].Data.number, Contracts[Leg].Data.skyName);
            Sfx.Play(Sound.Strap);
        }

        void Unload()
        {
            var contract = Contracts[Leg];
            foreach (var item in Items.FindAll(i => i.Owner == contract))
            {
                if (item.State != CargoState.Lost && !OnBed(item)) Lose(item, "짐칸 이탈");
                if (finished) return;
            }
            var result = Settlement.Deliver(this, contract);
            legs[Leg].Result = result;
            unloaded = true;

            watches.Clear();
            var leaving = Items.FindAll(i => i.Owner == contract);
            var unsupported = Contacts.Above(leaving, Items);
            foreach (var p in personalities)
                if (p != null) p.OnDelivered(leaving);
            Straps.Forget(leaving);
            foreach (var item in leaving)
            {
                if (item.State != CargoState.Lost) Puff.Poof(root, item.WorldBounds);
                for (int i = personalities.Count - 1; i >= 0; i--)
                {
                    if (personalities[i] == null || personalities[i].gameObject != item.gameObject) continue;
                    personalities[i].Cleanup();
                    personalities.RemoveAt(i);
                }
                rescues.Remove(item);
                Items.Remove(item);
                item.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(item.gameObject);
            }
            foreach (var item in Items)
                if (item.State != CargoState.Lost) item.Settle(true, !unsupported.Contains(item));
            Sfx.Play(Sound.Poof);
            float x = (Truck.BedLeft + TruckView.BedRight) / 2f;
            var kind = result.Failed ? NoteKind.Bad : NoteKind.Good;
            NotifyAt($"평판 {ReputationRank.Signed(result.Reputation)}", kind, x);
            NotifyAt(result.Failed ? $"{contract.Mark} 배달 실패" : $"{contract.Mark} 배달 완료 +{result.Pay:N0}", kind, x);
        }

        // 목적지 집 이동
        void MoveHouses()
        {
            float target = Truck.BedLeft - 2.1f;
            for (int i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                float x = target + (leg.End - Elapsed) * Truck.Vehicle.speed;
                if (!leg.HouseSpawned && i == Leg && x <= SpawnX)
                {
                    var house = Art.Make("Destination", $"house_{Contracts[i].Data.number}", scenery, new Vector2(x, -0.5f), -57);
                    var flag = Art.Make("Flag", "flag", house.transform, new Vector2(0.2f, 1.02f), -56);
                    flag.color = Contracts[i].Color;
                    leg.House = house.transform;
                    leg.HouseSpawned = true;
                }
                if (leg.House == null) continue;
                leg.House.localPosition = new Vector3(x, -0.5f, 0f);
                if (x < -14f) UnityEngine.Object.Destroy(leg.House.gameObject);
            }
        }

        // 관성력과 끈의 힘 적용
        public void FixedTick(float dt)
        {
            if (finished) return;
            float push = 0f;
            if (brakeTime > 0f) { brakeTime -= dt; push += brakeAccel; }
            if (restartDelay > 0f) restartDelay -= dt;
            else if (restartTime > 0f) { restartTime -= dt; push -= restartAccel; }
            if (uphillTime > 0f) { uphillTime -= dt; push -= uphillAccel * Mathf.Clamp01(Truck.Slope / uphillAngle); }
            if (Mathf.Abs(push) > 0.01f)
                foreach (var item in Items)
                    if (item.State != CargoState.Lost)
                        item.Body.AddForce(new Vector2(push * item.Body.mass, 0f));
            if (!(Unloading && unloaded))
                Straps.ApplyForces(Balance, dt, item => Notify($"{item.Data.displayName} 끈 이탈", NoteKind.Bad, item));
        }

        public bool TryNextEvent(out TimelineEvent next, out float remaining)
        {
            foreach (var p in events)
            {
                if (p.Fired) continue;
                next = p.Event;
                remaining = p.Event.time - Elapsed;
                return true;
            }
            next = default;
            remaining = 0f;
            return false;
        }

        public bool IsFired(int index) => events[index].Fired;

        // 도로 위험 생성과 발생
        void UpdateEvents()
        {
            foreach (var p in events)
            {
                var type = p.Event.hazard.type;
                float x = HazardTarget(type) + (p.Event.time - Elapsed) * Truck.Vehicle.speed;
                // 긴 구간은 앞쪽 끝 기준으로 생성과 제거
                float half = type == HazardType.Gravel ? GravelWidth / 2f : 0f;
                if (!p.Spawned && !p.Fired && x - half <= SpawnX)
                {
                    p.Spawned = true;
                    p.View = CreateHazardView(type, x);
                }
                if (p.View != null) MoveHazardView(p, type, x);
                if (!p.Fired && Elapsed >= p.Event.time)
                {
                    p.Fired = true;
                    ApplyHazard(p.Event.hazard);
                    if (finished) return;
                }
            }
        }

        float GravelWidth => Balance.gravelLength * Truck.Vehicle.speed;

        float HazardTarget(HazardType type)
        {
            switch (type)
            {
                case HazardType.Bump: return Truck.WheelX + Truck.Vehicle.speed * Balance.bumpTime * 0.5f;
                case HazardType.Brake: return 7.2f;
                case HazardType.Uphill: return 6.8f;
                // 시작 지점이 바퀴에 닿는 위치의 구간 중심
                default: return Truck.WheelX + GravelWidth / 2f;
            }
        }

        SpriteRenderer CreateHazardView(HazardType type, float x)
        {
            switch (type)
            {
                case HazardType.Bump: return Art.Make("Bump", "speedbump", scenery, new Vector2(x, -2.5f), 5);
                case HazardType.Brake: return Art.Make("Dog", "dog", scenery, new Vector2(x, -2.2f), 8);
                case HazardType.Uphill: return Art.Make("UphillSign", "sign_warn", scenery, new Vector2(x, -1.5f), -40);
                default:
                    var road = Art.Make("Gravel", "gravel", scenery, new Vector2(x, -3.065f), -49);
                    road.drawMode = SpriteDrawMode.Tiled;
                    road.size = new Vector2(GravelWidth, 1.25f);
                    Art.Make("GravelSign", "sign_warn", road.transform, new Vector2(-GravelWidth / 2f, 1.565f), -40);
                    return road;
            }
        }

        void MoveHazardView(Pending p, HazardType type, float x)
        {
            float y = p.View.transform.localPosition.y;
            if (type == HazardType.Brake)
            {
                float crossed = Mathf.Max(0f, Elapsed - p.Event.time);
                y = -2.2f - crossed * 3f + Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.12f;
                if (crossed > 0f) p.View.sortingOrder = 65;
                if (crossed > 1f) x = -20f;
            }
            p.View.transform.localPosition = new Vector3(x, y, 0f);
            float half = type == HazardType.Gravel ? GravelWidth / 2f : 0f;
            if (x + half < -12f)
            {
                UnityEngine.Object.Destroy(p.View.gameObject);
                p.View = null;
            }
        }

        // 위험별 효과 적용
        void ApplyHazard(HazardData hazard)
        {
            float factor = Slower.Factor(hazard);
            lastHazard = hazard.displayName;
            switch (hazard.type)
            {
                case HazardType.Bump:
                    float rough = factor * Roughness;
                    Truck.Bump(Balance.bumpHeight * rough, Balance.bumpTilt * rough, Balance.bumpTime);
                    Sfx.Play(Sound.Bump);
                    break;
                case HazardType.Brake:
                    brakeTime = Balance.brakeTime;
                    brakeAccel = Balance.brakeAccel * factor;
                    restartDelay = Balance.brakeTime + 0.35f;
                    restartTime = Balance.restartTime;
                    restartAccel = Balance.restartAccel * factor;
                    Truck.Dip(Balance.brakeTilt * factor, Balance.brakeTime * 1.5f);
                    Truck.DriverMood("shout", 1.2f);
                    Sfx.Play(Sound.Brake);
                    if (!Slower.Active) MakeNoise(hazard);
                    break;
                case HazardType.Uphill:
                    uphillTime = Balance.uphillTime;
                    uphillAccel = Balance.uphillAccel * factor;
                    uphillAngle = Balance.uphillAngle * (1f + (factor - 1f) * 0.5f);
                    Truck.Climb(uphillAngle, Balance.uphillTime);
                    Sfx.Play(Sound.Uphill);
                    if (factor > 1f) Notify("감속 중 오르막: 덜컹", NoteKind.Warn);
                    break;
                case HazardType.Gravel:
                    gravel = hazard;
                    gravelEnd = Elapsed + Balance.gravelLength;
                    nextRattle = Elapsed;
                    break;
            }
            foreach (var p in personalities)
                if (p != null && p.isActiveAndEnabled) p.OnHazard(hazard.type);
        }

        // 자갈길의 잦은 덜컹임
        void TickGravel()
        {
            if (Elapsed >= gravelEnd || Elapsed < nextRattle) return;
            nextRattle = Elapsed + Balance.gravelStep * UnityEngine.Random.Range(0.8f, 1.2f);
            float power = Slower.Factor(gravel) * Roughness;
            rattleSide = -rattleSide;
            Truck.Rattle(Balance.gravelHeight * power * UnityEngine.Random.Range(0.7f, 1.3f),
                Balance.gravelTilt * power * rattleSide * UnityEngine.Random.Range(0.6f, 1.3f));
            foreach (var item in Items)
            {
                if (item.State != CargoState.Free) continue;
                var hop = new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(0.3f, 1f));
                item.Body.AddForce(hop * (Balance.gravelHop * power * Mathf.Pow(item.Body.mass, Balance.hopMassExponent)), ForceMode2D.Impulse);
            }
            Truck.Spray(root);
            lastHazard = gravel.displayName;
            Sfx.Play(Sound.Gravel);
        }

        // 소음 발생(고양이 반응)
        public void MakeNoise(object source)
        {
            if (noiseCooldown.TryGetValue(source, out var until) && Clock < until) return;
            noiseCooldown[source] = Clock + 5f;
            noisePending = true;
        }

        void ProcessNoise()
        {
            if (!noisePending) return;
            noisePending = false;
            foreach (var p in personalities)
                if (p is CatBehaviour cat && cat.isActiveAndEnabled) cat.Startle();
        }

        public void CountStartle(CargoItem cat) => legs[cat.Owner.Index].Startles++;

        public void CountAlarm(CargoItem alarm)
        {
            legs[alarm.Owner.Index].Alarms++;
            lastHazard = "알람";
        }

        bool MetNow(Contract contract, RequestType request) => RequestEvaluator.IsMet(request, contract, Items,
            legs[contract.Index].Startles, legs[contract.Index].Alarms);

        public bool Meets(Contract contract, RequestType request)
        {
            int index = Array.IndexOf(contract.Plan.requests, request);
            var leg = legs[contract.Index];
            if (index >= 0 && leg.Broken[index]) return false;
            if (MetNow(contract, request)) return true;
            // 접촉 요청은 여유 시간 동안 성공 유지
            return index >= 0 && request == RequestType.FishCushion && leg.Seen[index] && leg.Wrong[index] < ContactPatience;
        }

        // 요청 실패 확정
        void UpdateRequests(float dt)
        {
            if (Clock < requestsFrom || Hand.Busy) return;
            foreach (var contract in Contracts)
            {
                var leg = legs[contract.Index];
                if (leg.Failed || leg.Result != null) continue;
                for (int i = 0; i < leg.Broken.Length; i++)
                {
                    if (leg.Broken[i]) continue;
                    var request = contract.Plan.requests[i];
                    bool met = MetNow(contract, request);
                    leg.Seen[i] |= met;
                    leg.Wrong[i] = met ? 0f : leg.Wrong[i] + dt;
                    if (leg.Wrong[i] < (request == RequestType.FishCushion ? ContactPatience : RequestPatience)) continue;
                    leg.Broken[i] = true;
                    NotifyAt($"{contract.Mark} 요청 실패", NoteKind.Bad, (Truck.BedLeft + TruckView.BedRight) / 2f);
                }
            }
        }

        // 붙어야 하거나 떨어져야 하는 짐 관계의 변화 알림
        void TickRelations(float dt)
        {
            watchTimer -= dt;
            if (watchTimer > 0f) return;
            watchTimer = 0.25f;
            for (int i = 0; i < Items.Count; i++)
                for (int j = i + 1; j < Items.Count; j++)
                {
                    var a = Items[i];
                    var b = Items[j];
                    if (a.State == CargoState.Lost || b.State == CargoState.Lost || a.State == CargoState.Dragged || b.State == CargoState.Dragged) continue;
                    int relation = Relations.Between(a.Data, b.Data);
                    if (relation == 0) continue;
                    bool now = Contacts.Touching(a, b);
                    if (!watches.TryGetValue((a, b), out var watch))
                    {
                        watches[(a, b)] = new RelationWatch { Touching = now };
                        continue;
                    }
                    if (now == watch.Touching)
                    {
                        watch.Pending = false;
                        continue;
                    }
                    // 두 번 연속 같은 변화일 때만 알림
                    if (!watch.Pending || Clock < watch.Quiet)
                    {
                        watch.Pending = true;
                        continue;
                    }
                    watch.Touching = now;
                    watch.Pending = false;
                    watch.Quiet = Clock + 1f;
                    var other = a.Data.isCushion ? b : a;
                    if (relation > 0)
                        Notify($"{Josa.Subject(other.Data.displayName)} 매트리스" + (now ? "에 다시 붙음" : "에서 떨어짐"), now ? NoteKind.Good : NoteKind.Warn, other, RelationSize);
                    else
                        Notify($"{Josa.With(a.Data.displayName)} {Josa.Subject(b.Data.displayName)}" + (now ? " 붙음" : " 떨어짐"), now ? NoteKind.Warn : NoteKind.Good, a, RelationSize);
                }
        }

        public bool OnBed(CargoItem item)
        {
            var c = item.WorldBounds.center;
            return c.x > Truck.BedLeft - 0.35f && c.x < TruckView.BedRight + 0.2f && c.y > TruckView.Floor - 0.25f;
        }

        // 낙하 판정
        void CheckFallen()
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                if (item.State == CargoState.Lost || item.State == CargoState.Held) continue;
                var c = item.WorldBounds.center;
                if (c.y < TruckView.GroundY || Mathf.Abs(c.x) > 10.5f || c.y > 6.5f)
                    Lose(item, c.y > 6.5f ? "날아감" : $"{lastHazard} 낙하".Trim());
                if (finished) return;
            }
        }

        void OnBroke(CargoItem item)
        {
            if (finished || item.State == CargoState.Lost) return;
            Sfx.Play(Sound.Pop);
            Lose(item, "부딪혀 파손");
        }

        // 눌림 파손 판정
        void CheckPressure(float dt)
        {
            pressTimer += dt;
            if (pressTimer < PressStep) return;
            float step = pressTimer;
            pressTimer = 0f;
            Contacts.UpdatePressed(Items, Truck);
            for (int i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                if (item.State == CargoState.Lost || item.Data.crushLoad <= 0f) continue;
                if (!item.Pressed)
                {
                    item.PressTime = Mathf.Max(0f, item.PressTime - step * 2f);
                    continue;
                }
                if (item.PressTime <= 0f) Notify($"{item.Data.displayName} 눌림", NoteKind.Warn, item);
                item.PressTime = Clock < graceUntil ? 0.001f : item.PressTime + step;
                if (item.PressTime < Balance.crushDelay) continue;
                Sfx.Play(Sound.Pop);
                Lose(item, "눌려서 파손");
                if (finished) return;
            }
        }

        // 짐 분실과 의뢰 실패 처리
        public void Lose(CargoItem item, string cause)
        {
            if (item.State == CargoState.Lost) return;
            item.LastCause = cause;
            Straps.Loosen(Contacts.Above(new List<CargoItem> { item }, Items));
            float x = item.transform.position.x;
            item.MarkLost();
            rescues.Remove(item);
            LostCount++;
            Sfx.Play(Sound.Lost);
            var contract = item.Owner;
            var leg = legs[contract.Index];
            leg.Lost++;
            int need = contract.Plan.RequiredCount(item.Data);
            bool lacking = need > 0 && Items.FindAll(i => i.Owner == contract && i.Data == item.Data && i.State != CargoState.Lost).Count < need;
            if (!lacking || leg.Failed || leg.Result != null)
            {
                NotifyAt($"{item.Data.displayName} 분실 ({cause})", NoteKind.Bad, x);
                return;
            }
            leg.Failed = true;
            if (Array.TrueForAll(legs, l => l.Failed))
            {
                finished = true;
                Truck.ScrollSpeed = 0f;
                Failed?.Invoke($"필수 짐 분실: {item.Data.displayName}\n원인: {cause}");
                return;
            }
            NotifyAt($"{contract.Mark} 의뢰 실패: {item.Data.displayName} ({cause})", NoteKind.Bad, x);
        }

        public void WatchRescue(CargoItem item) => rescues[item] = 1.5f;

        // 구조 판정
        void UpdateRescues(float dt)
        {
            foreach (var item in new List<CargoItem>(rescues.Keys))
            {
                if (item.State == CargoState.Dragged) continue;
                rescues[item] -= dt;
                if (rescues[item] > 0f) continue;
                rescues.Remove(item);
                if (item.State == CargoState.Lost || !OnBed(item)) continue;
                RescueCount++;
                Sfx.Play(Sound.Rescue);
                Notify($"구조 +{Balance.rescueBonus:N0}", NoteKind.Good, item);
            }
        }

        public void SlowDown()
        {
            if (Unloading) return;
            if (Slower.TrySlow()) Sfx.Play(Sound.Slow);
        }

        public void DevSkip()
        {
            if (finished || Unloading) return;
            Elapsed = Mathf.Max(Elapsed, HouseTime(Leg) - 1.5f);
            foreach (var p in events)
            {
                if (p.Fired || p.Event.time > Elapsed) continue;
                p.Fired = true;
                if (p.View != null) UnityEngine.Object.Destroy(p.View.gameObject);
                p.View = null;
            }
        }

        public CargoItem PickItem(Vector2 point)
        {
            CargoItem best = null;
            foreach (var col in Physics2D.OverlapPointAll(point))
            {
                var item = col.GetComponent<CargoItem>();
                if (item == null || item.State == CargoState.Lost) continue;
                if (best == null || (!OnBed(item) && OnBed(best))) best = item;
            }
            if (best != null) return best;
            float distance = 0.7f;
            foreach (var item in Items)
            {
                if (item.State == CargoState.Lost || OnBed(item)) continue;
                float d = Vector2.Distance(point, item.WorldBounds.ClosestPoint(point));
                if (d < distance) { distance = d; best = item; }
            }
            return best;
        }

        public CatBehaviour PickCat(Vector2 point)
        {
            foreach (var p in personalities)
                if (p is CatBehaviour cat && cat.isActiveAndEnabled && cat.Contains(point))
                    return cat;
            return null;
        }

        public const int NoteSize = 32, RelationSize = 26;

        public void Notify(string text, NoteKind kind, CargoItem item = null, int size = NoteSize) =>
            NotifyAt(text, kind, item != null ? item.WorldBounds.center.x : Truck.DriverX, size);

        void NotifyAt(string text, NoteKind kind, float x, int size = NoteSize) => Noted?.Invoke(text, kind, x, size);

        public void Dispose()
        {
            finished = true;
            Hand.Release();
            foreach (var p in personalities)
                if (p != null) p.Cleanup();
            personalities.Clear();
            if (scenery != null) UnityEngine.Object.Destroy(scenery.gameObject);
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
