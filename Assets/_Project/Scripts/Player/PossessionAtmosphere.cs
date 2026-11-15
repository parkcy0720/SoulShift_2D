using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>월드만 덮는 투명 화면 판. HUD 앞에는 그리지 않는다.</summary>
    internal sealed class PossessionAtmosphere
    {
        private static readonly int FocusId = Shader.PropertyToID("_Focus");
        private static readonly int TargetId = Shader.PropertyToID("_Target");
        private static readonly int ScreenId = Shader.PropertyToID("_ScreenShape");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private readonly Transform owner;
        private readonly Shader shader;
        private Camera camera;
        private Material material;
        private SpriteRenderer overlay;
        private Sprite quad;

        internal PossessionAtmosphere(Transform owner, Shader shader)
        {
            this.owner = owner;
            this.shader = shader;
        }

        internal void Render(Vector3 focus, Vector3 target, float radius, float dim, float glow, float impactTime)
        {
            if (shader == null) return;
            if (camera == null || !camera.isActiveAndEnabled) camera = Camera.main;
            if (camera == null || !camera.orthographic) { Hide(); return; }
            if (overlay == null)
            {
                var child = new GameObject("PossessionAtmosphere");
                child.transform.SetParent(owner, false);
                child.layer = owner.gameObject.layer;
                overlay = child.AddComponent<SpriteRenderer>();
                var white = Texture2D.whiteTexture;
                quad = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height),
                    new Vector2(0.5f, 0.5f), white.width, 0, SpriteMeshType.FullRect);
                overlay.sprite = quad;
                overlay.sortingOrder = short.MaxValue;
                material = new Material(shader);
                overlay.sharedMaterial = material;
            }

            float screenHeight = camera.orthographicSize * 2f;
            float width = screenHeight * camera.aspect;
            float depth = camera.nearClipPlane + 0.1f;
            overlay.transform.SetPositionAndRotation(camera.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, depth)),
                camera.transform.rotation);
            var scale = owner.lossyScale;
            overlay.transform.localScale = new Vector3(width / scale.x,
                screenHeight / (scale.y * quad.bounds.size.y), 1f / scale.z);
            Vector2 focalUv = camera.WorldToViewportPoint(focus);
            Vector2 targetUv = camera.WorldToViewportPoint(target);
            material.SetVector(FocusId, new Vector4(focalUv.x, focalUv.y));
            material.SetVector(TargetId, new Vector4(targetUv.x, targetUv.y));
            material.SetVector(ScreenId, new Vector4(camera.aspect, radius / screenHeight));
            float impact = impactTime < 0f ? 0f : Mathf.Clamp01(1f - impactTime / 0.19f);
            material.SetVector(IntensityId, new Vector4(dim, glow, impact));
            overlay.enabled = true;
        }

        internal void Hide()
        {
            if (overlay != null) overlay.enabled = false;
        }

        internal void Dispose()
        {
            if (material != null) Object.Destroy(material);
            if (quad != null) Object.Destroy(quad);
        }
    }
}
