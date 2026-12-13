using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 시간 종료 보스 점프 일격(#686)의 데이터. 시간·높이·대사·자세 그림을 Inspector에서 고친다.
    /// Resources/BossTimeOverJumpData 에 두고 런타임에 코드가 불러 쓴다(보스 프리팹은 수정하지 않는다).
    /// 자세 그림은 Tools/Soul Shift/Apply Boss Time Over Jump Art 메뉴가 채운다.
    /// </summary>
    [CreateAssetMenu(fileName = "BossTimeOverJumpData", menuName = "Soul Shift/Boss Time Over Jump Data")]
    public sealed class BossTimeOverJumpData : ScriptableObject
    {
        public const string ResourcePath = "BossTimeOverJumpData";

        /// <summary>자세 하나의 8방향 그림(S, SW, W, NW, N, NE, E, SE).</summary>
        [Serializable]
        public sealed class PoseSet
        {
            public Sprite[] directions = new Sprite[BossTimeOverJumpMath.DirectionCount];

            public Sprite Get(int direction)
            {
                if (directions == null || directions.Length == 0) return null;
                return directions[Mathf.Abs(direction) % directions.Length];
            }
        }

        [Serializable]
        public sealed class BossEntry
        {
            [Tooltip("보스 번호(BossDefinition 순서): 0 철쇄 집행관, 1 영혼 감찰관, 2 영혼 사냥꾼.")]
            public int bossIndex;
            public string bossId;
            [Tooltip("사망 사유에 들어가는 이름. 예: 시간 종료(철쇄 집행관)")]
            public string displayName;
            [Tooltip("시간 종료 대사(점프 직전 화면 가운데에 표시). 줄바꿈은 <br> 대신 실제 줄바꿈을 쓴다.")]
            [TextArea] public string line;
            [Tooltip("점프 그림의 월드 배율 보정. 보스 대기 그림 몸통 크기에 맞춰 가져오기 도구가 계산한 값이다(게임 안 확인 후 조정).")]
            [Min(0.01f)] public float spriteScale = 1f;
            public PoseSet crouch = new PoseSet();
            public PoseSet air = new PoseSet();
            public PoseSet dive = new PoseSet();
            public PoseSet land = new PoseSet();
        }

        [Header("시간(초). 상승·정점·급강하는 12/3 회의 예시값")]
        [Min(0f)] public float dialogueSeconds = 2.2f;
        [Min(0f)] public float crouchSeconds = 0.3f;
        [Min(0.01f)] public float riseSeconds = 0.62f;
        [Min(0f)] public float apexSeconds = 0.08f;
        [Min(0.01f)] public float diveSeconds = 0.14f;

        [Header("높이·이동")]
        [Tooltip("공중 최고 높이(월드 유닛). 화면 위로 너무 사라지지 않게 보스 크기에 맞춰 조정한다.")]
        [Min(0f)] public float peakHeight = 5f;
        [Tooltip("상승 동안 플레이어 쪽으로 이동하는 거리 비율(나머지는 급강하에서 이동).")]
        [Range(0f, 1f)] public float riseDistanceShare = 0.85f;

        [Header("그림자")]
        [Range(0.1f, 1f)] public float shadowMinScale = 0.45f;
        [Range(0f, 1f)] public float shadowAlpha = 0.45f;
        [Min(0.1f)] public float shadowWidth = 3.5f;

        [Header("보스별")]
        public BossEntry[] bosses = new BossEntry[0];

        /// <summary>그 번호의 보스 항목. 없으면 null.</summary>
        public BossEntry Find(int bossIndex)
        {
            if (bosses == null) return null;
            foreach (var entry in bosses)
                if (entry != null && entry.bossIndex == bossIndex) return entry;
            return null;
        }
    }
}
