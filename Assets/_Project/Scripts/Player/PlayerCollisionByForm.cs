using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 영혼은 장애물·적을 통과하고 육체는 모두에 막힌다(FR-P02·P03, #73).
    /// 플레이어 Collider2D의 Exclude Layers(충돌에서 제외할 레이어)를 형태에 따라 바꾼다.
    /// 맵 경계는 제외 목록에 넣지 않으므로 영혼도 통과하지 못한다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController), typeof(Collider2D))]
    [DisallowMultipleComponent]
    public sealed class PlayerCollisionByForm : MonoBehaviour
    {
        [Tooltip("영혼 상태에서 통과할 레이어. 기본은 Obstacle과 Enemy. MapBoundary는 넣지 않는다.")]
        [SerializeField] private LayerMask soulPassLayers;

        private PlayerStateController player;
        private Collider2D body;

        private void Reset()
        {
            soulPassLayers = LayerMask.GetMask("Obstacle", "Enemy");
        }

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            body = GetComponent<Collider2D>();
        }

        private void OnEnable()
        {
            player.FormChanged += Apply;
            Apply(player.Form);
        }

        private void OnDisable()
        {
            player.FormChanged -= Apply;
        }

        /// <summary>형태별 충돌 정책. 통과할 레이어를 돌려준다(육체는 없음).</summary>
        public LayerMask PassLayersFor(PlayerForm form) => form == PlayerForm.Soul ? soulPassLayers : (LayerMask)0;

        private void Apply(PlayerForm form)
        {
            body.excludeLayers = PassLayersFor(form);
        }
    }
}
