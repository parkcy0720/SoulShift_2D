using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 적 생성 설정(02_IMPLEMENTATION_PLAN 4장 SpawnSettings). 코드 수정 없이 Inspector에서 조정한다(NFR-06).
    /// 거리·수량·배율은 미정(TBD-09)이라 기본값은 임시값이다.
    /// </summary>
    [CreateAssetMenu(fileName = "SpawnSettings", menuName = "Soul Shift/Core/Spawn Settings")]
    public sealed class SpawnSettings : ScriptableObject
    {
        [Serializable]
        public sealed class EnemyWeight
        {
            [Tooltip("생성할 적 Prefab. B 담당의 적 Prefab을 그대로 쓴다.")]
            public GameObject prefab;

            [Tooltip("같은 구간 안에서 뽑힐 상대 비율. 0이면 뽑지 않는다.")]
            [Min(0f)] public float weight = 1f;

            [Tooltip("켜면 이 적의 비율을 주기마다 랜덤으로 다시 나눈다(#631). 켠 항목들의 weight 합(몸 적 4종 40%)은 그대로 두고 그 안의 몫만 바뀐다.")]
            public bool shuffleShare;
        }

        [Serializable]
        public sealed class Phase
        {
            [Tooltip("이 구간이 시작되는 진행 시간(초). 구간은 시작 시각 오름차순으로 적는다.")]
            [Min(0f)] public float startTime;

            [Tooltip("적을 하나 만드는 간격(초).")]
            [Min(0.05f)] public float spawnInterval = 2f;

            [Tooltip("동시에 살아 있을 수 있는 적 수. 시체는 세지 않는다.")]
            [Min(0)] public int maxAlive = 15;

            [Tooltip("이 구간에 생성된 적의 체력 배율. 1이면 EnemyDefinition 값 그대로(배율 값 미정 TBD-09).")]
            [Min(0.01f)] public float healthMultiplier = 1f;

            [Tooltip("이 구간에 생성된 적의 공격력 배율. 1이면 EnemyDefinition 값 그대로(배율 값 미정 TBD-09).")]
            [Min(0.01f)] public float damageMultiplier = 1f;

            public EnemyWeight[] enemies = Array.Empty<EnemyWeight>();
        }

        [Header("시간 구간 (FR-E03, 임시값 TBD-09)")]
        [SerializeField] private Phase[] phases =
        {
            new Phase { startTime = 0f, spawnInterval = 2f, maxAlive = 15 },
            new Phase { startTime = 300f, spawnInterval = 1.5f, maxAlive = 25 },
            new Phase { startTime = 600f, spawnInterval = 1f, maxAlive = 35 },
        };

        [Header("분당 선형 난이도 배율 (임시값 TBD-09)")]
        [Tooltip("켜면 구간 배율에 '진행 시간 분당 배율'을 곱한다. 끄면 구간 배율만 쓴다. 보스에는 적용하지 않는다(보스는 SpawnDirector가 만들지 않는다).")]
        [SerializeField] private bool minuteScalingEnabled;

        [Tooltip("기준 분(0부터, 진행 시간 7:00~7:59가 7분대)에서는 배율 ×1이다. 그 전후로 1분마다 '분당 증감'만큼 선형으로 바뀐다.")]
        [SerializeField, Min(0)] private int baselineMinute = 7;

        [Tooltip("분당 체력 배율 증감. 0.05면 기준 분보다 1분 늦을 때마다 +0.05(기준 분 이전에는 -0.05).")]
        [SerializeField, Min(0f)] private float healthStepPerMinute = 0.05f;

        [Tooltip("분당 공격력 배율 증감. 0.05면 기준 분보다 1분 늦을 때마다 +0.05(기준 분 이전에는 -0.05).")]
        [SerializeField, Min(0f)] private float damageStepPerMinute = 0.05f;

        [Tooltip("분당 배율의 하한. 증감이 커서 0 이하가 되는 일을 막는다.")]
        [SerializeField, Range(0.01f, 1f)] private float minimumMinuteScale = 0.1f;

        [Header("생성 위치 (FR-E02, 임시값 TBD-09)")]
        [Tooltip("카메라 화면 가장자리에서 이만큼 더 바깥부터 생성한다(유닛). 생성되는 모습이 보이지 않게 한다.")]
        [SerializeField, Min(0f)] private float offscreenMargin = 2f;

        [Tooltip("화면 바깥 여유선에서 최대 이만큼 더 멀리까지 생성한다(유닛).")]
        [SerializeField, Min(0f)] private float spawnBandWidth = 4f;

        [Tooltip("생성 위치가 장애물·맵 경계와 이 반경 안에서 겹치면 다른 위치를 찾는다(유닛).")]
        [SerializeField, Min(0f)] private float clearanceRadius = 0.5f;

        [Tooltip("겹침 검사에 쓸 레이어. 비우면 Obstacle·MapBoundary 레이어를 쓴다.")]
        [SerializeField] private LayerMask blockingLayers;

        [Tooltip("한 번 생성할 때 유효 위치를 찾는 최대 시도 횟수. 모두 실패하면 그 회차는 건너뛴다.")]
        [SerializeField, Min(1)] private int maxPositionAttempts = 12;

        // 기본 꺼짐: 보스 2분 제한 안에 필요한 몸이 안 나오는 문제로 끔(2026-12-12, A 플레이테스트). 켜면 #631 동작.
        [Header("몸 적 비율 섞기 (#631, 기본 꺼짐)")]
        [Tooltip("기본 꺼짐: 보스 2분 제한 안에 필요한 몸이 안 나오는 문제로 끔(2026-12-12, A 플레이테스트), 켜면 #631 동작. 켜면 shuffleShare를 켠 적(몸 적 4종)의 몫을 주기마다 랜덤으로 다시 나눈다(잡몹 60%는 그대로). 꺼져 있으면 각 항목의 weight 그대로 뽑는다.")]
        [SerializeField] private bool shareShuffleEnabled = false;

        [Tooltip("몫을 다시 나누는 주기(초, 진행 시간 기준). 구간이 바뀔 때도 다시 나눈다.")]
        [SerializeField, Min(1f)] private float shareShuffleSeconds = 30f;

        [Tooltip("섞는 적 하나가 받는 최소 몫(섞는 몫 전체 대비). 0.05면 몸 적 40% 중 2%로, 한 종류가 아예 안 나오지 않게 한다.")]
        [SerializeField, Range(0f, 0.25f)] private float minShuffleShare = 0.05f;

        public float OffscreenMargin => offscreenMargin;
        public float SpawnBandWidth => spawnBandWidth;
        public float ClearanceRadius => clearanceRadius;
        public int MaxPositionAttempts => maxPositionAttempts;
        public int PhaseCount => phases.Length;
        public bool ShareShuffleEnabled => shareShuffleEnabled;
        public float ShareShuffleSeconds => shareShuffleSeconds;
        public float MinShuffleShare => minShuffleShare;

        /// <summary>진행 시간이 몇 번째 섞기 주기인지(0부터). 섞기가 꺼져 있으면 -1.</summary>
        public int GetShufflePeriod(float elapsed) =>
            shareShuffleEnabled ? Mathf.FloorToInt(Mathf.Max(0f, elapsed) / Mathf.Max(1f, shareShuffleSeconds)) : -1;

        public LayerMask BlockingLayers =>
            blockingLayers.value != 0 ? blockingLayers : LayerMask.GetMask("Obstacle", "MapBoundary");

        /// <summary>진행 시간에 해당하는 구간 번호. 구간이 없으면 -1.</summary>
        public int GetPhaseIndex(float elapsed)
        {
            var index = -1;
            for (var i = 0; i < phases.Length; i++)
            {
                if (elapsed >= phases[i].startTime)
                {
                    index = i;
                }
            }

            return index;
        }

        public Phase GetPhase(int index) => phases[index];

        public bool MinuteScalingEnabled => minuteScalingEnabled;
        public int BaselineMinute => baselineMinute;

        /// <summary>
        /// 진행 시간(초)에 대한 분당 선형 배율. 분 단위로 계단식이며(분 안에서는 일정), 기준 분에서 1이다.
        /// 배율 = 1 + 분당 증감 × (현재 분 - 기준 분), 하한 minScale. 음수·NaN 시간은 0초로 본다.
        /// </summary>
        public static float MinuteScale(float elapsedSeconds, int baselineMinute, float stepPerMinute, float minScale)
        {
            if (!(elapsedSeconds >= 0f))
            {
                elapsedSeconds = 0f;
            }

            var minute = Mathf.FloorToInt(elapsedSeconds / 60f);
            return Mathf.Max(minScale, 1f + stepPerMinute * (minute - baselineMinute));
        }

        /// <summary>구간 체력 배율 × 분당 체력 배율(끄면 구간 배율 그대로).</summary>
        public float GetHealthMultiplier(Phase phase, float elapsedSeconds) =>
            phase.healthMultiplier * (minuteScalingEnabled
                ? MinuteScale(elapsedSeconds, baselineMinute, healthStepPerMinute, minimumMinuteScale)
                : 1f);

        /// <summary>구간 공격력 배율 × 분당 공격력 배율(끄면 구간 배율 그대로).</summary>
        public float GetDamageMultiplier(Phase phase, float elapsedSeconds) =>
            phase.damageMultiplier * (minuteScalingEnabled
                ? MinuteScale(elapsedSeconds, baselineMinute, damageStepPerMinute, minimumMinuteScale)
                : 1f);

        /// <summary>가중치에 따라 적 Prefab 하나를 고른다. 고를 수 있는 적이 없으면 null.</summary>
        public static GameObject PickEnemy(Phase phase, float random01) => PickEnemy(phase, random01, null);

        /// <summary>
        /// 섞은 몫(<see cref="RollShares(Phase, Func{float}, float)"/>, phase.enemies와 같은 순서)을 반영해 적 Prefab 하나를 고른다.
        /// shares가 null이거나 길이가 다르면 원래 weight 그대로 고른다. 고를 수 있는 적이 없으면 null.
        /// </summary>
        public static GameObject PickEnemy(Phase phase, float random01, float[] shares)
        {
            var index = PickEnemyIndex(phase, random01, shares, false);
            return index < 0 ? null : phase.enemies[index].prefab;
        }

        /// <summary>
        /// PickEnemy와 같은 규칙으로 고른 항목의 번호(phase.enemies 기준). 고를 수 있는 적이 없으면 -1.
        /// mobsOnly가 true면 몸 적 4종(shuffleShare가 켜진 항목)은 제외하고 잡몹만 고른다(발판 웨이브, 2026-12-05).
        /// </summary>
        public static int PickEnemyIndex(Phase phase, float random01, float[] shares, bool mobsOnly)
        {
            var count = phase.enemies.Length;
            var total = 0f;
            for (var i = 0; i < count; i++) total += PickWeight(phase, i, shares, mobsOnly);

            if (total <= 0f)
            {
                return -1;
            }

            var pick = random01 * total;
            for (var i = 0; i < count; i++)
            {
                var weight = PickWeight(phase, i, shares, mobsOnly);
                if (weight <= 0f) continue;
                pick -= weight;
                if (pick < 0f) return i;
            }

            // 부동소수 오차로 끝까지 온 경우 마지막 유효 항목.
            for (var i = count - 1; i >= 0; i--)
            {
                if (PickWeight(phase, i, shares, mobsOnly) > 0f) return i;
            }

            return -1;
        }

        private static float PickWeight(Phase phase, int index, float[] shares, bool mobsOnly)
        {
            if (mobsOnly && phase.enemies[index] != null && phase.enemies[index].shuffleShare) return 0f;
            return EffectiveWeight(phase, index, shares);
        }

        /// <summary>
        /// 항목 index가 실제로 뽑힐 가중치. 섞는 항목은 섞는 항목들의 weight 합(몸 적 40%)을 shares 비율로 나눈 값이고,
        /// 나머지(잡몹)는 weight 그대로다.
        /// </summary>
        public static float EffectiveWeight(Phase phase, int index, float[] shares)
        {
            var entry = phase.enemies[index];
            if (entry == null || entry.prefab == null || entry.weight <= 0f) return 0f;
            if (!entry.shuffleShare || shares == null || shares.Length != phase.enemies.Length) return entry.weight;
            return ShufflePool(phase) * Mathf.Max(0f, shares[index]);
        }

        /// <summary>섞는 항목들의 weight 합. 이 합은 섞어도 바뀌지 않는다.</summary>
        public static float ShufflePool(Phase phase)
        {
            var pool = 0f;
            foreach (var entry in phase.enemies)
            {
                if (entry != null && entry.prefab != null && entry.weight > 0f && entry.shuffleShare) pool += entry.weight;
            }

            return pool;
        }

        /// <summary>
        /// 섞는 항목(몸 적)의 몫을 랜덤으로 나눈다(#631). 결과는 phase.enemies와 같은 순서이고 섞는 항목만 값이 있으며 합은 1이다.
        /// 각 항목은 minShare 이상을 받는다. 섞는 항목이 2개 미만이면 null(원래 weight 그대로).
        /// </summary>
        public static float[] RollShares(Phase phase, Func<float> random01, float minShare)
        {
            var count = phase.enemies.Length;
            var picked = new List<int>(count);
            for (var i = 0; i < count; i++)
            {
                var entry = phase.enemies[i];
                if (entry != null && entry.prefab != null && entry.weight > 0f && entry.shuffleShare) picked.Add(i);
            }

            if (picked.Count < 2)
            {
                return null;
            }

            var fractions = RandomFractions(picked.Count, random01, minShare);
            var shares = new float[count];
            for (var k = 0; k < picked.Count; k++) shares[picked[k]] = fractions[k];
            return shares;
        }

        /// <summary>
        /// 합이 1인 count개의 랜덤 몫. 각 몫은 minShare 이상이다(minShare는 1/count를 넘지 않게 줄인다).
        /// 남는 몫은 지수 분포로 나눠 모든 나눔이 고르게 나온다.
        /// </summary>
        public static float[] RandomFractions(int count, Func<float> random01, float minShare)
        {
            var result = new float[count];
            if (count <= 0) return result;
            var floor = Mathf.Clamp(minShare, 0f, 1f / count);
            var free = 1f - floor * count;
            var draws = new float[count];
            var sum = 0f;
            for (var i = 0; i < count; i++)
            {
                // -ln(1-u), u∈[0,1). 0이 나오면 다른 항목 몫이 모두 가져가므로 아주 작은 값으로 막는다.
                var u = Mathf.Clamp(random01(), 0f, 0.999999f);
                draws[i] = Mathf.Max(1e-6f, -Mathf.Log(1f - u));
                sum += draws[i];
            }

            for (var i = 0; i < count; i++) result[i] = floor + free * draws[i] / sum;
            return result;
        }

        // 구간 순서가 뒤섞이면 앞 구간이 뒤 구간을 가리므로 Inspector에서 바로 알린다.
        private void OnValidate()
        {
            for (var i = 1; i < phases.Length; i++)
            {
                if (phases[i].startTime < phases[i - 1].startTime)
                {
                    Debug.LogWarning($"[SpawnSettings] 구간 시작 시각은 오름차순이어야 합니다: [{i - 1}]={phases[i - 1].startTime}, [{i}]={phases[i].startTime}", this);
                    return;
                }
            }
        }
    }
}
