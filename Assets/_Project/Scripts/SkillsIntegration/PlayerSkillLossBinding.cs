using System;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>
    /// A가 확정한 육체 소멸을 C의 스킬 상실에 연결한다.
    /// 육체와 함께 파괴되지 않는 플레이어 오브젝트에 인벤토리와 함께 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController), typeof(SkillInventory))]
    public sealed class PlayerSkillLossBinding : MonoBehaviour
    {
        private PlayerStateController player;
        private SkillInventory inventory;

        /// <summary>Raised after the slot is cleared. Supplies the former slot index and contents.</summary>
        public event Action<int, SkillSlot> SkillLost;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            inventory = GetComponent<SkillInventory>();
            // 게임 규칙 연결이므로 컴포넌트 비활성 중에도 확정된 전환을 반영한다.
            // OnEnable에서 다시 구독하지 않아 재활성화로 중복 상실하지 않는다.
            player.BodyDissolved += OnBodyDissolved;
        }

        private void OnDestroy()
        {
            if (player != null) player.BodyDissolved -= OnBodyDissolved;
        }

        private void OnBodyDissolved(BodyDefinition lostBody, BodyLeaveReason reason)
        {
            // 초기화·직접 육체 교체에서는 A가 이 이벤트를 발생시키지 않는다. 붕괴 0·자발 이탈·HP 0(#620)은 모두 이 이벤트로 한 번만 온다.
            // 빈 인벤토리는 API에서 알림·난수 소비 없이 생략한다.
            if (inventory != null && inventory.TryLoseRandomSkill(out var slotIndex, out var lostSkill))
                SkillLost?.Invoke(slotIndex, lostSkill);
        }
    }
}
