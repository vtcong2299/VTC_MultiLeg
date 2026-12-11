using System;
using UnityEngine;

namespace Vtcong.MultiLeg
{
    [Serializable]
    public class LegChain
    {
        const float ComfortableSpan = 0.82f;

        public string name;
        public Transform hip;
        public Transform upper;
        public Transform lower;
        public Transform end;
        public Transform tip;
        public bool threeBoneIK;
        [Range(0f, 90f)] public float hipYawLimit = 35f;
        public bool overrideRest;
        public Vector3 restLocal;
        public bool overridePole;
        public Vector3 poleLocal;
        public Transform targetOverride;
        public int[] neighbors = Array.Empty<int>();
        [Range(-1f, 1f), Tooltip("Pha trong chu kỳ nhịp bước (0..1), -1 = tự tính theo vị trí chân. Chỉ dùng khi profile chọn Gait khác Free")]
        public float gaitPhase = -1f;

        Transform poleSpace;
        Quaternion hipBind, upperBind, lowerBind, endBind, tipBind;
        Quaternion upperOffset, lowerOffset, endOffset;
        Vector3 hipAxisLocal, hipDirLocal;
        Vector3 lastBend;
        float bindSpan, bindAnkleSpan, ankleSign;
        Quaternion[] blendCache;
        internal Vector3 lastRest, restVelocity, desired, desiredNormal, stepFrom;
        internal float stepT, restSpan = 0.7f;
        internal bool hasGround, hanging;
        internal Vector3 hangLocal;
        internal int frontLeg = -1, backLeg = -1;
        internal Transform restSpace;
        internal Vector3 restSpaceLocal;
        internal float phase, groundLift;
        internal int lastCycle;
        internal bool gaitWindow;

        public LegState State { get; internal set; }
        public Vector3 FootPosition { get; internal set; }
        public Vector3 FootNormal { get; internal set; }
        public Vector3 Target { get; internal set; }
        public float Weight { get; internal set; } = 1f;
        public Vector3 Desired => desired;
        public bool HasGround => hasGround;
        public float StepProgress => stepT;
        public float Reach { get; private set; }
        public float MinReach { get; private set; }
        public bool IsInitialized { get; private set; }
        public bool IsValid => upper && tip;
        public bool SingleJoint => !lower;
        public bool UsesThreeBone => threeBoneIK && end && lower;

        #region Setup

        public bool Initialize(Transform frame, float stanceWidth = 1f)
        {
            if (IsInitialized) RestoreBindPose();
            IsInitialized = false;
            if (!IsValid || !frame) return false;

            hipBind = hip ? hip.localRotation : Quaternion.identity;
            upperBind = upper.localRotation;
            lowerBind = lower ? lower.localRotation : Quaternion.identity;
            endBind = end ? end.localRotation : Quaternion.identity;
            tipBind = tip.localRotation;
            blendCache ??= new Quaternion[4];

            var up = frame.up;
            var root = upper.position;
            var knee = lower ? lower.position : root;
            var tipPos = tip.position;
            var dir = tipPos - root;
            var bend = lower ? Vector3.ProjectOnPlane(knee - root, dir) : Vector3.zero;
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(up, dir);
            bend.Normalize();
            var normal = Vector3.Cross(bend, dir).normalized;

            poleSpace = hip ? hip : upper.parent;
            var poleRot = poleSpace ? poleSpace.rotation : Quaternion.identity;
            var poleInv = Quaternion.Inverse(poleRot);
            if (!overridePole) poleLocal = poleInv * bend;
            lastBend = bend;

            if (hip)
            {
                var parentInv = Quaternion.Inverse(hip.parent ? hip.parent.rotation : Quaternion.identity);
                hipAxisLocal = parentInv * up;
                hipDirLocal = parentInv * Vector3.ProjectOnPlane(tipPos - hip.position, up).normalized;
            }

            upperOffset = LegIK.AimOffset(upper.rotation, lower ? knee - root : dir, normal);
            if (UsesThreeBone)
            {
                lowerOffset = LegIK.AimOffset(lower.rotation, end.position - knee, normal);
                endOffset = LegIK.AimOffset(end.rotation, tipPos - end.position, normal);
                bindSpan = dir.magnitude;
                bindAnkleSpan = Vector3.Distance(knee, tipPos);
                ankleSign = Vector3.Dot(Vector3.ProjectOnPlane(end.position - knee, tipPos - knee), bend) >= 0f ? 1f : -1f;
            }
            else if (lower) lowerOffset = LegIK.AimOffset(lower.rotation, tipPos - knee, normal);

            Reach = MeasureReach();
            MinReach = UsesThreeBone || !lower ? 0f : Mathf.Abs(Vector3.Distance(root, knee) - Vector3.Distance(knee, tipPos));
            if (!overrideRest) restLocal = frame.InverseTransformPoint(ComfortableRest(root, WidenStance(frame, tipPos, stanceWidth), up));
            FootPosition = tipPos;
            FootNormal = up;
            Target = tipPos;
            lastRest = frame.TransformPoint(restLocal);
            restVelocity = Vector3.zero;
            desired = tipPos;
            desiredNormal = up;
            stepFrom = tipPos;
            stepT = 0f;
            hasGround = true;
            State = LegState.Grounded;
            Weight = 1f;
            IsInitialized = true;
            return true;
        }

