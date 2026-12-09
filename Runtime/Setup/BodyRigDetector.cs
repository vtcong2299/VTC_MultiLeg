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

        // độ sâu trong cây transform
        static int Depth(Transform t)
        {
            var d = 0;
            for (var p = t.parent; p; p = p.parent) d++;
            return d;
        }
    }
}
