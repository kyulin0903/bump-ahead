using System;
using UnityEngine;

namespace BumpAhead
{
    public enum CargoState { Free, Held, Dragged, Lost }

    public class CargoItem : MonoBehaviour
    {
        public ItemData Data { get; private set; }
        public CargoState State { get; private set; }
        public Collider2D Shape { get; private set; }
        Collider2D[] shapes;
        public Collider2D[] Shapes => shapes;
        public float OffscreenTime;
        Vector2[] baseSize, baseOffset;
        bool authored;
        Vector2 localCenter, localSize;
        public Rigidbody2D Body { get; private set; }
        public SpriteRenderer Renderer { get; private set; }

        public bool Driving { get; private set; }
        public bool IsStrapped;
        public bool Pressed;
        public float PressTime;
        public float Load;
        public bool Tilting;
        public bool Ringing;
        public bool ShowExcited;
        public float Scale { get; private set; } = 1f;
        public Sprite OverrideSprite;
        public string LastCause = "낙하";
        public Contract Owner { get; private set; }
        public float ImpactFactor = 1f, CrushFactor = 1f;

        public event Action<CargoItem> Broke;

        float heightRatio = 1f;
        TargetJoint2D joint;
        float drivingSince;
        SpriteRenderer ownerTag;
        bool settling;

        public static CargoItem Create(ItemData data, Vector2 position, float angle, Transform parent)
        {
            var go = data.hitPrefab != null ? Instantiate(data.hitPrefab) : new GameObject();
            go.name = data.id;
            var preview = go.transform.Find("Preview");
            if (preview != null) Destroy(preview.gameObject);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            var item = go.AddComponent<CargoItem>();
            item.Init(data);
            return item;
        }

        void Init(ItemData data)
        {
            Data = data;
            Body = gameObject.AddComponent<Rigidbody2D>();
            Body.useAutoMass = false;
            Body.mass = data.mass;
            Body.angularDamping = 0.6f;
            Body.linearDamping = 0.05f;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            shapes = GetComponents<Collider2D>();
            authored = shapes.Length > 0;
            if (data.round)
            {
                if (!authored) shapes = new Collider2D[] { gameObject.AddComponent<CircleCollider2D>() };
                Body.angularDamping = 6f;
                Body.linearDamping = 0.15f;
            }
            else if (!authored) shapes = new Collider2D[] { gameObject.AddComponent<BoxCollider2D>() };
            Shape = shapes[0];
            baseSize = new Vector2[shapes.Length];
            baseOffset = new Vector2[shapes.Length];
            for (int i = 0; i < shapes.Length && authored; i++)
                if (shapes[i] is BoxCollider2D b) (baseSize[i], baseOffset[i]) = (b.size, b.offset);
            ApplyShape();
            if (data.topHeavy > 0f) Body.centerOfMass = new Vector2(0f, data.size.y * data.topHeavy);
            float bounce = data.round ? 0.55f : data.isCushion ? 0f : 0.04f;
            Shape.sharedMaterial = new PhysicsMaterial2D(data.id) { friction = data.friction, bounciness = bounce };
            foreach (var shape in shapes) shape.sharedMaterial = Shape.sharedMaterial;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            Renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            Renderer.sprite = data.sprite;
            Renderer.sortingOrder = 12;
        }

        public void Assign(Contract owner, bool showTag)
        {
            Owner = owner;
            if (!showTag) return;
            ownerTag = Art.Make("Tag", $"item_tag_{owner.Index + 1}", transform, Vector2.zero, 13);
            PlaceTag();
        }

        void PlaceTag()
        {
            if (ownerTag == null) return;
            var half = Data.size * (Scale / 2f);
            float inset = Data.round ? 0.62f : 1f;
            ownerTag.transform.localPosition = new Vector2(-half.x * inset + 0.19f, -half.y * inset + 0.22f);
        }

        void SortAt(int order)
        {
            Renderer.sortingOrder = order;
            if (ownerTag != null) ownerTag.sortingOrder = order < 30 ? 33 : order + 1;
        }

        // 배달 후 짐 수직 정착
        public void Settle(bool on, bool upright = true)
        {
            if (on) SetFree();
            settling = on;
            Body.constraints = on && upright ? RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation
                : RigidbodyConstraints2D.None;
            if (on)
            {
                Body.linearVelocity = Vector2.zero;
                Body.angularVelocity = 0f;
            }
            else drivingSince = Time.time;
        }

        public void CarryInYard()
        {
            ReleaseJoint();
            State = CargoState.Dragged;
            Body.bodyType = RigidbodyType2D.Kinematic;
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;
            SetTrigger(true);
            SortAt(35);
        }

        public void SetFree()
        {
            ReleaseJoint();
            State = CargoState.Free;
            Body.bodyType = RigidbodyType2D.Dynamic;
            Body.gravityScale = 1f;
            Body.angularDamping = 0.6f;
            if (Data.round) Body.angularDamping = Driving ? 1.6f : 6f;
            SetTrigger(false);
            SortAt(12);
        }

        public void BeginDriving()
        {
            Driving = true;
            drivingSince = Time.time;
            Body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            SetFree();
        }

        // 짐 붙잡기
        public void Hold(Vector2 grabPoint, float forcePerMass, float maxForce)
        {
            Body.linearVelocity *= 0.5f;
            Body.angularVelocity *= 0.3f;
            Grab(grabPoint, Mathf.Min(Body.mass * forcePerMass, maxForce), 5f);
            State = CargoState.Held;
            Body.gravityScale = 1f;
            Body.angularDamping = 6f;
        }

        public void HoldAt(Vector2 point)
        {
            if (joint != null) joint.target = point;
        }

