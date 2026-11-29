using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스가 앞을 가로막는 일반 몹을 옆으로 밀어내며 지나가게 한다(#626, 제안, 팀 합의 대기). 보스에만 붙는다.
    /// 몹 무리가 보스를 막아 세우지 않도록, 보스가 움직이는 방향 앞쪽·옆쪽에 겹친 살아 있는 일반 몹(Enemy 레이어, 보스 아님)의
    /// Rigidbody2D 속도에 보스 진행 방향의 옆쪽 속도를 더한다. 위치를 직접 옮기지 않고 속도만 바꾸므로 벽·소품·맵 경계 충돌은 물리가 그대로 처리한다.
    /// 몹의 최종 속력은 maxMobSpeed로 제한해 튕겨 나가지 않게 한다. 보스끼리·플레이어·시체는 밀지 않는다.
    /// 보스 쪽 길 찾기(BossObstacleSteering, #583)와 소품·벽 회피는 건드리지 않는다. 몹 쪽 이동·충돌 코드도 바꾸지 않는다.
    /// BossPatternController가 Awake에서 없으면 기본값으로 붙인다(프리팹 수정 없음). 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DefaultExecutionOrder(110)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class BossMobShove : MonoBehaviour
    {
        public const string EnemyLayerName = "Enemy";
        private const int MaxOverlaps = 48;

        [Header("몹 밀치기 (임시값, TBD, #626)")]
        [SerializeField, Tooltip("끄면 몹을 밀지 않는다.")] private bool shoveEnabled = true;
        [SerializeField, Min(0f), Tooltip("보스 몸 앞·옆으로 이만큼(월드 유닛) 더 넓게 몹을 찾는다.")] private float reach = 0.8f;
        [SerializeField, Min(0f), Tooltip("몹에 더하는 옆쪽 속도(유닛/초).")] private float shoveSpeed = 6f;
        [SerializeField, Min(0f), Tooltip("밀린 몹의 최대 속력(유닛/초). 튕겨 나가는 것을 막는다.")] private float maxMobSpeed = 7f;
        [SerializeField, Min(0f), Tooltip("보스가 이 속력보다 느리면(멈춤·공격 중) 밀지 않는다.")] private float minBossSpeed = 0.3f;

        private readonly Collider2D[] overlaps = new Collider2D[MaxOverlaps];
        private Rigidbody2D body;
        private Collider2D bossCollider;
        private EnemyLifecycle2D lifecycle;
        private EnemyStatusEffects statusEffects;
        private BossEntrance entrance;
        private ContactFilter2D filter;

        /// <summary>지금까지 밀어낸 횟수(몹 한 마리·한 칸 단위, 시험용).</summary>
        public int ShovesApplied { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            bossCollider = GetComponent<Collider2D>();
            lifecycle = GetComponent<EnemyLifecycle2D>();
            statusEffects = GetComponent<EnemyStatusEffects>();
            entrance = GetComponent<BossEntrance>();
            filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = LayerMask.GetMask(EnemyLayerName) };
        }

        private void FixedUpdate()
        {
            if (!shoveEnabled || !CanShove()) return;

            var velocity = body.linearVelocity;
            if (velocity.sqrMagnitude < minBossSpeed * minBossSpeed) return;

            var heading = velocity.normalized;
            var bounds = bossCollider.bounds;
            var extent = Mathf.Max(bounds.extents.x, bounds.extents.y);
            var center = (Vector2)bounds.center;
            var count = Physics2D.OverlapCircle(center + heading * (extent * 0.5f), extent + reach, filter, overlaps);
            for (var i = 0; i < count; i++)
            {
                var other = overlaps[i];
                overlaps[i] = null;
                if (other == null) continue;
                var mobBody = other.attachedRigidbody;
                if (!IsShovable(mobBody)) continue;

                var offset = mobBody.position - center;
                if (Vector2.Dot(offset, heading) < -extent * 0.5f) continue; // 이미 지나친(뒤쪽) 몹은 밀지 않는다.

                var cross = heading.x * offset.y - heading.y * offset.x;
                var side = Mathf.Abs(cross) > 0.05f ? Mathf.Sign(cross) : ((mobBody.GetInstanceID() & 1) == 0 ? 1f : -1f);
                var sideways = new Vector2(-heading.y, heading.x) * side;
                var direction = (sideways + heading * 0.35f).normalized;
                mobBody.linearVelocity = Vector2.ClampMagnitude(mobBody.linearVelocity + direction * shoveSpeed, maxMobSpeed);
                ShovesApplied++;
            }
        }

        // 살아 있고 얼지 않은 일반 몹만 민다. 보스(BossPatternController)·플레이어·시체·고정 몸체·얼린 몹은 제외한다.
        private bool IsShovable(Rigidbody2D mobBody)
        {
            if (mobBody == null || mobBody == body || mobBody.bodyType != RigidbodyType2D.Dynamic) return false;
            var health = mobBody.GetComponent<EnemyHealth>();
            if (health == null || !health.IsAlive) return false;
            if (mobBody.GetComponent<BossPatternController>() != null) return false;
            // 얼린 몹은 밀리지 않는다(얼림 규칙: 얼어 있는 동안 넉백도 0).
            var mobStatus = mobBody.GetComponent<EnemyStatusEffects>();
            return mobStatus == null || !mobStatus.IsFrozen;
        }

        private bool CanShove()
        {
            if (body == null || bossCollider == null || Time.timeScale <= 0f || PlayerPauseRule.IsGamePaused()) return false;
            if (lifecycle == null || lifecycle.Health == null || !lifecycle.Health.IsAlive) return false;
            if (statusEffects != null && statusEffects.IsActionBlocked) return false;
            return entrance == null || !entrance.IsPlaying;
        }
    }
}
