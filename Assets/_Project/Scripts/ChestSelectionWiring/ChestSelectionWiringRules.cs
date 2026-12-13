using SoulShift.ShopSlotWiring;
using SoulShift.UI;

namespace SoulShift.ChestWiring
{
    /// <summary>선택창에서 고른 환경 공격의 지급 결과를 상자·선택창이 할 일로 바꾼다(#421 #423 #461).</summary>
    public enum ChestGrantAction
    {
        /// <summary>지급했다. 상자를 소비(CompleteSelection)하고 선택창을 닫는다.</summary>
        Complete,

        /// <summary>같은 종류를 이미 5개 가졌다. 선택창·상자는 그대로 두고 안내한다.</summary>
        KeepKindFull,

        /// <summary>새 종류인데 빈 슬롯이 없다. 선택창·상자는 그대로 두고 안내한다.</summary>
        KeepSlotsFull,

        /// <summary>종류·인벤토리가 잘못됐다. 아무것도 지급하지 않고 상자 선택을 보류(DeferSelection)한 뒤 선택창을 닫는다.</summary>
        Defer,
    }

    public static class ChestSelectionWiringRules
    {
        public static ChestGrantAction Decide(EnvironmentGrantResult result)
        {
            switch (result)
            {
                case EnvironmentGrantResult.Granted: return ChestGrantAction.Complete;
                case EnvironmentGrantResult.KindFull: return ChestGrantAction.KeepKindFull;
                case EnvironmentGrantResult.SlotsFull: return ChestGrantAction.KeepSlotsFull;
                default: return ChestGrantAction.Defer;
            }
        }

        /// <summary>선택창 콜백이 돌려줄 값. Defer는 선택창을 호출 쪽이 닫으므로 값은 화면에 쓰이지 않는다(SlotsFull로 둔다).</summary>
        public static ChestChoiceOutcome ToOutcome(ChestGrantAction action)
        {
            switch (action)
            {
                case ChestGrantAction.Complete: return ChestChoiceOutcome.Granted;
                case ChestGrantAction.KeepKindFull: return ChestChoiceOutcome.KindFull;
                default: return ChestChoiceOutcome.SlotsFull;
            }
        }
    }
}
