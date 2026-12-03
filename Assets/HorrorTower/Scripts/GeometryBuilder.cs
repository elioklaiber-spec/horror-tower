using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorTower
{
    /// <summary>
    /// Accumule des boîtes alignées sur les axes (UV en coordonnées monde pour que les textures se
    /// répètent à l'échelle réelle) et les fusionne en un mesh par matériau. Les collisions sont des
    /// BoxCollider regroupés sur un seul GameObject.
    /// </summary>
    public class GeometryBuilder
    {
        class Batch
        {
            public readonly List<Vector3> v = new();
            public readonly List<Vector3> n = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> t = new();
        }

        readonly Dictionary<Material, Batch> batches = new();
        readonly GameObject colHost;

        public GeometryBuilder(GameObject colliderHost) { colHost = colliderHost; }

        public void Collider(Vector3 min, Vector3 max)
        {
            if (colHost == null) return;
            var b = colHost.AddComponent<BoxCollider>();
            b.center = (min + max) * 0.5f - colHost.transform.position;
            b.size = max - min;
        }

        public void Box(Vector3 min, Vector3 max, Material m, bool collide = true, float uvScale = 2f)
        {
            if (collide) Collider(min, max);
            if (!batches.TryGetValue(m, out var b)) { b = new Batch(); batches[m] = b; }
            float s = 1f / uvScale;
            float x0 = min.x, x1 = max.x, y0 = min.y, y1 = max.y, z0 = min.z, z1 = max.z;
            Quad(b, new(x1, y0, z0), new(x1, y0, z1), new(x1, y1, z1), new(x1, y1, z0), Vector3.right, s);
            Quad(b, new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0), Vector3.left, s);
            Quad(b, new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), Vector3.up, s);
            Quad(b, new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), Vector3.down, s);
            Quad(b, new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), Vector3.forward, s);
            Quad(b, new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), Vector3.back, s);
        }

        static void Quad(Batch b, Vector3 a, Vector3 c1, Vector3 c2, Vector3 c3, Vector3 normal, float s)
        {
            int i = b.v.Count;
            b.v.Add(a); b.v.Add(c1); b.v.Add(c2); b.v.Add(c3);
            for (int k = 0; k < 4; k++) b.n.Add(normal);
            b.uv.Add(UV(a, normal, s)); b.uv.Add(UV(c1, normal, s)); b.uv.Add(UV(c2, normal, s)); b.uv.Add(UV(c3, normal, s));
            bool front = Vector3.Dot(Vector3.Cross(c1 - a, c2 - a), normal) > 0;
            if (front) { b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2); b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 3); }
            else { b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 1); b.t.Add(i); b.t.Add(i + 3); b.t.Add(i + 2); }
        }

        static Vector2 UV(Vector3 p, Vector3 n, float s)
        {
            if (Mathf.Abs(n.x) > 0.5f) return new Vector2(p.z * s, p.y * s);
            if (Mathf.Abs(n.y) > 0.5f) return new Vector2(p.x * s, p.z * s);
            return new Vector2(p.x * s, p.y * s);
        }

        public void Build(Transform parent)
        {
            foreach (var kv in batches)
            {
                var b = kv.Value;
                if (b.v.Count == 0) continue;
                var mesh = new Mesh { name = parent.name + "_" + kv.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(b.v);
                mesh.SetNormals(b.n);
                mesh.SetUVs(0, b.uv);
                mesh.SetTriangles(b.t, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var go = new GameObject(kv.Key.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
            }
            batches.Clear();
        }
    }
}
