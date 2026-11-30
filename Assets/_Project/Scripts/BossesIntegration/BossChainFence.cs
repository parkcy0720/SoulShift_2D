using System.Collections.Generic;
using SoulShift.Bosses;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Integration
{
    /// <summary>
    /// 창살 가두기(#353, 제안, 팀 합의 대기)의 울타리 오브젝트. 링 조각마다 Obstacle 레이어 BoxCollider2D(정적)와 LineRenderer 한 줄(임시 표현)을 둔다.
    /// Obstacle 레이어라서 육체는 막히고 영혼은 기존 규칙(PlayerCollisionByForm.soulPassLayers)대로 통과한다. 플레이어 코드는 건드리지 않는다.
    /// 일반 몹(Enemy 레이어)은 콜라이더의 excludeLayers로 울타리를 무시하고 안으로 들어올 수 있다(#626).
    /// 피해는 주지 않는다. Create로 만들고 Dispose로 지운다(BossChainVisual과 별개의 새 파일이다. 통합 때 합칠 수 있다).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossChainFence : MonoBehaviour
    {
        public const string ObjectName = "BossChainFence";
        public const string ObstacleLayerName = "Obstacle";
        public const string EnemyLayerName = "Enemy";

        private static readonly Color DefaultColor = new Color(0.62f, 0.64f, 0.7f, 1f);

        private Material material;

        public Vector2 Center { get; private set; }
        public float Radius { get; private set; }
        public int SegmentCount { get; private set; }

        public static BossChainFence Create(Scene scene, Vector2 center, float radius, float thickness, IReadOnlyList<BossFenceSegment> segments)
        {
            var root = new GameObject(ObjectName);
            if (scene.IsValid() && root.scene != scene)
            {
                SceneManager.MoveGameObjectToScene(root, scene);
            }

            root.transform.position = new Vector3(center.x, center.y, 0f);
            var fence = root.AddComponent<BossChainFence>();
            fence.Build(center, radius, thickness, segments);
            return fence;
        }

        private void Build(Vector2 center, float radius, float thickness, IReadOnlyList<BossFenceSegment> segments)
        {
            Center = center;
            Radius = radius;
            SegmentCount = segments.Count;
            int layer = LayerMask.NameToLayer(ObstacleLayerName);
            int enemyMask = LayerMask.GetMask(EnemyLayerName);
            var shader = Shader.Find("Sprites/Default");
            // 사슬 고리 이미지(#491)가 있으면 창살도 사슬 고리를 이어 붙여 그린다. 없으면 예전 회색 단색 선.
            var linkTexture = Resources.Load<Texture2D>(BossChainVisual.LinkTexturePath);
            var lineWidth = Mathf.Max(0.05f, thickness * 0.7f);
            if (shader != null)
            {
                material = new Material(shader) { name = "BossChainFenceMaterial" };
                if (linkTexture != null)
                {
                    material.mainTexture = linkTexture;
                }
            }

            bool textured = material != null && linkTexture != null;

            for (int i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                var child = new GameObject("FenceSegment" + i);
                child.layer = layer >= 0 ? layer : 0;
                var t = child.transform;
                t.SetParent(transform, false);
                t.position = new Vector3(segment.Center.x, segment.Center.y, 0f);
                t.rotation = Quaternion.Euler(0f, 0f, segment.RotationDegrees);

                var box = child.AddComponent<BoxCollider2D>();
                box.size = new Vector2(segment.Length, thickness);
                // #626: 일반 몹(Enemy 레이어)은 울타리를 지나 안으로 들어올 수 있다. 플레이어(육체)와 영혼의 통과 규칙은 그대로다.
                box.excludeLayers = enemyMask;

                var line = child.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 2;
                line.SetPosition(0, new Vector3(-segment.Length * 0.5f, 0f, 0f));
                line.SetPosition(1, new Vector3(segment.Length * 0.5f, 0f, 0f));
                line.startWidth = line.endWidth = lineWidth;
                line.numCapVertices = textured ? 0 : 3;
                line.alignment = LineAlignment.View;
                line.sortingOrder = 18;
                if (textured)
                {
                    line.textureMode = LineTextureMode.Tile;
                    // Sprites/Default는 material.mainTextureScale을 쓰지 않으므로 UV 배율은 LineRenderer에 직접 준다.
                    line.textureScale = new Vector2(BossChainVisual.TileScaleX(lineWidth, linkTexture), 1f);
                }
                line.startColor = line.endColor = textured ? Color.white : DefaultColor;
                if (material != null)
                {
                    line.sharedMaterial = material;
                }
            }
        }

        /// <summary>울타리를 즉시 지운다. 콜라이더가 같은 프레임에 남지 않게 먼저 끈다. null·이미 지운 것은 무시한다.</summary>
        public static void Dispose(BossChainFence fence)
        {
            if (fence == null)
            {
                return;
            }

            fence.gameObject.SetActive(false);
            Destroy(fence.gameObject);
        }

        private void OnDestroy()
        {
            if (material != null)
            {
                Destroy(material);
            }
        }
    }
}
