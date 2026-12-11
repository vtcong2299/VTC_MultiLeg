using System.Collections.Generic;
using UnityEngine;
using Vtcong.Core;
#if ENABLE_INPUT_SYSTEM && VTC_HAS_INPUTSYSTEM
using UnityEngine.InputSystem;
#endif

namespace Vtcong.MultiLeg.Samples
{
    public enum CameraLock
    {
        HeadLook,
        BodyFollow,
        Free
    }

    public class MultiLegDemo : CustomBehaviour, IUpdateBehaviour, ILateUpdateBehaviour
    {
        static readonly string[] LockNames = { "Dau nhin theo camera", "Than xoay theo camera", "Khong khoa" };

        class Creature
        {
            public string name;
            public CreatureKind kind;
            public SurfaceMotor motor;
            public LegLocomotion locomotion;
            public BodySegments body;
            public SegmentTrail trail;
        }

        [SerializeField] Camera view;
        [SerializeField] CameraLock cameraLock = CameraLock.HeadLook;
        [SerializeField] int terrainSeed = 7;
        [SerializeField] bool autopilot = true;
        [SerializeField] bool climbWalls;
        [SerializeField] float cameraDistance = 4f;
        [SerializeField] GameObject modelPrefab;
        [SerializeField] float modelScale = 0.5f;
        [SerializeField] string modelLegPattern = "Leg_[A-Za-z]+_1_[LR]";
        [SerializeField] bool modelFirstJointIsHip;
        [SerializeField, Range(0.5f, 2f)] float modelStanceWidth = 1.4f;
        [SerializeField] Vector3[] route =
        {
            new Vector3(0f, 0f, 0f), new Vector3(14f, 0f, -3f), new Vector3(14f, 0f, 4f), new Vector3(5f, 0f, 3f),
            new Vector3(-14f, 0f, 3f), new Vector3(-14f, 0f, -4f), new Vector3(-5f, 0f, -3f), new Vector3(-6f, 0f, 10f),
            new Vector3(5f, 0f, 10f), new Vector3(6f, 0f, 4f), new Vector3(0f, 0f, -9f)
        };

        readonly List<Creature> creatures = new List<Creature>();
        int current, waypoint;
        float yaw = 30f, pitch = 25f;
        Vector3 cameraFocus;

        Creature Selected => creatures.Count > 0 ? creatures[current] : null;
        public LegLocomotion Current => Selected?.locomotion;
        public SurfaceMotor CurrentMotor => Selected?.motor;
        public BodySegments CurrentBody => Selected?.body;
        public int Count => creatures.Count;
        public int Waypoint => waypoint;
        public bool Autopilot { get => autopilot; set => autopilot = value; }
        public CameraLock Lock { get => cameraLock; set => cameraLock = value; }

        #region Lifecycle

        // gán camera trong Inspector
        void OnValidate()
        {
            if (!view) view = GetComponentInChildren<Camera>();
        }

        // dựng sân thử và mỗi loài một con: kiến, nhện, 4 chân, robot 2 chân, rết, ấu trùng, cùng sinh vật từ model nếu có
        protected override void OnBehaviourStart()
        {
            DemoTerrainBuilder.Build(transform, terrainSeed);
            Physics.SyncTransforms();
            Spawn("Kien", PlaceholderSpec.Ant, new Vector3(0f, 0f, -1f), false);
            Spawn("Nhen", PlaceholderSpec.Spider, new Vector3(-3f, 0f, -2f), true);
            Spawn("Robot 4 chan", PlaceholderSpec.Quadruped, new Vector3(-6f, 0f, -1f), false);
            Spawn("Robot 2 chan", PlaceholderSpec.Biped, new Vector3(3f, 0f, -1f), false);
            SpawnSegmented("Ret", SegmentedSpec.Centipede, CreatureKind.Centipede, new Vector3(-3f, 0f, -5.5f));
            SpawnSegmented("Au trung", SegmentedSpec.Larva, CreatureKind.Larva, new Vector3(0f, 0f, -5f));
            if (modelPrefab) SpawnModel("Kien model", modelPrefab, new Vector3(6f, 0f, -4f));
            SetClimb(climbWalls);
            if (Selected != null) cameraFocus = Selected.motor.transform.position;
        }

