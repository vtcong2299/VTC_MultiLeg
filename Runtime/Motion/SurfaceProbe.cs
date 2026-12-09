using UnityEngine;

namespace Vtcong.MultiLeg
{
    public static class SurfaceProbe
    {
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        // raycast lấy điểm gần nhất, bỏ qua collider của chính sinh vật
        public static bool Cast(Vector3 origin, Vector3 direction, float distance, int mask, Transform ignore, out RaycastHit hit)
        {
            hit = default;
            var count = Physics.RaycastNonAlloc(origin, direction, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var h = Hits[i];
                if (h.distance >= best) continue;
                if (ignore && h.collider.transform.IsChildOf(ignore)) continue;
                best = h.distance;
                hit = h;
            }
            return best < float.MaxValue;
        }
    }
}
