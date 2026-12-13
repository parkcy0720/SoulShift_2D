using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.EnvironmentAttacks;
using SoulShift.Skills;
using SoulShift.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wiring = SoulShift.ShopSlotWiring.ShopSlotWiring;

namespace SoulShift.ChestWiring
{
    /// <summary>
    /// 보스 상자 → 환경 공격 선택창 → 슬롯 지급 연결(#421 #423 #461).
    /// 상자가 열리면(BossChest.SelectionRequested) ChestSelectionController.Open을 부르고, 고른 번호((EnvironmentAttackKind)index)를
    /// ShopSlotWiring.TryGrantEnvironmentAttack으로 지급한다. 지급되면 CompleteSelection(상자 소비, 재지급 없음),
    /// 종류당 5개·슬롯 6칸이 가득이면 선택창과 상자를 그대로 두고 안내만 바꾼다(D 정책). 선택창을 열 수 없거나 닫기·Esc로 미루면 DeferSelection으로 E 재개봉을 허용한다.
    /// 씬에 직접 배치하지 않아도 ShopInventory가 있는 씬이 로드되면 자동 설치된다(Main.unity 수정 없음). 이미 있으면 중복 설치하지 않는다.
    /// 상자는 BossChestSpawner가 나중에 만들므로 주기적으로 새 상자를 찾아 구독하고, 꺼지면 모두 해제한다.
    /// 어셈블리: BossChest·ChestSelectionController·GameFlow가 모두 기본 어셈블리(Assembly-CSharp)라 별도 asmdef로는 참조할 수 없어 같은 어셈블리에 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChestSelectionWiring : MonoBehaviour
    {
        public const string InstalledName = "ChestSelectionWiring";
        private const float RediscoverIntervalSeconds = 0.5f;

        [SerializeField, Tooltip("비우면 씬에서 찾는다.")] private ChestSelectionController selection;
        [SerializeField, Tooltip("비우면 씬에서 찾는다.")] private ShopInventory inventory;

        private readonly HashSet<BossChest> subscribed = new HashSet<BossChest>();
        private readonly HashSet<BossChestSpawner> spawners = new HashSet<BossChestSpawner>();
        private float nextSearchTime;
        private bool warnedMissingSelection;

        /// <summary>지금 구독 중인 상자 수(시험용).</summary>
        public int SubscribedCount => subscribed.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InstallHooks()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallForLoadedScene() => EnsureInstalled();

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstalled();

        /// <summary>ShopInventory가 있고 연결이 없으면 하나 만든다. 이미 있으면 아무것도 하지 않는다.</summary>
        public static ChestSelectionWiring EnsureInstalled()
        {
            var existing = FindFirstObjectByType<ChestSelectionWiring>();
            if (existing != null) return existing;
            if (FindFirstObjectByType<ShopInventory>() == null) return null;

            return new GameObject(InstalledName).AddComponent<ChestSelectionWiring>();
        }

        /// <summary>코드·테스트에서 대상을 직접 지정한다. null인 항목은 그대로 둔다.</summary>
        public void Bind(ChestSelectionController controller, ShopInventory shop)
        {
            if (controller != null) selection = controller;
            if (shop != null) inventory = shop;
        }

        private void OnEnable() => Discover();

        private void OnDisable()
        {
            foreach (var chest in subscribed)
            {
                if (chest == null) continue;
                chest.SelectionRequested -= OnSelectionRequested;
                chest.RewardOffered -= OnRewardOffered;
            }

            subscribed.Clear();
            foreach (var spawner in spawners)
                if (spawner != null) spawner.ChestCreated -= SubscribeChest;
            spawners.Clear();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextSearchTime) return;
            nextSearchTime = Time.unscaledTime + RediscoverIntervalSeconds;
            Discover();
        }

        /// <summary>씬의 상자를 찾아 아직 구독하지 않은 것만 구독하고, 사라진 상자는 목록에서 지운다.</summary>
        public void Discover()
        {
            subscribed.RemoveWhere(chest => chest == null);
            spawners.RemoveWhere(spawner => spawner == null);
            foreach (var spawner in FindObjectsByType<BossChestSpawner>(FindObjectsSortMode.None))
                if (spawners.Add(spawner)) spawner.ChestCreated += SubscribeChest;

            foreach (var chest in FindObjectsByType<BossChest>(FindObjectsSortMode.None))
                SubscribeChest(chest);
        }

        private void SubscribeChest(BossChest chest)
        {
            if (chest == null || subscribed.Contains(chest)) return;
            if (chest.HasRewardOffer)
            {
                if (selection == null) selection = FindFirstObjectByType<ChestSelectionController>();
                if (selection == null) return;
                chest.RewardOffered += OnRewardOffered;
            }
            else
            {
                chest.SelectionRequested += OnSelectionRequested;
            }
            subscribed.Add(chest);
        }

        private void OnRewardOffered(BossChest chest, BossChestRewardSession session)
        {
            var shop = inventory != null ? inventory : FindFirstObjectByType<ShopInventory>();
            var potionIcon = shop != null ? shop.FindProduct(ShopProductIds.HealthPotion)?.Icon : null;
            if (selection == null || !selection.OpenReward(session, potionIcon))
                session.Dismiss();
        }

        private void OnSelectionRequested(BossChest chest)
        {
            if (chest == null) return;

            var controller = selection != null ? selection : FindFirstObjectByType<ChestSelectionController>();
            var shop = inventory != null ? inventory : FindFirstObjectByType<ShopInventory>();
            if (controller == null || shop == null)
            {
                if (!warnedMissingSelection)
                {
                    warnedMissingSelection = true;
                    Debug.LogWarning("[ChestSelectionWiring] ChestSelectionController 또는 ShopInventory가 씬에 없어 선택창을 열 수 없습니다. 상자는 보류되어 E로 다시 열 수 있습니다.", this);
                }

                chest.DeferSelection();
                return;
            }

            var opened = controller.Open(index => Choose(chest, controller, shop, index), chest.DeferSelection);
            if (!opened) chest.DeferSelection();
        }

        private static ChestChoiceOutcome Choose(BossChest chest, ChestSelectionController controller, ShopInventory shop, int index)
        {
            // 이미 소비된 상자에서는 다시 지급하지 않는다(이중 확인 방지).
            if (chest == null || chest.IsConsumed) return ChestChoiceOutcome.Granted;

            var result = Wiring.TryGrantEnvironmentAttack(shop, (EnvironmentAttackKind)index);
            var action = ChestSelectionWiringRules.Decide(result);
            switch (action)
            {
                case ChestGrantAction.Complete:
                    chest.CompleteSelection();
                    break;
                case ChestGrantAction.Defer:
                    chest.DeferSelection();
                    controller.CloseAndDefer();
                    break;
            }

            return ChestSelectionWiringRules.ToOutcome(action);
        }
    }
}
