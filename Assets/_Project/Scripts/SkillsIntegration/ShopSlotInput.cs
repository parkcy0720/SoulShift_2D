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
    /// 보스 등장 연출(BossArrivalSequence.IsCinematic) 중에도 받지 않는다(#481 리뷰 합의, 01 §18.1).
    /// 육체·영혼 구분은 하지 않는다. 체력 포션처럼 영혼에서 막을 아이템은 자기 효과 실행기가 거부한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopSlotInput : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private ShopInventory inventory;
        private BossArrivalSequence arrival;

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
            if (IsBossCinematic()) return false; // 보스 등장 연출(컷씬~필드 확장) 중에는 아이템을 쓰지 못한다. 수량은 그대로다.
            if (gameFlow == null) return true;
            return gameFlow.IsPlaying && !gameFlow.IsHitStopActive;
        }

        private bool IsBossCinematic()
        {
            if (arrival == null) arrival = FindFirstObjectByType<BossArrivalSequence>();
            return arrival != null && arrival.isActiveAndEnabled && arrival.IsCinematic;
        }

        /// <summary>코드·테스트에서 연결한다.</summary>
        public void Bind(GameFlow flow, ShopInventory shop)
        {
            gameFlow = flow;
            inventory = shop;
        }
    }
}
