using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Vtcong.MultiLeg
{
    public static class LegRigDetector
    {
        public const string DefaultPattern = @"Leg_(L|R)(\d+)_(Coxa|Femur|Tibia|Tarsus|Tip)";

        class Parts
        {
            public string side;
            public int index;
            public Transform coxa, femur, tibia, tarsus, tip;
        }

        // dò chân theo chuỗi bone: tên bone gốc mỗi chân khớp pattern, đi xuống bone con tới ngọn,
        // gán vai trò theo số khớp; bone ngọn có mesh skin thì tạo thêm điểm mũi chân ở cuối bone đó;
        // firstJointIsHip = false thì khớp đầu là đùi, gối gập ở khớp thứ 2 (IK 3 đốt khi có 4 khớp)
        public static int DetectChains(Transform root, string legRootPattern, List<LegChain> legs, List<string> errors, bool firstJointIsHip = true)
        {
            legs.Clear();
            errors.Clear();
            if (!root)
            {
                errors.Add("No root transform.");
                return 0;
            }

            Regex regex;
            try { regex = new Regex($"^(?:{legRootPattern})$"); }
            catch (System.ArgumentException e)
            {
                errors.Add($"Invalid leg root pattern '{legRootPattern}': {e.Message}");
                return 0;
            }

            var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var joints = new List<Transform>();
            foreach (var start in root.GetComponentsInChildren<Transform>(true))
            {
                if (!regex.IsMatch(start.name)) continue;
                joints.Clear();
                for (var t = start; t; t = DeepestChild(t)) joints.Add(t);

                var leaf = joints[joints.Count - 1];
                if (joints.Count >= 1 && TipFromSkin(leaf, skins, out var tipPos))
                {
                    var tip = new GameObject(leaf.name + "_Tip").transform;
                    tip.SetParent(leaf, false);
                    tip.position = tipPos;
                    joints.Add(tip);
                }

                var n = joints.Count;
                if (n < 2)
                {
                    errors.Add($"{start.name}: chain has {n} joint, needs at least 2 (upper, tip). Add a tip bone or enable Read/Write on the mesh so the tip can be found from the skin.");
                    continue;
                }
                var leg = new LegChain { name = start.name, tip = joints[n - 1] };
                if (n == 2) leg.upper = joints[0];
                else if (n == 3)
                {
                    leg.upper = joints[0];
                    leg.lower = joints[1];
                }
                else if (n == 4 && !firstJointIsHip)
                {
                    leg.upper = joints[0];
                    leg.lower = joints[1];
                    leg.end = joints[2];
                    leg.threeBoneIK = true;
                }
                else if (n == 4)
                {
                    leg.hip = joints[0];
                    leg.upper = joints[1];
                    leg.lower = joints[2];
                }
                else
                {
                    leg.hip = joints[0];
                    leg.upper = joints[n - 4];
                    leg.lower = joints[n - 3];
                    leg.end = joints[n - 2];
                    leg.threeBoneIK = true;
                }
                legs.Add(leg);
            }

            if (legs.Count == 0 && errors.Count == 0) errors.Add($"No bone under '{root.name}' matches '{legRootPattern}'.");
            return legs.Count;
        }

        // người và robot 2 chân dùng Humanoid Avatar: mỗi chân là đùi > cẳng > bàn chân, mũi chân ở khớp cổ chân
        public static int DetectHumanoid(Animator animator, List<LegChain> legs, List<string> errors)
        {
            legs.Clear();
            errors.Clear();
            if (!animator || !animator.isHuman)
            {
                errors.Add("Animator is missing or its Avatar is not Humanoid.");
                return 0;
            }
            AddHumanLeg(animator, "Leg_L", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, legs, errors);
            AddHumanLeg(animator, "Leg_R", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, legs, errors);
            return legs.Count;
        }

        // thêm một chân Humanoid nếu đủ 3 xương
        static void AddHumanLeg(Animator animator, string label, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot, List<LegChain> legs, List<string> errors)
        {
            var u = animator.GetBoneTransform(upper);
            var l = animator.GetBoneTransform(lower);
            var f = animator.GetBoneTransform(foot);
            if (!u || !l || !f)
            {
                errors.Add($"{label}: Avatar has no {upper}, {lower} or {foot}.");
                return;
            }
            legs.Add(new LegChain { name = label, upper = u, lower = l, tip = f, hipYawLimit = 0f });
        }

        // bone con có nhánh sâu nhất, null nếu là ngọn
        static Transform DeepestChild(Transform t)
        {
            Transform best = null;
            var bestDepth = -1;
            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                var d = BranchDepth(c);
                if (d <= bestDepth) continue;
                bestDepth = d;
                best = c;
            }
            return best;
        }

        // số tầng con lớn nhất dưới một transform
        static int BranchDepth(Transform t)
        {
            var max = 0;
            for (var i = 0; i < t.childCount; i++) max = Mathf.Max(max, BranchDepth(t.GetChild(i)) + 1);
            return max;
        }

        // điểm cuối của bone ngọn: đỉnh mesh xa nhất theo hướng bone, chỉ xét đỉnh skin chủ yếu vào bone này
        static bool TipFromSkin(Transform leaf, SkinnedMeshRenderer[] skins, out Vector3 tip)
        {
            tip = default;
            var axis = Quaternion.Inverse(leaf.localRotation) * leaf.localPosition;
            if (axis.sqrMagnitude < 1e-8f) return false;
            axis.Normalize();
            foreach (var skin in skins)
            {
                var mesh = skin.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var index = System.Array.IndexOf(skin.bones, leaf);
                if (index < 0) continue;
                var bindPose = mesh.bindposes[index];
                var weights = mesh.boneWeights;
                var vertices = mesh.vertices;
                var max = 0f;
                var best = Vector3.zero;
                for (var v = 0; v < vertices.Length; v++)
                {
                    var w = weights[v];
                    if (w.boneIndex0 != index || w.weight0 < 0.5f) continue;
                    var local = bindPose.MultiplyPoint3x4(vertices[v]);
                    var d = Vector3.Dot(local, axis);
                    if (d <= max) continue;
                    max = d;
                    best = local;
                }
                if (max <= 0f) continue;
                tip = leaf.TransformPoint(best);
                return true;
            }
            return false;
        }

        public static int Detect(Transform root, string pattern, List<LegChain> legs, List<string> errors)
        {
            legs.Clear();
            errors.Clear();
            if (!root)
            {
                errors.Add("No root transform.");
                return 0;
            }

            Regex regex;
            try { regex = new Regex($"^(?:{pattern})$"); }
            catch (System.ArgumentException e)
            {
                errors.Add($"Invalid bone name pattern '{pattern}': {e.Message}");
                return 0;
            }

            var found = new Dictionary<string, Parts>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var m = regex.Match(t.name);
                if (!m.Success) continue;
                if (m.Groups.Count < 4)
                {
                    errors.Add($"Pattern '{pattern}' needs 3 groups: side, index, part.");
                    return 0;
                }

                var side = m.Groups[1].Value;
                int.TryParse(m.Groups[2].Value, out var index);
                var key = side + index;
                if (!found.TryGetValue(key, out var p)) found[key] = p = new Parts { side = side, index = index };
                switch (m.Groups[3].Value)
                {
                    case "Coxa": p.coxa = t; break;
                    case "Femur": p.femur = t; break;
                    case "Tibia": p.tibia = t; break;
                    case "Tarsus": p.tarsus = t; break;
                    case "Tip": p.tip = t; break;
                    default: errors.Add($"{t.name}: unknown part '{m.Groups[3].Value}'."); break;
                }
            }

            var ordered = new List<Parts>(found.Values);
            ordered.Sort((a, b) => a.index != b.index ? a.index.CompareTo(b.index) : string.CompareOrdinal(a.side, b.side));
            foreach (var p in ordered)
            {
                var label = $"Leg_{p.side}{p.index}";
                if (!p.femur) errors.Add($"{label}: missing Femur bone.");
                if (!p.tibia) errors.Add($"{label}: missing Tibia bone.");
                if (!p.tip) errors.Add($"{label}: missing Tip bone.");
                if (!p.femur || !p.tibia || !p.tip) continue;
                legs.Add(new LegChain { name = label, hip = p.coxa, upper = p.femur, lower = p.tibia, end = p.tarsus, tip = p.tip });
            }

            if (found.Count == 0) errors.Add($"No bone under '{root.name}' matches '{pattern}'.");
            return legs.Count;
        }
    }
}
