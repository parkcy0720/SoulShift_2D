using SoulShift.Bosses;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>흔들림 단계. 지속 시간은 요구사항 ST-12 초기 권장값 0.1·0.2·0.3·0.5초에 대응한다.</summary>
    public enum ShakeLevel { Light, Medium, Heavy, Boss }

    /// <summary>
    /// 피격·강한 피격·보스 공격·보스 처치에서 화면을 흔든다(FR-W04).
    /// 위치를 직접 바꾸지 않고 오프셋만 계산한다. CameraFollow2D가 추적 위치 위에 더하므로 추적 보간에 영향을 주지 않는다.
    /// 다른 담당 코드는 수정하지 않고 공개 이벤트만 구독한다. 단계별 세기와 기준은 TBD-12라 Inspector 값이다.
    /// </summary>
    // CameraFollow2D보다 먼저 오프셋을 계산해 같은 프레임에 반영되게 한다.
    [DisallowMultipleComponent, DefaultExecutionOrder(-50)]
    public sealed class CameraShake : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("연결할 카메라 추적. 비우면 같은 오브젝트에서 찾는다.")]
        [SerializeField] private CameraFollow2D follow;

        [Header("연결 (선택)")]
        [Tooltip("육체 HP가 줄 때 흔든다.")]
        [SerializeField] private PlayerStateController player;

        [Tooltip("보스 패턴 시작과 보스 처치에서 흔든다.")]
        [SerializeField] private BossDirector bossDirector;

        [Header("설정 (TBD-12 임시값)")]
        [Tooltip("끄면 흔들리지 않는다(설정 화면 연결용).")]
        [SerializeField] private bool shakeEnabled = true;

        [Tooltip("전체 세기 배율. 0이면 흔들리지 않는다.")]
        [SerializeField, Range(0f, 2f)] private float intensityScale = 1f;

        [Tooltip("단계별 지속 시간(초). 순서는 Light·Medium·Heavy·Boss.")]
        [SerializeField] private float[] durations = { 0.1f, 0.2f, 0.3f, 0.5f };

        [Tooltip("단계별 최대 이동 거리(월드 유닛, 32PPU라 0.0625 = 2픽셀). 순서는 Light·Medium·Heavy·Boss.")]
        [SerializeField] private float[] magnitudes = { 0.0625f, 0.09375f, 0.15625f, 0.25f };

        [Tooltip("한 번에 최대 HP의 이 비율 이상 잃으면 한 단계 강하게 흔든다.")]
        [SerializeField, Range(0f, 1f)] private float strongHitFraction = 0.2f;

        [Tooltip("켜면 패턴 종류별 강도 표(BossPatternShakeTable)를 따른다: 예고 시작은 큰 공격 4종만 약하게, 발동(PatternActivated)은 패턴별 단계. 끄면 예전처럼 모든 패턴의 예고 시작을 아래 단계로 흔든다.")]
        [SerializeField] private bool usePatternShakeTable = true;

        [Tooltip("보스 패턴 시작의 단계(강도 표를 끈 경우에만 쓴다).")]
        [SerializeField] private ShakeLevel bossPatternLevel = ShakeLevel.Heavy;

        [Tooltip("보스 처치의 단계.")]
        [SerializeField] private ShakeLevel bossDefeatLevel = ShakeLevel.Boss;

        private const float PixelsPerUnit = 32f;

        private readonly System.Collections.Generic.List<BossPatternController> patterns =
            new System.Collections.Generic.List<BossPatternController>();

        private float remaining;
        private float total;
        private float magnitude;
        private float lastHp = -1f;
        private bool subscribed;

        /// <summary>지금 남은 흔들림 시간(초).</summary>
        public float Remaining => remaining;

        public bool IsShaking => remaining > 0f;

        public float Duration(ShakeLevel level) => ValueAt(durations, level);

        public float Magnitude(ShakeLevel level) => ValueAt(magnitudes, level);

        /// <summary>피해량에 따른 단계. 최대 HP 대비 비율이 기준 이상이면 Medium, 아니면 Light.</summary>
        public static ShakeLevel LevelForDamage(float damage, float maxHp, float strongFraction)
        {
            if (damage <= 0f) return ShakeLevel.Light;
            // 부동소수 오차로 정확히 기준 비율인 피해가 빠지지 않게 아주 작은 여유를 둔다.
            return maxHp > 0f && damage / maxHp + 1e-5f >= strongFraction ? ShakeLevel.Medium : ShakeLevel.Light;
        }

        private void Awake()
        {
            if (follow == null) follow = GetComponent<CameraFollow2D>();
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested += OnRunReset;
                gameFlow.StateChanged += OnStateChanged;
                subscribed = true;
            }
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.HpChanged += OnHpChanged;
                player.FormChanged += OnFormChanged;
                SyncHpBaseline();
            }

            if (bossDirector != null)
            {
                bossDirector.BossSpawned += OnBossSpawned;
                bossDirector.BossDefeated += OnBossDefeated;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.HpChanged -= OnHpChanged;
                player.FormChanged -= OnFormChanged;
            }

            if (bossDirector != null)
            {
                bossDirector.BossSpawned -= OnBossSpawned;
                bossDirector.BossDefeated -= OnBossDefeated;
            }

            ClearPatterns();
            Cancel();
        }

        private void OnDestroy()
        {
            if (!subscribed) return;
            subscribed = false;
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunReset;
                gameFlow.StateChanged -= OnStateChanged;
            }
        }

        /// <summary>흔들림을 시작한다. 남은 흔들림보다 약하면 무시하고, 강하면 덮어쓴다.</summary>
        public void Shake(ShakeLevel level)
        {
            if (!shakeEnabled || intensityScale <= 0f) return;
            if (gameFlow != null && !gameFlow.IsPlaying) return;

            var duration = Duration(level);
            var strength = Magnitude(level) * intensityScale;
            if (duration <= 0f || strength <= 0f) return;

            // 지금 흔들림의 현재 세기보다 약한 요청이면 무시한다.
            if (strength < CurrentStrength()) return;

            total = duration;
            remaining = duration;
            magnitude = strength;
        }

        /// <summary>흔들림을 즉시 멈추고 오프셋을 0으로 돌린다.</summary>
        public void Cancel()
        {
            remaining = 0f;
            total = 0f;
            magnitude = 0f;
            if (follow != null) follow.ShakeOffset = Vector2.zero;
        }

        private float CurrentStrength() => remaining > 0f && total > 0f ? magnitude * (remaining / total) : 0f;

        // 정지 중에는 deltaTime이 0이라 시간이 흐르지 않는다. 정지·결과 화면에 들어가면 오프셋을 0으로 돌린다.
        private void LateUpdate()
        {
            if (follow == null) return;
            if (remaining <= 0f)
            {
                if (follow.ShakeOffset != Vector2.zero) follow.ShakeOffset = Vector2.zero;
                return;
            }

            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            if (remaining <= 0f)
            {
                Cancel();
                return;
            }

            // 시간이 지날수록 약해지게 한다. 픽셀 아트라 오프셋은 1픽셀 단위로 맞춘다.
            var offset = Random.insideUnitCircle.normalized * CurrentStrength();
            follow.ShakeOffset = new Vector2(SnapToPixel(offset.x), SnapToPixel(offset.y));
        }

        private static float SnapToPixel(float value) => Mathf.Round(value * PixelsPerUnit) / PixelsPerUnit;

        private static float ValueAt(float[] values, ShakeLevel level)
        {
            var index = (int)level;
            return values != null && index < values.Length ? Mathf.Max(0f, values[index]) : 0f;
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play) Cancel();
        }

        // 새 런: 흔들림을 끄고, 남은 보스 패턴 구독을 비우고, HP 비교 기준을 현재 값에 맞춘다.
        private void OnRunReset()
        {
            Cancel();
            ClearPatterns();
            SyncHpBaseline();
        }

        // 육체가 바뀌면 이전 육체의 HP와 비교하면 안 된다. 최대 HP가 낮은 육체로 빙의해도 피해로 오인하지 않게
        // 기준을 현재 육체의 HP로 맞춘다. EnterBody는 FormChanged 다음에 HpChanged를 보내므로 그 호출은 같은 값이라 흔들지 않는다.
        private void OnFormChanged(PlayerForm form) => SyncHpBaseline();

        // 기준 HP를 지금 육체의 HP로 맞춘다. 영혼이거나 연결이 없으면 -1(다음 HpChanged는 기준으로만 기억).
        private void SyncHpBaseline()
        {
            lastHp = player != null && player.Form == PlayerForm.Body ? player.CurrentHp : -1f;
        }

        private void ClearPatterns()
        {
            foreach (var pattern in patterns)
            {
                if (pattern != null)
                {
                    pattern.PatternStarted -= OnBossPattern;
                    pattern.PatternActivated -= OnBossPatternActivated;
                    pattern.PatternImpact -= OnBossPatternImpact;
                }
            }

            patterns.Clear();
        }

        // 육체 진입·회복처럼 HP가 늘거나 같은 호출은 흔들지 않는다. 처음 값은 기준으로만 기억한다.
        private void OnHpChanged(float current, float max)
        {
            var previous = lastHp;
            lastHp = current;
            if (previous < 0f || current >= previous) return;
            Shake(LevelForDamage(previous - current, max, strongHitFraction));
        }

        private void OnBossSpawned(int index, GameObject instance)
        {
            var pattern = instance != null ? instance.GetComponentInChildren<BossPatternController>() : null;
            if (pattern == null) return;
            pattern.PatternStarted += OnBossPattern;
            pattern.PatternActivated += OnBossPatternActivated;
            pattern.PatternImpact += OnBossPatternImpact;
            patterns.Add(pattern);
        }

        // 예고 시작. 강도 표를 쓰면 큰 공격 4종만 약하게 한 번 떨고, 끄면 예전처럼 모두 bossPatternLevel로 흔든다.
        private void OnBossPattern(BossPatternKind kind)
        {
            if (!usePatternShakeTable)
            {
                Shake(bossPatternLevel);
                return;
            }

            var level = BossPatternShakeTable.ForTelegraph(kind);
            if (level.HasValue) Shake(level.Value);
        }

        // 발동(판정 시작). 강도 표를 쓸 때만 패턴별 단계로 흔든다(끄면 예고 시작에서 이미 흔들었다).
        private void OnBossPatternActivated(BossPatternKind kind)
        {
            if (!usePatternShakeTable) return;
            if (BossPatternController.IsImpactTimed(kind)) return; // 도약 착지처럼 충격이 늦은 패턴은 OnBossPatternImpact에서 흔든다
            var level = BossPatternShakeTable.ForActivated(kind);
            if (level.HasValue) Shake(level.Value);
        }

        // 충격 순간(도약 착지). 단계는 같은 표(ForActivated)를 쓰고, 시점만 실행 시작에서 착지로 옮긴다.
        private void OnBossPatternImpact(BossPatternKind kind)
        {
            if (!usePatternShakeTable || !BossPatternController.IsImpactTimed(kind)) return;
            var level = BossPatternShakeTable.ForActivated(kind);
            if (level.HasValue) Shake(level.Value);
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp) => Shake(bossDefeatLevel);
    }
}
