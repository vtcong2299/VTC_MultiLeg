using UnityEngine;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    public enum CameraLockMode
    {
        HeadLook,
        BodyFollow,
        Free
    }

    public class CreatureCameraLock : CustomBehaviour, IUpdateBehaviour
    {
        [SerializeField] CameraLockMode mode = CameraLockMode.BodyFollow;
        [SerializeField] Camera view;
        [SerializeField] BodySegments body;
        [SerializeField] SurfaceMotor motor;
        [SerializeField] Transform frame;

        Vector3 moveDirection, lastPos;
        bool hasMoveDirection;

        public CameraLockMode Mode { get => mode; set => mode = value; }
        public Camera View { get => view; set => view = value; }
        // sinh vật chỉ bò về phía đầu (sâu, rết) không ngoảnh riêng đầu được nên HeadLook cũng kéo thân theo
        public bool LocksBody => mode == CameraLockMode.BodyFollow || mode == CameraLockMode.HeadLook && motor && motor.ForwardOnly;
        public Vector3 FacingDirection { get; private set; } = Vector3.forward;

        // gán thân, motor và khung trên cùng object
        void OnValidate()
        {
            if (!body) body = GetComponent<BodySegments>();
            if (!motor) motor = GetComponent<SurfaceMotor>();
            if (!frame) frame = transform;
        }

        // gán tham chiếu bằng code
        public void Configure(BodySegments bodySegments, SurfaceMotor surfaceMotor, Transform frameTransform)
        {
            body = bodySegments;
            motor = surfaceMotor;
            frame = frameTransform;
        }

        // lấy camera chính một lần nếu chưa gán
        protected override void OnBehaviourStart()
        {
            if (!view) view = Camera.main;
            if (!frame) frame = transform;
            lastPos = frame.position;
        }

        // đổi lần lượt: đầu nhìn theo camera, thân xoay theo camera, không khoá
        public void NextMode() => mode = (CameraLockMode)(((int)mode + 1) % 3);

        // hướng đi do controller báo, dùng cho kiểu không khoá để đầu quay trước khi rẽ
        public void SetMoveDirection(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            hasMoveDirection = worldDirection.sqrMagnitude > 1e-4f;
            moveDirection = hasMoveDirection ? worldDirection.normalized : Vector3.zero;
        }

        // cập nhật hướng thân, hướng nhìn của đầu theo kiểu khoá
        public void OnBehaviourUpdate(float dt)
        {
            if (!view || dt <= 0f) return;
            var camForward = view.transform.forward;
            var flat = Vector3.ProjectOnPlane(camForward, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f) FacingDirection = flat.normalized;

            if (motor)
            {
                if (LocksBody) motor.SetFacing(FacingDirection);
                else motor.ClearFacing();
            }
            if (!body) return;
            if (mode != CameraLockMode.Free)
            {
                body.SetLookDirection(camForward);
                return;
            }
            var look = hasMoveDirection ? moveDirection : MeasuredDirection(dt);
            if (look == Vector3.zero) body.ClearLook();
            else body.SetLookDirection(look);
        }

        // hướng gốc đang chạy khi controller không báo hướng đi
        Vector3 MeasuredDirection(float dt)
        {
            var pos = frame.position;
            var delta = Vector3.ProjectOnPlane(pos - lastPos, Vector3.up);
            lastPos = pos;
            return delta.sqrMagnitude > 0.05f * 0.05f * dt * dt ? delta.normalized : Vector3.zero;
        }
    }
}
