using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Vtcong.MultiLeg
{
    public static class BodyRigDetector
    {
        public const string DefaultHeadPattern = @"Neck(_\d+)?|Head";
        public const string DefaultTailPattern = @"(Abdomen|Tail)(_\d+)?";

        // dò chuỗi cổ-đầu (từ gốc ra ngọn) và chuỗi đuôi (theo số thứ tự) theo tên bone
        public static void Detect(Transform root, List<Transform> head, List<Transform> tail, string headPattern = DefaultHeadPattern,
            string tailPattern = DefaultTailPattern)
        {
            head.Clear();
            tail.Clear();
            if (!root) return;
            var headRegex = new Regex($"^(?:{headPattern})$");
            var tailRegex = new Regex($"^(?:{tailPattern})$");
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (headRegex.IsMatch(t.name)) head.Add(t);
                else if (tailRegex.IsMatch(t.name)) tail.Add(t);
            }
            head.Sort((a, b) => Depth(a).CompareTo(Depth(b)));
            tail.Sort((a, b) => Depth(a).CompareTo(Depth(b)));
        }

        public const string DefaultSegmentPattern = @"(Seg|Segment|Body)_?(\d+)";

        // dò các đốt thân của sâu, rết theo tên, xếp theo số thứ tự từ trước ra sau; không có thì lấy chuỗi đuôi
        public static void DetectSegments(Transform root, List<Transform> segments, string pattern = DefaultSegmentPattern)
        {
            segments.Clear();
            if (!root) return;
            var regex = new Regex($"^(?:{pattern})$", RegexOptions.IgnoreCase);
            var order = new List<int>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var m = regex.Match(t.name);
                if (!m.Success || t == root) continue;
                int.TryParse(m.Groups[m.Groups.Count - 1].Value, out var index);
                var at = 0;
                while (at < order.Count && order[at] <= index) at++;
                order.Insert(at, index);
                segments.Insert(at, t);
            }
            if (segments.Count > 0) return;
            var head = new List<Transform>();
            Detect(root, head, segments);
        }

        // độ sâu trong cây transform
        static int Depth(Transform t)
        {
            var d = 0;
            for (var p = t.parent; p; p = p.parent) d++;
            return d;
        }
    }
}
