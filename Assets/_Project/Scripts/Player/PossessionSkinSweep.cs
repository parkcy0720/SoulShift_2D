using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 50스택 스킨이 처음 드러날 때(#426) 바뀌기 직전 모습을 얼려 위에 얹고, 머리부터 발끝까지 그라데이션으로 지워 아래의 새 스킨이 드러나게 한다.
    /// 몸 렌더러는 건드리지 않고 자식 SpriteRenderer 하나만 만들었다 지운다. 셰이더를 못 찾으면 연출 없이 바로 바뀐다.
    /// 시간은 Time.deltaTime이라 일시정지 중에는 멈춘다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PossessionSkinSweep : MonoBehaviour
    {
        private const string ShaderResource = "PlayerSkinSweep";

        [SerializeField, Min(0.1f), Tooltip("머리에서 발끝까지 훑는 시간(초).")] private float duration = 1f;
        [SerializeField, Range(0.05f, 1f), Tooltip("지워지는 경계의 그라데이션 폭(캐릭터 키 대비 비율).")] private float softness = 0.35f;
        [SerializeField, Tooltip("경계를 따라 지나가는 빛 색.")] private Color glowColor = new Color(1f, 0.95f, 0.7f, 1f);
        [SerializeField, Range(0f, 1f)] private float glowStrength = 0.8f;

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int YMinId = Shader.PropertyToID("_YMin");
        private static readonly int YMaxId = Shader.PropertyToID("_YMax");

        private SpriteRenderer mainRenderer;
        private SpriteRenderer ghost;
        private Material material;
        private float age;

        public bool IsPlaying => ghost != null;

        private void Awake() => mainRenderer = GetComponent<SpriteRenderer>();

        /// <summary>바뀌기 직전 모습(oldSprite)을 얼려 위에 얹고 훑기를 시작한다. 이미 재생 중이면 처음부터 다시 한다.</summary>
        public void Play(Sprite oldSprite)
        {
            Clear();
            if (oldSprite == null || mainRenderer == null) return;

            var shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning($"{name}: 스킨 전환 셰이더('{ShaderResource}')를 쓸 수 없어 연출 없이 바로 바꿉니다.", this);
                return;
            }

            material = new Material(shader) { name = "PlayerSkinSweep (instance)", hideFlags = HideFlags.HideAndDontSave };
            material.SetColor("_GlowColor", glowColor);
            material.SetFloat("_GlowStrength", glowStrength);
            material.SetFloat("_Softness", softness);

            var go = new GameObject("SkinSweepGhost");
            go.transform.SetParent(transform, false);
            ghost = go.AddComponent<SpriteRenderer>();
            ghost.sprite = oldSprite;
            ghost.flipX = mainRenderer.flipX;
            ghost.flipY = mainRenderer.flipY;
            ghost.color = mainRenderer.color;
            ghost.sharedMaterial = material;
            ghost.sortingLayerID = mainRenderer.sortingLayerID;
            ghost.sortingOrder = mainRenderer.sortingOrder + 1;
            age = 0f;
            Apply(0f);
        }

        private void LateUpdate()
        {
            if (ghost == null) return;

            age += Time.deltaTime;
            float progress = Mathf.Clamp01(age / duration);
            if (progress >= 1f) { Clear(); return; }
            Apply(Mathf.SmoothStep(0f, 1f, progress));
        }

        private void Apply(float progress)
        {
            // 유령은 플레이어의 자식이라 이동·크기를 따라간다. 높이는 스프라이트 경계(월드)에서 매 프레임 구한다.
            var bounds = ghost.bounds;
            material.SetFloat(YMinId, bounds.min.y);
            material.SetFloat(YMaxId, bounds.max.y);
            material.SetFloat(ProgressId, progress);
        }

        /// <summary>재생 중인 훑기를 즉시 멈추고 얹어 둔 직전 모습을 지운다(새 판 시작 등).</summary>
        public void Cancel() => Clear();

        private void Clear()
        {
            if (ghost != null) Destroy(ghost.gameObject);
            if (material != null) Destroy(material);
            ghost = null;
            material = null;
        }

        private void OnDisable() => Clear();
    }
}
