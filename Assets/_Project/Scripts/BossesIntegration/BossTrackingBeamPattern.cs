using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 감찰관 패턴 — 추적 광선(#354, 제안, 팀 합의 대기). 얇은 조준선이 플레이어를 천천히 따라가다가(추적)
    /// 판정 폭으로 넓어지며 고정되고(고정) 직선 빔을 쏜다(발사). 발사 중에는 틱마다 빔 안의 플레이어에게 피해를 준다.
    /// 예고(추적·고정)와 판정(발사)이 모두 이 모듈의 실행 구간 안에서 일어난다: 컨트롤러는 예고 단계에서 Tick을 부르지 않으므로
    /// 스케줄러 예고 시간은 0으로 두고, 조준 추적은 Tick(일시정지·등장 연출·사망 게이트 통과 후)에서 한다.
    /// 즉 PatternStarted·PatternActivated는 추적 시작과 같은 시점에 함께 나온다(효과음 #372는 이 점을 감안해 연결).
    /// 영혼·무적은 PlayerStateController.TakeDamage가 맡으므로 영혼일 때도 예고·빔 연출은 그대로 진행되고 피해만 없다.
    /// 만든 예고는 컨트롤러의 추가 예고 목록이 추적·정리하고, Cancel에서도 이 모듈이 직접 지운다. 수치는 모두 임시값(TBD)이다.
    /// 단계·각도 계산은 BossTrackingBeamSequence(순수 C#)가 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossTrackingBeamPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 발사가 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("추적 광선 (임시값, TBD, #354)")]
        [SerializeField, Min(0f), Tooltip("조준선이 플레이어를 따라가는 시간(초)")] private float trackSeconds = 1.6f;
        [SerializeField, Min(0f), Tooltip("조준선이 고정된 채 판정 폭으로 넓어져 있는 시간(초). 이 동안은 방향이 바뀌지 않는다.")] private float lockSeconds = 0.5f;
        [SerializeField, Min(0.01f), Tooltip("빔이 나가 있는 시간(초)")] private float fireSeconds = 0.9f;
        [SerializeField, Min(0.01f), Tooltip("발사 중 피해 판정 간격(초). 발사 시작 순간 한 번, 이후 이 간격마다 한 번(발사 시간을 넘기지 않는다).")] private float tickIntervalSeconds = 0.3f;
        [SerializeField, Min(0f), Tooltip("조준선이 돌 수 있는 최대 각속도(도/초)")] private float turnSpeedDegrees = 90f;
        [SerializeField, Min(0.1f), Tooltip("빔 폭(유닛). 판정 폭 = 고정·발사 중 예고 폭")] private float beamWidth = 1.2f;
        [SerializeField, Min(0.5f), Tooltip("빔 최대 길이(유닛). 맵 경계 밖은 자른다.")] private float beamLength = 16f;
        [SerializeField, Range(0.05f, 1f), Tooltip("추적 중 조준선 폭 = 빔 폭 × 이 비율")] private float trackWidthRatio = 0.2f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 틱당 피해 배율. 발사 중 틱마다 최대 1회.")] private float damageMultiplierPerTick = 0.5f;
        [SerializeField, Tooltip("빔 예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 판정만 한다.")] private GameObject telegraphPrefab;

        private readonly List<Collider2D> overlaps = new List<Collider2D>(8);
        private readonly List<SpriteRenderer> telegraphRenderers = new List<SpriteRenderer>(4);
        private readonly List<Color> telegraphColors = new List<Color>(4);

        private BossPatternController host;
        private BossTrackingBeamSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private GameObject telegraph;
        private GameObject beamVfx;
        private GameObject lockVfx;
        private float beamLengthNow;

        public BossPatternKind Kind => BossPatternKind.TrackingBeam;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, 0f, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossBeamStep Step => sequence != null ? sequence.Step : BossBeamStep.Idle;

        /// <summary>지금 조준 각도(도, 테스트·표시용).</summary>
        public float AimDegrees => sequence != null ? sequence.AimDegrees : 0f;

        /// <summary>이번 패턴에서 판정한 틱 수(피해가 실제로 들어갔는지와 무관, 테스트·표시용).</summary>
        public int TicksFired { get; private set; }

        /// <summary>이번 패턴에서 플레이어가 빔 안에 있어 피해를 시도한 횟수(영혼·무적으로 무시돼도 센다, 테스트·표시용).</summary>
        public int TicksHit { get; private set; }

        public bool HasTelegraph => telegraph != null;

        private BossTrackingBeamSequence NewSequence() =>
            new BossTrackingBeamSequence(trackSeconds, lockSeconds, fireSeconds, tickIntervalSeconds, turnSpeedDegrees);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.StepStarted -= OnStepStarted;
                sequence.FireTick -= OnFireTick;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.StepStarted += OnStepStarted;
            sequence.FireTick += OnFireTick;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            // 예고 시간이 0이라 보통 오지 않는다. 설정이 바뀌어 와도 아무 것도 하지 않고 실행에서 시작한다.
        }

        public void BeginActive()
        {
            ResetState();
            TicksFired = 0;
            TicksHit = 0;
            host.Body.linearVelocity = Vector2.zero;
            sequence.Begin(BossBeamMath.AngleDegrees(host.DirectionToTarget()));
        }

        public void Tick(float deltaTime)
        {
            var targetDegrees = BossBeamMath.AngleDegrees(host.DirectionToTarget());
            sequence.Tick(deltaTime, targetDegrees);
            if (sequence.Step == BossBeamStep.Track)
            {
                UpdateTelegraph(trackWidthRatio * beamWidth);
            }
        }

        public void FixedTick()
        {
            // 빔을 쏘는 동안 보스는 제자리에 선다(추적이 꺼져 있어 속도는 0이다).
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

            RemoveTelegraph();
            RemoveBeamVfx();
            BossAttackVfx.Stop(lockVfx);
            lockVfx = null;
        }

        private void OnStepStarted(BossBeamStep step)
        {
            switch (step)
            {
                case BossBeamStep.Track:
                    CreateTelegraph();
                    UpdateTelegraph(trackWidthRatio * beamWidth);
                    break;
                case BossBeamStep.Lock:
                    beamLengthNow = 0f; // 고정된 방향으로 길이를 한 번 다시 구해 예고·판정이 같은 길이를 쓰게 한다.
                    UpdateTelegraph(beamWidth);
                    lockVfx = BossAttackVfx.TrackingLockAt(Origin, host.gameObject, beamWidth);
                    break;
                case BossBeamStep.Fire:
                    UpdateTelegraph(beamWidth);
                    SetTelegraphFiring(true);
                    ShowBeamVfx();
                    break;
                case BossBeamStep.Done:
                    RemoveTelegraph();
                    RemoveBeamVfx();
                    break;
            }
        }

        private void OnFireTick(int index)
        {
            TicksFired++;
            if (TryDamagePlayerInBeam())
            {
                TicksHit++;
            }
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        // ── 판정 ───────────────────────────────────────────────

        private Vector2 Origin => host.transform.position;

        /// <summary>빔(고정된 조준 방향·폭, 맵 경계에서 자른 길이) 안에 플레이어가 있으면 피해를 한 번 주고 true. 지속 판정은 틱마다 호출된다.</summary>
        private bool TryDamagePlayerInBeam()
        {
            var direction = BossBeamMath.Direction(sequence.AimDegrees);
            float length = CurrentLength(direction);
            if (length <= 0.01f)
            {
                return false;
            }

            var center = Origin + direction * (length * 0.5f);
            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            Physics2D.OverlapBox(center, new Vector2(length, beamWidth), sequence.AimDegrees, filter, overlaps);
            for (int i = 0; i < overlaps.Count; i++)
            {
                var player = overlaps[i] != null ? overlaps[i].GetComponentInParent<PlayerStateController>(true) : null;
                if (player == null)
                {
                    continue;
                }

                overlaps.Clear();
                // 영혼·무적으로 피해가 무시돼도 이 틱은 맞은 것으로 센다. 틱마다 한 번만 부른다.
                GameObject attacker = host.gameObject;
                if (player.TakeDamage(host.ScaledDamage(damageMultiplierPerTick), attacker))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.TrackingBeam); // 틱 피해: SoulEnemySfx가 간격을 제한한다
                }

                return true;
            }

            overlaps.Clear();
            return false;
        }

        private float CurrentLength(Vector2 direction)
        {
            ResolveMapBounds();
            // 고정 이후에는 길이를 다시 구하지 않는다: 예고와 판정이 같은 길이를 쓰게 한다.
            if (sequence.Step == BossBeamStep.Track || beamLengthNow <= 0f)
            {
                beamLengthNow = BossBeamMath.Length(mapBounds != null, mapBounds != null ? mapBounds.PlayableArea : default, Origin, direction, beamLength);
            }

            return beamLengthNow;
        }

        private void ResolveMapBounds()
        {
            if (mapBounds != null || mapBoundsSearched)
            {
                return;
            }

            mapBoundsSearched = true;
            mapBounds = FindFirstObjectByType<MapBounds>();
        }

        // ── 예고 표시 ──────────────────────────────────────────

        private void CreateTelegraph()
        {
            RemoveTelegraph();
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.ChargeTelegraphPrefab;
            telegraph = host.CreateExtraTelegraph(prefab, Origin, Quaternion.identity, Vector3.one);
            telegraphRenderers.Clear();
            telegraphColors.Clear();
            if (telegraph != null)
            {
                // 기본 예고 프리팹(Telegraph_Charge)의 Visual Animator는 SpriteRenderer.color.a를 매 프레임 덮어써(0.35~0.8) 발사 알파가 사라진다(#517).
                // 이 모듈이 만든 인스턴스에서만 Animator를 끄고 알파를 직접 정한다(공유 프리팹·다른 패턴은 그대로).
                foreach (var animator in telegraph.GetComponentsInChildren<Animator>(true))
                {
                    animator.enabled = false;
                }

                telegraph.GetComponentsInChildren(true, telegraphRenderers);
                for (int i = 0; i < telegraphRenderers.Count; i++)
                {
                    telegraphColors.Add(telegraphRenderers[i].color);
                }
            }

            beamLengthNow = 0f;
        }

        private void UpdateTelegraph(float width)
        {
            var direction = BossBeamMath.Direction(sequence.AimDegrees);
            float length = CurrentLength(direction);
            if (telegraph == null)
            {
                return;
            }

            var scale = BossTelegraphScale.Charge(width, length);
            if (scale == Vector2.zero)
            {
                telegraph.SetActive(false);
                return;
            }

            telegraph.SetActive(true);
            telegraph.transform.SetPositionAndRotation(Origin + direction * (length * 0.5f),
                Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction)));
            telegraph.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        }

        private void SetTelegraphFiring(bool firing)
        {
            for (int i = 0; i < telegraphRenderers.Count && i < telegraphColors.Count; i++)
            {
                if (telegraphRenderers[i] == null)
                {
                    continue;
                }

                var original = telegraphColors[i];
                telegraphRenderers[i].color = firing ? new Color(1f, 0.25f, 0.25f, Mathf.Max(original.a, 0.85f)) : original;
            }
        }

        // 실제 발사 구간의 빔 그림(발사구·몸통·착탄). 판정과 길이는 위 CurrentLength를 그대로 쓴다. 표시만 한다.
        private void ShowBeamVfx()
        {
            RemoveBeamVfx();
            var direction = BossBeamMath.Direction(sequence.AimDegrees);
            beamVfx = BossAttackVfx.TrackingBeamBegin(host.gameObject, Origin, direction, CurrentLength(direction), beamWidth);
        }

        private void RemoveBeamVfx()
        {
            BossAttackVfx.Stop(beamVfx);
            beamVfx = null;
        }

        private void RemoveTelegraph()
        {
            if (telegraph != null && host != null)
            {
                host.RemoveExtraTelegraph(telegraph);
            }

            telegraph = null;
            telegraphRenderers.Clear();
            telegraphColors.Clear();
        }
    }
}
