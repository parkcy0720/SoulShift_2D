using SoulShift.Bosses;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 감찰관 패턴 — 유도탄 살포(#357, 제안, 팀 합의 대기). 보스 둘레에 짧은 예고(원)를 띄운 뒤 플레이어 쪽을 향한 부채꼴로
    /// 유도탄 여러 발을 한꺼번에 쏜다. 탄은 플레이어를 느리게 쫓고(초당 최대 회전각 제한) 수명이 끝나거나 맵 경계에 닿으면 사라지며 장애물은 통과한다(확정 규칙).
    /// 영혼일 때도 탄은 계속 따라오고 피해만 TakeDamage에서 무시된다. 탄 생성·정리는 공용 BossProjectileLauncher(#355와 공유)가 맡는다:
    /// 취소(보스 사망·새 런·게임 오버·비활성)에서는 날아가는 탄도 즉시 지우고, 정상 종료에서는 수명까지 남는다.
    /// 예고(충전)와 발사가 모두 이 모듈의 실행 구간 안에서 센다(컨트롤러가 예고 단계에서 Tick을 부르지 않으므로 스케줄러 예고 시간은 0, #354와 같은 이유).
    /// 시간 흐름은 BossEyeSequence(충전 → 발사 1회 → 잠깐 남음)를 그대로 쓴다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    [RequireComponent(typeof(BossProjectileLauncher))]
    public sealed class BossHomingBarragePattern : MonoBehaviour, IBossPatternModule
    {
        private const float ActiveGuardSeconds = 0.5f;

        [Header("유도탄 살포 (임시값, TBD, #357)")]
        [SerializeField, Range(1, 12), Tooltip("한 번에 쏘는 유도탄 수")] private int shotCount = 4;
        [SerializeField, Min(0f), Tooltip("부채꼴 전체 각도(도). 플레이어 방향이 가운데.")] private float spreadDegrees = 90f;
        [SerializeField, Min(0.01f), Tooltip("발사 전 예고 시간(초)")] private float windupSeconds = 0.8f;
        [SerializeField, Min(0f), Tooltip("발사 뒤 패턴이 끝나기까지 남는 시간(초)")] private float lingerSeconds = 0.5f;
        [SerializeField, Min(0.01f), Tooltip("탄 속도(유닛/초)")] private float shotSpeed = 3.5f;
        [SerializeField, Min(0.01f), Tooltip("탄 수명(초)")] private float shotLifetime = 4f;
        [SerializeField, Min(0f), Tooltip("탄이 목표 쪽으로 돌 수 있는 최대 각속도(도/초)")] private float turnSpeedDegrees = 60f;
        [SerializeField, Min(0.01f), Tooltip("탄 판정 반지름(유닛)")] private float shotHitRadius = 0.3f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 탄 피해 배율(탄 하나당 최대 1회)")] private float damageMultiplier = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("예고 원 반지름(유닛)")] private float telegraphRadius = 1.5f;
        [SerializeField, Tooltip("예고 프리팹(Telegraph_Area). 비우면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private BossPatternController host;
        private BossProjectileLauncher launcher;
        private EnemyLifecycle2D lifecycle;
        private BossEyeSequence sequence;
        private GameObject telegraph;

        public BossPatternKind Kind => BossPatternKind.HomingBarrage;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, 0f, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossEyeStep Step => sequence != null ? sequence.Step : BossEyeStep.Idle;

        /// <summary>이번 패턴에서 쏜 탄 수(테스트·표시용).</summary>
        public int ShotsFired { get; private set; }

        public bool HasTelegraph => telegraph != null;

        private BossEyeSequence NewSequence() => new BossEyeSequence(1, windupSeconds, 1f, lingerSeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            launcher = GetComponent<BossProjectileLauncher>();
            lifecycle = GetComponent<EnemyLifecycle2D>();
            if (sequence != null)
            {
                sequence.ChargeStarted -= OnWindupStarted;
                sequence.VolleyFired -= OnFire;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.ChargeStarted += OnWindupStarted;
            sequence.VolleyFired += OnFire;
            sequence.Completed += OnCompleted;
            ResetState(true);
        }

        public void BeginTelegraph()
        {
            // 예고 시간이 0이라 보통 오지 않는다.
        }

        public void BeginActive()
        {
            // 새 패턴 시작은 이전 패턴이 남긴 탄을 지우지 않는다(탄은 수명·취소로만 사라진다).
            ResetState(false);
            ShotsFired = 0;
            host.Body.linearVelocity = Vector2.zero;
            sequence.Begin();
        }

        public void Tick(float deltaTime) => sequence.Tick(deltaTime);

        public void FixedTick()
        {
            // 쏘는 동안 보스는 제자리에 선다(추적이 꺼져 있어 속도는 0이다).
        }

        public void Finished() => ResetState(false);

        public void Cancel() => ResetState(true);

        private void ResetState(bool clearShots)
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            RemoveTelegraph();
            if (clearShots && launcher != null)
            {
                launcher.ClearAll();
            }
        }

        private Transform Target => lifecycle != null && lifecycle.Brain != null ? lifecycle.Brain.Target : null;

        private void OnWindupStarted(int _)
        {
            RemoveTelegraph();
            var scale = BossTelegraphScale.Area(telegraphRadius);
            if (scale != Vector2.zero)
            {
                telegraph = host.CreateAttachedExtraTelegraph(telegraphPrefab, host.transform.position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
            }
        }

        private void OnFire(int _)
        {
            RemoveTelegraph();
            var origin = (Vector2)host.transform.position;
            var target = Target;
            var toTarget = host.DirectionToTarget();
            float damage = host.ScaledDamage(damageMultiplier);
            var angles = BossHomingMath.FanAngles(shotCount, spreadDegrees, BossBeamMath.AngleDegrees(toTarget));
            for (int i = 0; i < angles.Count; i++)
            {
                if (launcher != null && launcher.FireHoming(origin, BossBeamMath.Direction(angles[i]), shotSpeed, shotLifetime, shotHitRadius,
                        damage, turnSpeedDegrees, target, host.transform))
                {
                    ShotsFired++;
                }
            }
        }

        private void OnCompleted()
        {
            RemoveTelegraph();
            host.EndPattern();
        }

        private void RemoveTelegraph()
        {
            if (telegraph != null && host != null)
            {
                host.RemoveExtraTelegraph(telegraph);
            }

            telegraph = null;
        }
    }
}
