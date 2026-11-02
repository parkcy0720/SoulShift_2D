using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>
    /// 적이 스킬에서 받는 기절·둔화·밀쳐내기. 플레이어의 PlayerStatusEffects와 같은 이름·시그니처·겹침 규칙이라
    /// 스킬 코드는 대상 Collider의 부모에서 GetComponentInParent&lt;IEnemyStatusEffects&gt;()를 찾아 같은 모양으로 호출하면 된다.
    /// 효과를 받지 못하는 경우(사망·면역·잘못된 인자)에는 false를 반환한다.
    /// </summary>
    public interface IEnemyStatusEffects
    {
        bool IsStunned { get; }
        bool IsSlowed { get; }
        bool IsKnockedBack { get; }

        /// <summary>현재 둔화로 곱해지는 이동 속도 배율(둔화 중이 아니면 1).</summary>
        float SlowMultiplier { get; }

        /// <summary>이동·공격을 멈춘다. 이미 기절 중이면 남은 시간이 더 긴 쪽을 따른다.</summary>
        bool ApplyStun(float seconds);

        /// <summary>이동 속도에 배율을 건다(0 초과 1 이하, 0.7이면 30% 느려짐). 겹치면 더 작은 배율과 더 긴 시간을 따르고 곱하지 않는다.</summary>
        bool ApplySlow(float speedMultiplier, float seconds);

        /// <summary>direction 방향으로 distance 유닛을 seconds 동안 밀어낸다. 밀리는 동안 이동·공격은 멈춘다. 겹치면 새 값으로 바꾼다.</summary>
        bool ApplyKnockback(Vector2 direction, float distance, float seconds = 0.15f);

        void ClearAll();
    }
}