        // tạo sinh vật placeholder một thân, dò chân theo tên đốt, đoán loài theo số chân
        void Spawn(string creatureName, PlaceholderSpec spec, Vector3 position, bool threeBone)
        {
            var root = PlaceholderCreatureBuilder.Build(creatureName, spec, position, Quaternion.identity);
            root.SetParent(transform, true);
            var legs = new List<LegChain>();
            var errors = new List<string>();
            LegRigDetector.Detect(root, LegRigDetector.DefaultPattern, legs, errors);
            for (var i = 0; i < errors.Count; i++) Debug.LogWarning($"[MultiLegDemo] {creatureName}: {errors[i]}", root);
            for (var i = 0; i < legs.Count; i++) legs[i].threeBoneIK = threeBone;
            Attach(creatureName, root, legs, new List<Transform>(), CreatureClassifier.Classify(legs, false, 0), position, 1f);
        }

        // tạo sâu hoặc rết: các đốt đi theo vệt của đầu
        void SpawnSegmented(string creatureName, SegmentedSpec spec, CreatureKind kind, Vector3 position)
        {
            var legs = new List<LegChain>();
            var segments = new List<Transform>();
            var root = PlaceholderCreatureBuilder.BuildSegmented(creatureName, spec, position, Quaternion.identity, legs, segments);
            root.SetParent(transform, true);
            Attach(creatureName, root, legs, segments, kind, position, 1f);
        }

        // dựng sinh vật từ model có rig: gốc rỗng làm khung, model con quay về +Z, dò chân theo chuỗi bone
        void SpawnModel(string creatureName, GameObject prefab, Vector3 position)
        {
            var root = new GameObject(creatureName).transform;
            root.SetParent(transform, false);
            root.position = position;
            var model = Instantiate(prefab, root, false).transform;
            model.localScale = Vector3.one * modelScale;
            var legs = new List<LegChain>();
            var errors = new List<string>();
            LegRigDetector.DetectChains(root, modelLegPattern, legs, errors, modelFirstJointIsHip);
            for (var i = 0; i < errors.Count; i++) Debug.LogWarning($"[MultiLegDemo] {creatureName}: {errors[i]}", root);
            if (legs.Count == 0) return;
            Attach(creatureName, root, legs, new List<Transform>(), CreatureClassifier.Classify(legs, false, 0), position, modelStanceWidth);
        }

        // gắn motor, thân theo vệt, locomotion và thân nhiều khúc theo preset của loài, rồi đặt xuống mặt đất
        void Attach(string creatureName, Transform root, List<LegChain> legs, List<Transform> segments, CreatureKind kind, Vector3 position, float stanceScale)
        {
            var preset = CreatureClassifier.Preset(kind);
            var c = new Creature { name = creatureName, kind = kind };
            var segmentLength = segments.Count > 1 ? Vector3.Distance(segments[0].position, segments[1].position) : 0f;
            c.motor = root.gameObject.AddComponent<SurfaceMotor>();
            c.motor.MoveSpeed = CreatureClassifier.SuggestedSpeed(kind, legs, segmentLength);
            c.motor.ForwardOnly = preset.forwardOnly;
            if (preset.forwardOnly) c.motor.TurnRadius = Mathf.Max(0.1f, segmentLength * 2f);
            if (preset.forwardOnly) c.motor.StraightenDistance = segmentLength * segments.Count;

            var head = new List<Transform>();
            var tail = new List<Transform>();
            BodyRigDetector.Detect(root, head, tail);
            if (preset.segmentTrail && segments.Count > 0)
            {
                c.trail = root.gameObject.AddComponent<SegmentTrail>();
                c.trail.Configure(root, segments.ToArray());
                c.trail.WaveMode = preset.wave;
                c.trail.WaveAmplitude = preset.waveAmplitude;
                c.trail.Initialize();
                tail.Clear();
                c.motor.Trail = c.trail;
            }
            if (legs.Count > 0)
            {
                c.locomotion = root.gameObject.AddComponent<LegLocomotion>();
                c.locomotion.Configure(root, legs.ToArray(), c.trail && head.Count > 0 ? head[head.Count - 1] : null, LocomotionProfile.Create(kind));
                c.locomotion.StanceWidth = preset.stanceWidth * stanceScale;
                c.locomotion.StanceLength = preset.stanceLength;
                c.locomotion.Procedural = preset.procedural;
                c.locomotion.RestOnSegment = preset.restOnSegment;
                c.locomotion.Initialize();
            }
            c.body = root.gameObject.AddComponent<BodySegments>();
            c.body.Configure(head.ToArray(), tail.ToArray(), c.locomotion);
            c.body.Initialize();

            c.motor.Teleport(position, Quaternion.identity);
            if (c.trail) c.trail.Initialize();
            if (c.locomotion) c.locomotion.SnapFeet();
            creatures.Add(c);
        }

