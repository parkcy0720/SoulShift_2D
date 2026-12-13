using UnityEngine;

namespace SoulShift.WaveEvent
{
    /// <summary>웨이브 이벤트 수치(#629, 회의 §10 [27-24]). 모두 Inspector 값이며 기본값은 임시(TBD)다.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Wave Event Settings", fileName = "WaveEventSettings")]
    public sealed class WaveEventSettings : ScriptableObject
    {
        [Header("수량·시간")]
        [Tooltip("초당 생성 마릿수.")]
        [SerializeField, Min(0f)] private float spawnsPerSecond = 3f;

        [Tooltip("이벤트가 이어지는 시간(초).")]
        [SerializeField, Min(0f)] private float durationSeconds = 20f;

        [Header("위치 (플레이어 주변 사방)")]
        [Tooltip("화면 제외 영역을 못 얻을 때의 대체값: 플레이어에서 가장 가까운 생성 거리(유닛).")]
        [SerializeField, Min(0f)] private float minRadius = 14f;

        [Tooltip("화면 제외 영역을 못 얻을 때의 대체값: 플레이어에서 가장 먼 생성 거리(유닛).")]
        [SerializeField, Min(0f)] private float maxRadius = 18f;

        [Tooltip("화면 제외 영역을 벗어나는 거리에 더하는 폭 0~이 값(유닛). 카메라 크기(해상도)와 무관하게 사방이 화면 밖에 놓인다. 임시값(TBD).")]
        [SerializeField, Min(0f)] private float outsideBandWidth = 4f;

        [Tooltip("방향 구간 수. 360도를 이 수로 나눠 한 마리씩 돌아가며 채우므로 연속한 이 수만큼의 생성이 사방을 덮는다.")]
        [SerializeField, Min(1)] private int directionSectors = 8;

        [Tooltip("구간 중앙에서 좌우로 흩는 각도(도). 구간 폭의 절반(360/구간 수/2)이면 구간 전체, 0이면 정확히 중앙.")]
        [SerializeField, Min(0f)] private float angleJitterDegrees = 22.5f;

        [Tooltip("한 마리의 유효 위치를 찾는 최대 시도 횟수. 모두 실패하면 그 마리는 건너뛴다.")]
        [SerializeField, Min(1)] private int maxPositionAttempts = 12;

        [Tooltip("한 프레임에 만드는 최대 마릿수(방향 대체 재시도는 한 마리 안의 시도라 세지 않는다). 프레임이 크게 튀어도 한꺼번에 몰아 만들지 않고 남은 몫은 다음 프레임으로 넘긴다. 임시값(TBD).")]
        [SerializeField, Min(1)] private int maxSpawnPerFrame = 5;

        [Tooltip("웨이브로 나온 몸 적 4종(기사·마법사·암살자·골렘)이 동시에 살아 있을 수 있는 최대 수. 잡몹은 세지도 막지도 않는다. 가득 차면 4종이 뽑힌 기회는 건너뛴다(잡몹으로 바꿔 내지 않는다). 0이면 제한 없음. 15는 임시값(TBD).")]
        [SerializeField, Min(0)] private int maxAliveWaveBodies = 15;

        [Tooltip("켜면 웨이브가 잡몹만 만든다(몸 적 4종은 뽑지 않음). 발판 웨이브가 런타임 설정에 켜서 쓰며, 정규 웨이브는 끈 채로 둔다.")]
        [SerializeField] private bool spawnMobsOnly;

        [Header("엘리트 (두 번째 보스 처치 웨이브)")]
        [Tooltip("웨이브로 만든 적 한 마리가 엘리트가 될 확률(0~1). 회의에서 비율을 정하지 않아 임시값이다(#788: 0.1 → 0.25, 플레이테스트 뒤 조정, TBD).")]
        [SerializeField, Range(0f, 1f)] private float eliteChance = 0.25f;

        [Tooltip("한 웨이브에서 만들 엘리트 최대 마릿수. 0이면 제한 없음. 확률만 올리면 상한에 막혀 체감이 안 바뀌어 함께 올렸다(#788: 6 → 10). 임시값(TBD).")]
        [SerializeField, Min(0)] private int maxElites = 10;

