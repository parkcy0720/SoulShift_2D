using System;
using SoulShift.Bosses;
using UnityEngine;

namespace SoulShift.EnvironmentAttacks
{
    /// <summary>
    /// 환경 공격 한 종류의 플레이어 사용 버전 수치. 범위·피해·예고 시간은 보스 버전(BossHazardSettings·Enemy_Boss*.asset)과 같은 값에서 출발한다.
    /// 개수·모양(문서 §12: 4개 / 5줄 / 3갈래)은 문서 확정값이며 현재 보스 코드의 동시 수(2/1/3)와 다르다(상태 파일 참고, TBD).
    /// 모든 값은 시험값이며 PlayerEnvironmentAttack Inspector에서 바꾼다.
    /// </summary>
    [Serializable]
    public sealed class EnvironmentAttackSpec
    {
        [SerializeField, Min(1), Tooltip("한 번 사용에 함께 예고·폭발하는 범위 수. 문서: 화로 불꽃 4, 감시 광선 5, 영혼 균열 3갈래.")]
        private int count = 4;

        [SerializeField, Min(0.05f), Tooltip("예고 시간(초). 이 시간이 지난 뒤 폭발한다. 보스와 같음(화로 불꽃 1초).")]
        private float telegraphSeconds = 1f;

        [SerializeField, Min(0f), Tooltip("해당 보스 EnemyDefinition.AttackDamage(집행관 20, 감찰관 35, 사냥꾼 60). 피해 = 이 값 × 피해 배율.")]
        private float bossAttackDamage = 20f;

        [SerializeField, Min(0f), Tooltip("피해 배율. 보스 버전과 같은 0.5.")]
        private float damageMultiplier = 0.5f;

        [SerializeField, Min(0.1f), Tooltip("원형(화로 불꽃) 폭발 반경(유닛). 보스 버전과 같은 2.0(artRangeScale 적용 값).")]
        private float radius = 1.5f;

        [SerializeField, Min(0f), Tooltip("화로 불꽃: 적 위치에서 중심이 흩어지는 반경. 감시 광선: 적 높이에서 위아래로 흩어지는 범위. (플레이어 버전 임시값)")]
        private float scatterRadius = 1f;

        [SerializeField, Min(0.1f), Tooltip("광선·균열의 폭(유닛). 보스 버전 1.5.")]
        private float width = 1.5f;

        [SerializeField, Min(0.1f), Tooltip("감시 광선: 가로 길이(보스 24, 화면 너비로 줄어듦). 영혼 균열: 플레이어에서 뻗는 길이(보스 13, artRangeScale 적용 값).")]
        private float length = 24f;

        [SerializeField, Min(0f), Tooltip("영혼 균열: 인접한 갈래 사이 각도(도). 문서에 값이 없어 임시값.")]
        private float spreadDegrees = 25f;

        public int Count => count;
        public float TelegraphSeconds => telegraphSeconds;
        public float BossAttackDamage => bossAttackDamage;
        public float DamageMultiplier => damageMultiplier;
        public float Radius => radius;
        public float ScatterRadius => scatterRadius;
        public float Width => width;
        public float Length => length;
        public float SpreadDegrees => spreadDegrees;

        /// <summary>범위 하나가 맞은 대상 하나에게 주는 피해. 보스 환경 공격과 같은 식이며 난이도 배율은 1이다.</summary>
        public float Damage => BossHazardMath.Damage(bossAttackDamage, damageMultiplier, 1f);

        public bool IsValid => count > 0 && telegraphSeconds > 0f && Damage > 0f && radius > 0f && width > 0f && length > 0f
                               && scatterRadius >= 0f && spreadDegrees >= 0f && IsFinite(telegraphSeconds) && IsFinite(radius) && IsFinite(width)
                               && IsFinite(length) && IsFinite(scatterRadius) && IsFinite(spreadDegrees);

        /// <summary>시험·상점 데이터 연결용 코드 설정.</summary>
        public EnvironmentAttackSpec Configure(int count, float telegraphSeconds, float bossAttackDamage, float damageMultiplier, float radius,
            float scatterRadius, float width, float length, float spreadDegrees)
        {
            this.count = count;
            this.telegraphSeconds = telegraphSeconds;
            this.bossAttackDamage = bossAttackDamage;
            this.damageMultiplier = damageMultiplier;
            this.radius = radius;
            this.scatterRadius = scatterRadius;
            this.width = width;
            this.length = length;
            this.spreadDegrees = spreadDegrees;
            return this;
        }

        /// <summary>종류별 임시안(문서 개수·모양, 보스 범위·피해·예고 시간).</summary>
        public static EnvironmentAttackSpec Proposal(EnvironmentAttackKind kind)
        {
            switch (kind)
            {
                case EnvironmentAttackKind.WatcherBeam:
                    return new EnvironmentAttackSpec().Configure(5, 1.2f, 35f, 0.5f, 1.5f, 0.5f, 1.5f, 24f, 25f);
                case EnvironmentAttackKind.SoulRift:
                    return new EnvironmentAttackSpec().Configure(3, 1f, 60f, 0.5f, 1.5f, 1f, 1.5f, 13f, 25f);
                default:
                    return new EnvironmentAttackSpec().Configure(4, 1f, 20f, 0.5f, 2f, 1f, 1.5f, 24f, 25f);
            }
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
