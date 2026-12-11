using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.MultiLeg
{
    [Serializable]
    public struct PlaceholderSpec
    {
        public int legPairs;
        public float bodyLength;
        public float bodyRadius;
        public float bodyHeight;
        public float coxaLength;
        public float femurLength;
        public float femurAngle;
        public float tibiaLength;
        public float tibiaAngle;
        public float tarsusAngle;
        public float legSpread;
        public float legThickness;
        public float neckLength;
        public float headRadius;
        public int abdomenSegments;
        public float abdomenLength;
        public float abdomenRadius;
        public Color bodyColor;
        public Color legColor;

        public static PlaceholderSpec Ant => new PlaceholderSpec
        {
            legPairs = 3, bodyLength = 0.9f, bodyRadius = 0.22f, bodyHeight = 0.28f, coxaLength = 0.06f,
            femurLength = 0.28f, femurAngle = 40f, tibiaLength = 0.3f, tibiaAngle = 55f, tarsusAngle = 80f,
            legSpread = 100f, legThickness = 0.05f,
            neckLength = 0.06f, headRadius = 0.16f, abdomenSegments = 3, abdomenLength = 0.3f, abdomenRadius = 0.22f,
            bodyColor = new Color(0.35f, 0.18f, 0.1f), legColor = new Color(0.2f, 0.1f, 0.06f)
        };

        public static PlaceholderSpec Quadruped => new PlaceholderSpec
        {
            legPairs = 2, bodyLength = 1f, bodyRadius = 0.26f, bodyHeight = 0.52f, coxaLength = 0.06f,
            femurLength = 0.36f, femurAngle = -35f, tibiaLength = 0.36f, tibiaAngle = 95f, tarsusAngle = 85f,
            legSpread = 20f, legThickness = 0.08f,
            neckLength = 0.12f, headRadius = 0.16f, abdomenSegments = 0, abdomenLength = 0f, abdomenRadius = 0f,
            bodyColor = new Color(0.55f, 0.6f, 0.68f), legColor = new Color(0.25f, 0.27f, 0.32f)
        };

        public static PlaceholderSpec Biped => new PlaceholderSpec
        {
            legPairs = 1, bodyLength = 0.45f, bodyRadius = 0.24f, bodyHeight = 0.66f, coxaLength = 0.04f,
            femurLength = 0.42f, femurAngle = -55f, tibiaLength = 0.42f, tibiaAngle = 105f, tarsusAngle = 88f,
            legSpread = 0f, legThickness = 0.09f,
            neckLength = 0.08f, headRadius = 0.15f, abdomenSegments = 0, abdomenLength = 0f, abdomenRadius = 0f,
            bodyColor = new Color(0.85f, 0.6f, 0.2f), legColor = new Color(0.3f, 0.3f, 0.33f)
        };

        public static PlaceholderSpec Spider => new PlaceholderSpec
        {
            legPairs = 4, bodyLength = 0.7f, bodyRadius = 0.25f, bodyHeight = 0.35f, coxaLength = 0.08f,
            femurLength = 0.55f, femurAngle = 55f, tibiaLength = 0.5f, tibiaAngle = 35f, tarsusAngle = 75f,
            legSpread = 140f, legThickness = 0.04f,
            neckLength = 0.03f, headRadius = 0.13f, abdomenSegments = 2, abdomenLength = 0.4f, abdomenRadius = 0.3f,
            bodyColor = new Color(0.15f, 0.15f, 0.17f), legColor = new Color(0.08f, 0.08f, 0.09f)
        };
    }

    [Serializable]
    public struct SegmentedSpec
    {
        public int segments;
        public float segmentLength;
        public float radius;
        public float tailTaper;
        public float height;
        public float headRadius;
        public int legJoints;
        public float legLength;
        public float legThickness;
        public Color headColor;
        public Color colorA;
        public Color colorB;
        public Color legColor;

        public static SegmentedSpec Larva => new SegmentedSpec
        {
            segments = 6, segmentLength = 0.15f, radius = 0.13f, tailTaper = 0.5f, height = 0.13f, headRadius = 0.16f,
            legJoints = 1, legLength = 0.06f, legThickness = 0.045f,
            headColor = new Color(0.95f, 0.55f, 0.9f), colorA = new Color(0.7f, 0.95f, 0.95f), colorB = new Color(0.75f, 0.6f, 1f),
            legColor = new Color(0.85f, 0.7f, 0.95f)
        };

        public static SegmentedSpec Centipede => new SegmentedSpec
        {
            segments = 12, segmentLength = 0.13f, radius = 0.06f, tailTaper = 0.6f, height = 0.1f, headRadius = 0.075f,
            legJoints = 2, legLength = 0.17f, legThickness = 0.022f,
            headColor = new Color(0.45f, 0.08f, 0.05f), colorA = new Color(0.55f, 0.15f, 0.06f), colorB = new Color(0.3f, 0.08f, 0.05f),
            legColor = new Color(0.9f, 0.6f, 0.2f)
        };
    }

    public static class PlaceholderCreatureBuilder
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public static Transform Build(string name, PlaceholderSpec spec, Vector3 position, Quaternion rotation)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(position, rotation);
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localPosition = Vector3.up * spec.bodyHeight;

            var torso = Mesh(PrimitiveType.Capsule, body, spec.bodyColor);
            torso.localRotation = Quaternion.Euler(90f, 0f, 0f);
            torso.localScale = new Vector3(spec.bodyRadius * 1.6f, spec.bodyLength * 0.45f, spec.bodyRadius * 1.3f);
            BuildHead(body, spec);
            BuildAbdomen(body, spec);

            var pairs = Mathf.Max(1, spec.legPairs);
            for (var i = 0; i < pairs; i++)
            {
                var t = pairs == 1 ? 0.5f : i / (float)(pairs - 1);
                var z = Mathf.Lerp(spec.bodyLength * 0.35f, -spec.bodyLength * 0.35f, t);
                var yaw = Mathf.Lerp(spec.legSpread * 0.5f, -spec.legSpread * 0.5f, t) * Mathf.Deg2Rad;
                BuildLeg(body, spec, "L", i + 1, -1f, z, yaw);
                BuildLeg(body, spec, "R", i + 1, 1f, z, yaw);
            }
            return root;
        }

        static void BuildLeg(Transform body, PlaceholderSpec s, string side, int index, float sign, float z, float yaw)
        {
            var outDir = new Vector3(sign * Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var attach = new Vector3(sign * s.bodyRadius * 0.9f, 0f, z);
            var c = new Vector2(s.coxaLength, 0f);
            var k = c + s.femurLength * Dir(s.femurAngle);
            var a = k + s.tibiaLength * Dir(-s.tibiaAngle);
            var drop = Mathf.Max(0.02f, a.y + s.bodyHeight);
            var tip = a + drop / Mathf.Sin(s.tarsusAngle * Mathf.Deg2Rad) * Dir(-s.tarsusAngle);

            Vector3 P(Vector2 v) => attach + outDir * v.x + Vector3.up * v.y;
            var points = new[] { P(Vector2.zero), P(c), P(k), P(a), P(tip) };
            var parts = new[] { "Coxa", "Femur", "Tibia", "Tarsus", "Tip" };
            var normal = Vector3.Cross(outDir, Vector3.up);

            var parent = body;
            for (var i = 0; i < points.Length; i++)
            {
                var bone = new GameObject($"Leg_{side}{index}_{parts[i]}").transform;
                bone.SetParent(parent, false);
                bone.localPosition = parent == body ? points[i] : parent.InverseTransformPoint(body.TransformPoint(points[i]));
                var dir = i < points.Length - 1 ? points[i + 1] - points[i] : points[i] - points[i - 1];
                bone.rotation = body.rotation * Quaternion.LookRotation(dir, normal) * Quaternion.Euler(90f, 0f, 0f);
                if (i < points.Length - 1)
                {
                    var len = dir.magnitude;
                    var mesh = Mesh(PrimitiveType.Capsule, bone, s.legColor);
                    mesh.localPosition = new Vector3(0f, len * 0.5f, 0f);
                    mesh.localScale = new Vector3(s.legThickness, Mathf.Max(len, s.legThickness) * 0.5f, s.legThickness);
                }
                parent = bone;
            }
        }

        // cổ và đầu ở trước ngực, có hai râu để thấy hướng nhìn
        static void BuildHead(Transform body, PlaceholderSpec s)
        {
            if (s.headRadius <= 0f) return;
            var neck = Joint("Neck", body, new Vector3(0f, s.bodyRadius * 0.15f, s.bodyLength * 0.45f));
            var neckMesh = Mesh(PrimitiveType.Sphere, neck, s.bodyColor);
            neckMesh.localScale = Vector3.one * s.headRadius * 0.8f;
            var head = Joint("Head", neck, new Vector3(0f, 0f, Mathf.Max(0.01f, s.neckLength)));
            var skull = Mesh(PrimitiveType.Sphere, head, s.bodyColor);
            skull.localPosition = new Vector3(0f, 0f, s.headRadius * 0.9f);
            skull.localScale = new Vector3(s.headRadius * 2f, s.headRadius * 1.7f, s.headRadius * 2.2f);
            var length = s.headRadius * 2.6f;
            for (var side = -1; side <= 1; side += 2)
            {
                var dir = new Vector3(side * 0.45f, 0.55f, 1f).normalized;
                var antenna = Mesh(PrimitiveType.Capsule, head, s.legColor);
                antenna.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                antenna.localPosition = new Vector3(side * s.headRadius * 0.35f, s.headRadius * 0.6f, s.headRadius * 1.6f) + dir * length * 0.5f;
                antenna.localScale = new Vector3(s.legThickness * 0.6f, length * 0.5f, s.legThickness * 0.6f);
            }
        }

        // các đốt bụng nối đuôi nhau sau ngực, đốt đầu nhỏ làm cuống
        static void BuildAbdomen(Transform body, PlaceholderSpec s)
        {
            var count = s.abdomenSegments;
            if (count <= 0 || s.abdomenLength <= 0f) return;
            var parent = body;
            var offset = new Vector3(0f, 0f, -s.bodyLength * 0.45f);
            for (var i = 0; i < count; i++)
            {
                var small = i == 0 && count > 1;
                var length = s.abdomenLength * (small ? 0.4f : 1f);
                var radius = s.abdomenRadius * (small ? 0.45f : 1f - 0.12f * Mathf.Max(0, i - 1));
                var joint = Joint($"Abdomen_{i + 1}", parent, offset);
                var mesh = Mesh(PrimitiveType.Sphere, joint, s.bodyColor);
                mesh.localPosition = new Vector3(0f, 0f, -length * 0.5f);
                mesh.localScale = new Vector3(radius * 2f, radius * 1.7f, length * 1.15f);
                parent = joint;
                offset = new Vector3(0f, 0f, -length);
            }
        }

        // khớp rỗng đặt theo hệ toạ độ của cha
        static Transform Joint(string name, Transform parent, Vector3 localPosition)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = localPosition;
            return joint;
        }

        // sâu, rết: đầu và các đốt "Seg_số" là con trực tiếp của gốc (để SegmentTrail xếp theo vệt), mỗi đốt một cặp chân 1 hoặc 2 khớp
        public static Transform BuildSegmented(string name, SegmentedSpec spec, Vector3 position, Quaternion rotation, List<LegChain> legs, List<Transform> segments)
        {
            legs.Clear();
            segments.Clear();
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(position, rotation);
            var head = Joint("Head", root, new Vector3(0f, spec.headRadius, spec.segmentLength * 0.3f));
            var skull = Mesh(PrimitiveType.Sphere, head, spec.headColor);
            skull.localScale = Vector3.one * spec.headRadius * 2f;
            for (var side = -1; side <= 1; side += 2)
            {
                var eye = Mesh(PrimitiveType.Sphere, head, Color.black);
                eye.localPosition = new Vector3(side * spec.headRadius * 0.5f, spec.headRadius * 0.15f, spec.headRadius * 0.8f);
                eye.localScale = Vector3.one * spec.headRadius * 0.35f;
                var dir = new Vector3(side * 0.35f, 1f, 0.4f).normalized;
                var antenna = Mesh(PrimitiveType.Capsule, head, spec.legColor);
                antenna.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                antenna.localPosition = new Vector3(side * spec.headRadius * 0.35f, spec.headRadius * 0.8f, spec.headRadius * 0.3f) + dir * spec.headRadius * 0.4f;
                antenna.localScale = new Vector3(spec.legThickness * 0.7f, spec.headRadius * 0.4f, spec.legThickness * 0.7f);
            }

            for (var i = 0; i < spec.segments; i++)
            {
                var t = spec.segments > 1 ? i / (float)(spec.segments - 1) : 0f;
                var radius = spec.radius * Mathf.Lerp(1f, spec.tailTaper, t * t);
                var seg = Joint($"Seg_{i + 1}", root, new Vector3(0f, spec.height * Mathf.Lerp(1f, spec.tailTaper, t * t), -spec.segmentLength * (i + 0.6f)));
                var mesh = Mesh(PrimitiveType.Sphere, seg, Color.Lerp(spec.colorA, spec.colorB, t));
                mesh.localScale = new Vector3(radius * 2.1f, radius * 1.9f, Mathf.Max(spec.segmentLength * 1.8f, radius * 1.6f));
                segments.Add(seg);
                if (spec.legJoints <= 0) continue;
                for (var side = -1; side <= 1; side += 2) legs.Add(BuildSegmentLeg(seg, spec, i + 1, side, radius));
            }
            return root;
        }

        // chân của một đốt: 1 khớp thì là mấu chĩa xuống đất, 2 khớp thì gối nhô lên rồi cẳng xuống đất
        static LegChain BuildSegmentLeg(Transform seg, SegmentedSpec s, int index, int side, float radius)
        {
            var label = $"Leg_{(side < 0 ? "L" : "R")}{index}";
            var ground = -seg.localPosition.y;
            var attach = new Vector3(side * radius * 0.7f, -radius * 0.5f, 0f);
            var upper = Joint(label + "_Femur", seg, attach);
            if (s.legJoints == 1)
            {
                var foot = new Vector3(side * (radius * 0.7f + s.legLength * 0.35f), ground, 0f);
                var tip = Joint(label + "_Tip", upper, foot - attach);
                Bone(upper, foot - attach, s);
                return new LegChain { name = label, upper = upper, tip = tip };
            }
            var knee = attach + new Vector3(side * s.legLength * 0.45f, s.legLength * 0.3f, 0f);
            var footPos = new Vector3(side * (radius + s.legLength * 0.8f), ground, 0f);
            var lower = Joint(label + "_Tibia", upper, knee - attach);
            var tipBone = Joint(label + "_Tip", lower, footPos - knee);
            Bone(upper, knee - attach, s);
            Bone(lower, footPos - knee, s);
            return new LegChain { name = label, upper = upper, lower = lower, tip = tipBone };
        }

        // mesh trụ dọc theo một đoạn xương, đặt trong toạ độ của khớp
        static void Bone(Transform joint, Vector3 localDir, SegmentedSpec s)
        {
            var len = localDir.magnitude;
            var mesh = Mesh(PrimitiveType.Capsule, joint, s.legColor);
            mesh.localRotation = Quaternion.FromToRotation(Vector3.up, localDir);
            mesh.localPosition = localDir * 0.5f;
            mesh.localScale = new Vector3(s.legThickness, Mathf.Max(len, s.legThickness) * 0.5f, s.legThickness);
        }

        static Vector2 Dir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        static Transform Mesh(PrimitiveType type, Transform parent, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = "Mesh";
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) UnityEngine.Object.Destroy(col);
            else UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            go.GetComponent<Renderer>().SetPropertyBlock(block);
            return go.transform;
        }
    }
}