        [Header("주기 웨이브 (#680, 60초마다 20초: 중간 보스 처치 웨이브 뒤에만, 다음 보스 30초 전부터는 쉼)")]
        [Tooltip("true면 런 시작 후 게임 시간 periodicInterval초마다 웨이브를 시작한다(보스 처치 웨이브와 별개로 추가). 경고 화면·사이렌은 WaveStarted를 그대로 쓴다.")]
        [SerializeField] private bool periodicEnabled = true;

        [Tooltip("주기 웨이브 간격(초, 게임 시간). 회의 확정값 60.")]
        [SerializeField, Min(1f)] private float periodicInterval = 60f;

        [Tooltip("주기 웨이브 지속 시간(초). 20은 임시값(TBD).")]
        [SerializeField, Min(0.1f)] private float periodicDuration = 20f;

        [Tooltip("주기 웨이브 수량 배율(초당 마릿수 × 이 값). 1은 임시값(TBD).")]
        [SerializeField, Min(0f)] private float periodicCountMultiplier = 1f;

        [Tooltip("다음 보스 등장 몇 초 전부터 웨이브를 시작하지 않는다(초, 게임 시간). 보스 전투 중에도 웨이브는 나오지 않는다. 30은 요청값(2026-12-05, TBD).")]
        [SerializeField, Min(0f)] private float periodicBossBlackoutSeconds = 30f;

        public bool PeriodicEnabled => periodicEnabled;
        public float PeriodicBossBlackoutSeconds => Mathf.Max(0f, periodicBossBlackoutSeconds);
        public float PeriodicInterval => Mathf.Max(1f, periodicInterval);
        public float PeriodicDuration => Mathf.Max(0.1f, periodicDuration);
        public float PeriodicCountMultiplier => Mathf.Max(0f, periodicCountMultiplier);

        public bool SpawnMobsOnly => spawnMobsOnly;
        public int MaxAliveWaveBodies => Mathf.Max(0, maxAliveWaveBodies);
        public float EliteChance => eliteChance;
        public int MaxElites => maxElites;
        public int MaxSpawnPerFrame => Mathf.Max(1, maxSpawnPerFrame);
        public float SpawnsPerSecond => spawnsPerSecond;
        public float DurationSeconds => durationSeconds;
        public float MinRadius => minRadius;
        public float OutsideBandWidth => outsideBandWidth;
        public float MaxRadius => Mathf.Max(minRadius, maxRadius);
        public int DirectionSectors => Mathf.Max(1, directionSectors);
        public float AngleJitterDegrees => angleJitterDegrees;
        public int MaxPositionAttempts => Mathf.Max(1, maxPositionAttempts);

        /// <summary>설정대로 이벤트 동안 만들려는 총 마릿수.</summary>
        public int PlannedTotal => Mathf.FloorToInt(spawnsPerSecond * durationSeconds + 1e-4f);

        /// <summary>코드·시험에서 값을 직접 정해 만든다(에셋 없이).</summary>
        public static WaveEventSettings Create(float spawnsPerSecond, float durationSeconds, float minRadius, float maxRadius,
            int directionSectors, float angleJitterDegrees, int maxPositionAttempts = 12, float outsideBandWidth = 4f, int maxSpawnPerFrame = 5,
            bool periodicEnabled = true, float periodicInterval = 60f, float periodicDuration = 20f, float periodicCountMultiplier = 1f,
            float periodicBossBlackoutSeconds = 30f, int maxAliveWaveBodies = 0, bool spawnMobsOnly = false)
        {
            var s = CreateInstance<WaveEventSettings>();
            s.spawnsPerSecond = spawnsPerSecond;
            s.durationSeconds = durationSeconds;
            s.minRadius = minRadius;
            s.maxRadius = maxRadius;
            s.directionSectors = directionSectors;
            s.angleJitterDegrees = angleJitterDegrees;
            s.maxPositionAttempts = maxPositionAttempts;
            s.outsideBandWidth = outsideBandWidth;
            s.maxSpawnPerFrame = maxSpawnPerFrame;
            s.periodicEnabled = periodicEnabled;
            s.periodicInterval = periodicInterval;
            s.periodicDuration = periodicDuration;
            s.periodicCountMultiplier = periodicCountMultiplier;
            s.periodicBossBlackoutSeconds = periodicBossBlackoutSeconds;
            s.maxAliveWaveBodies = maxAliveWaveBodies;
            s.spawnMobsOnly = spawnMobsOnly;
            return s;
        }
    }
}
