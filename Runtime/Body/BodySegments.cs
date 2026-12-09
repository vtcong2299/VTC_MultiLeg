using System;
using UnityEngine;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    [DefaultExecutionOrder(150)]
    public class BodySegments : CustomBehaviour, ILateUpdateBehaviour
    {
        [Header("Head")]
        [SerializeField] Transform[] headChain = Array.Empty<Transform>();
        [SerializeField, Range(0f, 180f)] float maxLookYaw = 55f;
        [SerializeField, Range(0f, 89f)] float maxLookUp = 35f;
        [SerializeField, Range(0f, 89f)] float maxLookDown = 30f;
        [SerializeField] float lookSpeed = 360f;

        [Header("Tail")]
        [SerializeField] Transform[] tailChain = Array.Empty<Transform>();
        [SerializeField] float tailStiffness = 10f;
        [SerializeField, Range(0f, 90f)] float maxTailBend = 35f;

        [Header("Lean")]
        [SerializeField] LegLocomotion locomotion;
        [SerializeField, Range(0f, 60f)] float leanPerAcceleration = 25f;
        [SerializeField, Range(0f, 15f)] float spinLean = 5f;
        [SerializeField, Range(0f, 45f)] float maxBank = 20f;
        [SerializeField] float leanSmoothing = 6f;

        Quaternion[] headBind = Array.Empty<Quaternion>();
        Quaternion[] tailBind = Array.Empty<Quaternion>();
        Quaternion[] tailRot = Array.Empty<Quaternion>();
        Vector3 headForwardLocal, headUpLocal, lookDirection, lastPos, lastForward;
        float yaw, pitch, bank, speed, turnRate;
        bool hasLook;

        public Transform[] HeadChain => headChain;
        public Transform[] TailChain => tailChain;
        public float Bank => bank;
        public float LookYaw => yaw;
        public float LookPitch => pitch;
        public bool IsInitialized { get; private set; }

        #region Lifecycle

        // gán chuỗi đầu, chuỗi đuôi và locomotion bằng code
        public void Configure(Transform[] head, Transform[] tail, LegLocomotion legLocomotion)
        {
            headChain = head ?? Array.Empty<Transform>();
            tailChain = tail ?? Array.Empty<Transform>();
            locomotion = legLocomotion;
            IsInitialized = false;
        }

        // lưu bind pose của cổ, đầu, đuôi và hướng nhìn gốc của đầu
        public void Initialize()
        {
            var frame = Frame;
            headBind = new Quaternion[headChain.Length];
            for (var i = 0; i < headChain.Length; i++) headBind[i] = headChain[i] ? headChain[i].localRotation : Quaternion.identity;
            var head = headChain.Length > 0 ? headChain[headChain.Length - 1] : null;
            if (head)
            {
                var inv = Quaternion.Inverse(head.rotation);
                headForwardLocal = inv * frame.forward;
                headUpLocal = inv * frame.up;
            }

            tailBind = new Quaternion[tailChain.Length];
            tailRot = new Quaternion[tailChain.Length];
            for (var i = 0; i < tailChain.Length; i++)
            {
                if (!tailChain[i]) continue;
                tailBind[i] = tailChain[i].localRotation;
                tailRot[i] = tailChain[i].rotation;
            }

            lastPos = frame.position;
            lastForward = frame.forward;
            yaw = pitch = bank = speed = turnRate = 0f;
            IsInitialized = true;
        }

        // hướng đầu cần nhìn theo world, ví dụ hướng camera
        public void SetLookDirection(Vector3 worldDirection)
        {
            hasLook = worldDirection.sqrMagnitude > 1e-6f;
            lookDirection = hasLook ? worldDirection.normalized : Vector3.zero;
        }

        // bỏ hướng nhìn, đầu về thẳng phía trước
        public void ClearLook() => hasLook = false;

        // khởi tạo lần đầu khi vào play mode
        protected override void OnBehaviourStart()
        {
            if (!IsInitialized) Initialize();
        }

        // sau khi chân và thân đã đặt: tính nghiêng, xoay đầu, kéo đuôi
        public void OnBehaviourLateUpdate(float dt)
        {
            if (!IsInitialized || dt <= 0f) return;
            UpdateLean(dt);
            UpdateHead(dt);
            UpdateTail(dt);
        }

        Transform Frame => locomotion ? locomotion.Frame : transform;

        #endregion

        #region Lean

        // đo tốc độ và tốc độ quay, nghiêng thân vào phía trong khúc cua
        void UpdateLean(float dt)
        {
            var frame = Frame;
            var up = frame.up;
            var pos = frame.position;
            var forward = frame.forward;
            var k = 1f - Mathf.Exp(-leanSmoothing * dt);
            if ((pos - lastPos).sqrMagnitude > 1f) lastPos = pos;
            speed =Mathf.Lerp(speed, Vector3.ProjectOnPlane(pos - lastPos, up).magnitude / dt, k);
            turnRate = Mathf.Lerp(turnRate, Vector3.SignedAngle(lastForward, forward, up) * Mathf.Deg2Rad / dt, k);
            lastPos = pos;
            lastForward = forward;

            var target = speed * turnRate * leanPerAcceleration + turnRate * spinLean;
            bank = Mathf.Lerp(bank, Mathf.Clamp(target, -maxBank, maxBank), k);
            if (locomotion) locomotion.BodyLean = new Vector2(bank, 0f);
        }

        #endregion

        #region Head

        // xoay cổ và đầu về hướng nhìn, chia đều góc cho các khớp, có giới hạn
        void UpdateHead(float dt)
        {
            var count = headChain.Length;
            if (count == 0) return;
            var head = headChain[count - 1];
            if (!head) return;

            for (var i = 0; i < count; i++) if (headChain[i]) headChain[i].localRotation = headBind[i];
            var rest = Quaternion.LookRotation(head.rotation * headForwardLocal, head.rotation * headUpLocal);

            float targetYaw = 0f, targetPitch = 0f;
            if (hasLook)
            {
                var local = Quaternion.Inverse(rest) * lookDirection;
                targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxLookYaw, maxLookYaw);
                var flat = new Vector2(local.x, local.z).magnitude;
                targetPitch = Mathf.Clamp(-Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg, -maxLookUp, maxLookDown);
            }
            yaw = Mathf.MoveTowards(yaw, targetYaw, lookSpeed * dt);
            pitch = Mathf.MoveTowards(pitch, targetPitch, lookSpeed * dt);

            var step = Quaternion.Euler(pitch / count, yaw / count, 0f);
            for (var i = 0; i < count; i++)
            {
                var joint = headChain[i];
                if (!joint) continue;
                joint.rotation = rest * step * Quaternion.Inverse(rest) * joint.rotation;
                rest = Quaternion.LookRotation(head.rotation * headForwardLocal, head.rotation * headUpLocal);
            }
        }

        #endregion

        #region Tail

        // mỗi đốt đuôi đuổi theo hướng đốt trước với độ trễ, không gập quá giới hạn
        void UpdateTail(float dt)
        {
            var k = 1f - Mathf.Exp(-tailStiffness * dt);
            for (var i = 0; i < tailChain.Length; i++)
            {
                var joint = tailChain[i];
                if (!joint) continue;
                var parent = joint.parent;
                var target = (parent ? parent.rotation : Quaternion.identity) * tailBind[i];
                var current = Quaternion.Slerp(tailRot[i], target, k);
                var angle = Quaternion.Angle(current, target);
                if (angle > maxTailBend) current = Quaternion.Slerp(target, current, maxTailBend / angle);
                tailRot[i] = current;
                joint.rotation = current;
            }
        }

        #endregion
    }
}
