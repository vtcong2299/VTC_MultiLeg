using UnityEngine;

namespace Vtcong.MultiLeg
{
    [CreateAssetMenu(menuName = "VTC/Multi-Leg/Locomotion Profile", fileName = "LocomotionProfile")]
    public class LocomotionProfile : ScriptableObject
    {
        static LocomotionProfile fallback;

        [field: Header("Ground")]
        [field: SerializeField] public LayerMask GroundMask { get; private set; } = ~(1 << 2);
        [field: SerializeField, Range(0.1f, 2f)] public float RayAbove { get; private set; } = 0.6f;
        [field: SerializeField, Range(0.1f, 2f)] public float RayBelow { get; private set; } = 0.9f;
        [field: SerializeField, Range(0f, 90f), Tooltip("Mặt dốc hơn góc này (so với thân) không đặt chân, trừ khi đang leo")]
        public float MaxFootSlope { get; private set; } = 60f;
        [field: SerializeField, Range(0.05f, 1f), Tooltip("Mặt thấp hơn mặt đang đứng quá mức này (theo tầm với) thì giữ chân lại trên mép")]
        public float EdgeDrop { get; private set; } = 0.35f;

        [field: Header("Step")]
        [field: SerializeField, Range(0.05f, 1f), Tooltip("Bàn chân lệch bao xa (theo tầm với) thì bước; lớn thì bước dài và thưa")]
        public float StepThreshold { get; private set; } = 0.4f;
        [field: SerializeField, Range(0.03f, 1f)] public float StepDuration { get; private set; } = 0.16f;
        [field: SerializeField, Range(0f, 1f)] public float StepHeight { get; private set; } = 0.22f;
        [field: SerializeField, Range(0f, 2f)] public float StepLead { get; private set; } = 1f;
        [field: SerializeField, Range(0f, 0.8f), Tooltip("Đặt chân đón trước tối đa (theo tầm với)")]
        public float MaxLead { get; private set; } = 0.45f;
        [field: SerializeField, Tooltip("Free: chân lệch xa thì bước (mặc định). Alternate: hai nhóm chân chéo nhau bước luân phiên (6 chân tripod, 4 chân trot, 2 chân trái phải). Wave: từng chân nối nhau từ sau ra trước mỗi bên (8 chân, rết)")]
        public GaitMode Gait { get; private set; } = GaitMode.Free;
        [field: SerializeField, Range(0.1f, 1f)] public float MaxSteppingRatio { get; private set; } = 0.5f;
        [field: SerializeField, Range(0f, 2f), Tooltip("Dừng bao lâu (giây) thì bắt đầu xếp chân về tư thế đứng")]
        public float IdleSettleDelay { get; private set; } = 0.08f;
        [field: SerializeField, Range(0f, 0.3f)] public float IdleSettleThreshold { get; private set; } = 0.04f;
        [field: SerializeField, Range(1f, 3f), Tooltip("Bước nhanh gấp mấy lần khi xếp chân lúc dừng")]
        public float IdleSettleSpeed { get; private set; } = 1.6f;

        [field: Header("Body")]
        [field: SerializeField] public bool AdaptBody { get; private set; } = true;
        [field: SerializeField, Range(0f, 1f)] public float BodyHeightFollow { get; private set; } = 0.8f;
        [field: SerializeField, Range(0f, 1f)] public float BodyTiltFollow { get; private set; } = 0.8f;
        [field: SerializeField, Range(0f, 60f)] public float MaxBodyTilt { get; private set; } = 30f;
        [field: SerializeField, Range(0.5f, 30f)] public float BodySmoothing { get; private set; } = 10f;

        // thông số bước và thân theo loài: kiến bước ngắn nhanh, nhện bước dài, 4 chân bước nặng, sâu và rết không nghiêng thân chính
        public void ApplyPreset(CreatureKind kind)
        {
            var preset = CreatureClassifier.Preset(kind);
            Gait = preset.gait;
            AdaptBody = !preset.segmentTrail;
            switch (kind)
            {
                case CreatureKind.Insect: SetStep(0.35f, 0.14f, 0.22f); break;
                case CreatureKind.Spider: SetStep(0.45f, 0.18f, 0.25f); break;
                case CreatureKind.Quadruped:
                    SetStep(0.4f, 0.2f, 0.15f);
                    MaxBodyTilt = 15f;
                    break;
                case CreatureKind.Biped: SetStep(0.35f, 0.25f, 0.18f); break;
                case CreatureKind.Humanoid: BodySmoothing = 12f; break;
                case CreatureKind.Centipede: SetStep(0.35f, 0.12f, 0.18f); break;
                case CreatureKind.Larva: SetStep(0.3f, 0.12f, 0.3f); break;
            }
        }

        // ngưỡng, thời gian và độ cao bước
        void SetStep(float threshold, float duration, float height)
        {
            StepThreshold = threshold;
            StepDuration = duration;
            StepHeight = height;
        }

        // tạo profile tạm theo loài (không lưu thành asset)
        public static LocomotionProfile Create(CreatureKind kind)
        {
            var profile = CreateInstance<LocomotionProfile>();
            profile.name = $"LocomotionProfile ({kind})";
            profile.ApplyPreset(kind);
            return profile;
        }

        public static LocomotionProfile Fallback
        {
            get
            {
                if (!fallback)
                {
                    fallback = CreateInstance<LocomotionProfile>();
                    fallback.name = "LocomotionProfile (default)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }
    }
}
