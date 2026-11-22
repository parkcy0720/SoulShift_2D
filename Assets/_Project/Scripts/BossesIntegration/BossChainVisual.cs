using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 사슬 표현(#491). 두 점 사이를 LineRenderer Tile 모드로 사슬 고리 이미지(Resources/BossChainLink_v1)를 이어 붙여 그린다.
    /// 이미지를 못 찾으면 예전처럼 회색 단색 선(둥근 끝)으로 그린다.
    /// 사슬 회전(#351)이 쓰고, 사슬 당기기(#350, W2-2)도 같은 컴포넌트를 쓴다: Create로 만들고 SetEndpoints로 두 점을 갱신하고 Dispose로 지운다.
    /// 판정·피해는 모른다(표현만). 일시정지 중에는 호출하는 쪽이 갱신하지 않으므로 그대로 멈춰 보인다.
    /// 나중에 아트가 오면 이 컴포넌트의 그리기만 스프라이트로 바꾸면 되고 호출하는 패턴은 고치지 않아도 된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossChainVisual : MonoBehaviour
    {
        public const string ObjectName = "BossChainVisual";

        /// <summary>사슬 고리 한 칸 이미지(Resources). 가로 28x8px에 정면 고리와 옆면 고리가 한 쌍으로 들어 있어 이어 붙이면 사슬이 된다(#491).</summary>
        public const string LinkTexturePath = "BossChainLink_v1";
        public const string HookSpritePath = "BossChainHook_v2";

        // 이미지가 있으면 원래 색 그대로(흰색 곱), 없으면 예전 회색 선으로 그린다.
        private static readonly Color DefaultColor = Color.white;
        private static readonly Color FallbackColor = new Color(0.62f, 0.64f, 0.7f, 1f);

        private LineRenderer line;
        private Material material;
        private Texture2D linkTexture;
        private float width;
        [SerializeField, Min(1f), Tooltip("사슬 굵기 대비 끝 갈고리 길이. 사용자 가독성 피드백 반영 시험값.")]
        private float hookLengthScale = 3f;
        private SpriteRenderer hook;

        /// <summary>지금 화면에 보이는가.</summary>
        public bool IsVisible => line != null && line.enabled;

        public Vector2 From { get; private set; }
        public Vector2 To { get; private set; }

        /// <summary>
        /// 사슬 표현 하나를 만든다. scene을 주면 그 Scene으로 옮긴다(보스와 같은 Scene에 둬 Scene 전환 때 같이 정리되게).
        /// width는 선 굵기(월드 유닛), sortingOrder는 몸체보다 앞에 보이게 하는 값이다.
        /// </summary>
        public static BossChainVisual Create(Scene scene, float width = 0.3f, int sortingOrder = 20)
        {
            var go = new GameObject(ObjectName);
            if (scene.IsValid() && go.scene != scene)
            {
                SceneManager.MoveGameObjectToScene(go, scene);
            }

            var visual = go.AddComponent<BossChainVisual>();
            visual.Build(width, sortingOrder);
            return visual;
        }

        private void Build(float width, int sortingOrder)
        {
            line = gameObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.sortingOrder = sortingOrder;
            this.width = Mathf.Max(0.01f, width);
            line.startWidth = line.endWidth = this.width;
            linkTexture = Resources.Load<Texture2D>(LinkTexturePath);
            line.numCapVertices = linkTexture != null ? 0 : 4;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                material = new Material(shader) { name = "BossChainVisualMaterial" };
                if (linkTexture != null)
                {
                    material.mainTexture = linkTexture;
                    line.textureMode = LineTextureMode.Tile;
                    ApplyTileScale();
                }

                line.sharedMaterial = material;
            }

            SetColor(linkTexture != null ? DefaultColor : FallbackColor);
            var hookSprite = Resources.Load<Sprite>(HookSpritePath);
            if (hookSprite != null)
            {
                var tip = new GameObject("ChainHook");
                tip.transform.SetParent(transform, false);
                hook = tip.AddComponent<SpriteRenderer>();
                hook.sprite = hookSprite;
                hook.sharedMaterial = material;
                hook.sortingOrder = sortingOrder + 1;
                hook.enabled = false;
            }
        }

        /// <summary>
        /// 고리 한 쌍의 길이를 이미지 가로세로 비율에 맞춘다(선 굵기 x 비율). 굵기가 바뀌어도 고리가 늘어나거나 찌그러지지 않는다.
        /// Tile 모드는 월드 길이 1유닛당 이미지 한 장이라, 한 장의 길이의 역수를 UV 배율로 준다.
        /// Sprites/Default 셰이더는 material.mainTextureScale(_MainTex_ST)을 쓰지 않으므로 LineRenderer.textureScale로 준다.
        /// </summary>
        private void ApplyTileScale()
        {
            if (line == null || linkTexture == null)
            {
                return;
            }

            var distance = Vector3.Distance(line.GetPosition(0), line.GetPosition(1));
            var natural = TileScaleX(width, linkTexture);
            // 끝에서 고리가 반 토막 나지 않도록 전체 길이에 완전한 타일 수를 배치한다.
            var tiles = Mathf.Max(1, Mathf.RoundToInt(distance * natural));
            line.textureScale = new Vector2(distance > .001f ? tiles / distance : natural, 1f);
        }

        /// <summary>고리 한 장이 선 굵기에 맞는 가로세로 비율로 보이게 하는 UV 가로 배율. 굵기·이미지 크기로만 정해진다.</summary>
        internal static float TileScaleX(float lineWidth, Texture linkTexture)
        {
            float tileLength = lineWidth * linkTexture.width / Mathf.Max(1, linkTexture.height);
            return 1f / Mathf.Max(0.01f, tileLength);
        }

        public void SetColor(Color color)
        {
            if (line == null)
            {
                return;
            }

            line.startColor = line.endColor = color;
            if (hook != null) hook.color = color;
        }

        public void SetWidth(float width)
        {
            this.width = Mathf.Max(0.01f, width);
            if (line != null)
            {
                line.startWidth = line.endWidth = this.width;
                SetEndpoints(From, To);
            }
        }

        /// <summary>사슬의 두 끝을 월드 좌표로 정한다(from = 보스 쪽, to = 끝).</summary>
        public void SetEndpoints(Vector2 from, Vector2 to)
        {
            From = from;
            To = to;
            if (line == null)
            {
                return;
            }

            line.SetPosition(0, new Vector3(from.x, from.y, 0f));
            var delta = to - from;
            var distance = delta.magnitude;
            // 단조 갈고리의 왼쪽 연결 고리(x=셀의 약 16%)에서 사슬을 끝낸다.
            // 끝까지 선을 그리면 갈고리의 열린 안쪽을 사슬이 관통해 보인다.
            var bodyEnd = hook != null && distance > .01f
                ? to - delta / distance * HookSize(distance) * .84f : to;
            line.SetPosition(1, new Vector3(bodyEnd.x, bodyEnd.y, 0f));
            ApplyTileScale();
            UpdateHook();
        }

        private void UpdateHook()
        {
            if (hook == null || line == null) return;
            var delta = To - From;
            var distance = delta.magnitude;
            hook.enabled = line.enabled && distance > .01f;
            if (!hook.enabled) return;
            // 갈고리 그림 전체를 끝점 안쪽에 둔다. 피해·도달 거리 바깥으로 끝이 튀어나가지 않는다.
            var bounds = hook.sprite.bounds;
            var size = HookSize(distance);
            var scale = size / Mathf.Max(.01f, bounds.size.x);
            hook.transform.localScale = Vector3.one * scale;
            var direction = delta / distance;
            hook.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            hook.transform.position = (Vector3)(To - direction * size * .5f);
        }

        private float HookSize(float distance) => Mathf.Min(width * Mathf.Max(1f, hookLengthScale), distance);

        public void SetVisible(bool visible)
        {
            if (line != null)
            {
                line.enabled = visible;
                UpdateHook();
            }
        }

        /// <summary>
        /// 사슬을 지운다. Destroy는 프레임 끝에 일어나므로 같은 프레임에 겹쳐 보이지 않게 먼저 끈다. null·이미 지운 것은 무시한다.
        /// </summary>
        public static void Dispose(BossChainVisual visual)
        {
            if (visual == null)
            {
                return;
            }

            visual.gameObject.SetActive(false);
            Destroy(visual.gameObject);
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
