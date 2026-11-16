using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.SkillsIntegration
{
    /// <summary>
    /// 숫자키 1~6을 ShopInventory 슬롯 사용으로 잇는다(01 §18.1, #414).
    /// 실제 플레이 중(PLAY, 히트스톱 아님)에만 받는다. Pause·선택·상점·결과 화면은 GameFlow 상태가 PLAY가 아니라 자연히 막힌다.
    /// 보스 등장 연출(경고~입장) 중에도 막는다(2026-11-16 결정, #453 리뷰). 연출이 끝나면 다시 받는다.
    /// 육체·영혼 구분은 하지 않는다. 체력 포션처럼 영혼에서 막을 아이템은 자기 효과 실행기가 거부한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopSlotInput : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private ShopInventory inventory;
        [Tooltip("보스 등장 연출 중에는 숫자키를 막는다. 비워도 동작하지만 연출 중 차단은 꺼진다.")]
        [SerializeField] private BossArrivalSequence bossArrival;

        /// <summary>마지막으로 처리한 사용 시도 결과. 테스트·디버그용.</summary>
        public ShopUseResult LastResult { get; private set; } = ShopUseResult.EmptySlot;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.digit1Key.wasPressedThisFrame) PressSlot(0);
            else if (keyboard.digit2Key.wasPressedThisFrame) PressSlot(1);
            else if (keyboard.digit3Key.wasPressedThisFrame) PressSlot(2);
            else if (keyboard.digit4Key.wasPressedThisFrame) PressSlot(3);
            else if (keyboard.digit5Key.wasPressedThisFrame) PressSlot(4);
            else if (keyboard.digit6Key.wasPressedThisFrame) PressSlot(5);
        }

        /// <summary>슬롯(0~5)을 누른 것으로 처리한다. 쓸 수 없는 때는 false이고 수량은 그대로다.</summary>
        public bool PressSlot(int index)
        {
            if (inventory == null || !CanUseNow())
            {
                return false;
            }

            LastResult = inventory.TryUseSlot(index);
            return LastResult == ShopUseResult.Used;
        }

        /// <summary>지금 숫자키 입력을 받아도 되는지. gameFlow가 없으면 막지 않는다(씬 단독 테스트용).</summary>
        public bool CanUseNow()
        {
            if (gameFlow == null) return true;
            if (!gameFlow.IsPlaying || gameFlow.IsHitStopActive) return false;
            return bossArrival == null || !bossArrival.isActiveAndEnabled || !bossArrival.IsCinematic;
        }

        /// <summary>보스 등장 연출 중 차단에 쓸 연출 시퀀스를 연결한다.</summary>
        public void BindBossArrival(BossArrivalSequence arrival)
        {
            bossArrival = arrival;
        }

        /// <summary>코드·테스트에서 연결한다.</summary>
        public void Bind(GameFlow flow, ShopInventory shop)
        {
            gameFlow = flow;
            inventory = shop;
        }
    }
}