        // dãn điểm nghỉ sang hai bên theo trục ngang của khung, 1 = giữ như bind
        static Vector3 WidenStance(Transform frame, Vector3 tipPos, float width)
        {
            if (Mathf.Approximately(width, 1f)) return tipPos;
            var local = frame.InverseTransformPoint(tipPos);
            local.x *= width;
            return frame.TransformPoint(local);
        }

        // bind duỗi gần thẳng thì kéo điểm nghỉ vào gần thân theo phương ngang để còn tầm bước
        Vector3 ComfortableRest(Vector3 root, Vector3 tipPos, Vector3 up)
        {
            var limit = Reach * ComfortableSpan;
            var offset = tipPos - root;
            if (offset.sqrMagnitude <= limit * limit) return tipPos;
            var vertical = Vector3.Dot(offset, up);
            var flat = offset - up * vertical;
            var flatLength = flat.magnitude;
            if (Mathf.Abs(vertical) >= limit || flatLength < 1e-5f) return tipPos;
            return root + up * vertical + flat * (Mathf.Sqrt(limit * limit - vertical * vertical) / flatLength);
        }

        public float MeasureReach()
        {
            if (!IsValid) return 0f;
            if (!lower) return Vector3.Distance(upper.position, tip.position);
            if (!UsesThreeBone) return Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, tip.position);
            return Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, end.position) +
                   Vector3.Distance(end.position, tip.position);
        }

        public void RestoreBindPose()
        {
            if (!IsInitialized || !upper || !tip) return;
            if (hip) hip.localRotation = hipBind;
            upper.localRotation = upperBind;
            if (lower) lower.localRotation = lowerBind;
            if (end) end.localRotation = endBind;
            tip.localRotation = tipBind;
        }

        #endregion

        #region Solve

        public void Solve(Vector3 target, float weight)
        {
            if (!IsInitialized || weight <= 0f) return;
            var blend = weight < 0.999f;
            if (blend) CacheLocal();
            if (hip) AimHip(target);
            var pole = (poleSpace ? poleSpace.rotation : Quaternion.identity) * poleLocal;
            if (!lower) SolveOne(target, pole);
            else if (UsesThreeBone) SolveThree(target, pole);
            else SolveTwo(target, pole);
            if (blend) BlendLocal(weight);
        }

        void AimHip(Vector3 target)
        {
            var parentRot = hip.parent ? hip.parent.rotation : Quaternion.identity;
            var axis = parentRot * hipAxisLocal;
            var desired = Vector3.ProjectOnPlane(target - hip.position, axis);
            if (desired.sqrMagnitude < 1e-8f) return;
            var angle = Mathf.Clamp(Vector3.SignedAngle(parentRot * hipDirLocal, desired, axis), -hipYawLimit, hipYawLimit);
            hip.rotation = Quaternion.AngleAxis(angle, axis) * parentRot * hipBind;
        }

        // chân 1 khớp: chỉ xoay xương gốc chĩa về điểm đặt chân
        void SolveOne(Vector3 target, Vector3 pole)
        {
            var dir = target - upper.position;
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();
            var bend = LegIK.BendDirection(dir, pole, lastBend);
            lastBend = bend;
            upper.rotation = LegIK.Aim(dir, Vector3.Cross(bend, dir), upperOffset);
        }

        void SolveTwo(Vector3 target, Vector3 pole)
        {
            var root = upper.position;
            var l1 = Vector3.Distance(root, lower.position);
            var l2 = Vector3.Distance(lower.position, tip.position);
            Reach = l1 + l2;
            var knee = LegIK.SolveTwoBone(root, target, l1, l2, pole, lastBend, out var bend, out var dir, out var effector);
            lastBend = bend;
            var normal = Vector3.Cross(bend, dir);
            upper.rotation = LegIK.Aim(knee - root, normal, upperOffset);
            lower.rotation = LegIK.Aim(effector - lower.position, normal, lowerOffset);
        }

        void SolveThree(Vector3 target, Vector3 pole)
        {
            var root = upper.position;
            var l0 = Vector3.Distance(root, lower.position);
            var l1 = Vector3.Distance(lower.position, end.position);
            var l2 = Vector3.Distance(end.position, tip.position);
            Reach = l0 + l1 + l2;

            var to = target - root;
            var d = to.magnitude;
            var cd = Mathf.Min(LegIK.SoftDistance(d, Reach), Reach * LegIK.MaxStretch);
            var soft = d > 1e-6f ? root + to * (cd / d) : target;
            var bindAnkle = Mathf.Clamp(bindAnkleSpan, Mathf.Abs(l1 - l2), l1 + l2);
            var foldAnkle = Mathf.Clamp(l0, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2);
            var ankleSpan = cd >= bindSpan
                ? Mathf.Lerp(bindAnkle, l1 + l2, Mathf.InverseLerp(bindSpan, Reach, cd))
                : Mathf.Lerp(foldAnkle, bindAnkle, Mathf.InverseLerp(Mathf.Abs(l0 - foldAnkle), bindSpan, cd));

            var knee = LegIK.SolveTwoBone(root, soft, l0, ankleSpan, pole, lastBend, out var bend, out var dir, out var effector, 0f);
            lastBend = bend;
            var normal = Vector3.Cross(bend, dir);
            var ankleBend = bend * ankleSign;
            var ankle = LegIK.SolveTwoBone(knee, effector, l1, l2, ankleBend, ankleBend, out _, out _, out var foot, 0f);

            upper.rotation = LegIK.Aim(knee - root, normal, upperOffset);
            lower.rotation = LegIK.Aim(ankle - lower.position, normal, lowerOffset);
            end.rotation = LegIK.Aim(foot - end.position, normal, endOffset);
        }

        void CacheLocal()
        {
            blendCache[0] = hip ? hip.localRotation : Quaternion.identity;
            blendCache[1] = upper.localRotation;
            blendCache[2] = lower ? lower.localRotation : Quaternion.identity;
            blendCache[3] = end ? end.localRotation : Quaternion.identity;
        }

        void BlendLocal(float weight)
        {
            if (hip) hip.localRotation = Quaternion.Slerp(blendCache[0], hip.localRotation, weight);
            upper.localRotation = Quaternion.Slerp(blendCache[1], upper.localRotation, weight);
            if (lower) lower.localRotation = Quaternion.Slerp(blendCache[2], lower.localRotation, weight);
            if (end) end.localRotation = Quaternion.Slerp(blendCache[3], end.localRotation, weight);
        }

        #endregion
    }
}
