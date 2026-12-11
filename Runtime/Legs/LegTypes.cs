using System;

namespace Vtcong.MultiLeg
{
    public enum LegState
    {
        Grounded,
        Stepping,
        Airborne
    }

    public enum GaitMode
    {
        Free,
        Alternate,
        Wave
    }

    public enum LegPoseSource
    {
        BindPose,
        Animator
    }

    [Flags]
    public enum LegGizmos
    {
        None = 0,
        Bones = 1,
        RestPoint = 2,
        Target = 4,
        Rays = 8,
        FootPlane = 16,
        BodyUp = 32,
        Reach = 64,
        All = Bones | RestPoint | Target | Rays | FootPlane | BodyUp | Reach
    }
}
