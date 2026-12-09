using UnityEngine;

namespace Vtcong.MultiLeg
{
    public static class LegIK
    {
        public const float MaxStretch = 0.9999f;
        public const float DefaultSoftness = 0.03f;
        const float Epsilon = 1e-6f;
        const float PoleSingularity = 0.0025f;

        public static Vector3 SolveTwoBone(Vector3 root, Vector3 target, float l1, float l2, Vector3 pole, Vector3 fallbackBend,
            out Vector3 bend, out Vector3 dir, out Vector3 effector, float softness = DefaultSoftness)
        {
            var to = target - root;
            var d = to.magnitude;
            dir = d > Epsilon ? to / d : Vector3.down;
            var cd = Mathf.Clamp(SoftDistance(d, l1 + l2, softness), Mathf.Abs(l1 - l2) + 1e-4f, (l1 + l2) * MaxStretch);
            effector = root + dir * cd;
            bend = BendDirection(dir, pole, fallbackBend);
            var a = (l1 * l1 - l2 * l2 + cd * cd) / (2f * cd);
            var h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            return root + dir * a + bend * h;
        }

        public static float SoftDistance(float distance, float reach, float softness = DefaultSoftness)
        {
            var soft = reach * softness;
            var start = reach - soft;
            if (distance <= start || soft <= 0f) return distance;
            return reach - soft * Mathf.Exp(-(distance - start) / soft);
        }

        public static Vector3 BendDirection(Vector3 dir, Vector3 pole, Vector3 fallbackBend)
        {
            var bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < PoleSingularity * pole.sqrMagnitude) bend = Vector3.ProjectOnPlane(fallbackBend, dir);
            if (bend.sqrMagnitude < Epsilon) bend = Vector3.ProjectOnPlane(Vector3.up, dir);
            if (bend.sqrMagnitude < Epsilon) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            return bend.normalized;
        }

        public static Quaternion AimOffset(Quaternion boneRotation, Vector3 dirToChild, Vector3 planeNormal) =>
            Quaternion.Inverse(Quaternion.LookRotation(dirToChild, planeNormal)) * boneRotation;

        public static Quaternion Aim(Vector3 dirToChild, Vector3 planeNormal, Quaternion offset) =>
            Quaternion.LookRotation(dirToChild, planeNormal) * offset;
    }
}
