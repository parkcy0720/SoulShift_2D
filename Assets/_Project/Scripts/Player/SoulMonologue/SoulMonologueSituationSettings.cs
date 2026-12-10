using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 상황 판정 대사(포위·원거리 위협·근접 접근)의 기준값. 설계 문서의 숫자는 확정이 아니라 시험값이다(임시값, 플레이테스트 뒤 조정).
    /// 이 판정은 안내·QA용 혼잣말 신호이며 전투 기능(범위 공격·기본 공격·적 AI)과 연결되지 않는다.
    /// </summary>
    [Serializable]
    public sealed class SoulMonologueSituationSettings
    {
        [Header("공통 (임시값)")]
        [Tooltip("임시값. 적을 검색하는 주기(초).")]
        [Min(0.05f)] public float scanInterval = .25f;
        [Tooltip("임시값. 같은 상황 대사를 다시 말하기까지의 대기(초). 새 런·영혼 상태에서는 초기화된다.")]
        [Min(30f)] public float cooldown = 60f;
        [Tooltip("임시값. 마지막 상황 대사가 '표시된' 뒤 이 시간(초) 안에는 다른 상황 대사도 판정하지 않는다(포위→원거리→근접이 연달아 나오는 것을 막는다). 같은 상황의 반복은 위 쿨다운이 막는다. 새 런에서만 초기화된다.")]
        [Min(0f)] public float sharedGap = 20f;
        [Tooltip("임시값. 검색에 쓰는 충돌체 버퍼 크기. 가득 차면 가까운 순이 아니라 검색된 순서로 잘리므로 크게 둔다.")]
        [Range(16, 256)] public int colliderBuffer = 128;

        [Header("포위 (임시값)")]
        [Tooltip("임시값. 플레이어 반경(유닛) 안의 살아 있는 적만 센다. 여러 충돌체를 가진 같은 적은 한 마리로 센다.")]
        [Min(1f)] public float surroundRadius = 6f;
        [Tooltip("임시값. 반경 안 적 수 기준.")]
        [Min(1)] public int surroundMinEnemies = 6;
        [Tooltip("임시값. 8방향 구역 중 적이 있는 구역 수 기준. 적 수만 보면 한쪽에 몰린 적도 포위가 된다.")]
        [Range(1, 8)] public int surroundMinSectors = 5;
        [Tooltip("임시값. 조건이 이 시간(초) 이상 이어져야 한다.")]
        [Min(0f)] public float surroundSustain = .75f;

        [Tooltip("임시값. 포위 상황에서 HP 비율이 이 값 이하(같으면 포함)이고 현재 몸이 골렘이 아니면 포위 대사 대신 골렘 몸을 찾는 대사를 낸다.")]
        [Range(0f, 1f)] public float lowHpRatio = .5f;

        [Header("원거리 위협 (임시값)")]
        [Tooltip("임시값. 플레이어에서 이 거리(유닛, 화면 안) 안의 원거리 역할 일반 적(보스·엘리트 제외)을 본다. 적이 플레이어를 겨냥하는지는 공개 정보가 없어 쓰지 않는다.")]
        [Min(1f)] public float rangedRadius = 9f;
        [Tooltip("임시값. 원거리 적 말고 주변에 있어야 하는 다른 적 수(검색 반경 안).")]
        [Min(0)] public int rangedMinOthers = 1;
        [Tooltip("임시값. 조건이 이 시간(초) 이상 이어져야 한다.")]
        [Min(0f)] public float rangedSustain = 1f;

        [Header("근접 적 접근 (임시값)")]
        [Tooltip("임시값. 플레이어에서 이 거리(유닛) 안의 근접 역할 적만 본다.")]
        [Min(1f)] public float meleeRadius = 8f;
        [Tooltip("임시값. 거리를 비교하는 간격(초).")]
        [Min(.1f)] public float meleeSampleInterval = .5f;
        [Tooltip("임시값. 적 자신의 이동으로 플레이어와 가까워지는 속도 기준(유닛/초). 플레이어가 움직여 줄어든 거리는 뺀다.")]
        [Min(0f)] public float meleeMinApproachSpeed = .6f;
        [Tooltip("임시값. 이 수 이상의 근접 적이 공격 사거리 밖에서 다가와야 한다.")]
        [Min(1)] public int meleeMinApproachers = 2;
        [Tooltip("임시값. 조건이 이 시간(초) 이상 이어져야 한다.")]
        [Min(0f)] public float meleeSustain = 1f;
    }
}
