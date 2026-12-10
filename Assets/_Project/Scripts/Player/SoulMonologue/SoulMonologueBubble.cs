using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>둥근 본체와 꼬리를 한 윤곽으로 그린다. 테두리·배경이 겹치지 않아 HUD 투명도가 유지된다.</summary>
    [AddComponentMenu(""), RequireComponent(typeof(CanvasRenderer))]
    public sealed class SoulMonologueBubble : UnityEngine.UI.MaskableGraphic
    {
        private Color outlineColor;
        private float radius = 6f, stroke = 1f, tailWidth = 10f, tailHeight = 6f, tailX;
        private readonly List<Vector2> outer = new List<Vector2>(24);
        private readonly List<Vector2> inner = new List<Vector2>(24);

        public void Configure(Color outline, float cornerRadius, float outlineWidth, Vector2 tail)
        {
            outlineColor = outline;
            radius = Mathf.Max(0f, cornerRadius);
            stroke = Mathf.Max(.5f, outlineWidth);
            tailWidth = Mathf.Max(2f, tail.x);
            tailHeight = Mathf.Max(0f, tail.y);
            SetVerticesDirty();
        }
        public void SetTailPosition(float x)
        {
            if (Mathf.Approximately(tailX, x)) return;
            tailX = x;
            SetVerticesDirty();
        }
        private void Contour(List<Vector2> points, Rect body, float rounding, float halfTail, float tipY, float x)
        {
            points.Clear();
            Corner(points, new Vector2(body.xMax - rounding, body.yMax - rounding), rounding, 90f);
            Corner(points, new Vector2(body.xMax - rounding, body.yMin + rounding), rounding, 0f);
            points.Add(new Vector2(x + halfTail, body.yMin));
            points.Add(new Vector2(x, tipY));
            points.Add(new Vector2(x - halfTail, body.yMin));
            Corner(points, new Vector2(body.xMin + rounding, body.yMin + rounding), rounding, -90f);
            Corner(points, new Vector2(body.xMin + rounding, body.yMax - rounding), rounding, -180f);
        }
        private static void Corner(List<Vector2> points, Vector2 center, float rounding, float start)
        {
            // 작은 해상도에서도 깔끔한 네 구간의 둥근 모서리.
            for (var i = 0; i <= 4; i++)
            {
                var angle = (start - i * 22.5f) * Mathf.Deg2Rad;
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rounding);
            }
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var body = Rect.MinMaxRect(rect.xMin, rect.yMin + tailHeight, rect.xMax, rect.yMax);
            if (body.width <= 2f || body.height <= 2f) return;
            var rounding = Mathf.Min(radius, Mathf.Min(body.width, body.height) * .5f);
            var border = Mathf.Min(stroke, Mathf.Min(body.width, body.height) * .25f);
            var halfTail = Mathf.Min(tailWidth * .5f, Mathf.Max(1f, body.width * .5f - rounding - border));
            var reach = Mathf.Max(0f, body.width * .5f - rounding - halfTail - border);
            var x = Mathf.Clamp(tailX, -reach, reach) + body.center.x;
            Contour(outer, body, rounding, halfTail, rect.yMin, x);
            var inset = Rect.MinMaxRect(body.xMin + border, body.yMin + border, body.xMax - border, body.yMax - border);
            Contour(inner, inset, Mathf.Max(0f, rounding - border), Mathf.Max(.1f, halfTail - border),
                Mathf.Min(body.yMin + border, rect.yMin + border * 2f), x);

            // 꼬리 바로 위의 내부 점에서 채워 오목한 접합부 밖으로 삼각형이 나오지 않는다.
            var count = inner.Count;
            mesh.AddVert(new Vector3(x, inset.center.y, 0f), color, Vector2.zero);
            for (var i = 0; i < count; i++) mesh.AddVert(inner[i], color, Vector2.zero);
            var borderColor = new Color(outlineColor.r, outlineColor.g, outlineColor.b, color.a);
            for (var i = 0; i < count; i++) mesh.AddVert(outer[i], borderColor, Vector2.zero);
            for (var i = 0; i < count; i++) mesh.AddVert(inner[i], borderColor, Vector2.zero);
            for (var i = 0; i < count; i++)
            {
                var next = (i + 1) % count;
                mesh.AddTriangle(0, i + 1, next + 1);
                var o = 1 + count; var n = 1 + count * 2;
                mesh.AddTriangle(o + i, o + next, n + next);
                mesh.AddTriangle(o + i, n + next, n + i);
            }
        }
    }
}
