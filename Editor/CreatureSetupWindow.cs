using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vtcong.Core;

namespace Vtcong.MultiLeg.Editor
{
    public class CreatureSetupWindow : EditorWindow
    {
        enum DetectMode
        {
            ByChain,
            ByPartName
        }

        const string InputTypeName = "Vtcong.MultiLeg.CreatureKeyboardInput, vtcong.multileg.input";
        static readonly string[] ModeLabels = { "Theo bone gốc mỗi chân (tên tuỳ ý)", "Theo tên từng đốt (Leg_L1_Femur...)" };

        [SerializeField] GameObject target;
        [SerializeField] DetectMode mode = DetectMode.ByChain;
        [SerializeField] string chainPattern = "Leg_[A-Za-z]+_1_[LR]";
        [SerializeField] string partPattern = LegRigDetector.DefaultPattern;
        [SerializeField] bool firstJointIsHip;
        [SerializeField] bool createRoot = true;
        [SerializeField] bool makeReadable = true;
        [SerializeField, Range(0.5f, 2f)] float stanceWidth = 1f;
        [SerializeField] bool climbWalls;
        [SerializeField] bool addBody = true;
        [SerializeField] bool addKeyboard = true;
        [SerializeField] LocomotionProfile profile;

        readonly List<LegChain> legs = new List<LegChain>();
        readonly List<string> errors = new List<string>();
        readonly List<Transform> head = new List<Transform>();
        readonly List<Transform> tail = new List<Transform>();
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
            EditorGUILayout.HelpBox("Chọn model (trong scene hoặc prefab), bấm Dò thử để xem chân tìm được, rồi bấm Setup.", MessageType.None);
            target = (GameObject)EditorGUILayout.ObjectField("Model / sinh vật", target, typeof(GameObject), true);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Dò chân", EditorStyles.boldLabel);
            mode = (DetectMode)EditorGUILayout.Popup("Cách dò", (int)mode, ModeLabels);
            if (mode == DetectMode.ByChain)
            {
                chainPattern = EditorGUILayout.TextField(new GUIContent("Regex bone gốc", "Khớp tên bone đầu tiên của mỗi chân"), chainPattern);
                firstJointIsHip = EditorGUILayout.Toggle(new GUIContent("Khớp đầu là háng", "Tắt: khớp 1 là đùi, gối gập ở khớp 2 (kiến, nhện)"), firstJointIsHip);
            }
            else partPattern = EditorGUILayout.TextField(new GUIContent("Regex từng đốt", "3 nhóm: bên, số thứ tự, tên đốt"), partPattern);
            makeReadable = EditorGUILayout.Toggle(new GUIContent("Bật Read/Write mesh", "Cần để tự tạo mũi chân từ mesh skin"), makeReadable);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Thành phần", EditorStyles.boldLabel);
            createRoot = EditorGUILayout.Toggle(new GUIContent("Tạo gốc rỗng bọc model", "Gốc là khung di chuyển, model nằm bên trong"), createRoot);
            stanceWidth = EditorGUILayout.Slider(new GUIContent("Stance Width", "> 1 khi chân trong bind pose khép sát thân"), stanceWidth, 0.5f, 2f);
            climbWalls = EditorGUILayout.Toggle("Leo tường", climbWalls);
            addBody = EditorGUILayout.Toggle(new GUIContent("Body Segments", "Đầu nhìn theo hướng, đuôi kéo theo, thân nghiêng khi cua"), addBody);
            var inputType = Type.GetType(InputTypeName);
            using (new EditorGUI.DisabledScope(inputType == null))
                addKeyboard = EditorGUILayout.Toggle(inputType == null ? "Điều khiển WASD (cần Input System)" : "Điều khiển WASD", addKeyboard);
            using (new EditorGUILayout.HorizontalScope())
            {
                profile = (LocomotionProfile)EditorGUILayout.ObjectField("Profile", profile, typeof(LocomotionProfile), false);
                if (GUILayout.Button("Tạo", GUILayout.Width(50f))) CreateProfile();
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!target || EditorApplication.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Dò thử", GUILayout.Height(28f))) Preview();
                if (GUILayout.Button("Setup", GUILayout.Height(28f))) Setup();
            }
            if (!string.IsNullOrEmpty(report)) EditorGUILayout.HelpBox(report, reportType);
            EditorGUILayout.EndScrollView();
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

        // dò trên bản sao ẩn để xem kết quả mà không sửa model
        void Preview()
        {
            var clone = Instantiate(target);
            clone.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                if (makeReadable) MakeReadable(clone.transform);
                Detect(clone.transform);
                BodyRigDetector.Detect(clone.transform, head, tail);
                SetReport(BuildReport(clone.transform), legs.Count > 0 ? MessageType.Info : MessageType.Warning);
            }
            finally
            {
                DestroyImmediate(clone);
            }
        }

