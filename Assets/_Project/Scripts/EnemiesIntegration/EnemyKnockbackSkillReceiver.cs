using SoulShift.Enemies;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 스킬(골렘 대지의 맥동)의 밀쳐내기 요청을 적의 상태이상 수신부로 전달한다. 면역·사망·겹침 규칙은 EnemyStatusEffects가 정한다.
    /// 받지 못하면 false를 돌려주며, 이는 이미 적용된 피해를 취소하지 않는다(C의 계약).
    /// 맵 경계·장애물은 기존 밀쳐내기(EnemyBrain2D가 속도를 반영하는 방식)의 물리 규칙을 따른다.
    /// 플레이어 쪽 수신부는 A 소유라 여기서 만들지 않는다.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyStatusEffects))]
    public sealed class EnemyKnockbackSkillReceiver : MonoBehaviour, ISkillKnockbackReceiver
    {
        private EnemyStatusEffects status;

        private void Awake() => status = GetComponent<EnemyStatusEffects>();

        public bool TryKnockback(Vector2 direction, float distance)
        {
            if (status == null) status = GetComponent<EnemyStatusEffects>();
            return isActiveAndEnabled && status != null && status.isActiveAndEnabled
                && status.ApplyKnockback(direction, distance, EnemyStatusEffects.DefaultKnockbackSeconds);
        }
    }
}
