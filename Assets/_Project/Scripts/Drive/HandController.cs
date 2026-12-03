using UnityEngine;

namespace BumpAhead
{
    public class HandController
    {
        enum Mode { None, Hold, Drag, Cat }

        readonly DriveController drive;
        readonly BalanceData balance;
        readonly float drainFactor;
        Mode mode;
        CargoItem target;
        CatBehaviour cat;
        Vector2 pressPoint, holdLocal;
        float lockTime;

        public float Grip { get; private set; }
        public bool Locked => lockTime > 0f;
        public bool Busy => mode == Mode.Drag || mode == Mode.Cat;

        public HandController(DriveController drive, BalanceData balance, float drainFactor)
        {
            this.drive = drive;
            this.balance = balance;
            this.drainFactor = drainFactor;
            Grip = balance.gripMax;
        }

        // 잡기, 끌기, 손힘 계산
        public void Tick(float dt)
        {
            lockTime -= dt;
            if (GameInput.Down && !GameInput.OverUI) Press(GameInput.World);

            if (mode == Mode.None)
            {
                Grip = Mathf.Min(balance.gripMax, Grip + balance.gripRecoverPerSecond * dt);
                return;
            }
            if (target != null && target.State == CargoState.Lost) { Release(); return; }

            Vector2 point = GameInput.World;
            float mass = target != null ? target.Data.mass : 1f;
            Grip = Mathf.Max(0f, Grip - (balance.gripBaseDrain + mass * balance.gripMassDrain) * drainFactor * dt);

            if (mode == Mode.Hold && Vector2.Distance(point, pressPoint) >= balance.dragThreshold)
            {
                mode = Mode.Drag;
                drive.Straps.Loosen(Contacts.Above(new System.Collections.Generic.List<CargoItem> { target }, drive.Items));
                    target.BeginDrag(drive.Truck.ToWorld(holdLocal), balance.dragForce, MaxForce(target));
            }
            if (mode == Mode.Drag) target.DragTo(point);
            else if (mode == Mode.Hold) target.HoldAt(drive.Truck.ToWorld(holdLocal));
            else if (mode == Mode.Cat)
            {
                if (cat == null) { mode = Mode.None; return; }
                cat.DragTo(point);
            }

            if (Grip <= 0f)
            {
                lockTime = balance.gripLockTime;
                drive.Notify("손힘 소진", NoteKind.Bad, target);
                Release();
            }
            else if (GameInput.Up || !GameInput.Held)
            {
                Release();
            }
        }

        void Press(Vector2 point)
        {
            if (Locked || mode != Mode.None) return;

            cat = drive.PickCat(point);
            if (cat != null)
            {
                mode = Mode.Cat;
                cat.BeginDrag();
                return;
            }

            var item = drive.PickItem(point);
            if (item == null) return;
            target = item;
            pressPoint = point;
            holdLocal = drive.Truck.ToLocal(point);
            if (!drive.OnBed(item))
            {
                mode = Mode.Drag;
                drive.WatchRescue(item);
                item.BeginDrag(point, balance.dragForce, MaxForce(item));
            }
            else
            {
                mode = Mode.Hold;
                item.Hold(point, balance.holdForce, MaxForce(item));
            }
            Sfx.Play(Sound.Click);
        }

        float MaxForce(CargoItem item) =>
            item.Data.mass >= balance.heavyMass ? balance.heavyMaxForce : balance.handMaxForce;

        public void Release()
        {
            if ((mode == Mode.Hold || mode == Mode.Drag) && target != null && target.State != CargoState.Lost)
            {
                target.SetFree();
                target.Body.linearVelocity *= 0.6f;
                target.Body.angularVelocity *= 0.6f;
            }
            else if (mode == Mode.Cat && cat != null)
            {
                cat.EndDrag();
            }
            target = null;
            cat = null;
            mode = Mode.None;
        }
    }
}
