using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 필드 안을 보스 색으로 덮는 반투명 층. 타일 색 곱하기로는 초록 숲이 보라·빨강이 되지 않아 따로 둔다.
    /// 경계 안쪽(원판)은 새 테마 색, 바깥쪽(고리)은 아직 남은 이전 테마 색으로 그린다. 바닥과 같은 2D 조명을 받는다.
    /// </summary>
    internal sealed class BossFieldOverlay
    {
        private readonly GameObject root;
        private readonly MeshRenderer renderer;
        private readonly Mesh mesh;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        public BossFieldOverlay(Transform parent, Material material, int sortingLayerId, int sortingOrder)
        {
            root = new GameObject("BossFieldOverlay") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(parent, false);
            root.transform.position = Vector3.zero;
            mesh = new Mesh { name = "BossFieldOverlay", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        /// <summary>
        /// origin에서 radius(+각도별 edge) 안쪽은 inner 색, 그 바깥 farRadius까지는 outer 색. 알파 0인 쪽은 그리지 않는다.
        /// </summary>
        public void Draw(Vector2 origin, float radius, Func<float, float> edge, int segments, Color inner, Color outer, float farRadius)
        {
            vertices.Clear(); colors.Clear(); triangles.Clear();
            radius = Mathf.Max(0f, radius);
            if (inner.a > 0f && radius > 0f)
            {
                vertices.Add(origin); colors.Add(inner);
                for (var i = 0; i < segments; i++) { vertices.Add(EdgePoint(origin, radius, edge, i, segments)); colors.Add(inner); }
                for (var i = 0; i < segments; i++) { triangles.Add(0); triangles.Add(1 + i); triangles.Add(1 + (i + 1) % segments); }
            }
            if (outer.a > 0f && farRadius > radius)
            {
                var start = vertices.Count;
                for (var i = 0; i < segments; i++) { vertices.Add(EdgePoint(origin, radius, edge, i, segments)); colors.Add(outer); }
                for (var i = 0; i < segments; i++)
                {
                    var angle = i * Mathf.PI * 2f / segments;
                    vertices.Add(origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * farRadius); colors.Add(outer);
                }
                for (var i = 0; i < segments; i++)
                {
                    int a = start + i, b = start + (i + 1) % segments, c = start + segments + i, d = start + segments + (i + 1) % segments;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }
            mesh.Clear();
            if (triangles.Count == 0) { renderer.enabled = false; return; }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            renderer.enabled = true;
        }

        private static Vector3 EdgePoint(Vector2 origin, float radius, Func<float, float> edge, int index, int segments)
        {
            var angle = index * Mathf.PI * 2f / segments;
            var r = radius > 0f ? Mathf.Max(0f, radius + edge(angle)) : 0f;
            return origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
        }

        public void Hide() { if (renderer != null) renderer.enabled = false; }

        public void Destroy()
        {
            if (Application.isPlaying) { UnityEngine.Object.Destroy(root); UnityEngine.Object.Destroy(mesh); }
            else { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(mesh); }
        }
    }
}
