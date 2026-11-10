namespace SoulShift.Combat
{
    /// <summary>
    /// 적의 "추적 차단" 입구(AD-S07 망자의 발걸음 연결 지점). 제안, 팀 합의 대기.
    /// 차단 중인 적은 대상을 향한 이동만 멈춘다. 이미 공격 사거리 안이면 공격은 계속하고, 기절·밀쳐내기·정지 동작은 그대로다.
    /// 차단은 일시적 오버레이라서 AlwaysChase 정책을 바꾸지 않으며, 모든 출처가 끝나면 바로 추적으로 돌아간다.
    /// 스킬 코드는 대상 Collider의 부모에서 GetComponentInParent&lt;IEnemyChaseBlock&gt;()를 찾아 호출한다.
    /// 효과를 받지 못하는 경우(사망·보스 등 면역·잘못된 인자)에는 false를 반환한다.
    /// </summary>
    public interface IEnemyChaseBlock
    {
        /// <summary>하나라도 유효한 출처가 남아 있으면 true.</summary>
        bool IsChaseBlocked { get; }

        /// <summary>
        /// sourceId 출처로 seconds 동안 추적을 막는다(0 초과 유한). 같은 출처가 다시 걸면 더 긴 남은 시간을 따르고,
        /// 서로 다른 출처는 각자 만료되며 모두 끝나야 풀린다. seconds는 최대 지속 시간으로 잘린다(무한 지속 방지).
        /// </summary>
        bool ApplyChaseBlock(int sourceId, float seconds);

        /// <summary>sourceId 출처만 즉시 해제한다(스킬 상실 등). 다른 출처는 그대로 둔다. 해제할 것이 있었으면 true.</summary>
        bool ReleaseChaseBlock(int sourceId);
    }
}
