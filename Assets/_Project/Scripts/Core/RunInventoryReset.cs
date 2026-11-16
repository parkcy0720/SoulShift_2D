using SoulShift.Skills;
using SoulShift.SkillsIntegration;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 새 런이 시작될 때(GameFlow.RunResetRequested) C의 스킬 슬롯·선택 대기·코인·바닥 드롭을 비운다.
    /// 초기화 호출은 D 담당이다(Skills/README "D의 새 런 시작/재시작 요청에서 ResetInventory()", CoinWallet "ResetForNewRun()").
    /// 꺼진 동안 시작한 새 런도 놓치지 않도록 RunClock과 같이 Awake~OnDestroy 동안 구독한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunInventoryReset : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("플레이어의 스킬 인벤토리. 스킬 상실·획득과 같은 인스턴스를 연결한다.")]
        [SerializeField] private SkillInventory inventory;

        [Tooltip("선택 사항. 있으면 Session.TryResetForNewRun()으로 선택 대기와 인벤토리를 함께 비운다.")]
        [SerializeField] private PlayerSkillSelectionBinding selection;

        [Tooltip("선택 사항. 런 단위 코인 지갑.")]
        [SerializeField] private CoinWallet wallet;

        [Tooltip("선택 사항. 상점 구매 상태(보유 상품·숫자키 슬롯·부활권·최대 체력 증가 횟수, #414).")]
        [SerializeField] private ShopInventory shop;

        [Tooltip("선택 사항. 바닥에 남은 드롭을 새 런에서 되돌린다. 같은 오브젝트의 획득 연출(DropCollectionFeedback)도 함께 비운다.")]
        [SerializeField] private DropSystem drops;

        private bool subscribed;

        private void Awake()
        {
            if (gameFlow == null)
            {
                Debug.LogError("[RunInventoryReset] Inspector 참조가 없습니다: gameFlow", this);
                return;
            }

            gameFlow.RunResetRequested += ResetRun;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested -= ResetRun;
            }
        }

        /// <summary>스킬 슬롯·선택 대기·코인을 새 런 상태로 되돌린다. 꺼진 상태에서도 호출될 수 있다.</summary>
        public void ResetRun()
        {
            // 선택 세션 초기화는 인벤토리 초기화를 포함한다. 세션이 바쁘면(false) 인벤토리만이라도 비운다.
            var sessionReset = selection != null && selection.Session != null && selection.Session.TryResetForNewRun();
            if (!sessionReset && inventory != null)
            {
                inventory.ResetInventory();
            }

            if (wallet != null)
            {
                wallet.ResetForNewRun();
            }

            if (shop != null)
            {
                shop.ResetForNewRun();
            }

            if (drops != null)
            {
                drops.ResetForNewRun();
                // 획득 파티클·효과음도 이전 런 것이 남지 않게 함께 비운다(Skills README #178 D 연결 3).
                var feedback = drops.GetComponent<DropCollectionFeedback>();
                if (feedback != null)
                {
                    feedback.ResetForNewRun();
                }
            }
        }
    }
}
