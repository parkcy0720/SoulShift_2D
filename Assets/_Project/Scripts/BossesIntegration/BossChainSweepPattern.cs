using SoulShift.Bosses;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 패턴 — 사슬 회전(#351, 제안, 팀 합의 대기). 보스는 제자리에 서고, 보스 주위를 도는 사슬이 반경 안을 훑는다.
    /// 예고(스케줄러 예고 단계)에는 범위 원과 사슬이 시작할 위치가 보이고, 실행이 시작되면 사슬이 일정 각도만큼 돈다.
    /// 지속 판정은 틱 단위다: 매 프레임 사슬이 이전 각도에서 지금 각도까지 훑은 구간에 플레이어가 들었는지 보고(프레임이 길어도 건너뛰지 않는다),
    /// 피해가 들어가면 hitIntervalSeconds 동안 다시 맞지 않는다. 피해가 무시되면(영혼·무적) 간격을 걸지 않아 무적이 끝난 뒤 사슬이 닿는 다음 틱부터 맞는다(조사 문서 Q6 추천 그대로).
    /// 영혼은 TakeDamage가 걸러 피해가 없다(예고·사슬 표시는 그대로). 시간은 컨트롤러가 주는 deltaTime만 쓴다(scaled time).
    /// 각도·판정 계산은 BossChainSweepSequence·BossChainSweepMath(순수 C#)가, 사슬 그림은 BossChainVisual이 맡는다.
    /// 만든 객체(사슬 표시·범위 표시)는 Cancel·Finished에서 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 ChainSweep을 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossChainSweepPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 회전 끝이 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("사슬 회전 (임시값, TBD, #351)")]
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 범위와 사슬 시작 위치를 보여 준다.")] private float telegraphSeconds = 1f;
        [SerializeField, Min(0.5f), Tooltip("사슬 길이 = 판정 반경(유닛, 보스 중심 기준)")] private float length = 4.5f;
        [SerializeField, Min(0.05f), Tooltip("사슬 굵기의 절반(유닛). 판정 폭에 쓴다.")] private float halfWidth = 0.4f;
        [SerializeField, Min(1f), Tooltip("회전 속도(도/초)")] private float degreesPerSecond = 180f;
        [SerializeField, Min(1f), Tooltip("이번 패턴에서 도는 총 각도(도). 720 = 두 바퀴")] private float totalDegrees = 720f;
        [SerializeField, Tooltip("true면 시계 방향, false면 반시계 방향으로 돈다.")] private bool clockwise = true;
        [SerializeField, Tooltip("사슬이 시작하는 각도를 예고 시작 때 플레이어 방향에서 이만큼(도) 돌려 잡는다. 180이면 플레이어 반대편에서 출발한다.")] private float startOffsetDegrees = 180f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 피해 배율(맞을 때마다)")] private float damageMultiplier = 0.8f;
        [SerializeField, Min(0.05f), Tooltip("한 번 맞은 뒤 다시 맞을 때까지의 간격(초)")] private float hitIntervalSeconds = 0.5f;
        [SerializeField, Tooltip("원형 예고 프리팹(범위 표시). 비우면 컨트롤러의 원형 예고 프리팹을 쓴다. 둘 다 비면 범위 표시 없이 실행한다.")] private GameObject telegraphPrefab;

        [SerializeField, Min(0.1f), Tooltip("2026-11-22 사용자 승인 시험값: 회전 사슬 반경 배율. 기존 프리팹 수치에 곱하며 예고·판정·표현에 함께 적용한다.")] private float artRangeScale = 1.5f;
        private float EffectiveLength => length * Mathf.Max(.1f, artRangeScale);
        // IsSwept는 사슬 끝의 반폭까지 맞음을 판정하므로 예고도 같은 바깥 반경을 쓴다.
        private float WarningRadius => EffectiveLength + Mathf.Max(0f, halfWidth);

        private BossPatternController host;
        private BossChainSweepSequence sequence;
        private BossChainVisual chain;
        private GameObject rangeMarker;
        private float startAngle;
        private float hitCooldown;
        private bool aimed;
        private bool completed;

        public BossPatternKind Kind => BossPatternKind.ChainSweep;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence(0f).TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossSweepStep Step => sequence != null ? sequence.Step : BossSweepStep.Idle;

        /// <summary>이번 패턴에서 플레이어에게 피해가 들어간 횟수(테스트·표시용).</summary>
        public int HitCount { get; private set; }

        /// <summary>지금 사슬 각도(도, 테스트·표시용).</summary>
        public float CurrentAngle => sequence != null ? sequence.Angle : startAngle;

        public bool HasChainVisual => chain != null;

        public float Length => EffectiveLength;

        private float Speed => clockwise ? -Mathf.Abs(degreesPerSecond) : Mathf.Abs(degreesPerSecond);

        private BossChainSweepSequence NewSequence(float start) => new BossChainSweepSequence(start, totalDegrees, Speed);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            RebuildSequence(0f);
            ResetState();
        }

        public void BeginTelegraph()
        {
            Aim();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 시작 각도를 정한다.
            if (!aimed)
            {
                Aim();
            }

            HitCount = 0;
            hitCooldown = 0f;
            host.Body.linearVelocity = Vector2.zero;
            // 예고 표시는 실행과 함께 지워지므로 범위 표시는 여기서 다시 만든다(회전하는 동안 위험 범위를 계속 보여 준다).
            ShowRangeMarker();
            EnsureChain();
            sequence.Begin();
            UpdateChain();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            if (hitCooldown > 0f)
            {
                hitCooldown -= deltaTime;
            }

            UpdateChain();
            if (hitCooldown <= 0f)
            {
                TryHit();
            }

            // 마지막 구간까지 판정한 뒤에 끝낸다(끝나는 Tick의 구간을 놓치지 않는다).
            if (completed)
            {
                completed = false;
                host.EndPattern();
            }
        }

        public void FixedTick()
        {
            // 사슬이 도는 동안 보스는 제자리에 있는다(추적은 패턴이 끝난 뒤 다시 켜진다).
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

            ClearChain();
            ClearRangeMarker();
            aimed = false;
            completed = false;
            hitCooldown = 0f;
        }

        private void RebuildSequence(float start)
        {
            if (sequence != null)
            {
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence(start);
            sequence.Completed += OnCompleted;
        }

        /// <summary>예고 시작 시점의 플레이어 방향을 기준으로 시작 각도를 고정하고, 범위 원과 사슬 시작 위치를 보여 준다.</summary>
        private void Aim()
        {
            aimed = true;
            host.Body.linearVelocity = Vector2.zero;
            startAngle = BossChainSweepMath.AngleOf(host.DirectionToTarget()) + startOffsetDegrees;
            RebuildSequence(startAngle);
            ShowTelegraph();
            EnsureChain();
            UpdateChain();
        }

        private void ShowTelegraph()
        {
            var scale = BossTelegraphScale.Area(WarningRadius);
            if (scale == Vector2.zero)
            {
                host.ClearTelegraph();
                return;
            }

            host.CreateAttachedTelegraph(ResolvePrefab(), host.transform.position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        private void ShowRangeMarker()
        {
            ClearRangeMarker();
            var scale = BossTelegraphScale.Area(WarningRadius);
            if (scale == Vector2.zero)
            {
                return;
            }

            rangeMarker = host.CreateExtraTelegraph(ResolvePrefab(), host.transform.position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        private void ClearRangeMarker()
        {
            if (rangeMarker != null && host != null)
            {
                host.RemoveExtraTelegraph(rangeMarker);
            }

            rangeMarker = null;
        }

        private void EnsureChain()
        {
            if (chain == null)
            {
                chain = BossChainVisual.Create(host.gameObject.scene, halfWidth * 2f);
            }
        }

        private void UpdateChain()
        {
            if (chain == null)
            {
                return;
            }

            Vector2 origin = host.transform.position;
            chain.SetEndpoints(origin, origin + BossChainSweepMath.Direction(sequence.Angle) * EffectiveLength);
        }

        private void ClearChain()
        {
            BossChainVisual.Dispose(chain);
            chain = null;
        }

        /// <summary>이번 틱 구간(이전 각도 → 지금 각도)에 플레이어가 들었으면 피해를 준다. 피해가 들어갔을 때만 재피격 간격을 건다.</summary>
        private void TryHit()
        {
            if (sequence.Step == BossSweepStep.Idle)
            {
                return;
            }

            var player = host.TargetPlayer;
            if (player == null)
            {
                return;
            }

            Vector2 origin = host.transform.position;
            if (!BossChainSweepMath.IsSwept(origin, sequence.PreviousAngle, sequence.Angle, EffectiveLength, halfWidth, player.transform.position))
            {
                return;
            }

            GameObject attacker = host.gameObject;
            if (player.TakeDamage(host.ScaledDamage(damageMultiplier), attacker))
            {
                HitCount++;
                hitCooldown = hitIntervalSeconds;
                SoulEnemySfx.PatternHit(BossPatternKind.ChainSweep);
            }
        }

        private void OnCompleted()
        {
            completed = true;
        }

        private GameObject ResolvePrefab() => telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
    }
}
