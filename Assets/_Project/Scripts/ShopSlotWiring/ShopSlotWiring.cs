using System;
using SoulShift.EnvironmentAttacks;
using SoulShift.ShopEffects;
using SoulShift.ShopFreeze;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.ShopSlotWiring
{
    /// <summary>
    /// 상점 슬롯 연결(#417 #418 #423). 메테오·얼리기·환경 공격 3종의 실행기를 ShopInventory.SetUseEffect에 등록한다.
    /// - 수치 기준은 상품 데이터다: 사용할 때마다 메테오 피해(Amount)·얼리기 시간(DurationSeconds)을 실행기에 밀어 넣는다.
    ///   상품 데이터에 없는 값(메테오 개수·간격·반경)은 실행기 값을 그대로 둔다.
    /// - 등록 효과는 대상 실행기를 사용 시점에 찾는다(없으면 이 오브젝트에 만든다). 실행기가 다시 만들어져도 등록은 유효하다.
    /// - 인벤토리가 파괴·재생성되면 Update가 새 인벤토리를 찾아 다시 등록한다. 같은 인벤토리에 여러 번 등록해도 마지막 등록이 유효하다.
    /// - 효과가 막히면(Cast/Use가 false) ShopInventory가 수량을 유지한다(#414 규칙).
    /// 씬에 직접 배치하지 않아도 ShopInventory가 있는 씬이 로드되면 자동 설치된다(Main.unity 수정 없음).
    /// 쉴드·체력 포션·순간이동(#415 #416 #419, A 담당)은 같은 방식으로 붙인다: ShopInventory.SetUseEffect(ShopProductIds.X, () => 실행기.Use()) 한 줄이다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopSlotWiring : MonoBehaviour
    {
        public const string InstalledName = "ShopSlotWiring";
        private const float RediscoverIntervalSeconds = 0.5f;

        [SerializeField, Tooltip("비우면 씬에서 찾는다.")] private ShopInventory inventory;
        [SerializeField, Tooltip("비우면 씬에서 찾고, 없으면 사용할 때 이 오브젝트에 만든다.")] private ShopMeteorEffect meteor;
        [SerializeField] private ShopFreezeEffect freeze;
        [SerializeField] private PlayerEnvironmentAttack environmentAttack;
        [SerializeField, Tooltip("실행기가 씬에 없을 때 사용 시점에 이 오브젝트에 만든다. 끄면 실행기가 없을 때 사용이 거부된다(수량 유지).")] private bool createMissingExecutors = true;

        private ShopInventory registered;
        private float nextSearchTime;

        /// <summary>지금 효과를 등록해 둔 인벤토리. 없으면 null.</summary>
        public ShopInventory RegisteredInventory => registered;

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
        public static ShopSlotWiring EnsureInstalled()
        {
            var existing = FindFirstObjectByType<ShopSlotWiring>();
            if (existing != null) return existing;
            if (FindFirstObjectByType<ShopInventory>() == null) return null;

            return new GameObject(InstalledName).AddComponent<ShopSlotWiring>();
        }

        /// <summary>환경 공격(#423) 지급: 코인 없이 슬롯 풀에 넣는다. 종류당 최대 5개, 슬롯이 가득 차면 false(아무것도 바뀌지 않음).</summary>
        public static bool TryGrantEnvironmentAttack(ShopInventory shop, EnvironmentAttackKind kind)
        {
            var id = ShopSlotWiringRules.EnvironmentItemId(kind);
            return shop != null && id != null && shop.TryGrant(id, EnvironmentAttackRules.MaxHoldPerKind);
        }

        /// <summary>선택창이 카드를 보여 주기 전에 지급 가능한지 묻는다(상자 선택 보류 규칙 #421에 쓴다).</summary>
        public static bool CanGrantEnvironmentAttack(ShopInventory shop, EnvironmentAttackKind kind)
        {
            var id = ShopSlotWiringRules.EnvironmentItemId(kind);
            return shop != null && id != null && shop.CanGrant(id, EnvironmentAttackRules.MaxHoldPerKind);
        }

        /// <summary>코드·테스트에서 대상을 직접 지정한다. null인 항목은 그대로 둔다. 바로 다시 등록한다.</summary>
        public void Bind(ShopInventory shop, ShopMeteorEffect meteorEffect = null, ShopFreezeEffect freezeEffect = null,
            PlayerEnvironmentAttack attack = null)
        {
            if (shop != null) inventory = shop;
            if (meteorEffect != null) meteor = meteorEffect;
            if (freezeEffect != null) freeze = freezeEffect;
            if (attack != null) environmentAttack = attack;
            RegisterAll();
        }

        private void OnEnable() => RegisterAll();

        private void Start() => RegisterAll(); // 인벤토리가 더 늦게 Awake된 씬 대응

        private void OnDisable() => Unregister();

        private void Update()
        {
            if (registered != null || Time.unscaledTime < nextSearchTime) return;

            nextSearchTime = Time.unscaledTime + RediscoverIntervalSeconds;
            RegisterAll();
        }

        /// <summary>인벤토리를 찾아 4종(메테오·얼리기·환경 공격 3종)을 등록한다. 여러 번 불러도 안전하다. 인벤토리가 없으면 false.</summary>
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
            shop.SetUseEffect(ShopProductIds.Meteor, UseMeteor);
            shop.SetUseEffect(ShopProductIds.Freeze, UseFreeze);
            foreach (EnvironmentAttackKind kind in Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                var captured = kind;
                shop.SetUseEffect(ShopSlotWiringRules.EnvironmentItemId(kind), () => UseEnvironment(captured));
            }

            return true;
        }

        private void Unregister()
        {
            var shop = registered;
            registered = null;
            if (shop == null) return;

            shop.SetUseEffect(ShopProductIds.Meteor, null);
            shop.SetUseEffect(ShopProductIds.Freeze, null);
            foreach (EnvironmentAttackKind kind in Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                shop.SetUseEffect(ShopSlotWiringRules.EnvironmentItemId(kind), null);
            }
        }

        /// <summary>메테오를 쓴다. 상품 피해(Amount)를 실행기에 먼저 반영한다. 실행기가 불가하면 false(수량 유지).</summary>
        public bool UseMeteor()
        {
            if (this == null) return false;
            var effect = Resolve(ref meteor);
            if (effect == null) return false;

            var product = registered != null ? registered.FindProduct(ShopProductIds.Meteor) : null;
            if (ShopSlotWiringRules.TryBuildMeteorSettings(product, effect.MeteorCount, effect.SpawnInterval, effect.BlastRadius,
                    out var count, out var interval, out var radius, out var damage))
            {
                effect.Configure(count, interval, radius, damage);
            }

            return effect.Cast();
        }

        /// <summary>얼리기를 쓴다. 상품 지속 시간(DurationSeconds)을 실행기에 먼저 반영한다.</summary>
        public bool UseFreeze()
        {
            if (this == null) return false;
            var effect = Resolve(ref freeze);
            if (effect == null) return false;

            var product = registered != null ? registered.FindProduct(ShopProductIds.Freeze) : null;
            if (ShopSlotWiringRules.TryGetFreezeSeconds(product, out var seconds)) effect.Configure(seconds);

            return effect.Cast();
        }

        /// <summary>환경 공격을 쓴다. 화면 안 대상이 없으면 false(수량 유지).</summary>
        public bool UseEnvironment(EnvironmentAttackKind kind)
        {
            if (this == null) return false;
            var attack = Resolve(ref environmentAttack);
            return attack != null && attack.Use(kind);
        }

        private T Resolve<T>(ref T cached) where T : Component
        {
            if (cached != null) return cached;

            cached = FindFirstObjectByType<T>();
            if (cached == null && createMissingExecutors) cached = gameObject.AddComponent<T>();
            return cached;
        }
    }
}
