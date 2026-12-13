using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>보스별 맵 환경 공격의 모양. 예고와 피해 범위가 같은 모양을 쓴다.</summary>
    public enum BossHazardKind
    {
        /// <summary>플레이어 주변 무작위 위치의 원형 폭발(집행관 "화로 불꽃").</summary>
        Circle,

        /// <summary>플레이어 높이의 가로 띠 직선 피해(감찰관 "감시 광선").</summary>
        Band,

        /// <summary>보스에서 플레이어 쪽으로 이어지는 균열선 폭발(영혼 사냥꾼 "영혼 균열").</summary>
        Rift
    }

    /// <summary>
    /// 보스 한 종류의 환경 공격 설정. 환경 공격 목록(AD-Q04)이 미정이라 모든 값은 임시값이며(제안, 팀 합의 대기)
    /// Inspector에서 조정한다. 피해량은 해당 보스 EnemyDefinition.AttackDamage × damageMultiplier다.
    /// </summary>
    [CreateAssetMenu(fileName = "BossHazardSettings", menuName = "Soul Shift/Bosses/Boss Hazard Settings")]
    public sealed class BossHazardSettings : ScriptableObject
    {
        [SerializeField, Min(0), Tooltip("BossDefinition.SpawnIndex와 같은 보스에 적용한다. 0: 집행관, 1: 감찰관, 2: 영혼 사냥꾼.")]
        private int spawnIndex;

        [SerializeField, Tooltip("환경 공격 이름(표시·문서용).")]
        private string hazardName = "환경 공격";

        [SerializeField] private BossHazardKind kind = BossHazardKind.Circle;

        [SerializeField, Min(0.1f), Tooltip("새 환경 공격을 시작하는 주기(초). 보스가 등장한 뒤 이 시간이 지나면 처음 시작한다.")]
        private float intervalSeconds = 3f;

        [SerializeField, Min(0.05f), Tooltip("예고를 보여 주는 시간(초). 이 시간이 지나기 전에는 피해가 없다.")]
        private float telegraphSeconds = 1f;

        [SerializeField, Min(1), Tooltip("동시에 존재할 수 있는 환경 공격 수(예고 중인 것 포함).")]
        private int maxConcurrent = 2;

        [SerializeField, Min(0f), Tooltip("해당 보스 EnemyDefinition.AttackDamage에 곱하는 피해 배율.")]
        private float damageMultiplier = 0.5f;

        [SerializeField, Min(0.1f), Tooltip("Circle: 폭발 반경(유닛).")]
        private float radius = 1.5f;

        [SerializeField, Min(0.1f), Tooltip("Circle: 플레이어 주변 이 반경 안에서 중심을 무작위로 정한다. Band: 플레이어 높이에서 위아래로 흩어지는 범위.")]
        private float scatterRadius = 4f;

        [SerializeField, Min(0.1f), Tooltip("Band·Rift: 띠(균열선)의 폭(유닛).")]
        private float width = 1.5f;

        [SerializeField, Min(0.1f), Tooltip("Band: 가로 띠 길이(유닛). Rift: 보스에서 플레이어 쪽으로 뻗는 길이.")]
        private float length = 24f;

        public int SpawnIndex => spawnIndex;
        public string HazardName => hazardName;
        public BossHazardKind Kind => kind;
        public float IntervalSeconds => intervalSeconds;
        public float TelegraphSeconds => telegraphSeconds;
        public int MaxConcurrent => maxConcurrent;
        public float DamageMultiplier => damageMultiplier;
        [SerializeField, Min(1f), Tooltip("환경 연출 v2 시험 배율. 화로는 반경, 영혼 균열은 길이에만 적용하며 예고·판정이 함께 커진다.")]
        private float artRangeScale = 1f;

        public float ArtRangeScale => artRangeScale;
        public float Radius => radius * (kind == BossHazardKind.Circle ? artRangeScale : 1f);
        public float ScatterRadius => scatterRadius;
        public float Width => width;
        public float Length => length * (kind == BossHazardKind.Rift ? artRangeScale : 1f);

        /// <summary>코드(테스트·에셋 생성 도구)에서 값을 정한다. 런타임 중 임의 변경용이 아니다.</summary>
        public void Configure(int spawnIndex, string hazardName, BossHazardKind kind, float intervalSeconds, float telegraphSeconds,
            int maxConcurrent, float damageMultiplier, float radius, float scatterRadius, float width, float length)
        {
            this.spawnIndex = spawnIndex;
            this.hazardName = hazardName;
            this.kind = kind;
            this.intervalSeconds = intervalSeconds;
            this.telegraphSeconds = telegraphSeconds;
            this.maxConcurrent = maxConcurrent;
            this.damageMultiplier = damageMultiplier;
            this.radius = radius;
            this.scatterRadius = scatterRadius;
            this.width = width;
            this.length = length;
            OnValidate();
        }

        /// <summary>임시안(제안, 팀 합의 대기) 값으로 채운다.</summary>
        public void ConfigureProposal(int spawnIndex)
        {
            switch (spawnIndex)
            {
                case 0:
                    Configure(0, "화로 불꽃", BossHazardKind.Circle, 3f, 1f, 2, 0.5f, 1.5f, 4f, 1.5f, 24f);
                    break;
                case 1:
                    Configure(1, "감시 광선", BossHazardKind.Band, 3f, 1.2f, 1, 0.5f, 1.5f, 3f, 1.5f, 24f);
                    break;
                default:
                    Configure(2, "영혼 균열", BossHazardKind.Rift, 3f, 1f, 3, 0.5f, 1.5f, 4f, 1.5f, 10f);
                    break;
            }
        }

        private void OnValidate()
        {
            artRangeScale = float.IsNaN(artRangeScale) || float.IsInfinity(artRangeScale) ? 1f : Mathf.Max(1f, artRangeScale);
            spawnIndex = Mathf.Max(0, spawnIndex);
            intervalSeconds = Mathf.Max(0.1f, intervalSeconds);
            telegraphSeconds = Mathf.Max(0.05f, telegraphSeconds);
            maxConcurrent = Mathf.Max(1, maxConcurrent);
            damageMultiplier = Mathf.Max(0f, damageMultiplier);
            radius = Mathf.Max(0.1f, radius);
            scatterRadius = Mathf.Max(0.1f, scatterRadius);
            width = Mathf.Max(0.1f, width);
            length = Mathf.Max(0.1f, length);
        }
    }
}