        #endregion

        #region Control

        // bật/tắt leo tường cho các loài leo được
        public void SetClimb(bool enable)
        {
            climbWalls = enable;
            for (var i = 0; i < creatures.Count; i++)
                creatures[i].motor.ClimbWalls = enable && CreatureClassifier.Preset(creatures[i].kind).climb;
        }

        // chuyển sinh vật đang điều khiển
        public void Select(int index)
        {
            if (creatures.Count == 0) return;
            var motor = CurrentMotor;
            motor.SetMoveInput(Vector3.zero);
            motor.ClearFacing();
            current = (index % creatures.Count + creatures.Count) % creatures.Count;
            waypoint = 0;
        }

        // chuyển sang con kế tiếp
        public void SelectNext() => Select(current + 1);

        // đổi lần lượt: đầu nhìn theo camera, thân xoay theo camera, không khoá
        public void NextCameraLock() => cameraLock = (CameraLock)(((int)cameraLock + 1) % LockNames.Length);

        // đọc phím, lái sinh vật đang chọn, áp chế độ khoá camera; các con còn lại đứng yên
        public void OnBehaviourUpdate(float dt)
        {
            var motor = CurrentMotor;
            if (!motor) return;
            var input = ReadKeys();
            if (input.sqrMagnitude > 0.01f) autopilot = false;
            var move = autopilot ? FollowRoute(motor) : input;
            motor.SetMoveInput(move);
            var locksBody = cameraLock == CameraLock.BodyFollow || cameraLock == CameraLock.HeadLook && motor.ForwardOnly;
            if (locksBody) motor.SetFacing(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            else motor.ClearFacing();

            var look = LookTarget(motor, move);
            for (var i = 0; i < creatures.Count; i++)
            {
                var body = creatures[i].body;
                if (i == current && look != Vector3.zero) body.SetLookDirection(look);
                else body.ClearLook();
            }
        }

        // hướng đầu nhìn: theo camera khi khoá, theo hướng đi khi không khoá để đầu quay trước lúc rẽ
        Vector3 LookTarget(SurfaceMotor motor, Vector3 move)
        {
            if (cameraLock != CameraLock.Free) return view ? view.transform.forward : Vector3.zero;
            if (move.sqrMagnitude < 0.01f) return Vector3.zero;
            var up = motor.transform.up;
            var toSurface = Vector3.Dot(up, Vector3.up) > -0.98f ? Quaternion.FromToRotation(Vector3.up, up) : Quaternion.AngleAxis(180f, motor.transform.right);
            return Vector3.ProjectOnPlane(toSurface * move, up);
        }

        // hướng tới điểm kế tiếp của lộ trình tự chạy
        Vector3 FollowRoute(SurfaceMotor motor)
        {
            if (route == null || route.Length == 0) return Vector3.zero;
            var pos = motor.transform.position;
            var target = route[waypoint % route.Length];
            var delta = target - pos;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.36f)
            {
                if (route.Length == 1) return Vector3.zero;
                waypoint++;
                target = route[waypoint % route.Length];
                delta = target - pos;
                delta.y = 0f;
            }
            return delta.normalized;
        }

