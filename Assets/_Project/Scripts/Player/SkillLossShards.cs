using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace SoulShift.Player
{
    /// <summary>Uses the lost sprite's UVs so the glass pieces carry fragments of that icon.</summary>
    public sealed class SkillLossShards : UnityEngine.UI.Image
    {
        internal static readonly Vector2 Impact = new(0.43f, 0.55f);
        internal static readonly Vector2[] Rim =
        {
            new(0f, 0f), new(0f, 0.38f), new(0f, 1f), new(0.58f, 1f),
            new(1f, 1f), new(1f, 0.68f), new(1f, 0f), new(0.36f, 0f)
        };

        private float progress = -1f;

        internal void SetShatterProgress(float value)
        {
            progress = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            if (progress < 0f)
            {
                base.OnPopulateMesh(mesh);
                return;
            }

            mesh.Clear();
            if (progress >= 1f) return;

            var rect = GetPixelAdjustedRect();
            if (sprite != null && preserveAspect)
            {
                var scale = Mathf.Min(rect.width / sprite.rect.width, rect.height / sprite.rect.height);
                var size = sprite.rect.size * scale;
                rect = new Rect(rect.center - size * 0.5f, size);
            }

            var uv = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
            var tint = color;
            tint.a *= 1f - progress;
            for (var i = 0; i < Rim.Length; i++)
            {
                var next = Rim[(i + 1) % Rim.Length];
                var center = Rect.NormalizedToPoint(rect, (Impact + Rim[i] + next) / 3f);
                var outward = (center - Rect.NormalizedToPoint(rect, Impact)).normalized;
                var offset = (outward * progress * 0.95f + Vector2.down * progress * progress * 1.4f)
                             * rect.height;
                var spin = Quaternion.Euler(0f, 0f, progress * (i % 2 == 0 ? 90f : -75f));
                var first = mesh.currentVertCount;
                AddVertex(Impact);
                AddVertex(Rim[i]);
                AddVertex(next);
                mesh.AddTriangle(first, first + 1, first + 2);

                void AddVertex(Vector2 point)
                {
                    var position = center + (Vector2)(spin * (Rect.NormalizedToPoint(rect, point) - center)) + offset;
                    var texturePoint = new Vector2(Mathf.Lerp(uv.x, uv.z, point.x), Mathf.Lerp(uv.y, uv.w, point.y));
                    mesh.AddVert(position, tint, texturePoint);
                }
            }
        }
    }
}
