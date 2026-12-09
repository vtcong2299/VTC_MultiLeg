using UnityEngine;
using UnityEngine.InputSystem;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    public class CreatureKeyboardInput : CustomBehaviour, IUpdateBehaviour
    {
        [SerializeField] SurfaceMotor motor;
        [SerializeField] BodySegments body;
        [SerializeField] Camera view;
        [SerializeField] bool headFollowsCamera = true;
        [SerializeField] bool climbToggleKey = true;

        public Camera View { get => view; set => view = value; }

        // gán motor và thân trên cùng object
        void OnValidate()
        {
            if (!motor) motor = GetComponent<SurfaceMotor>();
            if (!body) body = GetComponent<BodySegments>();
        }

        // lấy camera chính một lần nếu chưa gán
        protected override void OnBehaviourStart()
        {
            if (!view) view = Camera.main;
        }

        // WASD theo hướng camera, C bật tắt leo tường, đầu nhìn theo camera
        public void OnBehaviourUpdate(float dt)
        {
            var kb = Keyboard.current;
            if (!motor || kb == null) return;
            if (climbToggleKey && kb.cKey.wasPressedThisFrame) motor.ClimbWalls = !motor.ClimbWalls;

            var h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            var v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            var forward = view ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            var rot = Quaternion.LookRotation(forward.normalized, Vector3.up);
            motor.SetMoveInput(Vector3.ClampMagnitude(rot * new Vector3(h, 0f, v), 1f));

            if (!body) return;
            if (headFollowsCamera && view) body.SetLookDirection(view.transform.forward);
            else body.ClearLook();
        }
    }
}
