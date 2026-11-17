#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.ShopShield.Tests
{
    /// <summary>
    /// 상점 쉴드(#416) 시험. 가짜 호스트로 실행기 규칙(지속·재사용 불가·정지·정리)을, 실제 Player 프리팹으로
    /// 피해·기절·둔화·밀쳐내기·끌어당김 차단과 붕괴(영혼 시간) 지속을 확인한다.
    /// Player 어셈블리는 직접 참조할 수 없어 기존 시험처럼 리플렉션으로 접근한다.
    /// </summary>
    public sealed class ShopShieldPlayModeTests
    {
        private sealed class StubHost : MonoBehaviour, IPlayerShieldHost
        {
            public bool IsShielded { get; private set; }
            public void SetShielded(bool on) => IsShielded = on;
            public void ClearExternally() => IsShielded = false; // 새 판 시작·사망과 같은 외부 정리
        }

        private readonly List<Object> created = new List<Object>();
        private StubHost host;
        private ShopShieldEffect effect;

        private static Type TypeOf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);

        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods()
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);

        private static T Get<T>(object target, string property) => (T)target.GetType().GetProperty(property).GetValue(target);

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var go = new GameObject("ShieldTest");
            created.Add(go);
            host = go.AddComponent<StubHost>();
            effect = go.AddComponent<ShopShieldEffect>();
            effect.Bind(host);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var instance in created)
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }

            created.Clear();
        }

        // ── 실행기 규칙(가짜 호스트) ───────────────────────────────

        [Test]
        public void UseTurnsShieldOnAndFiresActivated()
        {
            var activated = 0;
            effect.Activated += () => activated++;

            Assert.That(effect.Use(), Is.True);

            Assert.That(effect.IsActive, Is.True);
            Assert.That(host.IsShielded, Is.True);
            Assert.That(effect.Remaining, Is.EqualTo(5f).Within(0.001f), "기본 5초");
            Assert.That(activated, Is.EqualTo(1));
        }

        [Test]
        public void SecondUseWhileActiveIsRejectedAndDoesNotExtend()
        {
            effect.Use(2f);

            Assert.That(effect.Use(9f), Is.False);
            Assert.That(effect.Duration, Is.EqualTo(2f));
        }

        [Test]
        public void UseWithoutPlayerReturnsFalse()
        {
            effect.Bind(null);
            Object.DestroyImmediate(host);
            host = null;

            Assert.That(effect.Use(), Is.False);
            Assert.That(effect.IsActive, Is.False);
        }

        [UnityTest]
        public IEnumerator ShieldExpiresAfterDurationAndAllowsReuse()
        {
            var deactivated = 0;
            effect.Deactivated += () => deactivated++;
            effect.Use(0.3f);

            yield return new WaitForSeconds(0.6f);

            Assert.That(effect.IsActive, Is.False);
            Assert.That(host.IsShielded, Is.False);
            Assert.That(deactivated, Is.EqualTo(1));
            Assert.That(effect.Use(0.3f), Is.True, "지속이 끝나면 다시 쓸 수 있다");
        }

        [UnityTest]
        public IEnumerator DurationStopsWhileTimeIsStopped()
        {
            effect.Use(1f);
            yield return null;
            Time.timeScale = 0f; // 일시정지·선택창·상점은 timeScale 0
            var before = effect.Remaining;

            yield return new WaitForSecondsRealtime(0.4f);

            Assert.That(effect.IsActive, Is.True);
            Assert.That(effect.Remaining, Is.EqualTo(before).Within(0.0001f), "정지 중에는 남은 시간이 줄지 않는다");

            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.2f);
            Assert.That(effect.Remaining, Is.LessThan(before));
        }

        [UnityTest]
        public IEnumerator HostClearingShieldEndsEffect()
        {
            effect.Use(5f);
            yield return null;

            host.ClearExternally(); // 새 판 시작·사망
            yield return null;

            Assert.That(effect.IsActive, Is.False);
            Assert.That(effect.Remaining, Is.EqualTo(0f));
        }

        [Test]
        public void DisablingEffectEndsShield()
        {
            effect.Use(5f);

            effect.enabled = false;

            Assert.That(host.IsShielded, Is.False);
            Assert.That(effect.Use(), Is.False, "꺼진 실행기는 쓸 수 없다");
        }

        [Test]
        public void PlaceholderVisualShowsOnlyWhileActive()
        {
            var visual = effect.gameObject.AddComponent<ShopShieldPlaceholderVisual>();
            Assert.That(visual.IsShown, Is.False);

            effect.Use();
            Assert.That(visual.IsShown, Is.True);
            Assert.That(host.transform.Find(ShopShieldPlaceholderVisual.VisualName), Is.Not.Null);

            effect.End();
            Assert.That(visual.IsShown, Is.False);
        }

        // ── 상점 슬롯 연결(수량 규칙) ─────────────────────────────

        private ShopInventory NewInventory(out ShopShieldWiring wiring)
        {
            var go = new GameObject("ShieldInventory");
            created.Add(go);
            var wallet = go.AddComponent<CoinWallet>();
            var shop = go.AddComponent<ShopInventory>();
            shop.Bind(wallet);
            wallet.TryAdd(100000);
            wiring = new GameObject("ShieldWiring").AddComponent<ShopShieldWiring>();
            created.Add(wiring.gameObject);
            wiring.Bind(shop, effect);
            return shop;
        }

        private static int SlotOf(ShopInventory shop, string id)
        {
            for (var i = 0; i < ShopInventory.SlotCount; i++)
            {
                if (shop.GetSlot(i).ProductId == id) return i;
            }

            return -1;
        }

        [Test]
        public void ReuseWhileActiveKeepsItemCount()
        {
            var shop = NewInventory(out _);
            shop.TryPurchase(ShopProductIds.Shield);
            shop.TryPurchase(ShopProductIds.Shield);
            var slot = SlotOf(shop, ShopProductIds.Shield);

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));
            Assert.That(shop.CountOf(ShopProductIds.Shield), Is.EqualTo(1));
            Assert.That(effect.Duration, Is.EqualTo(5f), "상품 데이터 DurationSeconds 기준");

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Rejected), "지속 중 재사용 거부");
            Assert.That(shop.CountOf(ShopProductIds.Shield), Is.EqualTo(1), "아이템 유지");

            effect.End();
            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));
            Assert.That(shop.CountOf(ShopProductIds.Shield), Is.EqualTo(0));
        }

        [Test]
        public void WiringCreatesExecutorWhenSceneHasNone()
        {
            var shop = NewInventory(out var wiring);
            Object.DestroyImmediate(effect);
            effect = null;
            Object.DestroyImmediate(host); // 플레이어(호스트)가 없는 씬
            host = null;
            var spare = new GameObject("NoExecutorWiring").AddComponent<ShopShieldWiring>();
            created.Add(spare.gameObject);
            spare.Bind(shop);

            shop.TryPurchase(ShopProductIds.Shield);
            var slot = SlotOf(shop, ShopProductIds.Shield);

            // 플레이어(호스트)가 씬에 없으므로 실행기는 만들어지지만 사용은 거부되고 수량은 유지된다.
            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Rejected));
            Assert.That(shop.CountOf(ShopProductIds.Shield), Is.EqualTo(1));
            Assert.That(spare.Effect, Is.Not.Null);
            Assert.That(wiring, Is.Not.Null);
        }

        [Test]
        public void EnsureInstalledNeedsInventoryAndDoesNotDuplicate()
        {
            foreach (var old in Object.FindObjectsByType<ShopShieldWiring>(FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            foreach (var old in Object.FindObjectsByType<ShopInventory>(FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            Assert.That(ShopShieldWiring.EnsureInstalled(), Is.Null);

            var go = new GameObject("Inv");
            created.Add(go);
            var shop = go.AddComponent<ShopInventory>();
            var first = ShopShieldWiring.EnsureInstalled();
            Assert.That(first, Is.Not.Null);
            created.Add(first.gameObject);
            Assert.That(ShopShieldWiring.EnsureInstalled(), Is.SameAs(first));
            Assert.That(first.RegisteredInventory, Is.SameAs(shop));
        }

        // ── 실제 Player 프리팹 ────────────────────────────────────

        private GameObject player;
        private Component state, status, movement;

        private void SpawnPlayer(bool body)
        {
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            created.Add(player);
            player.transform.position = Vector3.zero;
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            movement = player.GetComponent(TypeOf("SoulShift.Player.PlayerMovement"));
            if (body) Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
            effect.Bind((IPlayerShieldHost)state);
        }

        private float Hp => Get<float>(state, "CurrentHp");
        private bool TakeDamage(float amount, GameObject source = null) => (bool)state.GetType().GetMethod("TakeDamage", new[] { typeof(float), typeof(GameObject) }).Invoke(state, new object[] { amount, source });

        [Test]
        public void ShieldBlocksEveryDamagePathAndRestoresAfterwards()
        {
            SpawnPlayer(true);
            var attacker = new GameObject("Attacker");
            created.Add(attacker);
            var start = Hp;
            Assert.That(effect.Use(), Is.True);

            Assert.That(TakeDamage(20f, attacker), Is.False, "근접·투사체·보스 패턴(source 있음)");
            Assert.That((bool)state.GetType().GetMethod("TakeDamage", new[] { typeof(float) }).Invoke(state, new object[] { 20f }), Is.False, "보스 환경 공격(source 없음)");
            Assert.That(Hp, Is.EqualTo(start));

            effect.End();
            Assert.That(TakeDamage(20f, attacker), Is.True, "쉴드가 끝나면 피해 복구");
            Assert.That(Hp, Is.EqualTo(start - 20f));
        }

        [Test]
        public void ShieldBlocksStunSlowKnockbackAndPull()
        {
            SpawnPlayer(true);
            effect.Use();

            Assert.That(Call(status, "ApplyStun", 1f), Is.False);
            Assert.That(Call(status, "ApplySlow", 0.5f, 1f), Is.False);
            Assert.That(Call(status, "ApplyKnockback", Vector2.right, 2f, 0.15f), Is.False);
            Assert.That(Call(status, "BeginPull", this, new Vector2(5f, 0f), 6f, 1f, PullKind.Chain), Is.False);
            Assert.That(Get<bool>(status, "IsStunned"), Is.False);
            Assert.That(Get<bool>(status, "IsSlowed"), Is.False);
            Assert.That(Get<bool>(status, "IsKnockedBack"), Is.False);
            Assert.That(Get<bool>(status, "IsPulled"), Is.False);

            effect.End();
            Assert.That(Call(status, "ApplyStun", 1f), Is.True, "쉴드가 끝나면 상태이상 복구");
            Assert.That(Call(status, "ApplySlow", 0.5f, 1f), Is.True);
            Assert.That(Call(status, "ApplyKnockback", Vector2.right, 2f, 0.15f), Is.True);
        }

        [UnityTest]
        public IEnumerator SoulCanUseShieldAndCollapseTimerKeepsDecreasing()
        {
            SpawnPlayer(false);
            Assert.That(Get<object>(state, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That(effect.Use(), Is.True, "영혼 상태에서도 사용할 수 있다");
            var before = Get<float>(state, "SoulTimeRemaining");

            yield return new WaitForSeconds(0.3f);

            Assert.That(effect.IsActive, Is.True);
            Assert.That(Get<float>(state, "SoulTimeRemaining"), Is.LessThan(before - 0.1f), "붕괴 자연 감소는 쉴드 중에도 계속");
        }

        [UnityTest]
        public IEnumerator BodyCollapseTimerKeepsDecreasingAfterLeavingBodyWhileShielded()
        {
            SpawnPlayer(true);
            effect.Use();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true));
            Call(state, "LeaveBody", Enum.Parse(TypeOf("SoulShift.Player.BodyLeaveReason"), "Voluntary"));
            var before = Get<float>(state, "SoulTimeRemaining");

            yield return new WaitForSeconds(0.3f);

            Assert.That(Get<float>(state, "SoulTimeRemaining"), Is.LessThan(before - 0.1f));
        }

        [UnityTest]
        public IEnumerator NewRunClearsShieldAndVisual()
        {
            SpawnPlayer(true);
            var visual = effect.gameObject.AddComponent<ShopShieldPlaceholderVisual>();
            effect.Use();
            Assert.That(visual.IsShown, Is.True);

            Call(state, "ResetForNewRun");
            Assert.That(Get<bool>(state, "IsShielded"), Is.False);
            yield return null;

            Assert.That(effect.IsActive, Is.False);
            Assert.That(visual.IsShown, Is.False);
            Assert.That(effect.Use(), Is.True, "새 판에서 다시 쓸 수 있다");
        }

        [UnityTest]
        public IEnumerator DeathClearsShield()
        {
            SpawnPlayer(true);
            effect.Use();
            LogAssert.Expect(LogType.Warning, new Regex("GameFlow"));

            state.GetType().GetMethod("RequestGameOver", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(state, new object[] { "시험" });
            yield return null;

            Assert.That(Get<bool>(state, "IsShielded"), Is.False);
            Assert.That(effect.IsActive, Is.False);
        }

        [Test]
        public void SoulIsAlreadyImmuneSoShieldChangesNothingThere()
        {
            SpawnPlayer(false);
            effect.Use();

            Assert.That(TakeDamage(10f), Is.False);
            Assert.That(Call(status, "ApplyStun", 1f), Is.False);
        }
    }
}
#endif
