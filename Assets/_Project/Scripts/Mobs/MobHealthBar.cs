using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Mobs
{
    /// <summary>
    /// 적 머리 위에 작은 초록 체력바를 그린다. EnemyHealth 값을 읽어서 표시만 하고 체력은 바꾸지 않는다.
    /// 스프라이트는 코드로 만들기 때문에 별도 아트·프리팹 에셋이 필요 없다.
    /// EnemyHealth에 HP 변경 이벤트가 없어 매 프레임 값을 읽는다(적 수가 많아지면 B와 이벤트 추가를 협의).
    /// 체력이 가득 찬 동안에는 숨기고, 피해를 입으면 보인다. 사망하면 숨긴다.
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    [DisallowMultipleComponent]
    public sealed class MobHealthBar : MonoBehaviour
    {
        private const string RootName = "HealthBar";
        private const string BossIdPrefix = "boss.";

        [Header("크기·위치")]
        [Tooltip("체력바 가로 길이(월드 단위). 32 PPU 기준 0.75는 24픽셀이다. 임시값.")]
        [SerializeField, Min(0.05f)] private float width = 0.75f;

        [Tooltip("체력바 세로 두께(월드 단위). 0.1은 약 3픽셀이다. 임시값.")]
        [SerializeField, Min(0.02f)] private float height = 0.1f;

        [Tooltip("스프라이트 윗면(투명 여백 포함)에서 체력바까지의 거리(월드 단위). 음수면 아래로 내려간다. 임시값.")]
        [SerializeField] private float offsetAboveSprite = -0.6f;

        [Header("색")]
        [SerializeField] private Color fillColor = new Color(0.2f, 0.85f, 0.25f, 1f);
        [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.6f);

        [Header("표시")]
        [Tooltip("켜면 체력이 가득 차 있어도 항상 보인다. 끄면 피해를 입은 뒤부터 보인다.")]
        [SerializeField] private bool showWhenFull;

        private static Sprite centerSprite;
        private static Sprite leftSprite;

        private EnemyHealth health;
        private SpriteRenderer ownerRenderer;
        private Transform root;
        private Transform fill;
        private SpriteRenderer fillRenderer;
        private SpriteRenderer backgroundRenderer;

        private void Awake()
        {
            health = GetComponent<EnemyHealth>();
            ownerRenderer = GetComponentInChildren<SpriteRenderer>();
            Build();
        }

        private void LateUpdate()
        {
            if (health == null || root == null)
            {
                return;
            }

            var maxHealth = health.MaxHealth;
            var visible = health.IsAlive && maxHealth > 0f && !IsHiddenBoss();
            var ratio = visible ? Mathf.Clamp01(health.CurrentHealth / maxHealth) : 0f;
            if (visible && !showWhenFull && ratio >= 1f)
            {
                visible = false;
            }

            if (root.gameObject.activeSelf != visible)
            {
                root.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            UpdatePosition();
            fill.localScale = new Vector3(width * ratio, height, 1f);
        }

        // 보스는 중앙 보스 체력바(BossHealthHUD)만 쓰므로 머리 위 체력바를 항상 숨긴다(#647).
        private bool IsHiddenBoss()
        {
            return health.Definition != null && IsBossId(health.Definition.Id);
        }

        /// <summary>EnemyDefinition.Id가 보스("boss."로 시작)인지 판정한다.</summary>
        public static bool IsBossId(string id)
        {
            return !string.IsNullOrEmpty(id)
                   && id.StartsWith(BossIdPrefix, System.StringComparison.Ordinal);
        }

        private void UpdatePosition()
        {
            var top = ownerRenderer != null ? ownerRenderer.bounds.max.y : transform.position.y;
            root.position = new Vector3(transform.position.x, top + offsetAboveSprite + height * 0.5f, transform.position.z);
            root.rotation = Quaternion.identity;

            // 적이 좌우 반전(scale.x 음수)돼도 체력바가 뒤집혀 오른쪽에서 줄어들지 않게 한다.
            var parentScale = transform.lossyScale;
            root.localScale = new Vector3(
                parentScale.x == 0f ? 1f : 1f / parentScale.x,
                parentScale.y == 0f ? 1f : 1f / parentScale.y,
                1f);
        }

        private void Build()
        {
            var existing = transform.Find(RootName);
            if (existing != null)
            {
                Destroy(existing.gameObject);
            }

            var rootObject = new GameObject(RootName);
            root = rootObject.transform;
            root.SetParent(transform, false);

            var sprite = GetWhiteSprite();
            var sortingLayerId = ownerRenderer != null ? ownerRenderer.sortingLayerID : 0;
            var sortingOrder = ownerRenderer != null ? ownerRenderer.sortingOrder + 10 : 10;

            var background = new GameObject("Background");
            background.transform.SetParent(root, false);
            background.transform.localScale = new Vector3(width, height, 1f);
            backgroundRenderer = background.AddComponent<SpriteRenderer>();
            backgroundRenderer.sprite = sprite;
            backgroundRenderer.color = backgroundColor;
            backgroundRenderer.sortingLayerID = sortingLayerId;
            backgroundRenderer.sortingOrder = sortingOrder;

            // 피벗이 왼쪽 끝인 스프라이트라 scale.x만 줄이면 왼쪽에서 오른쪽으로 줄어든다.
            var fillObject = new GameObject("Fill");
            fill = fillObject.transform;
            fill.SetParent(root, false);
            fill.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
            fill.localScale = new Vector3(width, height, 1f);
            fillRenderer = fillObject.AddComponent<SpriteRenderer>();
            fillRenderer.sprite = GetLeftPivotSprite();
            fillRenderer.color = fillColor;
            fillRenderer.sortingLayerID = sortingLayerId;
            fillRenderer.sortingOrder = sortingOrder + 1;

            rootObject.SetActive(false);
        }

        private static Sprite GetWhiteSprite()
        {
            if (centerSprite == null)
            {
                centerSprite = CreateWhiteSprite(new Vector2(0.5f, 0.5f));
            }

            return centerSprite;
        }

        private static Sprite GetLeftPivotSprite()
        {
            if (leftSprite == null)
            {
                leftSprite = CreateWhiteSprite(new Vector2(0f, 0.5f));
            }

            return leftSprite;
        }

        private static Sprite CreateWhiteSprite(Vector2 pivot)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), pivot, 1f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private void OnValidate()
        {
            if (!Application.isPlaying || root == null)
            {
                return;
            }

            backgroundRenderer.color = backgroundColor;
            fillRenderer.color = fillColor;
        }
    }
}
