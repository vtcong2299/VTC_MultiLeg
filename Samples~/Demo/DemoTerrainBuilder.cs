using UnityEngine;

namespace Vtcong.MultiLeg.Samples
{
    public static class DemoTerrainBuilder
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color GroundColor = new Color(0.42f, 0.45f, 0.38f);
        static readonly Color RoughColor = new Color(0.5f, 0.42f, 0.3f);
        static readonly Color RockColor = new Color(0.55f, 0.55f, 0.58f);
        static readonly Color BlockColor = new Color(0.62f, 0.58f, 0.5f);
        static readonly Color WallColor = new Color(0.45f, 0.5f, 0.6f);

        // dựng toàn bộ sân thử: nền, vùng gồ ghề, đá, dốc, bậc, tường
        public static Transform Build(Transform parent, int seed)
        {
            var root = new GameObject("Terrain").transform;
            root.SetParent(parent, false);
            var random = new System.Random(seed);

            Box(root, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), Quaternion.identity, GroundColor);
            Heightfield(root, "Rough", new Vector3(10f, 0f, 0f), 12f, 80, 0.45f, seed, RoughColor);
            Rocks(root, new Vector3(-10f, 0f, 0f), 12f, 45, random);
            RampAndStairs(root, new Vector3(0f, 0f, 10f));
            Walls(root, new Vector3(0f, 0f, -12f));
            return root;
        }

        // mặt đất nhấp nhô bằng Perlin, mép giảm dần về 0 để nối với nền
        static void Heightfield(Transform parent, string name, Vector3 center, float size, int res, float amplitude, int seed, Color color)
        {
            var count = res + 1;
            var vertices = new Vector3[count * count];
            var uvs = new Vector2[vertices.Length];
            var ox = seed * 0.37f;
            var oz = seed * 0.71f;
            for (var z = 0; z < count; z++)
            for (var x = 0; x < count; x++)
            {
                var u = x / (float)res;
                var v = z / (float)res;
                var px = (u - 0.5f) * size;
                var pz = (v - 0.5f) * size;
                var h = 0.55f * Mathf.PerlinNoise(ox + px * 0.35f, oz + pz * 0.35f) +
                        0.3f * Mathf.PerlinNoise(ox + 11f + px * 0.9f, oz + 7f + pz * 0.9f) +
                        0.15f * Mathf.PerlinNoise(ox + 23f + px * 2.2f, oz + 3f + pz * 2.2f);
                var edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * size;
                var fade = Mathf.SmoothStep(0f, 1f, edge / 1.5f);
                vertices[z * count + x] = new Vector3(px, h * amplitude * 1.6f * fade, pz);
                uvs[z * count + x] = new Vector2(u, v);
            }

            var triangles = new int[res * res * 6];
            var t = 0;
            for (var z = 0; z < res; z++)
            for (var x = 0; x < res; x++)
            {
                var i = z * count + x;
                triangles[t++] = i;
                triangles[t++] = i + count;
                triangles[t++] = i + 1;
                triangles[t++] = i + 1;
                triangles[t++] = i + count;
                triangles[t++] = i + count + 1;
            }

            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center + Vector3.up * 0.001f;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = DefaultMaterial();
            Tint(renderer, color);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // rải đá tròn dẹt và khối xoay ngẫu nhiên, lún một phần xuống đất
        static void Rocks(Transform parent, Vector3 center, float size, int count, System.Random random)
        {
            var group = new GameObject("Rocks").transform;
            group.SetParent(parent, false);
            for (var i = 0; i < count; i++)
            {
                var pos = center + new Vector3(Range(random, -0.5f, 0.5f) * size, 0f, Range(random, -0.5f, 0.5f) * size);
                var s = Range(random, 0.15f, 0.7f);
                var scale = new Vector3(s * Range(random, 0.8f, 1.6f), s * Range(random, 0.4f, 0.9f), s * Range(random, 0.8f, 1.6f));
                var rot = Quaternion.Euler(Range(random, -20f, 20f), Range(random, 0f, 360f), Range(random, -20f, 20f));
                var type = i % 3 == 0 ? PrimitiveType.Cube : PrimitiveType.Sphere;
                pos.y = scale.y * (type == PrimitiveType.Cube ? 0.2f : 0.15f);
                Primitive(group, type, "Rock", pos, scale, rot, RockColor);
            }
        }

        // dốc 20 độ lên bục, bậc thang xuống phía bên kia
        static void RampAndStairs(Transform parent, Vector3 origin)
        {
            var group = new GameObject("RampStairs").transform;
            group.SetParent(parent, false);
            const float height = 0.8f;
            const float angle = 20f;
            var length = height / Mathf.Sin(angle * Mathf.Deg2Rad);
            var run = height / Mathf.Tan(angle * Mathf.Deg2Rad);
            var rampCenter = origin + new Vector3(-2f - run * 0.5f, height * 0.5f - 0.05f, 0f);
            Box(group, "Ramp", rampCenter, new Vector3(length, 0.1f, 3f), Quaternion.Euler(0f, 0f, angle), BlockColor);
            Box(group, "Platform", origin + new Vector3(0f, height * 0.5f, 0f), new Vector3(4f, height, 3f), Quaternion.identity, BlockColor);

            const int steps = 6;
            const float depth = 0.35f;
            for (var i = 0; i < steps; i++)
            {
                var h = height * (steps - i) / (steps + 1f);
                Box(group, "Step", origin + new Vector3(2f + depth * (i + 0.5f), h * 0.5f, 0f), new Vector3(depth, h, 3f), Quaternion.identity, BlockColor);
            }
        }

        // tường đứng cao để leo, tường nghiêng 60 độ, khối thấp
        static void Walls(Transform parent, Vector3 origin)
        {
            var group = new GameObject("Walls").transform;
            group.SetParent(parent, false);
            Box(group, "Wall", origin + new Vector3(0f, 1.25f, -1f), new Vector3(4f, 2.5f, 2f), Quaternion.identity, WallColor);
            Box(group, "SlopedWall", origin + new Vector3(-6f, 0.9f, 0f), new Vector3(3f, 0.2f, 2.4f), Quaternion.Euler(60f, 0f, 0f), WallColor);
            Box(group, "LowBlock", origin + new Vector3(6f, 0.3f, 0f), new Vector3(2f, 0.6f, 2f), Quaternion.identity, WallColor);
        }

        // khối hộp có collider
        static void Box(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Color color) =>
            Primitive(parent, PrimitiveType.Cube, name, pos, scale, rot, color);

        // tạo primitive, giữ collider, tô màu bằng property block
        static void Primitive(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var t = go.transform;
            t.SetParent(parent, false);
            t.SetLocalPositionAndRotation(pos, rot);
            t.localScale = scale;
            Tint(go.GetComponent<Renderer>(), color);
        }

        // tô màu không nhân bản material
        static void Tint(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
        }

        // lấy material mặc định của primitive cho pipeline hiện tại
        static Material DefaultMaterial()
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var material = probe.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(probe);
            return material;
        }

        // số ngẫu nhiên trong khoảng
        static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
