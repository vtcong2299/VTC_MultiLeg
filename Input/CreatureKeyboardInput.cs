using UnityEngine;
using UnityEngine.InputSystem;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    public class CreatureKeyboardInput : CustomBehaviour, IUpdateBehaviour
    {
        [SerializeField] SurfaceMotor motor;
        [SerializeField] CreatureCameraLock cameraLock;
        [SerializeField] Camera view;
        [SerializeField] bool climbToggleKey = true;

        public Camera View { get => view; set => view = value; }

        // gán motor và khoá camera trên cùng object
        void OnValidate()
        {
            if (!motor) motor = GetComponent<SurfaceMotor>();
            if (!cameraLock) cameraLock = GetComponent<CreatureCameraLock>();
        }

        // lấy camera chính một lần nếu chưa gán
        protected override void OnBehaviourStart()
        {
            if (!view) view = Camera.main;
        }

        // WASD theo hướng camera, C bật tắt leo tường, V đổi kiểu khoá camera
        public void OnBehaviourUpdate(float dt)
        {
            var kb = Keyboard.current;
            if (!motor || kb == null) return;
            if (climbToggleKey && kb.cKey.wasPressedThisFrame) motor.ClimbWalls = !motor.ClimbWalls;
            if (cameraLock && kb.vKey.wasPressedThisFrame) cameraLock.NextMode();

            var h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            var v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            var forward = view ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            var move = Vector3.ClampMagnitude(Quaternion.LookRotation(forward.normalized, Vector3.up) * new Vector3(h, 0f, v), 1f);
            motor.SetMoveInput(move);
            if (cameraLock) cameraLock.SetMoveDirection(move);
        }
    }
}
