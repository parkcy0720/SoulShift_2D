using SoulShift.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.ShopShield
{
    /// <summary>
    /// 상점 쉴드 등록(#416). ShopInventory의 쉴드 효과로 <see cref="ShopShieldEffect.Use"/>를 등록한다.
    /// - 지속 시간은 상품 데이터(ShopProduct.DurationSeconds)가 기준이며 사용할 때마다 읽는다. 없으면 실행기 설정값(Inspector)을 쓴다.
    /// - 실행기·자리 표시자는 씬에 있으면 그것을 쓰고, 없으면 이 오브젝트에 만든다(Main.unity 수정 없음).
    /// - 지속 중 다시 쓰면 Use가 false라 ShopInventory가 수량을 유지한다(#414 규칙).
    /// - 인벤토리가 파괴·재생성되면 다시 찾아 등록한다.
    /// ShopInventory가 있는 씬이 로드되면 자동 설치된다. #467(ShopSlotWiring)과 같은 방식이며, 병합 후에는
    /// ShopSlotWiring.RegisterAll에서 <see cref="RegisterTo"/>를 한 번 더 부르면 한 곳으로 합칠 수 있다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopShieldWiring : MonoBehaviour
    {
        public const string InstalledName = "ShopShieldWiring";
        private const float RediscoverIntervalSeconds = 0.5f;

        [SerializeField, Tooltip("비우면 씬에서 찾는다.")] private ShopInventory inventory;
        [SerializeField, Tooltip("비우면 씬에서 찾고, 없으면 이 오브젝트에 만든다.")] private ShopShieldEffect effect;
        [SerializeField, Tooltip("실행기를 이 오브젝트에 만들 때 자리 표시자 원도 붙인다. 에셋이 정해지면 끈다.")] private bool addPlaceholderVisual = true;

        private ShopInventory registered;
        private float nextSearchTime;

        public ShopInventory RegisteredInventory => registered;

        public ShopShieldEffect Effect => effect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InstallHooks()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallForLoadedScene() => EnsureInstalled();

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstalled();

        /// <summary>ShopInventory가 있고 등록기가 없으면 하나 만든다. 이미 있으면 아무것도 하지 않는다.</summary>
        public static ShopShieldWiring EnsureInstalled()
        {
            var existing = FindFirstObjectByType<ShopShieldWiring>();
            if (existing != null) return existing;
            if (FindFirstObjectByType<ShopInventory>() == null) return null;

            return new GameObject(InstalledName).AddComponent<ShopShieldWiring>();
        }

        /// <summary>코드·테스트에서 대상을 지정한다. null인 항목은 그대로 둔다. 바로 다시 등록한다.</summary>
        public void Bind(ShopInventory shop, ShopShieldEffect shieldEffect = null)
        {
            if (shop != null) inventory = shop;
            if (shieldEffect != null) effect = shieldEffect;
            RegisterAll();
        }

        private void OnEnable() => RegisterAll();

        private void Start() => RegisterAll(); // 인벤토리가 더 늦게 Awake된 씬 대응

        private void OnDisable() => Unregister();

        private void Update()
        {
            if (registered != null || Time.realtimeSinceStartup < nextSearchTime) return;

            nextSearchTime = Time.realtimeSinceStartup + RediscoverIntervalSeconds;
            RegisterAll();
        }

        /// <summary>인벤토리를 찾아 쉴드 효과를 등록한다. 여러 번 불러도 안전하다. 인벤토리가 없으면 false.</summary>
        public bool RegisterAll()
        {
            var shop = inventory != null ? inventory : FindFirstObjectByType<ShopInventory>();
            if (shop == null)
            {
                registered = null;
                return false;
            }

            if (registered != null && registered != shop) Unregister();

            registered = shop;
            RegisterTo(shop);
            return true;
        }

        /// <summary>지정한 인벤토리에 쉴드 효과를 등록한다(#467 ShopSlotWiring과 합칠 때 쓰는 접점).</summary>
        public void RegisterTo(ShopInventory shop)
        {
            if (shop != null) shop.SetUseEffect(ShopProductIds.Shield, UseShield);
        }

        private void Unregister()
        {
            if (registered != null) registered.SetUseEffect(ShopProductIds.Shield, null);
            registered = null;
        }

        private bool UseShield()
        {
            var executor = ResolveEffect();
            if (executor == null) return false;

            var product = registered != null ? registered.FindProduct(ShopProductIds.Shield) : null;
            return executor.Use(product != null ? product.DurationSeconds : 0f);
        }

        private ShopShieldEffect ResolveEffect()
        {
            if (effect != null) return effect;

            effect = FindFirstObjectByType<ShopShieldEffect>();
            if (effect != null) return effect;

            effect = gameObject.AddComponent<ShopShieldEffect>();
            if (addPlaceholderVisual && effect.GetComponent<ShopShieldPlaceholderVisual>() == null) gameObject.AddComponent<ShopShieldPlaceholderVisual>();
            return effect;
        }
    }
}
