using System.Collections.Generic;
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

        // 스킬(그림자 질주 등)이 요청한 적 통과(#364). 요청이 모두 풀려도 적과 겹쳐 있으면 빠져나올 때까지 유지한다.
        private readonly HashSet<object> enemyPassRequests = new HashSet<object>();
        private bool waitingToLeaveEnemies;
        private readonly Collider2D[] overlapBuffer = new Collider2D[8];

        /// <summary>스킬 요청이나 겹침 대기로 적을 통과하는 중인지.</summary>
        public bool IsPassingEnemiesBySkill => enemyPassRequests.Count > 0 || waitingToLeaveEnemies;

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
            ClearSkillPass();
        }

        private void FixedUpdate()
        {
            if (!waitingToLeaveEnemies) return;
            if (!OverlapsEnemy()) { waitingToLeaveEnemies = false; Apply(player.Form); }
        }

        /// <summary>스킬이 적 통과를 요청한다. Obstacle·MapBoundary는 통과하지 않는다.</summary>
        public bool RequestEnemyPass(object source)
        {
            if (source == null) return false;
            enemyPassRequests.Add(source);
            waitingToLeaveEnemies = false;
            Apply(player.Form);
            return true;
        }

        /// <summary>적 통과 요청을 푼다. 적과 겹쳐 있으면 겹침이 사라질 때까지만 통과를 이어 간다.</summary>
        public void ReleaseEnemyPass(object source)
        {
            if (source == null || !enemyPassRequests.Remove(source)) return;
            if (enemyPassRequests.Count > 0) return;

            waitingToLeaveEnemies = OverlapsEnemy();
            Apply(player.Form);
        }

        /// <summary>모든 스킬 통과 요청을 즉시 해제한다. 재시작·비활성화에서 호출된다.</summary>
        public void ClearSkillPass()
        {
            enemyPassRequests.Clear();
            waitingToLeaveEnemies = false;
            if (body != null && player != null) Apply(player.Form);
        }

        private static int EnemyMask => LayerMask.GetMask("Enemy");

        private bool OverlapsEnemy()
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(EnemyMask);
            return body.Overlap(filter, overlapBuffer) > 0;
        }

        /// <summary>형태별 충돌 정책. 통과할 레이어를 돌려준다(육체는 없음).</summary>
        public LayerMask PassLayersFor(PlayerForm form) => form == PlayerForm.Soul ? soulPassLayers : (LayerMask)0;

        private void Apply(PlayerForm form)
        {
            LayerMask layers = PassLayersFor(form);
            if (IsPassingEnemiesBySkill) layers |= EnemyMask;
            body.excludeLayers = layers;
        }
    }
}
