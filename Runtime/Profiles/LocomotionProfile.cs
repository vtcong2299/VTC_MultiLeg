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

        [field: Header("Step")]
        [field: SerializeField, Range(0.05f, 1f)] public float StepThreshold { get; private set; } = 0.3f;
        [field: SerializeField, Range(0.03f, 1f)] public float StepDuration { get; private set; } = 0.16f;
        [field: SerializeField, Range(0f, 1f)] public float StepHeight { get; private set; } = 0.22f;
        [field: SerializeField, Range(0f, 2f)] public float StepLead { get; private set; } = 0.8f;
        [field: SerializeField, Range(0.1f, 1f)] public float MaxSteppingRatio { get; private set; } = 0.5f;
        [field: SerializeField, Range(0f, 2f)] public float IdleSettleDelay { get; private set; } = 0.25f;
        [field: SerializeField, Range(0f, 0.3f)] public float IdleSettleThreshold { get; private set; } = 0.04f;

        [field: Header("Body")]
        [field: SerializeField] public bool AdaptBody { get; private set; } = true;
        [field: SerializeField, Range(0f, 1f)] public float BodyHeightFollow { get; private set; } = 0.8f;
        [field: SerializeField, Range(0f, 1f)] public float BodyTiltFollow { get; private set; } = 0.8f;
        [field: SerializeField, Range(0f, 60f)] public float MaxBodyTilt { get; private set; } = 30f;
        [field: SerializeField, Range(0.5f, 30f)] public float BodySmoothing { get; private set; } = 10f;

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
