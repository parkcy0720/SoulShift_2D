using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>실제 E 키 선택 대상인 시체에 실루엣 외곽선을 표시한다.</summary>
    [DefaultExecutionOrder(11010)]
    [DisallowMultipleComponent]
    public sealed class CorpsePossessionHighlight : MonoBehaviour
    {
        private const string MaterialPath = "CorpseOutline/CorpsePossessionSilhouette";

        [SerializeField] private Material outlineMaterial;
        [SerializeField] private Color outlineColor = new Color(0.35f, 0.9f, 1f, 1f);
        [SerializeField, Range(0.5f, 3f)] private float outlinePixels = 1f;

        private static readonly Vector2[] Offsets =
        {
            new Vector2(-1, -1), new Vector2(0, -1), new Vector2(1, -1),
            new Vector2(-1, 0), new Vector2(1, 0),
            new Vector2(-1, 1), new Vector2(0, 1), new Vector2(1, 1)
        };

        private readonly SpriteRenderer[] outlines = new SpriteRenderer[8];
        private PossessionSystem possession;
        private PlayerStateController player;
        private Component selectedCorpse;
        private SpriteRenderer source;
        private GameObject outlineRoot;

        private void Awake()
        {
            possession = GetComponent<PossessionSystem>();
            player = GetComponent<PlayerStateController>();
            if (outlineMaterial == null)
                outlineMaterial = Resources.Load<Material>(MaterialPath);
        }

        private void LateUpdate()
        {
            if (possession == null || !possession.enabled || player == null
                || player.IsGameOverRequested || PlayerPauseRule.IsPlayerControlLocked()
                || outlineMaterial == null || outlinePixels <= 0f)
            {
                Hide();
                return;
            }

            // E 키와 같은 판정으로 시체(빙의)나 열 수 있는 상자 중 실제로 실행될 대상을 고른다.
            var target = possession.FindInteractionTarget();
            if (target == null)
            {
                Hide();
                return;
            }

            if (selectedCorpse != target || !CanDraw(source))
            {
                selectedCorpse = target;
                source = FindSource(target);
            }

            if (!CanDraw(source))
            {
                Hide();
                return;
            }

            EnsureRenderers();
            // 시체 Visual의 실제 크기·회전·부모 변환을 그대로 따른다.
            outlineRoot.transform.SetParent(source.transform, false);
            outlineRoot.transform.localPosition = Vector3.zero;
            outlineRoot.transform.localRotation = Quaternion.identity;
            outlineRoot.transform.localScale = Vector3.one;
            outlineRoot.SetActive(true);

            // 소멸 직전 깜빡임(#562)은 시체 그림에만 적용한다. 빙의 안내 외곽선은 계속 선명하게 보인다.
            var sourceColor = source.color;
            var enemyCorpse = selectedCorpse != null ? selectedCorpse.GetComponentInParent<SoulShift.Enemies.EnemyCorpse>() : null;
            if (enemyCorpse != null) sourceColor = enemyCorpse.WithoutBlink(sourceColor);
            var color = outlineColor;
            color.a *= sourceColor.a;
            var pixelSize = outlinePixels / source.sprite.pixelsPerUnit;
            for (int i = 0; i < outlines.Length; i++)
            {
                var renderer = outlines[i];
                renderer.sprite = source.sprite;
                renderer.sharedMaterial = outlineMaterial;
                renderer.color = color;
                renderer.flipX = source.flipX;
                renderer.flipY = source.flipY;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder - 1;
                renderer.maskInteraction = source.maskInteraction;
                renderer.transform.localPosition = (Vector3)(Offsets[i] * pixelSize);
            }
        }

        private SpriteRenderer FindSource(Component corpse)
        {
            var renderer = corpse.GetComponent<SpriteRenderer>();
            if (CanDraw(renderer)) return renderer;

            foreach (var candidate in corpse.GetComponentsInChildren<SpriteRenderer>())
            {
                if (outlineRoot != null && candidate.transform.IsChildOf(outlineRoot.transform))
                    continue;
                if (CanDraw(candidate)) return candidate;
            }
            return null;
        }

        private static bool CanDraw(SpriteRenderer renderer)
        {
            return renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy
                && renderer.sprite != null && renderer.color.a > 0f;
        }

        private void EnsureRenderers()
        {
            // 시체가 제거되면서 표시 자식도 함께 제거된 경우 다음 대상에 다시 만든다.
            if (outlineRoot != null) return;

            outlineRoot = new GameObject("PossessableCorpseOutline");
            outlineRoot.SetActive(false);
            for (int i = 0; i < outlines.Length; i++)
            {
                var child = new GameObject("Outline" + i);
                child.transform.SetParent(outlineRoot.transform, false);
                outlines[i] = child.AddComponent<SpriteRenderer>();
            }
        }

        private void Hide()
        {
            if (outlineRoot != null) outlineRoot.SetActive(false);
            selectedCorpse = null;
            source = null;
        }

        private void OnDisable()
        {
            Hide();
        }

        private void OnDestroy()
        {
            if (outlineRoot != null) Destroy(outlineRoot);
        }
    }
}
