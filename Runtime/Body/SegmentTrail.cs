using System;
using System.Collections.Generic;
using UnityEngine;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    public enum TrailWave
    {
        Lateral,
        Vertical
    }

    [DefaultExecutionOrder(90)]
    public class SegmentTrail : CustomBehaviour, ILateUpdateBehaviour
    {
        [SerializeField, Tooltip("Điểm dẫn đầu, các đốt đi theo vệt nó đã qua. Trống = transform này")] Transform head;
        [SerializeField, Tooltip("Các đốt thân sau đầu, theo thứ tự từ trước ra sau")] Transform[] segments = Array.Empty<Transform>();
        [SerializeField, Range(0f, 1f), Tooltip("Biên độ sóng co duỗi theo khoảng cách giữa hai đốt, 0 = tắt")] float waveAmplitude = 0.25f;
        [SerializeField, Range(2f, 16f), Tooltip("Số đốt trong một bước sóng")] float waveSegments = 5f;
        [SerializeField, Tooltip("Lateral: uốn sang hai bên (rắn, rết). Vertical: gù lên chạy từ đuôi ra đầu (sâu đo, sâu bướm)")] TrailWave waveMode = TrailWave.Vertical;

        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector3> ups = new List<Vector3>();
        float[] spacing = Array.Empty<float>();
        float[] heights = Array.Empty<float>();
        Quaternion[] offsets = Array.Empty<Quaternion>();
        Vector3 lastHead;
        float length, step, travel, motion;

        public Transform Head => head ? head : transform;
        public Transform[] Segments => segments;
        public bool IsInitialized { get; private set; }

        #region Lifecycle

        // gán điểm dẫn đầu và các đốt bằng code
        public void Configure(Transform headTransform, Transform[] segmentChain)
        {
            head = headTransform;
            segments = segmentChain ?? Array.Empty<Transform>();
            IsInitialized = false;
        }

        // đo khoảng cách, độ cao so với đầu và hướng gốc của các đốt, lấy dáng hiện tại (chiếu xuống mặt phẳng của đầu) làm vệt ban đầu
        public void Initialize()
        {
            var h = Head;
            spacing = new float[segments.Length];
            heights = new float[segments.Length];
            offsets = new Quaternion[segments.Length];
            points.Clear();
            ups.Clear();
            points.Add(h.position);
            ups.Add(h.up);
            length = 0f;
            var prev = h.position;
            for (var i = 0; i < segments.Length; i++)
            {
                var s = segments[i];
                if (!s) continue;
                heights[i] = Vector3.Dot(s.position - h.position, h.up);
                var flat = s.position - h.up * heights[i];
                spacing[i] = Mathf.Max(Vector3.Distance(prev, flat), 1e-3f);
                offsets[i] = Quaternion.Inverse(Quaternion.LookRotation(prev - flat, h.up)) * s.rotation;
                length += spacing[i];
                prev = flat;
                points.Add(prev);
                ups.Add(h.up);
            }
            step = segments.Length > 0 ? length / segments.Length * 0.25f : 0.05f;
            lastHead = h.position;
            travel = motion = 0f;
            IsInitialized = segments.Length > 0;
        }

        // khởi tạo lần đầu khi vào play mode
        protected override void OnBehaviourStart()
        {
            if (!IsInitialized) Initialize();
        }

        // ghi vệt đầu rồi xếp từng đốt lên vệt, cộng sóng co duỗi khi đang bò
        public void OnBehaviourLateUpdate(float dt)
        {
            if (!IsInitialized || dt <= 0f) return;
            var h = Head;
            var pos = h.position;
            var moved = Vector3.Distance(pos, lastHead);
            lastHead = pos;
            if (moved > length) Initialize();
            travel += moved;
            motion = Mathf.Lerp(motion, Mathf.Clamp01(moved / dt / Mathf.Max(step * 8f, 1e-3f)), 1f - Mathf.Exp(-6f * dt));
            Record(pos, h.up);
            Place();
        }

        #endregion

        #region Trail

        // điểm đầu vệt luôn bám đầu; đầu đi xa hơn một nấc thì giữ lại thành điểm mới, cắt phần vệt thừa sau đuôi
        void Record(Vector3 pos, Vector3 up)
        {
            if (points.Count > 1 && Vector3.Distance(pos, points[1]) >= step)
            {
                points.Insert(1, pos);
                ups.Insert(1, up);
            }
            points[0] = pos;
            ups[0] = up;
            var total = 0f;
            for (var i = 1; i < points.Count; i++)
            {
                total += Vector3.Distance(points[i - 1], points[i]);
                if (total <= length + step * 2f) continue;
                var extra = points.Count - i - 1;
                if (extra > 0)
                {
                    points.RemoveRange(i + 1, extra);
                    ups.RemoveRange(i + 1, extra);
                }
                break;
            }
        }

        // đặt từng đốt tại khoảng cách tích luỹ dọc vệt, quay về phía đốt trước
        void Place()
        {
            var prev = points[0];
            var distance = 0f;
            var amplitude = waveAmplitude * motion;
            for (var i = 0; i < segments.Length; i++)
            {
                var s = segments[i];
                if (!s) continue;
                distance += spacing[i];
                var pos = Sample(distance, out var up);
                var forward = prev - pos;
                prev = pos;
                pos += up * heights[i];
                if (forward.sqrMagnitude < 1e-8f) forward = Head.forward;
                if (amplitude > 0f)
                {
                    var phase = (i + 1) / waveSegments + (waveMode == TrailWave.Vertical ? 1f : -1f) * travel / (waveSegments * spacing[i]);
                    var wave = Mathf.Sin(phase * Mathf.PI * 2f) * amplitude * spacing[i];
                    pos += waveMode == TrailWave.Vertical ? up * Mathf.Max(0f, wave) : Vector3.Cross(up, forward.normalized) * wave;
                }
                s.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, up) * offsets[i]);
            }
        }

        // điểm và hướng lên trên vệt cách đầu một khoảng; quá cuối vệt thì kéo dài theo đoạn cuối
        Vector3 Sample(float distance, out Vector3 up)
        {
            for (var i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                var d = Vector3.Distance(a, b);
                if (distance > d && i < points.Count - 1)
                {
                    distance -= d;
                    continue;
                }
                var t = d > 1e-6f ? distance / d : 0f;
                up = Vector3.Slerp(ups[i - 1], ups[i], Mathf.Clamp01(t));
                return Vector3.LerpUnclamped(a, b, t);
            }
            up = ups[0];
            return points[0];
        }

        #endregion
    }
}
