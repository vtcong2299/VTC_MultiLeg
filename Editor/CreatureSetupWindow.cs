using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vtcong.Core;
using Object = UnityEngine.Object;

namespace Vtcong.MultiLeg.Editor
{
    public class CreatureSetupWindow : EditorWindow
    {
        enum DetectMode
        {
            ByChain,
            ByPartName,
            Humanoid
        }

        enum MoverMode
        {
            Auto,
            SurfaceMotor,
            ExistingController
        }

        enum PoseMode
        {
            Auto,
            BindPose,
            Animator
        }

        const string InputTypeName = "Vtcong.MultiLeg.CreatureKeyboardInput, vtcong.multileg.input";
        const string AgentTypeName = "UnityEngine.AI.NavMeshAgent, UnityEngine.AIModule";
        static readonly string[] ModeLabels = { "Theo bone gốc mỗi chân (tên tuỳ ý)", "Theo tên từng đốt (Leg_L1_Femur...)", "Humanoid Avatar (người, robot 2 chân)" };
        static readonly string[] MoverLabels = { "Tự nhận (có Rigidbody/CharacterController/NavMeshAgent thì dùng)", "SurfaceMotor của package", "Controller có sẵn của game" };
        static readonly string[] LockLabels = { "Đầu nhìn theo camera", "Thân xoay theo camera", "Không khoá" };
        static readonly string[] PoseLabels = { "Tự nhận (có Animator thì Animator)", "Bind Pose", "Animator" };
        static readonly string[] KindLabels = { "Kiến, bọ (6 chân)", "Nhện (8 chân)", "Thú, robot 4 chân", "Robot 2 chân", "Người (Humanoid)", "Rết", "Sâu, ấu trùng" };

        [SerializeField] GameObject target;
        [SerializeField] DetectMode mode = DetectMode.ByChain;
        [SerializeField] string chainPattern = "Leg_[A-Za-z]+_1_[LR]";
        [SerializeField] string partPattern = LegRigDetector.DefaultPattern;
        [SerializeField] bool firstJointIsHip;
        [SerializeField] bool makeReadable = true;
        [SerializeField] MoverMode moverMode = MoverMode.Auto;
        [SerializeField] PoseMode poseMode = PoseMode.Auto;
        [SerializeField] bool createRoot = true;
        [SerializeField] bool fixFacing = true;
        [SerializeField] bool overwrite;
        [SerializeField, Range(0.5f, 2f)] float stanceWidth = 1.4f;
        [SerializeField, Range(0f, 2f)] float stanceLength = 1.5f;
        [SerializeField] bool climbWalls = true;
        [SerializeField] bool addBody = true;
        [SerializeField] bool addKeyboard = true;
        [SerializeField] bool addCameraLock = true;
        [SerializeField] CameraLockMode lockMode = CameraLockMode.BodyFollow;
        [SerializeField] LocomotionProfile profile;
        [SerializeField] CreatureKind kind = CreatureKind.Auto;

        readonly List<LegChain> legs = new List<LegChain>();
        readonly List<string> errors = new List<string>();
        readonly List<Transform> head = new List<Transform>();
        readonly List<Transform> tail = new List<Transform>();
        readonly List<string> notes = new List<string>();
        readonly List<Transform> segments = new List<Transform>();
        CreatureKind resolved;
        bool humanoidAvatar;
        bool recordUndo;
        string report;
        MessageType reportType;
        Vector2 scroll;

        #region Menu

        // mở cửa sổ với object đang chọn
        [MenuItem("VTC/Multi-Leg/Creature Setup", priority = 80)]
        static void Open() => Show(Selection.activeGameObject);

        // mở cửa sổ từ menu chuột phải của LegLocomotion
        [MenuItem("CONTEXT/LegLocomotion/Creature Setup")]
        static void OpenFromContext(MenuCommand command) => Show(((Component)command.context).gameObject);

        // hiện cửa sổ và gán đối tượng
        static void Show(GameObject go)
        {
            var window = GetWindow<CreatureSetupWindow>("Creature Setup");
            if (go) window.target = go;
            window.report = null;
        }

        #endregion

        #region GUI

