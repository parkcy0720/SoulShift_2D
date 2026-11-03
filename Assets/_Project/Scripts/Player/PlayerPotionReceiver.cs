using System;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 물약을 먹었을 때 플레이어 HP를 회복한다. C의 DropCollector가 이 컴포넌트를 PotionReceiver로 호출한다.
    /// 회복량은 물약이 생성될 때 정해진 값을 그대로 받고, 상한과 소비 정책은 PlayerStateController.Heal이 정한다.
    /// 최대 HP이거나 영혼 상태이면 회복하지 않고 false를 반환하므로 물약은 바닥에 남는다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController))]
    [DisallowMultipleComponent]
    public sealed class PlayerPotionReceiver : PotionReceiver
    {
        private PlayerStateController player;

        private void Awake() => player = GetComponent<PlayerStateController>();

        public override bool TryReceivePotion(int amount)
        {
            if (player == null || amount <= 0) return false;

            var before = player.CurrentHp;
            try
            {
                return player.Heal(amount);
            }
            catch (Exception exception)
            {
                // HP는 Heal이 알림 전에 확정한다. 알림 구독자의 예외로 이미 먹은 물약이 되살아나지 않게,
                // 회복이 반영됐으면 받아들인 것으로 본다.
                Debug.LogException(exception, this);
                return player.CurrentHp > before;
            }
        }
    }
}