        // dò chân theo cách đã chọn, đặt IK 3 đốt khi chân có đốt cuối
        void Detect(Transform root)
        {
            if (mode == DetectMode.ByChain)
            {
                LegRigDetector.DetectChains(root, chainPattern, legs, errors, firstJointIsHip);
                return;
            }
            LegRigDetector.Detect(root, partPattern, legs, errors);
            for (var i = 0; i < legs.Count; i++) legs[i].threeBoneIK = legs[i].end;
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

        // liệt kê chân, đầu, đuôi, lỗi và cảnh báo hướng model
        string BuildReport(Transform root)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Tìm được {legs.Count} chân:");
            for (var i = 0; i < legs.Count; i++)
            {
                var leg = legs[i];
                sb.Append("  ").Append(leg.name).Append(leg.UsesThreeBone ? " (IK 3 đốt): " : " (IK 2 đốt): ");
                if (leg.hip) sb.Append(leg.hip.name).Append(" > ");
                sb.Append(leg.upper.name).Append(" > ").Append(leg.lower.name).Append(" > ");
                if (leg.end) sb.Append(leg.end.name).Append(" > ");
                sb.AppendLine(leg.tip.name);
            }
            sb.AppendLine($"Đầu: {head.Count} khớp, đuôi: {tail.Count} đốt.");
            for (var i = 0; i < errors.Count; i++) sb.AppendLine("Lỗi: " + errors[i]);
            if (head.Count > 0 && root.InverseTransformPoint(head[head.Count - 1].position).z < 0f)
                sb.AppendLine("Cảnh báo: đầu đang ở phía -Z, xoay model 180° quanh trục Y để đầu hướng về +Z.");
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

        // tạo gốc, dò chân, gắn script, điền tham chiếu, gộp thành một bước Undo
        void Setup()
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Multi-Leg Creature Setup");

            var go = target;
            if (EditorUtility.IsPersistent(go))
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(go);
                Undo.RegisterCreatedObjectUndo(go, "Instantiate model");
            }
            var root = createRoot && !go.GetComponent<LegLocomotion>() ? WrapInRoot(go.transform) : go.transform;
            if (makeReadable) MakeReadable(root);

            var before = new HashSet<Transform>(root.GetComponentsInChildren<Transform>(true));
            Detect(root);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!before.Contains(t)) Undo.RegisterCreatedObjectUndo(t.gameObject, "Create leg tip");
            BodyRigDetector.Detect(root, head, tail);
            if (legs.Count == 0)
            {
                SetReport(BuildReport(root) + "\nKhông có chân nào, chưa gắn script.", MessageType.Error);
                Undo.CollapseUndoOperations(group);
                return;
            }

            var motor = GetOrAdd<SurfaceMotor>(root);
            var locomotion = GetOrAdd<LegLocomotion>(root);
            var reach = 0f;
            for (var i = 0; i < legs.Count; i++) reach += legs[i].MeasureReach() / legs.Count;

            Undo.RecordObject(motor, "Setup motor");
            motor.ClimbWalls = climbWalls;
            motor.MoveSpeed = reach * 1.2f;
            Undo.RecordObject(locomotion, "Setup locomotion");
            locomotion.Configure(root, legs.ToArray(), null, profile);
            locomotion.StanceWidth = stanceWidth;
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            PrefabUtility.RecordPrefabInstancePropertyModifications(locomotion);

            BodySegments body = null;
            if (addBody)
            {
                body = GetOrAdd<BodySegments>(root);
                Undo.RecordObject(body, "Setup body");
                body.Configure(head.ToArray(), tail.ToArray(), locomotion);
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
            }
            if (addKeyboard) AddKeyboard(root, motor, body);
            EnsureBehaviourManager();

            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeGameObject = root.gameObject;
            target = root.gameObject;
            SetReport("Đã setup " + root.name + ".\n" + BuildReport(root), errors.Count > 0 ? MessageType.Warning : MessageType.Info);
        }

        // tạo gốc rỗng cùng vị trí, chỉ giữ góc quay Y, đặt model làm con
        static Transform WrapInRoot(Transform model)
        {
            var root = new GameObject(model.name + "_Creature").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create creature root");
            root.SetParent(model.parent, false);
            root.SetPositionAndRotation(model.position, Quaternion.Euler(0f, model.eulerAngles.y, 0f));
            Undo.SetTransformParent(model, root, "Parent model");
            return root;
        }

        // lấy component có sẵn hoặc thêm mới có Undo
        static T GetOrAdd<T>(Transform root) where T : Component =>
            root.TryGetComponent(out T existing) ? existing : Undo.AddComponent<T>(root.gameObject);

        // thêm điều khiển WASD qua tên kiểu vì assembly input là tuỳ chọn
        static void AddKeyboard(Transform root, SurfaceMotor motor, BodySegments body)
        {
            var type = Type.GetType(InputTypeName);
            if (type == null) return;
            var input = root.GetComponent(type);
            if (!input) input = Undo.AddComponent(root.gameObject, type);
            var so = new SerializedObject(input);
            so.FindProperty("motor").objectReferenceValue = motor;
            so.FindProperty("body").objectReferenceValue = body;
            if (!so.FindProperty("view").objectReferenceValue) so.FindProperty("view").objectReferenceValue = Camera.main;
            so.ApplyModifiedProperties();
        }

        // scene chưa có BehaviourManager thì tạo một cái
        static void EnsureBehaviourManager()
        {
#if UNITY_2023_1_OR_NEWER
            if (FindAnyObjectByType<BehaviourManager>()) return;
#else
            if (FindObjectOfType<BehaviourManager>()) return;
#endif
            var go = new GameObject("BehaviourManager", typeof(BehaviourManager));
            Undo.RegisterCreatedObjectUndo(go, "Create BehaviourManager");
        }

        #endregion
    }
}
