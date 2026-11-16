using SoulShift.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>
    /// 상점 최대 체력 증가(#419)를 플레이어 최대 HP에 연결한다. ShopInventory.MaxHealthBonus(구매 횟수 × 증가량, 한도·초기화는 ShopInventory가 관리)를
    /// 읽어 PlayerStateController.SetShopMaxHpBonus로 넘긴다. 최대 체력 증가는 숫자키 슬롯을 쓰지 않는 즉시 적용 상품이다.
    /// ShopInventory.Changed(구매·새 판 초기화)를 받아 바뀐 값만 반영하므로 영혼 상태에서 산 가산도 다음 육체 진입에 반영된다.
    /// Main 씬은 건드리지 않고, 플레이어가 있는 씬이 열리면 자동으로 붙는다(RuntimeInitializeOnLoadMethod).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed class PlayerShopMaxHp : MonoBehaviour
    {
        [Tooltip("비우면 씬에서 ShopInventory를 찾는다.")]
        [SerializeField] private ShopInventory shop;

        private PlayerStateController player;
        private ShopInventory subscribed;

        /// <summary>코드·테스트에서 상점을 직접 연결한다. 이전 연결은 해제한다.</summary>
        public void Bind(ShopInventory inventory)
        {
            shop = inventory;
            Subscribe();
        }

        private void Awake() => player = GetComponent<PlayerStateController>();

        private void OnEnable() => Subscribe();

        private void OnDisable() => Unsubscribe();

        private void Update()
        {
            // 상점이 나중에 생기는 씬도 놓치지 않도록, 찾을 때까지만 매 프레임 확인한다.
            if (subscribed == null) Subscribe();
        }

        private void Subscribe()
        {
            if (shop == null) shop = FindFirstObjectByType<ShopInventory>();
            if (shop == subscribed) return;

            Unsubscribe();
            if (shop == null) return;

            subscribed = shop;
            subscribed.Changed += Sync;
            Sync();
        }

        private void Unsubscribe()
        {
            if (subscribed != null) subscribed.Changed -= Sync;
            subscribed = null;
        }

        private void Sync()
        {
            if (player != null && subscribed != null) player.SetShopMaxHpBonus(subscribed.MaxHealthBonus);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachToPlayers();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToPlayers();

        private static void AttachToPlayers()
        {
            foreach (var controller in FindObjectsByType<PlayerStateController>(FindObjectsSortMode.None))
            {
                if (!controller.TryGetComponent<PlayerShopMaxHp>(out _)) controller.gameObject.AddComponent<PlayerShopMaxHp>();
            }
        }
    }
}
