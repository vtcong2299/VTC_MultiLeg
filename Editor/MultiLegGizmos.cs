using UnityEditor;
using UnityEngine;

namespace Vtcong.MultiLeg.Editor
{
    static class MultiLegGizmos
    {
        static readonly Color Grounded = new Color(0.2f, 0.9f, 0.3f);
        static readonly Color Stepping = new Color(1f, 0.85f, 0.1f);
        static readonly Color Airborne = new Color(1f, 0.25f, 0.2f);
        static readonly Color Rest = new Color(0.2f, 0.8f, 1f);
        static readonly Color ReachColor = new Color(1f, 1f, 1f, 0.15f);

        [DrawGizmo(GizmoType.InSelectionHierarchy | GizmoType.Active)]
        static void Draw(LegLocomotion loco, GizmoType type)
        {
            var legs = loco.Legs;
            if (legs == null) return;
            var flags = loco.Gizmos;
            var frame = loco.Frame;
            var size = HandleUtility.GetHandleSize(loco.transform.position) * 0.04f;

            foreach (var leg in legs)
            {
                if (leg == null || !leg.IsValid) continue;
                var color = StateColor(leg.State);

                if ((flags & LegGizmos.Bones) != 0)
                {
                    Gizmos.color = color;
                    if (leg.hip) Gizmos.DrawLine(leg.hip.position, leg.upper.position);
                    if (!leg.lower) Gizmos.DrawLine(leg.upper.position, leg.tip.position);
                    else if (leg.end)
                    {
                        Gizmos.DrawLine(leg.lower.position, leg.end.position);
                        Gizmos.DrawLine(leg.end.position, leg.tip.position);
                    }
                    else Gizmos.DrawLine(leg.lower.position, leg.tip.position);
                    if (leg.lower) Gizmos.DrawLine(leg.upper.position, leg.lower.position);
                    Gizmos.DrawSphere(leg.tip.position, size);
                }

                if ((flags & LegGizmos.RestPoint) != 0 && (leg.IsInitialized || leg.overrideRest))
                {
                    Gizmos.color = Rest;
                    Gizmos.DrawWireSphere(frame.TransformPoint(leg.restLocal), size * 1.5f);
                }

                if ((flags & LegGizmos.Target) != 0 && leg.IsInitialized)
                {
                    Gizmos.color = Stepping;
                    Gizmos.DrawWireCube(leg.Target, Vector3.one * size * 2f);
                }

                if ((flags & LegGizmos.Rays) != 0 && leg.IsInitialized)
                {
                    Gizmos.color = leg.HasGround ? Rest : Airborne;
                    Gizmos.DrawLine(leg.FootPosition, leg.Desired);
                    Gizmos.DrawWireSphere(leg.Desired, size);
                }

                if ((flags & LegGizmos.FootPlane) != 0 && leg.IsInitialized)
                {
                    Gizmos.color = color;
                    Gizmos.DrawLine(leg.FootPosition, leg.FootPosition + leg.FootNormal * size * 6f);
                }

                if ((flags & LegGizmos.Reach) != 0)
                {
                    Gizmos.color = ReachColor;
                    Gizmos.DrawWireSphere(leg.upper.position, leg.IsInitialized ? leg.Reach : leg.MeasureReach());
                }
            }
        }

        static Color StateColor(LegState state) => state switch
        {
            LegState.Grounded => Grounded,
            LegState.Stepping => Stepping,
            LegState.Airborne => Airborne,
            _ => throw new System.ArgumentOutOfRangeException(nameof(state), state, null)
        };
    }
}