        // 짐 끌기
        public void BeginDrag(Vector2 grabPoint, float forcePerMass, float maxForce)
        {
            Grab(grabPoint, Mathf.Min(Body.mass * forcePerMass, maxForce), 3f);
            State = CargoState.Dragged;
            Body.gravityScale = 0.8f;
            Body.angularDamping = 2f;
            SortAt(35);
        }

        void Grab(Vector2 grabPoint, float force, float frequency)
        {
            ReleaseJoint();
            Body.bodyType = RigidbodyType2D.Dynamic;
            SetTrigger(false);
            joint = gameObject.AddComponent<TargetJoint2D>();
            joint.autoConfigureTarget = false;
            joint.anchor = transform.InverseTransformPoint(grabPoint);
            joint.target = grabPoint;
            joint.maxForce = force;
            joint.frequency = frequency;
            joint.dampingRatio = 1f;
        }

        public void DragTo(Vector2 point)
        {
            if (joint == null) return;
            joint.target = point;
            if (Data.round) return;
            float nearest = Data.mustStandUpright ? 0f : Mathf.Round(Body.rotation / 90f) * 90f;
            Body.angularVelocity = Mathf.Lerp(Body.angularVelocity, Mathf.DeltaAngle(Body.rotation, nearest) * 3f, 0.12f);
        }

        void ReleaseJoint()
        {
            if (joint == null) return;
            Destroy(joint);
            joint = null;
        }

        public void MarkLost()
        {
            ReleaseJoint();
            State = CargoState.Lost;
            gameObject.SetActive(false);
        }

        public void MoveTo(Vector2 position)
        {
            transform.position = position;
            Body.position = position;
        }

        // 기울어진 상태에서도 90도 단위의 다음 각도로 맞춤
        public void Rotate90()
        {
            float angle = (Mathf.Round(Body.rotation / 90f) + 1f) * 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            Body.rotation = angle;
        }

        // 세워 싣는 짐은 원래 각도로만 되돌림
        public void StandUp()
        {
            transform.rotation = Quaternion.identity;
            Body.rotation = 0f;
            Body.angularVelocity = 0f;
        }

        public void SetScale(float scale)
        {
            Scale = scale;
            PlaceTag();
            ApplyShape();
        }

        public void SetHeight(float ratio)
        {
            heightRatio = ratio;
            ApplyShape();
        }

        void SetTrigger(bool on)
        {
            foreach (var shape in shapes) shape.isTrigger = on;
        }

        void ApplyShape()
        {
            var size = Data.size * Scale;
            if (Shape is CircleCollider2D circle)
            {
                circle.radius = (size.x - 0.02f) / 2f;
                return;
            }
            if (authored)
            {
                // 프리팹에 만든 충돌 범위에 크기와 눌림 비율을 적용
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < shapes.Length; i++)
                {
                    if (!(shapes[i] is BoxCollider2D part)) continue;
                    float squash = i == 0 ? heightRatio : 1f;
                    float drop = baseSize[i].y * (1f - squash);
                    part.size = new Vector2(baseSize[i].x * Scale, baseSize[i].y * Scale * squash);
                    part.offset = new Vector2(baseOffset[i].x * Scale, baseOffset[i].y * Scale - drop * Scale / 2f);
                    min = Vector2.Min(min, part.offset - part.size / 2f);
                    max = Vector2.Max(max, part.offset + part.size / 2f);
                }
                localCenter = (min + max) / 2f;
                localSize = max - min + new Vector2(0.03f, 0.02f);
                return;
            }
            var box = (BoxCollider2D)Shape;
            float cut = size.y * (1f - heightRatio);
            box.size = new Vector2(size.x - 0.03f, size.y - cut - 0.02f);
            box.offset = new Vector2(0f, -cut / 2f);
        }

        public Bounds WorldBounds
        {
            get
            {
                if (Data.round) return new Bounds(transform.position, new Vector3(Data.size.x * Scale, Data.size.x * Scale, 0.1f));
                float a = transform.eulerAngles.z * Mathf.Deg2Rad;
                float c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
                var size = Data.size * Scale;
                size.y *= heightRatio;
                var center = Shape.offset;
                if (authored) (size, center) = (localSize, localCenter);
                return new Bounds(transform.TransformPoint(center), new Vector3(size.x * c + size.y * s, size.x * s + size.y * c, 0.1f));
            }
        }

        // 충격 파손 판정
        void OnCollisionEnter2D(Collision2D collision)
        {
            if (!Driving || settling || !Data.fragile || State != CargoState.Free || Time.time - drivingSince < 1f) return;
            if (collision.relativeVelocity.magnitude < GameDatabase.Instance.balance.breakSpeed * ImpactFactor) return;
            var other = collision.collider.GetComponent<CargoItem>();
            if (other != null && (other.Data.isCushion || other.Data.round)) return;
            Broke?.Invoke(this);
        }

        public void UpdateVisual()
        {
            if (Renderer == null) return;
            var visual = Renderer.transform;
            float shake = Ringing ? Mathf.Sin(Time.time * 60f) * 0.05f : 0f;
            visual.localPosition = new Vector3(shake, 0f, 0f);
            visual.localScale = new Vector3(Scale, Scale, 1f);
            Renderer.sprite = OverrideSprite != null ? OverrideSprite
                : Pressed && Data.pressedSprite != null ? Data.pressedSprite
                : ShowExcited && Data.excitedSprite != null ? Data.excitedSprite : Data.sprite;
            if (State == CargoState.Held) Renderer.color = new Color(0.82f, 1f, 0.88f);
            else if ((Pressed || Tilting) && Mathf.Sin(Time.time * 14f) > 0f) Renderer.color = new Color(1f, 0.55f, 0.5f);
            else Renderer.color = Color.white;
        }
    }
}