        // vẽ tuỳ chọn, nút dò thử và nút setup
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox("Chọn model, prefab hoặc player có sẵn controller, bấm Dò thử để xem kết quả, rồi bấm Setup.", MessageType.None);
            target = (GameObject)EditorGUILayout.ObjectField("Model / sinh vật", target, typeof(GameObject), true);
            kind = (CreatureKind)EditorGUILayout.EnumPopup(new GUIContent("Loài", "Auto: đoán theo số chân, số khớp, Humanoid Avatar và số đốt thân. Chọn loài thì dùng nhịp bước và thân theo loài đó"), kind);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Dò chân", EditorStyles.boldLabel);
            mode = (DetectMode)EditorGUILayout.Popup("Cách dò", (int)mode, ModeLabels);
            if (mode == DetectMode.ByChain)
            {
                chainPattern = EditorGUILayout.TextField(new GUIContent("Regex bone gốc", "Khớp tên bone đầu tiên của mỗi chân"), chainPattern);
                firstJointIsHip = EditorGUILayout.Toggle(new GUIContent("Khớp đầu là háng", "Tắt: khớp 1 là đùi, gối gập ở khớp 2 (kiến, nhện)"), firstJointIsHip);
            }
            else if (mode == DetectMode.ByPartName) partPattern = EditorGUILayout.TextField(new GUIContent("Regex từng đốt", "3 nhóm: bên, số thứ tự, tên đốt"), partPattern);
            makeReadable = EditorGUILayout.Toggle(new GUIContent("Bật Read/Write mesh", "Cần để tự tạo mũi chân từ mesh skin; đổi import setting của model"), makeReadable);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Di chuyển", EditorStyles.boldLabel);
            moverMode = (MoverMode)EditorGUILayout.Popup("Ai di chuyển gốc", (int)moverMode, MoverLabels);
            var existing = UsesExisting(target ? FindMover(target.transform) : null);
            climbWalls = EditorGUILayout.Toggle(new GUIContent("Leo tường", "Chân bám tường đứng; với controller có sẵn chỉ chân bám, thân do controller của game xoay"), climbWalls);
            using (new EditorGUI.DisabledScope(existing))
            {
                createRoot = EditorGUILayout.Toggle(new GUIContent("Tạo gốc rỗng bọc model", "Chỉ khi dùng SurfaceMotor và model chưa có gốc"), createRoot);
                var inputType = Type.GetType(InputTypeName);
                using (new EditorGUI.DisabledScope(inputType == null))
                    addKeyboard = EditorGUILayout.Toggle(inputType == null ? "Điều khiển WASD (cần Input System)" : "Điều khiển WASD", addKeyboard);
            }
            if (existing) EditorGUILayout.HelpBox("Dùng controller có sẵn: chỉ gắn LegLocomotion và BodySegments lên gốc đang di chuyển, không thêm SurfaceMotor và điều khiển WASD.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Chân và thân", EditorStyles.boldLabel);
            poseMode = (PoseMode)EditorGUILayout.Popup("Tư thế gốc của chân", (int)poseMode, PoseLabels);
            stanceWidth = EditorGUILayout.Slider(new GUIContent("Stance Width", "> 1 khi chân trong bind pose khép sát thân"), stanceWidth, 0.5f, 2f);
            stanceLength = EditorGUILayout.Slider(new GUIContent("Stance Length", "Dãn chân theo chiều trước sau; 0 = tự tính để các chân cùng bên không chụm khi chạy nhanh"), stanceLength, 0f, 2f);
            fixFacing = EditorGUILayout.Toggle(new GUIContent("Tự xoay model quay ngược", "Đầu nằm phía -Z của gốc thì xoay phần model chứa đầu 180°"), fixFacing);
            addBody = EditorGUILayout.Toggle(new GUIContent("Body Segments", "Đầu nhìn theo hướng, đuôi kéo theo, thân nghiêng khi cua"), addBody);
            using (new EditorGUILayout.HorizontalScope())
            {
                addCameraLock = EditorGUILayout.Toggle(new GUIContent("Khoá camera", "Đầu nhìn theo camera / thân xoay theo camera / không khoá"), addCameraLock);
                using (new EditorGUI.DisabledScope(!addCameraLock))
                    lockMode = (CameraLockMode)EditorGUILayout.Popup((int)lockMode, LockLabels);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                profile = (LocomotionProfile)EditorGUILayout.ObjectField("Profile", profile, typeof(LocomotionProfile), false);
                if (GUILayout.Button("Tạo", GUILayout.Width(50f))) CreateProfile();
            }
            overwrite = EditorGUILayout.Toggle(new GUIContent("Ghi đè cấu hình có sẵn", "Tắt: component đã có thì chỉ điền chỗ còn trống, giữ chỉnh tay"), overwrite);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!target || EditorApplication.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Dò thử", GUILayout.Height(28f))) Preview();
                if (GUILayout.Button("Setup", GUILayout.Height(28f))) Setup();
            }
            if (!string.IsNullOrEmpty(report)) EditorGUILayout.HelpBox(report, reportType);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Setup nhanh theo loài", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!target || EditorApplication.isPlaying))
            {
                var kinds = CreatureClassifier.Kinds;
                for (var i = 0; i < kinds.Length; i += 2)
                    using (new EditorGUILayout.HorizontalScope())
                        for (var j = i; j < i + 2 && j < kinds.Length; j++)
                            if (GUILayout.Button(new GUIContent("Setup " + KindLabels[j], CreatureClassifier.Preset(kinds[j]).motion), GUILayout.Height(24f)))
                            {
                                UsePreset(kinds[j]);
                                Setup();
                            }
            }
            EditorGUILayout.EndScrollView();
        }

        // chọn loài và lấy thông số đứng, leo, cách dò theo preset của loài đó
        void UsePreset(CreatureKind creature)
        {
            kind = creature;
            var p = CreatureClassifier.Preset(creature);
            stanceWidth = p.stanceWidth;
            stanceLength = p.stanceLength;
            climbWalls = p.climb;
            if (creature == CreatureKind.Humanoid)
            {
                mode = DetectMode.Humanoid;
                poseMode = PoseMode.Animator;
            }
            else if (mode == DetectMode.Humanoid) mode = DetectMode.ByChain;
        }

        // tạo asset LocomotionProfile và gán vào
        void CreateProfile()
        {
            var path = EditorUtility.SaveFilePanelInProject("Locomotion Profile", "LocomotionProfile", "asset", "Chọn nơi lưu profile");
            if (string.IsNullOrEmpty(path)) return;
            var asset = CreateInstance<LocomotionProfile>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            profile = asset;
        }

        #endregion

        #region Detect

        // dò trên bản sao ẩn để xem kết quả mà không sửa object
        void Preview()
        {
            notes.Clear();
            var mover = FindMover(target.transform);
            var existing = UsesExisting(mover);
            notes.Add(existing ? $"Di chuyển: controller có sẵn ({(mover ? mover.GetType().Name + " trên " + mover.name : "không thấy, dùng object đã chọn")})." : "Di chuyển: SurfaceMotor của package.");
            var clone = Instantiate(target);
            clone.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                if (makeReadable) MakeReadable(clone.transform);
                Detect(clone.transform);
                BodyRigDetector.Detect(clone.transform, head, tail);
                if (FacesBackward(clone.transform)) notes.Add(fixFacing ? "Đầu đang ở phía -Z: Setup sẽ xoay model 180°." : "Cảnh báo: đầu đang ở phía -Z, bật Tự xoay model hoặc xoay tay 180°.");
                SetReport(BuildReport(), CanSetup ? MessageType.Info : MessageType.Warning);
            }
            finally
            {
                DestroyImmediate(clone);
            }
        }

        // dò chân theo cách đã chọn, đặt IK 3 đốt khi chân có đốt cuối
        // không thấy chân nào mà model có Humanoid Avatar thì lấy chân từ Avatar; dò thêm đốt thân rồi đoán loài
        void Detect(Transform root)
        {
            var animator = root.GetComponentInChildren<Animator>(true);
            humanoidAvatar = animator && animator.isHuman;
            if (mode == DetectMode.Humanoid || kind == CreatureKind.Humanoid) LegRigDetector.DetectHumanoid(animator, legs, errors);
            else if (mode == DetectMode.ByChain) LegRigDetector.DetectChains(root, chainPattern, legs, errors, firstJointIsHip);
            else
            {
                LegRigDetector.Detect(root, partPattern, legs, errors);
                for (var i = 0; i < legs.Count; i++) legs[i].threeBoneIK = legs[i].end;
            }
            if (legs.Count == 0 && humanoidAvatar && kind == CreatureKind.Auto) LegRigDetector.DetectHumanoid(animator, legs, errors);
            BodyRigDetector.DetectSegments(root, segments);
            resolved = kind != CreatureKind.Auto ? kind : CreatureClassifier.Classify(legs, humanoidAvatar && legs.Count == 2, segments.Count);
            if (legs.Count == 0 && CreatureClassifier.Preset(resolved).segmentTrail && segments.Count >= 3) errors.Clear();
        }

        // sinh vật không chân vẫn setup được khi loài có thân đi theo vệt và đủ đốt
        bool CanSetup => legs.Count > 0 || (CreatureClassifier.Preset(resolved).segmentTrail && segments.Count >= 3);

        // chiều dài trung bình một đốt thân
        float SegmentLength()
        {
            if (segments.Count < 2) return 0f;
            var sum = 0f;
            for (var i = 1; i < segments.Count; i++) sum += Vector3.Distance(segments[i - 1].position, segments[i].position);
            return sum / (segments.Count - 1);
        }

        // bật Read/Write cho model có mesh skin chưa đọc được
        static void MakeReadable(Transform root)
        {
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (!mesh || mesh.isReadable) continue;
                if (!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModelImporter importer) || importer.isReadable) continue;
                importer.isReadable = true;
                importer.SaveAndReimport();
                Debug.Log($"[MultiLeg] Bật Read/Write cho {importer.assetPath}.", mesh);
            }
        }

        // bộ di chuyển có sẵn ở object hoặc cha: Rigidbody, CharacterController, NavMeshAgent
        static Component FindMover(Transform t)
        {
            if (!t) return null;
            var rb = t.GetComponentInParent<Rigidbody>(true);
            if (rb) return rb;
            var cc = t.GetComponentInParent<CharacterController>(true);
            if (cc) return cc;
            var agentType = Type.GetType(AgentTypeName);
            return agentType != null ? t.GetComponentInParent(agentType, true) : null;
        }

        // có dùng controller của game thay cho SurfaceMotor không
        bool UsesExisting(Component mover) => moverMode == MoverMode.ExistingController || (moverMode == MoverMode.Auto && mover);

        // đầu nằm phía sau gốc theo trục Z
        bool FacesBackward(Transform root)
        {
            BodyRigDetector.Detect(root, head, tail);
            return head.Count > 0 && root.InverseTransformPoint(head[head.Count - 1].position).z < 0f;
        }

        // liệt kê chân, đầu, đuôi, tốc độ gợi ý, ghi chú và lỗi
        string BuildReport()
        {
            var sb = new StringBuilder();
            var preset = CreatureClassifier.Preset(resolved);
            sb.AppendLine($"Kiểu xương: {CreatureClassifier.DescribeRig(legs, humanoidAvatar, segments.Count)}.");
            sb.AppendLine($"Loài: {preset.label}{(kind == CreatureKind.Auto ? " (tự nhận)" : "")}.");
            sb.AppendLine($"Di chuyển: {preset.motion}");
            if (resolved != CreatureKind.Auto)
                sb.AppendLine($"Thiết lập: nhịp {preset.gait}, {(preset.procedural ? "chân tự bước" : "chỉ đặt chân theo Animator")}{(preset.segmentTrail ? $", thân theo vệt (sóng {preset.wave})" : "")}, tốc độ gợi ý ~{CreatureClassifier.SuggestedSpeed(resolved, legs, SegmentLength()):F1} m/s.");
            sb.AppendLine();
            sb.AppendLine($"Tìm được {legs.Count} chân:");
            var reach = 0f;
            for (var i = 0; i < legs.Count; i++)
            {
                var leg = legs[i];
                reach += leg.MeasureReach() / legs.Count;
                sb.Append("  ").Append(leg.name).Append(leg.SingleJoint ? " (1 khớp): " : leg.UsesThreeBone ? " (IK 3 đốt): " : " (IK 2 đốt): ");
                if (leg.hip) sb.Append(leg.hip.name).Append(" > ");
                sb.Append(leg.upper.name).Append(" > ");
                if (leg.lower) sb.Append(leg.lower.name).Append(" > ");
                if (leg.end) sb.Append(leg.end.name).Append(" > ");
                sb.AppendLine(leg.tip.name);
            }
            sb.AppendLine($"Đầu: {head.Count} khớp, đuôi: {tail.Count} đốt, thân: {segments.Count} đốt.");
            if (legs.Count > 0) sb.AppendLine($"Tầm với chân ~{reach:F2} m.");
            for (var i = 0; i < notes.Count; i++) sb.AppendLine(notes[i]);
            for (var i = 0; i < errors.Count; i++) sb.AppendLine("Lỗi: " + errors[i]);
            return sb.ToString().TrimEnd();
        }

        // gán nội dung khung báo cáo
        void SetReport(string text, MessageType type)
        {
            report = text;
            reportType = type;
        }

        #endregion

        #region Setup

        // chọn nơi setup: model thì tạo bản trong scene, prefab thì sửa thẳng asset, còn lại sửa object trong scene
        void Setup()
        {
            notes.Clear();
            if (!EditorUtility.IsPersistent(target)) RunWithUndo(target, false);
            else if (PrefabUtility.GetPrefabAssetType(target) == PrefabAssetType.Model) RunWithUndo(target, true);
            else SetupPrefabAsset(AssetDatabase.GetAssetPath(target));
        }

        // setup object trong scene hoặc Prefab Mode (model thì tạo bản trong scene trước), gộp thành một bước Undo
        void RunWithUndo(GameObject go, bool instantiate)
        {
            recordUndo = true;
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Multi-Leg Creature Setup");
            if (instantiate)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(go);
                Undo.RegisterCreatedObjectUndo(go, "Instantiate model");
            }
            var root = Run(go, true);
            Undo.CollapseUndoOperations(group);
            if (!root) return;
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeGameObject = root.gameObject;
            target = root.gameObject;
        }

        // mở nội dung prefab, setup gốc prefab rồi lưu lại asset
        void SetupPrefabAsset(string path)
        {
            recordUndo = false;
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (Run(contents, false)) PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // xác định gốc, dò chân, gắn component, điền tham chiếu; trả về gốc hoặc null khi không có chân
        Transform Run(GameObject go, bool canWrap)
        {
            var mover = moverMode == MoverMode.SurfaceMotor ? null : FindMover(go.transform);
            var existing = UsesExisting(mover);
            var oldLoco = go.GetComponentInParent<LegLocomotion>(true);
            var stage = PrefabStageUtility.GetPrefabStage(go);
            if (stage && go == stage.prefabContentsRoot) canWrap = false;
            Transform root;
            if (oldLoco) root = oldLoco.transform;
            else if (existing) root = mover ? mover.transform : go.transform;
            else root = createRoot && canWrap && !go.GetComponent<SurfaceMotor>() ? WrapInRoot(go.transform) : go.transform;
            notes.Add(existing ? $"Di chuyển: controller có sẵn ({(mover ? mover.GetType().Name : "không thấy Rigidbody/CharacterController/NavMeshAgent")}), gốc là {root.name}." : $"Di chuyển: SurfaceMotor trên {root.name}.");

            if (makeReadable) MakeReadable(root);
            var before = new HashSet<Transform>(root.GetComponentsInChildren<Transform>(true));
            Detect(root);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!before.Contains(t)) Created(t.gameObject, "Create leg tip");
            if (fixFacing && FacesBackward(root)) TurnModel(root);
            BodyRigDetector.Detect(root, head, tail);
            if (!CanSetup)
            {
                SetReport(BuildReport() + "\nKhông có chân nào (và không đủ đốt thân cho sâu), chưa gắn script.", MessageType.Error);
                return null;
            }

            if (existing) SetupExistingMover(root, mover);
            else SetupMotor(root);
            var trail = CreatureClassifier.Preset(resolved).segmentTrail && segments.Count > 0 ? SetupTrail(root) : null;
            var locomotion = legs.Count > 0 ? SetupLocomotion(root, trail) : root.GetComponent<LegLocomotion>();
            var body = addBody ? SetupBody(root, locomotion, trail) : root.GetComponent<BodySegments>();
            var motor = root.GetComponent<SurfaceMotor>();
            if (motor && trail && motor.Trail != trail)
            {
                Record(motor, "Gán trail cho motor");
                motor.Trail = trail;
                PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            }
            var cameraLock = addCameraLock ? SetupCameraLock(root, body, existing ? null : motor, existing) : root.GetComponent<CreatureCameraLock>();
            if (!existing && addKeyboard) AddKeyboard(root, motor, cameraLock, recordUndo && !stage);
            if (recordUndo && !stage) EnsureBehaviourManager();
            else notes.Add("Scene game cần có BehaviourManager (scene có CustomBehaviour thì thường đã có).");

            SetReport($"Đã setup {root.name}.\n" + BuildReport(), errors.Count > 0 ? MessageType.Warning : MessageType.Info);
            return root;
        }

        // controller có sẵn: không thêm SurfaceMotor, bật Interpolate cho Rigidbody để chân đo vận tốc mượt
        void SetupExistingMover(Transform root, Component mover)
        {
            if (root.GetComponent<SurfaceMotor>()) notes.Add("Cảnh báo: gốc đang có SurfaceMotor, nó sẽ tranh di chuyển với controller của game; nên xoá.");
            if (!(mover is Rigidbody rb) || rb.interpolation != RigidbodyInterpolation.None) return;
            Record(rb, "Rigidbody interpolate");
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            notes.Add("Đã bật Interpolate cho Rigidbody (không bật thì chân bước giật).");
        }

        // gắn SurfaceMotor; component đã có thì giữ thông số trừ khi bật ghi đè
        void SetupMotor(Transform root)
        {
            var isNew = !root.TryGetComponent(out SurfaceMotor motor);
            if (isNew) motor = AddComp<SurfaceMotor>(root.gameObject);
            if (!isNew && !overwrite) return;
            Record(motor, "Setup motor");
            motor.ClimbWalls = climbWalls;
            motor.MoveSpeed = resolved != CreatureKind.Auto ? CreatureClassifier.SuggestedSpeed(resolved, legs, SegmentLength()) : AverageReach() * 1.2f;
            motor.WallProbeDistance = BodyHalfLength(root) + 0.05f;
            var preset = CreatureClassifier.Preset(resolved);
            motor.ForwardOnly = preset.forwardOnly;
            if (preset.forwardOnly) motor.TurnRadius = Mathf.Max(0.1f, SegmentLength() * 2f);
            if (preset.forwardOnly) motor.StraightenDistance = SegmentLength() * segments.Count;
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
        }

        // gắn LegLocomotion; component đã có chân thì chỉ đổi profile và tư thế khi được chọn rõ
        LegLocomotion SetupLocomotion(Transform root, SegmentTrail trail)
        {
            var isNew = !root.TryGetComponent(out LegLocomotion locomotion);
            if (isNew) locomotion = AddComp<LegLocomotion>(root.gameObject);
            Record(locomotion, "Setup locomotion");
            var fill = isNew || overwrite || locomotion.Legs.Length == 0;
            var useProfile = profile ? profile : locomotion.ProfileAsset ? locomotion.ProfileAsset : ProfileFor(resolved);
            var pose = fill || poseMode != PoseMode.Auto ? ResolvePose(root) : locomotion.PoseSource;
            var preset = CreatureClassifier.Preset(resolved);
            if (preset.animatorPose) pose = LegPoseSource.Animator;
            if (fill)
            {
                var bodyBone = trail && head.Count > 0 ? head[head.Count - 1] : overwrite ? null : locomotion.Body;
                locomotion.Configure(root, legs.ToArray(), bodyBone, useProfile, pose);
                locomotion.StanceWidth = stanceWidth;
                locomotion.StanceLength = stanceLength > 0f ? stanceLength : AutoStanceLength(root);
                locomotion.ClimbWalls = climbWalls;
                locomotion.Procedural = preset.procedural;
                locomotion.RestOnSegment = preset.restOnSegment && trail;
                if (!preset.procedural) notes.Add("Chỉ đặt chân: Animator lo dáng đi, LegLocomotion chỉ chỉnh bàn chân khớp mặt đất (Procedural tắt).");
            }
            else
            {
                locomotion.Configure(locomotion.Frame, locomotion.Legs, locomotion.Body, useProfile, pose);
                notes.Add("LegLocomotion đã có chân: giữ nguyên danh sách chân và chỉnh tay (bật Ghi đè để dò lại).");
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(locomotion);
            return locomotion;
        }

        // gắn BodySegments; chuỗi đầu đuôi đã có thì giữ trừ khi bật ghi đè
        BodySegments SetupBody(Transform root, LegLocomotion locomotion, SegmentTrail trail)
        {
            var isNew = !root.TryGetComponent(out BodySegments body);
            if (isNew) body = AddComp<BodySegments>(root.gameObject);
            var keep = !isNew && !overwrite && (body.HeadChain.Length > 0 || body.TailChain.Length > 0);
            Record(body, "Setup body");
            body.Configure(keep ? body.HeadChain : head.ToArray(), keep ? body.TailChain : trail ? Array.Empty<Transform>() : tail.ToArray(), locomotion);
            PrefabUtility.RecordPrefabInstancePropertyModifications(body);
            return body;
        }

        // gắn SegmentTrail cho sâu, rết: các đốt đi theo vệt của gốc, sóng theo loài
        SegmentTrail SetupTrail(Transform root)
        {
            var isNew = !root.TryGetComponent(out SegmentTrail trail);
            if (isNew) trail = AddComp<SegmentTrail>(root.gameObject);
            if (!isNew && !overwrite) return trail;
            Record(trail, "Setup segment trail");
            var p = CreatureClassifier.Preset(resolved);
            trail.Configure(root, segments.ToArray());
            trail.WaveMode = p.wave;
            trail.WaveAmplitude = p.waveAmplitude;
            PrefabUtility.RecordPrefabInstancePropertyModifications(trail);
            notes.Add($"SegmentTrail: {segments.Count} đốt đi theo vệt của {root.name}, sóng {p.wave}.");
            return trail;
        }

        // profile theo loài: dùng lại LocomotionProfile_<loài>.asset cạnh model (hoặc trong Assets) nếu có, không thì tạo
        LocomotionProfile ProfileFor(CreatureKind creature)
        {
            if (creature == CreatureKind.Auto) return null;
            var source = target ? AssetDatabase.GetAssetPath(target) : null;
            var folder = string.IsNullOrEmpty(source) ? "Assets" : System.IO.Path.GetDirectoryName(source)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder) || !folder.StartsWith("Assets")) folder = "Assets";
            var path = $"{folder}/LocomotionProfile_{creature}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<LocomotionProfile>(path);
            if (asset) return asset;
            asset = CreateInstance<LocomotionProfile>();
            asset.ApplyPreset(creature);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            notes.Add($"Đã tạo profile {path} (nhịp {asset.Gait}).");
            return asset;
        }

        // tư thế gốc của chân: Animator khi model có Animator đang chạy controller
        LegPoseSource ResolvePose(Transform root)
        {
            if (poseMode == PoseMode.BindPose) return LegPoseSource.BindPose;
            if (poseMode == PoseMode.Animator) return LegPoseSource.Animator;
            var animator = root.GetComponentInChildren<Animator>(true);
            return animator && animator.runtimeAnimatorController ? LegPoseSource.Animator : LegPoseSource.BindPose;
        }

        // xoay 180° phần con của gốc có chứa đầu, giữ nguyên các object khác của gốc
        void TurnModel(Transform root)
        {
            var part = head[head.Count - 1];
            while (part.parent && part.parent != root) part = part.parent;
            if (part.parent != root) return;
            Record(part, "Turn model");
            part.RotateAround(root.position, root.up, 180f);
            notes.Add($"Đã xoay {part.name} 180° để đầu hướng về +Z của gốc.");
        }

        // tạo gốc rỗng cùng vị trí, chỉ giữ góc quay Y, đặt model làm con
        Transform WrapInRoot(Transform model)
        {
            var root = new GameObject(model.name + "_Creature").transform;
            Created(root.gameObject, "Create creature root");
            root.SetParent(model.parent, false);
            root.SetPositionAndRotation(model.position, Quaternion.Euler(0f, model.eulerAngles.y, 0f));
            if (recordUndo) Undo.SetTransformParent(model, root, "Parent model");
            else model.SetParent(root, true);
            return root;
        }

        // thêm điều khiển WASD qua tên kiểu; chỉ gán camera khi sửa trong scene, prefab tự lấy Camera.main lúc chạy
        void AddKeyboard(Transform root, SurfaceMotor motor, CreatureCameraLock cameraLock, bool sceneCamera)
        {
            var type = Type.GetType(InputTypeName);
            if (type == null) return;
            var input = root.GetComponent(type);
            if (!input) input = recordUndo ? Undo.AddComponent(root.gameObject, type) : root.gameObject.AddComponent(type);
            var so = new SerializedObject(input);
            so.FindProperty("motor").objectReferenceValue = motor;
            so.FindProperty("cameraLock").objectReferenceValue = cameraLock;
            if (sceneCamera && !so.FindProperty("view").objectReferenceValue) so.FindProperty("view").objectReferenceValue = Camera.main;
            so.ApplyModifiedProperties();
        }

        // gắn khoá camera; component đã có thì giữ kiểu khoá trừ khi bật ghi đè
        CreatureCameraLock SetupCameraLock(Transform root, BodySegments body, SurfaceMotor motor, bool existing)
        {
            var isNew = !root.TryGetComponent(out CreatureCameraLock cameraLock);
            if (isNew) cameraLock = AddComp<CreatureCameraLock>(root.gameObject);
            Record(cameraLock, "Setup camera lock");
            cameraLock.Configure(body, motor, root);
            if (isNew || overwrite) cameraLock.Mode = lockMode;
            PrefabUtility.RecordPrefabInstancePropertyModifications(cameraLock);
            if (existing) notes.Add("Khoá thân theo camera (BodyFollow) cần controller của game đọc cameraLock.LocksBody và FacingDirection, xem README.");
            return cameraLock;
        }

        // scene chưa có BehaviourManager thì tạo một cái
        void EnsureBehaviourManager()
        {
#if UNITY_2023_1_OR_NEWER
            if (FindAnyObjectByType<BehaviourManager>()) return;
#else
            if (FindObjectOfType<BehaviourManager>()) return;
#endif
            Created(new GameObject("BehaviourManager", typeof(BehaviourManager)), "Create BehaviourManager");
        }

        // nửa chiều dài thân theo trục Z của gốc, đo từ mesh, để motor dừng trước khi đầu hoặc bụng chạm tường
        static float BodyHalfLength(Transform root)
        {
            var half = 0.35f;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    half = Mathf.Max(half, Mathf.Abs(root.InverseTransformPoint(corner).z));
                }
            }
            return half;
        }

        // độ dãn trước sau để hai chân kề nhau cùng bên cách nhau ít nhất nửa tầm với
        float AutoStanceLength(Transform root)
        {
            var minGap = float.MaxValue;
            for (var i = 0; i < legs.Count; i++)
            for (var j = i + 1; j < legs.Count; j++)
            {
                var a = root.InverseTransformPoint(legs[i].tip.position);
                var b = root.InverseTransformPoint(legs[j].tip.position);
                if (Mathf.Sign(a.x) == Mathf.Sign(b.x)) minGap = Mathf.Min(minGap, Mathf.Abs(a.z - b.z));
            }
            if (minGap == float.MaxValue || minGap < 1e-4f) return 1f;
            var length = Mathf.Clamp(AverageReach() * 0.5f / minGap, 1f, 1.8f);
            if (length > 1.01f) notes.Add($"Chân cùng bên đứng sát nhau: đặt Stance Length = {length:F2} để không chụm khi chạy nhanh.");
            return length;
        }

        // tầm với trung bình của các chân vừa dò
        float AverageReach()
        {
            var reach = 0f;
            for (var i = 0; i < legs.Count; i++) reach += legs[i].MeasureReach() / legs.Count;
            return reach;
        }

        // thêm component, có Undo khi sửa trong scene
        T AddComp<T>(GameObject go) where T : Component => recordUndo ? Undo.AddComponent<T>(go) : go.AddComponent<T>();

        // ghi lại trạng thái trước khi sửa, có Undo khi sửa trong scene
        void Record(Object obj, string label)
        {
            if (recordUndo) Undo.RecordObject(obj, label);
        }

        // đăng ký object mới tạo để Undo xoá được
        void Created(GameObject go, string label)
        {
            if (recordUndo) Undo.RegisterCreatedObjectUndo(go, label);
        }

        #endregion
    }
}
