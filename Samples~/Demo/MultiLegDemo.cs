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

        readonly List<SurfaceMotor> motors = new List<SurfaceMotor>();
        readonly List<LegLocomotion> creatures = new List<LegLocomotion>();
        readonly List<BodySegments> bodies = new List<BodySegments>();
        int current, waypoint;
        float yaw = 30f, pitch = 25f;
        Vector3 cameraFocus;

        public LegLocomotion Current => creatures.Count > 0 ? creatures[current] : null;
        public SurfaceMotor CurrentMotor => motors.Count > 0 ? motors[current] : null;
        public BodySegments CurrentBody => bodies.Count > 0 ? bodies[current] : null;
        public IReadOnlyList<LegLocomotion> Creatures => creatures;
        public int Waypoint => waypoint;
        public bool Autopilot { get => autopilot; set => autopilot = value; }
        public CameraLock Lock { get => cameraLock; set => cameraLock = value; }

        #region Lifecycle

        // gán camera trong Inspector
        void OnValidate()
        {
            if (!view) view = GetComponentInChildren<Camera>();
        }

        // dựng sân thử, hai sinh vật placeholder và sinh vật từ model nếu có
        protected override void OnBehaviourStart()
        {
            DemoTerrainBuilder.Build(transform, terrainSeed);
            Physics.SyncTransforms();
            Spawn("Ant", PlaceholderSpec.Ant, new Vector3(0f, 0f, -1f), false);
            Spawn("Spider", PlaceholderSpec.Spider, new Vector3(-2.5f, 0f, -3f), true);
            if (modelPrefab) SpawnModel("Ant3", modelPrefab, new Vector3(2.5f, 0f, -3f));
            SetClimb(climbWalls);
            if (Current) cameraFocus = Current.Frame.position;
        }

        // tạo sinh vật placeholder, dò chân, gắn locomotion và motor
        void Spawn(string creatureName, PlaceholderSpec spec, Vector3 position, bool threeBone)
        {
            var root = PlaceholderCreatureBuilder.Build(creatureName, spec, position, Quaternion.identity);
            root.SetParent(transform, true);
            var legs = new List<LegChain>();
            var errors = new List<string>();
            LegRigDetector.Detect(root, LegRigDetector.DefaultPattern, legs, errors);
            for (var i = 0; i < errors.Count; i++) Debug.LogWarning($"[MultiLegDemo] {creatureName}: {errors[i]}", root);
            for (var i = 0; i < legs.Count; i++) legs[i].threeBoneIK = threeBone;

            Attach(root, legs, position, spec.femurLength * 3.2f);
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
            var reach = 0f;
            for (var i = 0; i < legs.Count; i++) reach += Vector3.Distance(legs[i].upper.position, legs[i].lower.position) + Vector3.Distance(legs[i].lower.position, legs[i].tip.position);
            Attach(root, legs, position, reach / legs.Count * 1.2f, modelStanceWidth);
        }

        // gắn motor, locomotion, thân nhiều khúc rồi đặt sinh vật xuống mặt đất
        void Attach(Transform root, List<LegChain> legs, Vector3 position, float speed, float stanceWidth = 1f)
        {
            var motor = root.gameObject.AddComponent<SurfaceMotor>();
            motor.MoveSpeed = speed;
            var locomotion = root.gameObject.AddComponent<LegLocomotion>();
            locomotion.Configure(root, legs.ToArray());
            locomotion.StanceWidth = stanceWidth;
            locomotion.Initialize();
            var head = new List<Transform>();
            var tail = new List<Transform>();
            BodyRigDetector.Detect(root, head, tail);
            var segments = root.gameObject.AddComponent<BodySegments>();
            segments.Configure(head.ToArray(), tail.ToArray(), locomotion);
            segments.Initialize();

            motor.Teleport(position, Quaternion.identity);
            locomotion.SnapFeet();
            motors.Add(motor);
            creatures.Add(locomotion);
            bodies.Add(segments);
        }

        #endregion

        #region Control

        // bật/tắt leo tường cho mọi sinh vật
        public void SetClimb(bool enable)
        {
            climbWalls = enable;
            for (var i = 0; i < motors.Count; i++) motors[i].ClimbWalls = enable;
        }

        // chuyển sinh vật đang điều khiển
        public void SelectNext()
        {
            if (motors.Count == 0) return;
            motors[current].SetMoveInput(Vector3.zero);
            motors[current].ClearFacing();
            current = (current + 1) % motors.Count;
            waypoint = 0;
        }

        // đổi lần lượt: đầu nhìn theo camera, thân xoay theo camera, không khoá
        public void NextCameraLock() => cameraLock = (CameraLock)(((int)cameraLock + 1) % LockNames.Length);

        // đọc phím, lái sinh vật đang chọn, áp chế độ khoá camera; con còn lại đứng yên
        public void OnBehaviourUpdate(float dt)
        {
            var motor = CurrentMotor;
            if (!motor) return;
            var input = ReadKeys();
            if (input.sqrMagnitude > 0.01f) autopilot = false;
            var move = autopilot ? FollowRoute(motor) : input;
            motor.SetMoveInput(move);
            if (cameraLock == CameraLock.BodyFollow) motor.SetFacing(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            else motor.ClearFacing();

            var look = LookTarget(motor, move);
            for (var i = 0; i < bodies.Count; i++)
            {
                if (i == current && look != Vector3.zero) bodies[i].SetLookDirection(look);
                else bodies[i].ClearLook();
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

        // phím WASD theo hướng camera, Tab đổi con, C bật leo, P tự chạy, V đổi khoá camera
        Vector3 ReadKeys()
        {
#if ENABLE_INPUT_SYSTEM && VTC_HAS_INPUTSYSTEM
            var kb = Keyboard.current;
            if (kb == null) return Vector3.zero;
            if (kb.tabKey.wasPressedThisFrame) SelectNext();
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
            var target = Current;
            if (!view || !target) return;
            cameraFocus = Vector3.Lerp(cameraFocus, target.Frame.position, 1f - Mathf.Exp(-6f * dt));
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            view.transform.SetPositionAndRotation(cameraFocus + rot * new Vector3(0f, 0f, -cameraDistance) + Vector3.up * 0.3f, rot);
        }

        // bảng hướng dẫn phím
        void OnGUI()
        {
            GUI.Label(new Rect(10f, 10f, 640f, 22f), "WASD: di chuyen | Chuot phai: xoay | Cuon: zoom | Tab: doi con | C: leo tuong | P: tu chay | V: khoa camera");
            GUI.Label(new Rect(10f, 30f, 640f, 22f), $"Climb: {(climbWalls ? "ON" : "OFF")} | Autopilot: {(autopilot ? "ON" : "OFF")} | Camera: {LockNames[(int)cameraLock]}");
        }

        #endregion
    }
}
