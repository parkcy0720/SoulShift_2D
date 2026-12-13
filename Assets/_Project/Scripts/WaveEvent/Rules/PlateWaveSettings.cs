using UnityEngine;

namespace SoulShift.WaveEvent
{
    /// <summary>
    /// 영혼 감찰관 발판 웨이브 수치(#683). 모두 Inspector 값이며 기본값은 임시(TBD)다.
    /// 방향 분포·화면 밖 위치 규칙은 정규 웨이브 설정(WaveEventSettings)을 그대로 재사용한다. 적은 잡몹만 나온다(몸 적 4종은 정규 생성 비율 그대로, 2026-12-05).
    /// </summary>
    [CreateAssetMenu(menuName = "SoulShift/Plate Wave Settings", fileName = "PlateWaveSettings")]
    public sealed class PlateWaveSettings : ScriptableObject
    {
        [Tooltip("분포·반경·방향 구간을 빌려 올 정규 웨이브 설정. 비우면 WaveEventSettings 기본값을 쓴다.")]
        [SerializeField] private WaveEventSettings baseSettings;

        [Tooltip("발판 웨이브가 이어지는 시간(초). 회의 결정 5초.")]
        [SerializeField, Min(0.1f)] private float plateWaveDuration = 5f;

        [Tooltip("정규 웨이브 총 수량에 곱하는 배율. 기본 0.25 = 5초/20초. 정규 3마리/초×20초=60 → 15마리(초당 3마리, 정규와 같은 밀도). 임시값(TBD).")]
        [SerializeField, Min(0f)] private float plateWaveCountMultiplier = 0.25f;

        [Tooltip("웨이브가 끝난 뒤 다음 발판이 다시 웨이브를 시작할 수 있을 때까지의 대기(초). 0이면 끝나자마자. 임시값(TBD).")]
        [SerializeField, Min(0f)] private float plateWaveCooldown = 5f;

        public WaveEventSettings BaseSettings => baseSettings;
        public float PlateWaveDuration => Mathf.Max(0.1f, plateWaveDuration);
        public float PlateWaveCountMultiplier => Mathf.Max(0f, plateWaveCountMultiplier);
        public float PlateWaveCooldown => Mathf.Max(0f, plateWaveCooldown);

        /// <summary>발판 웨이브 한 번에 만들려는 총 마릿수(정규 계획 수량 x 배율).</summary>
        public int PlannedTotal(WaveEventSettings source) =>
            Mathf.FloorToInt((source != null ? source.PlannedTotal : 0) * PlateWaveCountMultiplier + 1e-4f);

        /// <summary>실제 러너에 넘길 설정을 만든다. 기본 설정에서 시간과 초당 수량만 바꾼다.</summary>
        public WaveEventSettings BuildRunnerSettings()
        {
            var source = baseSettings != null ? baseSettings : WaveEventSettings.Create(3f, 20f, 14f, 18f, 8, 22.5f);
            var duration = PlateWaveDuration;
            return WaveEventSettings.Create(PlannedTotal(source) / duration, duration, source.MinRadius, source.MaxRadius,
                source.DirectionSectors, source.AngleJitterDegrees, source.MaxPositionAttempts, source.OutsideBandWidth, source.MaxSpawnPerFrame, spawnMobsOnly: true);
        }

        /// <summary>코드·시험에서 값을 직접 정해 만든다(에셋 없이).</summary>
        public static PlateWaveSettings Create(WaveEventSettings baseSettings, float duration, float countMultiplier, float cooldown)
        {
            var s = CreateInstance<PlateWaveSettings>();
            s.baseSettings = baseSettings;
            s.plateWaveDuration = duration;
            s.plateWaveCountMultiplier = countMultiplier;
            s.plateWaveCooldown = cooldown;
            return s;
        }
    }

    /// <summary>발판 웨이브 시작 규칙(#683). 순수 함수라 EditMode에서 확인한다.</summary>
    public static class PlateWaveRules
    {
        /// <summary>
        /// 반복 밟음 규칙: 진행 중이면 추가 발판은 무시하고(연장 없음), 끝난 뒤 쿨다운이 지나야 다시 시작한다.
        /// 동시에 웨이브는 하나: 정규 웨이브(보스 처치)가 진행 중이면 발판 웨이브는 시작하지 않는다.
        /// </summary>
        public static bool CanStart(bool plateWaveActive, float cooldownRemaining, bool regularWaveActive) =>
            !plateWaveActive && !regularWaveActive && cooldownRemaining <= 0f;
    }
}
