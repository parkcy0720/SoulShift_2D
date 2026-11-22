using SoulShift.Bosses;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 패턴 — 이동 입력 반전(#555, AD-BS04·AD-Q25). 예고가 시작될 때의 플레이어 위치에 원형 예고를 띄우고(위치 고정, 따라가지 않는다),
    /// 예고가 끝나는 발동 순간 그 원 안에 있는 플레이어의 WASD 이동 입력을 3초 동안 뒤집는다(W↔S, A↔D). 범위 밖으로 피하면 맞지 않고, 한 번 놓치면 재시도하지 않는다.
    /// 육체·영혼 모두 대상이다(영혼의 일반 상태이상 면역과 무관한 별도 예외 — 피해·기절 경로를 거치지 않는다).
    /// 상태는 PlayerInputReversal(플레이어 오브젝트와 독립)에 있어 빙의·이탈·영혼 전환 후에도 남은 시간이 유지된다. 상점 쉴드 지속 중에는 적용되지 않는다.
    /// 재사용 최소 간격(기본 10초) 안이면 예고·적용 없이 바로 끝낸다(스케줄러는 고정 순서라 대개 간격이 저절로 넘지만 안전장치로 둔다).
    /// 피해는 없다. 단계 계산은 BossGroundSlamSequence를 재사용한다(발동 순간 판정 1회 → 짧은 후딜 → 종료).
    /// 효과음·연출은 A 소관이며 여기서는 기존 예고 프리팹과 시험 가능한 상태(<see cref="LastApplied"/>)만 둔다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 InputReversal을 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossInputReversalPattern : MonoBehaviour, IBossPatternModule
    {
        private const float ActiveGuardSeconds = 0.5f;

        [Header("이동 입력 반전 (임시값, TBD, #555 · AD-Q25)")]
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 위치를 고정한 뒤 이 동안 원 밖으로 피한다.")] private float telegraphSeconds = BossInputReversalPolicy.DefaultTelegraphSeconds;
        [SerializeField, Min(0.1f), Tooltip("범위 반지름(유닛). 예고 원 = 판정 원.")] private float radius = BossInputReversalPolicy.DefaultRadius;
        [SerializeField, Min(0.1f), Tooltip("이동 입력 반전 지속 시간(초). 빙의·이탈 후에도 남은 시간이 유지된다.")] private float reverseSeconds = BossInputReversalPolicy.DefaultReverseSeconds;
        [SerializeField, Min(0f), Tooltip("이 패턴의 최소 재사용 간격(초). 마지막 발동 뒤 이 시간이 지나기 전에는 쓰지 않는다.")] private float minReuseSeconds = BossInputReversalPolicy.DefaultMinReuseSeconds;
        [SerializeField, Min(0.01f), Tooltip("발동 뒤 보스가 멈춰 있는 시간(초)")] private float recoverySeconds = 0.3f;
        [SerializeField, Tooltip("원형 예고 프리팹. 비우면 컨트롤러의 원형 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private BossPatternController host;
        private BossGroundSlamSequence sequence;
        private Vector2 center;
        private bool aimed;
        private bool restricted;
        private float lastActivatedTime = float.NegativeInfinity;

        public BossPatternKind Kind => BossPatternKind.InputReversal;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>이번(또는 마지막) 발동 판정에서 반전이 실제로 걸렸는가(범위 밖·쉴드 차단이면 false, 테스트·표시용).</summary>
        public bool LastApplied { get; private set; }

        /// <summary>이번 패턴에서 판정이 일어난 횟수(패턴 하나에 최대 1, 테스트용).</summary>
        public int ImpactCount { get; private set; }

        /// <summary>재사용 제한 때문에 이번 차례를 건너뛰었는가(테스트·표시용).</summary>
        public bool WasSkippedByReuseLimit => restricted;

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
            if (!BossInputReversalPolicy.IsReuseReady(lastActivatedTime, Time.time, minReuseSeconds))
            {
                restricted = true; // 제한 중: 예고도 없이 지나간다
                host.Body.linearVelocity = Vector2.zero;
                return;
            }

            Aim();
        }

        public void BeginActive()
        {
            if (!restricted && !aimed && !BossInputReversalPolicy.IsReuseReady(lastActivatedTime, Time.time, minReuseSeconds))
            {
                restricted = true; // 예고 시간이 0이라 BeginTelegraph 없이 온 경우
            }

            ImpactCount = 0;
            LastApplied = false;
            host.Body.linearVelocity = Vector2.zero;
            if (restricted)
            {
                host.EndPattern();
                return;
            }

            if (!aimed) Aim();
            lastActivatedTime = Time.time;
            sequence.Begin();
        }

        public void Tick(float deltaTime) => sequence.Tick(deltaTime);

        public void FixedTick() => host.Body.linearVelocity = Vector2.zero;

        public void Finished() => ResetState();

        public void Cancel() => ResetState();

        private void ResetState()
        {
            if (sequence != null) sequence.Cancel();
            aimed = false;
            restricted = false;
        }

        private void Aim()
        {
            aimed = true;
            host.Body.linearVelocity = Vector2.zero;
            var player = host.TargetPlayer;
            // 대상이 없으면 보스 자리에 둔다(헛 타격). 예고 시작 시점에 위치를 고정한다.
            center = player != null ? (Vector2)player.transform.position : (Vector2)host.transform.position;
            ShowTelegraph();
        }

        private void OnImpact()
        {
            ImpactCount++;
            LastApplied = false;
            var player = host.TargetPlayer;
            if (player == null || !BossGroundSlamMath.IsInside(center, radius, player.transform.position)) return;

            // 영혼 면역 검사를 거치지 않는다(별도 예외). 쉴드 지속 중이면 TryApply가 거부한다.
            LastApplied = PlayerInputReversal.TryApply(reverseSeconds);
        }

        private void OnCompleted() => host.EndPattern();

        private void ShowTelegraph()
        {
            var scale = BossTelegraphScale.Area(radius);
            if (scale == Vector2.zero)
            {
                host.ClearTelegraph();
                return;
            }

            var prefab = telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
            host.CreateTelegraph(prefab, center, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }
    }
}
