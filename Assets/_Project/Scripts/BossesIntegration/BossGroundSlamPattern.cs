using SoulShift.Bosses;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 패턴 — 내리찍기(#352, 제안, 팀 합의 대기). 예고가 시작될 때의 플레이어 위치에 원형 예고를 띄우고(위치는 고정, 따라가지 않는다),
    /// 예고가 끝나는 순간 그 원 안에 있는 육체에게 강한 피해 한 번과 기절을 준다. 판정은 그 한 번뿐이라 놓치면 다시 시도하지 않는다.
    /// 영혼·빙의 직후 무적이면 PlayerStateController.TakeDamage와 PlayerStatusEffects.ApplyStun이 둘 다 걸러 아무 일도 없다(예고·연출은 그대로).
    /// 기절은 PlayerStatusEffects.ApplyStun을 그대로 쓴다(플레이어 쪽 코드는 수정하지 않는다).
    /// 단계 계산은 BossGroundSlamSequence·BossGroundSlamMath(순수 C#)가 맡는다. 만든 객체(충격 표시)는 Cancel·Finished에서 지운다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 GroundSlam을 넣으면 쓰인다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossGroundSlamPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 후딜이 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("내리찍기 (임시값, TBD, #352)")]
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 이 동안 플레이어가 원 밖으로 피한다.")] private float telegraphSeconds = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("내리찍기 범위 반지름(유닛). 예고 원 = 판정 원.")] private float radius = 2.5f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 피해 배율(한 번)")] private float damageMultiplier = 1.5f;
        [SerializeField, Min(0f), Tooltip("기절 시간(초). 육체만 받는다.")] private float stunSeconds = 1f;
        [SerializeField, Min(0.01f), Tooltip("내리찍은 뒤 보스가 멈춰 있는 시간(초)")] private float recoverySeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("내리찍는 순간 범위를 보여 주는 시간(초). 0이면 표시하지 않는다.")] private float impactFlashSeconds = 0.25f;
        [SerializeField, Tooltip("원형 예고 프리팹. 비우면 컨트롤러의 원형 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private BossPatternController host;
        private BossGroundSlamSequence sequence;
        private Vector2 center;
        private bool aimed;
        private GameObject flash;
        private float flashRemaining;

        public BossPatternKind Kind => BossPatternKind.GroundSlam;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossSlamStep Step => sequence != null ? sequence.Step : BossSlamStep.Idle;

        /// <summary>이번 패턴에서 내리찍기 판정이 일어난 횟수(테스트·표시용). 패턴 하나에 최대 1이다.</summary>
        public int ImpactCount { get; private set; }

        /// <summary>마지막 내리찍기가 플레이어에게 피해를 입혔는가(영혼·범위 밖·무적이면 false, 테스트·표시용).</summary>
        public bool LastImpactHit { get; private set; }

        public Vector2 Center => center;
        public float Radius => radius;

        private BossGroundSlamSequence NewSequence() => new BossGroundSlamSequence(recoverySeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.Impact -= OnImpact;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.Impact += OnImpact;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            Aim();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 위치를 정한다.
            if (!aimed)
            {
                Aim();
            }

            ImpactCount = 0;
            LastImpactHit = false;
            host.Body.linearVelocity = Vector2.zero;
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            if (flash != null)
            {
                flashRemaining -= deltaTime;
                if (flashRemaining <= 0f)
                {
                    ClearFlash();
                }
            }
        }

        public void FixedTick()
        {
            // 내리찍는 동안 보스는 제자리에 있는다(추적은 패턴이 끝난 뒤 다시 켜진다).
            host.Body.linearVelocity = Vector2.zero;
        }

        public void Finished()
        {
            ResetState();
        }

        public void Cancel()
        {
            ResetState();
        }

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ClearFlash();
            aimed = false;
        }

        private void Aim()
        {
            aimed = true;
            host.Body.linearVelocity = Vector2.zero;
            var player = host.TargetPlayer;
            // 대상이 없으면 보스 앞(+X)이 아니라 보스 자리에 둔다(헛 타격). 예고 시작 시점에 위치를 고정한다.
            center = player != null ? (Vector2)player.transform.position : (Vector2)host.transform.position;
            ShowTelegraph();
        }

        private void OnImpact()
        {
            ImpactCount++;
            LastImpactHit = false;
            ShowFlash();
            BossAttackVfx.SlamImpactAt(center, host.gameObject, radius); // 타격 중심

            var player = host.TargetPlayer;
            if (player == null || !BossGroundSlamMath.IsInside(center, radius, player.transform.position))
            {
                return;
            }

            // 기절은 육체·무적 아님일 때만 들어간다(PlayerStatusEffects.CanReceive). 피해와 같은 조건이라 영혼은 둘 다 무시된다.
            var effects = player.GetComponentInParent<PlayerStatusEffects>();
            if (effects != null)
            {
                effects.ApplyStun(stunSeconds);
            }

            GameObject attacker = host.gameObject;
            LastImpactHit = player.TakeDamage(host.ScaledDamage(damageMultiplier), attacker);
            if (LastImpactHit)
            {
                SoulEnemySfx.PatternHit(BossPatternKind.GroundSlam);
            }
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        /// <summary>플레이어 위치에 원형 예고. 판정 반지름 = 예고 반지름.</summary>
        private void ShowTelegraph()
        {
            var scale = BossTelegraphScale.Area(radius);
            if (scale == Vector2.zero)
            {
                host.ClearTelegraph();
                return;
            }

            host.CreateTelegraph(ResolvePrefab(), center, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        /// <summary>내리찍는 순간 범위를 잠깐 보여 준다. 컨트롤러가 추적하므로 놓쳐도 패턴 종료·사망·새 런에서 지워진다.</summary>
        private void ShowFlash()
        {
            ClearFlash();
            var scale = BossTelegraphScale.Area(radius);
            if (impactFlashSeconds <= 0f || scale == Vector2.zero)
            {
                return;
            }

            flash = host.CreateExtraTelegraph(ResolvePrefab(), center, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
            flashRemaining = impactFlashSeconds;
        }

        private void ClearFlash()
        {
            if (flash != null && host != null)
            {
                host.RemoveExtraTelegraph(flash);
            }

            flash = null;
            flashRemaining = 0f;
        }

        private GameObject ResolvePrefab() => telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
    }
}