        // phím WASD theo hướng camera, Tab hoặc 1-9 đổi con, C bật leo, P tự chạy, V đổi khoá camera
        Vector3 ReadKeys()
        {
#if ENABLE_INPUT_SYSTEM && VTC_HAS_INPUTSYSTEM
            var kb = Keyboard.current;
            if (kb == null) return Vector3.zero;
            if (kb.tabKey.wasPressedThisFrame) SelectNext();
            for (var i = 0; i < creatures.Count && i < 9; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) Select(i);
            if (kb.vKey.wasPressedThisFrame) NextCameraLock();
            if (kb.cKey.wasPressedThisFrame) SetClimb(!climbWalls);
            if (kb.pKey.wasPressedThisFrame) autopilot = !autopilot;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    var delta = mouse.delta.ReadValue();
                    yaw += delta.x * 0.2f;
                    pitch = Mathf.Clamp(pitch - delta.y * 0.15f, 5f, 80f);
                }
                var scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f) cameraDistance = Mathf.Clamp(cameraDistance - Mathf.Sign(scroll) * 0.4f, 1.5f, 15f);
            }
            var h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            var v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            if (h == 0f && v == 0f) return Vector3.zero;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            return Vector3.ClampMagnitude(rot * new Vector3(h, 0f, v), 1f);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Tab)) SelectNext();
            for (var i = 0; i < creatures.Count && i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Select(i);
            if (Input.GetKeyDown(KeyCode.V)) NextCameraLock();
            if (Input.GetKeyDown(KeyCode.C)) SetClimb(!climbWalls);
            if (Input.GetKeyDown(KeyCode.P)) autopilot = !autopilot;
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 4f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3f, 5f, 80f);
            }
            cameraDistance = Mathf.Clamp(cameraDistance - Input.mouseScrollDelta.y * 0.4f, 1.5f, 15f);
            var h = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            var v = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            if (h == 0f && v == 0f) return Vector3.zero;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            return Vector3.ClampMagnitude(rot * new Vector3(h, 0f, v), 1f);
#else
            return Vector3.zero;
#endif
        }

        // camera bám theo sinh vật đang chọn
        public void OnBehaviourLateUpdate(float dt)
        {
            var c = Selected;
            if (!view || c == null) return;
            cameraFocus = Vector3.Lerp(cameraFocus, c.motor.transform.position, 1f - Mathf.Exp(-6f * dt));
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            view.transform.SetPositionAndRotation(cameraFocus + rot * new Vector3(0f, 0f, -cameraDistance) + Vector3.up * 0.3f, rot);
        }

        // bảng hướng dẫn phím, danh sách con và cách con đang chọn di chuyển
        void OnGUI()
        {
            GUI.Label(new Rect(10f, 10f, 760f, 22f), "WASD: di chuyen | Chuot phai: xoay | Cuon: zoom | Tab / 1-9: doi con | C: leo tuong | P: tu chay | V: khoa camera");
            GUI.Label(new Rect(10f, 30f, 760f, 22f), $"Climb: {(climbWalls ? "ON" : "OFF")} | Autopilot: {(autopilot ? "ON" : "OFF")} | Camera: {LockNames[(int)cameraLock]}");
            for (var i = 0; i < creatures.Count; i++)
                GUI.Label(new Rect(10f, 54f + i * 18f, 300f, 20f), $"{(i == current ? ">" : " ")} {i + 1}. {creatures[i].name} ({creatures[i].kind})");
            var c = Selected;
            if (c != null) GUI.Label(new Rect(10f, 60f + creatures.Count * 18f, 760f, 60f), CreatureClassifier.Preset(c.kind).motion);
        }

        #endregion
    }
}
