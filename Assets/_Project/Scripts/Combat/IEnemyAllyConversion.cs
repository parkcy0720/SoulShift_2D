namespace SoulShift.Combat
{
    /// <summary>
    /// 적의 "아군 전환" 입구(AD-S06 정신 지배 연결 지점). 제안, 팀 합의 대기.
    /// 아군이 된 적은 플레이어를 타깃·피해 대상으로 삼지 않고, 가장 가까운 비아군 적을 공격한다.
    /// 전환은 일시적 오버레이이며 만료·사망·새 런·컴포넌트 비활성에서 원래 동작(플레이어 추적·공격)으로 돌아간다.
    /// 스킬 코드는 대상 Collider의 부모에서 GetComponentInParent&lt;IEnemyAllyConversion&gt;()를 찾아 호출한다.
    /// 효과를 받지 못하는 경우(사망·보스 등 면역·동시 아군 수 상한·잘못된 인자)에는 false를 반환한다.
    /// </summary>
    public interface IEnemyAllyConversion
    {
        /// <summary>유효한 전환 출처가 하나라도 남아 있으면 true.</summary>
        bool IsAlly { get; }

        /// <summary>
        /// sourceId 출처로 seconds 동안 아군으로 전환한다(0 초과 유한). 같은 출처가 다시 걸면 더 긴 남은 시간을 따르고,
        /// 서로 다른 출처는 각자 만료되며 모두 끝나야 원복한다. seconds는 최대 지속 시간으로 잘린다(무한 지속 방지).
        /// </summary>
        bool ConvertToAlly(int sourceId, float seconds);

        /// <summary>sourceId 출처만 즉시 해제한다(스킬 상실 등). 다른 출처는 그대로 둔다. 해제할 것이 있었으면 true.</summary>
        bool ReleaseAlly(int sourceId);
    }
}
