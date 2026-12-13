#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// #637: 상점·용암·발판·환경 공격·사망 슬로우 소리가 SoulSfxBindings를 거쳐 한 번씩만 나고,
    /// 12개 음성 제한·정지·재시작 규칙 안에서 동작하는지 확인한다. 이벤트는 소유 시스템의 이벤트 필드를 직접 호출해 흉내 낸다
    /// (상점 UI·용암 맵·발판 맵을 통째로 짓지 않고 이 연결만 본다). 실제 청취는 NOT_RUN이다.
    /// </summary>
    public sealed class SoulSfxIssue637PlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<string> accepted = new List<string>();
        private Action<string> acceptedHandler;
        private Component flow, bank, shopView, plateMap, lavaMap, envAttack, bindings;
        private GameObject player;

        private static Type Core(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static Type EnvType(string name) => Type.GetType(name + ", SoulShift.EnvironmentAttacks", true);
        private static object Call(object target, string method, params object[] args)
            => target.GetType().GetMethods(Flags).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static Type BankType => Core("SoulShift.Player.SoulSfx");
        private int Active => (int)bank.GetType().GetProperty("ActiveVoiceCount").GetValue(bank);
        private int Count(string id) => accepted.Count(x => x == id);

        // 소유 시스템이 "이벤트가 일어났다"고 알리는 순간을 같은 이벤트 필드로 흉내 낸다. 구독이 없으면 실패한다.
        private static void Raise(object target, string eventName, params object[] args)
        {
            var field = target.GetType().GetField(eventName, Flags);
            Assert.That(field, Is.Not.Null, eventName + " 이벤트 필드");
            var handler = (Delegate)field.GetValue(target);
            Assert.That(handler, Is.Not.Null, eventName + "을(를) 구독한 곳이 없다");
            handler.DynamicInvoke(args);
        }

        private GameObject Make(string name) { var go = new GameObject(name); created.Add(go); return go; }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            accepted.Clear();
            var flowRoot = Make("637 Flow");
            flow = flowRoot.AddComponent(Core("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");
            bank = Make("637 Bank").AddComponent(BankType);
            acceptedHandler = id => accepted.Add(id);
            BankType.GetEvent("Accepted").AddEventHandler(null, acceptedHandler);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            player.transform.position = new Vector3(70f, 70f);
            created.Add(player);
        }

        [TearDown]
        public void TearDown()
        {
            if (acceptedHandler != null) BankType.GetEvent("Accepted").RemoveEventHandler(null, acceptedHandler);
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            Time.timeScale = 1f;
        }

        // 소유 시스템 컴포넌트를 먼저 만든 뒤 바인딩을 붙인다(Start의 첫 Scan이 모두 찾아 구독한다).
        private IEnumerator Install(bool shop = true, bool plate = true, bool lava = true, bool env = true)
        {
            if (shop) shopView = Make("637 Shop").AddComponent(Core("SoulShift.UI.QuickBuyShopView"));
            if (plate) plateMap = Make("637 Plates").AddComponent(Core("SoulShift.InspectorMap.InspectorObservationMap"));
            if (lava)
            {
                lavaMap = Make("637 Lava").AddComponent(Core("SoulShift.WardenLava.WardenLavaMap"));
                var active = lavaMap.GetType().GetProperty("Active");
                active.GetSetMethod(true).Invoke(null, new object[] { lavaMap }); // OnEnable이 설정하는 값. 구성 없이도 같은 상태로 만든다
            }
            if (env) envAttack = Make("637 Env").AddComponent(EnvType("SoulShift.EnvironmentAttacks.PlayerEnvironmentAttack"));
            bindings = Make("637 Bindings").AddComponent(Core("SoulShift.Player.SoulSfxBindings"));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Shop_OpenHoverPurchase_EachPlayOnce_AndHoverSpamIsRateLimited()
        {
            yield return Install();
            Raise(shopView, "Opened");
            Raise(shopView, "ProductHovered", "health_potion");
            Raise(shopView, "Purchased", "health_potion");
            Assert.That(Count("shop.open"), Is.EqualTo(1));
            Assert.That(Count("shop.hover"), Is.EqualTo(1));
            Assert.That(Count("shop.purchase"), Is.EqualTo(1));

            // 커서를 빠르게 훑어도(같은 프레임 20번) 같은 소리는 반복 간격(0.14초) 안에서 한 번만 난다.
            for (var i = 0; i < 20; i++) Raise(shopView, "ProductHovered", "health_potion");
            Assert.That(Count("shop.hover"), Is.EqualTo(1));
            Assert.That(Active, Is.LessThanOrEqualTo(12));
        }

        [UnityTest]
        public IEnumerator Shop_Sounds_PlayWhileTheShopPausesTheGame_ButCombatSoundsDoNot()
        {
            yield return Install();
            var shop = Enum.Parse(Core("SoulShift.Core.PauseReason"), "Shop");
            Call(flow, "Pause", shop);
            yield return null;
            Raise(shopView, "Opened");
            Assert.That(Count("shop.open"), Is.EqualTo(1), "상점은 정지(Shop) 중에 열리므로 표시용으로 재생된다");
            Raise(shopView, "Purchased", "health_potion");
            Assert.That(Count("shop.purchase"), Is.EqualTo(1));
            Raise(plateMap, "PlateStepped", Vector2.zero);
            Assert.That(Count("map.plate_step"), Is.Zero, "전투·환경 소리는 정지 중에 나지 않는다");
            Call(flow, "Resume", shop);
        }

        [UnityTest]
        public IEnumerator Lava_SizzlesOnRealDamageOnly_AndOnlyForThePlayer()
        {
            yield return Install();
            var state = player.GetComponent(Core("SoulShift.Player.PlayerStateController"));
            Raise(lavaMap, "PlayerDamagedByLava", state);
            Assert.That(Count("map.lava_sizzle"), Is.EqualTo(1));
            // 플레이어가 아닌 대상에 대한 알림은 무시한다(대기 간격 0.14초가 지난 뒤에 확인해야 간격 제한과 구분된다).
            yield return new WaitForSecondsRealtime(.2f);
            var before = Count("map.lava_sizzle");
            Raise(lavaMap, "PlayerDamagedByLava", new object[] { null });
            Assert.That(Count("map.lava_sizzle"), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator Plate_PlaysOncePerStep()
        {
            yield return Install();
            Raise(plateMap, "PlateStepped", new Vector2(3f, 4f));
            Assert.That(Count("map.plate_step"), Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(.2f);
            Raise(plateMap, "PlateStepped", new Vector2(5f, 4f));
            Assert.That(Count("map.plate_step"), Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator EnvironmentAttack_UsesHazardSounds_ForEachKind_AndManyShapesDoNotPileUp()
        {
            yield return Install();
            var kindType = EnvType("SoulShift.EnvironmentAttacks.EnvironmentAttackKind");
            var shapeType = Type.GetType("SoulShift.Bosses.BossHazardShape, SoulShift.Bosses", true);
            var shape = Activator.CreateInstance(shapeType);
            var expected = new[] { ("BrazierFlame", "hazard.furnace"), ("WatcherBeam", "hazard.watch_beam"), ("SoulRift", "hazard.soul_rift") };
            foreach (var (kind, id) in expected)
            {
                Raise(envAttack, "Detonated", Enum.Parse(kindType, kind), shape, 2);
                Assert.That(Count(id), Is.EqualTo(1), kind);
                yield return new WaitForSecondsRealtime(.16f);
            }
            // 한 번의 환경 공격이 여러 곳에서 동시에 터져도 같은 소리는 한 번만 난다.
            accepted.Clear();
            for (var i = 0; i < 8; i++) Raise(envAttack, "Detonated", Enum.Parse(kindType, "BrazierFlame"), shape, 1);
            Assert.That(Count("hazard.furnace"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator EnvironmentAttack_CreatedAfterBindings_IsAlsoBound()
        {
            yield return Install(env: false);
            envAttack = Make("637 Late Env").AddComponent(EnvType("SoulShift.EnvironmentAttacks.PlayerEnvironmentAttack")); // OnEnable의 Enabled 알림으로 바로 구독
            var kindType = EnvType("SoulShift.EnvironmentAttacks.EnvironmentAttackKind");
            Raise(envAttack, "Detonated", Enum.Parse(kindType, "SoulRift"), Activator.CreateInstance(Type.GetType("SoulShift.Bosses.BossHazardShape, SoulShift.Bosses", true)), 0);
            Assert.That(Count("hazard.soul_rift"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DeathSlow_PlaysWhenSlowMotionStarts_OncePerSlowMotion()
        {
            yield return Install();
            Assert.That((bool)Call(flow, "RequestSlowMotion", .3f, .5f), Is.True);
            yield return null;
            yield return null;
            Assert.That(Count("death.slow"), Is.EqualTo(1));
            // 이미 슬로모션 중에 다시 요청해도(시간 연장) 소리는 다시 나지 않는다.
            Call(flow, "RequestSlowMotion", .3f, .5f);
            yield return null;
            Assert.That(Count("death.slow"), Is.EqualTo(1));
            // 끝난 뒤 새로 시작하면 다시 난다.
            var until = Time.realtimeSinceStartup + 2f;
            while ((bool)flow.GetType().GetProperty("IsSlowMotionActive").GetValue(flow) && Time.realtimeSinceStartup < until) yield return null;
            Assert.That((bool)flow.GetType().GetProperty("IsSlowMotionActive").GetValue(flow), Is.False, "슬로모션이 끝나야 한다");
            yield return new WaitForSecondsRealtime(.2f);
            Call(flow, "RequestSlowMotion", .3f, .5f);
            yield return null;
            yield return null;
            Assert.That(Count("death.slow"), Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator DeathSlow_PlaysEvenWhenTheResultScreenFollowsImmediately()
        {
            yield return Install();
            Call(flow, "RequestSlowMotion", .3f, 1f);
            yield return null;
            Assert.That(Count("death.slow"), Is.EqualTo(1), "슬로모션을 켠 다음 프레임에 소리가 시작된다");
        }

        [UnityTest]
        public IEnumerator NewSounds_ShareTheTwelveVoicePool_WithoutStealingOrExceedingIt()
        {
            yield return Install();
            // 풀을 거의 채운 전투 한가운데에서 새 소리 6종을 한꺼번에 요청한다.
            var filler = new[] { "cinematic.rumble", "result.game_over", "boss.death", "boss.warden.arrival", "boss.inspector.arrival",
                "cinematic.portal", "cinematic.field", "ambient.wind", "ambient.leaves", "boss.shockwave" };
            foreach (var id in filler) Call(bank, "TryPlay", id, .5f, false);
            Assert.That(Active, Is.InRange(10, 12));
            var state = player.GetComponent(Core("SoulShift.Player.PlayerStateController"));
            Raise(shopView, "Opened");
            Raise(shopView, "ProductHovered", "x");
            Raise(shopView, "Purchased", "x");
            Raise(lavaMap, "PlayerDamagedByLava", state);
            Raise(plateMap, "PlateStepped", Vector2.zero);
            Call(flow, "RequestSlowMotion", .3f, .5f);
            yield return null;
            Assert.That(Active, Is.LessThanOrEqualTo(12), "동시 재생은 12개를 넘지 않는다");
            Assert.That(bank.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(12));
            // 가득 찬 뒤의 요청은 꼬리를 끊지 않고 건너뛴다. 이미 재생 중인 소리가 남아 있어야 한다.
            var playing = bank.GetComponentsInChildren<AudioSource>().Where(s => s.isPlaying).Select(s => s.clip.name).ToArray();
            foreach (var id in filler.Take(3)) Assert.That(playing, Has.Member(id), id + "의 꼬리가 끊기면 안 된다");
        }

        [UnityTest]
        public IEnumerator RestartAndTitle_ClearEveryNewSound_AndSlowMotionStateResets()
        {
            yield return Install();
            Raise(shopView, "Opened");
            Raise(plateMap, "PlateStepped", Vector2.zero);
            Call(flow, "RequestSlowMotion", .3f, 1f);
            yield return null;
            Assert.That(Active, Is.GreaterThan(0));
            Call(flow, "GameOver");          // 결과 화면: 전투 소리는 정리, 표시용 소리는 남을 수 있다
            Call(flow, "BackToStart");       // 타이틀로: 뱅크 전체 정지
            yield return null;
            Assert.That(Active, Is.Zero, "타이틀에서 재생 중인 소리가 남지 않는다");
            Call(flow, "StartGame");         // 새 런
            yield return null;
            Assert.That(Active, Is.Zero, "새 런 시작에 지난 소리가 남지 않는다");
            accepted.Clear();
            Call(flow, "RequestSlowMotion", .3f, .5f);
            yield return null;
            yield return null;
            Assert.That(Count("death.slow"), Is.EqualTo(1), "재시작 뒤 슬로모션 소리가 다시 난다");
        }

        [UnityTest]
        public IEnumerator DestroyingTheBindings_UnsubscribesFromEverySystem()
        {
            yield return Install();
            var watched = new (Component owner, string eventName)[]
            {
                (shopView, "Opened"), (shopView, "ProductHovered"), (shopView, "Purchased"),
                (lavaMap, "PlayerDamagedByLava"), (plateMap, "PlateStepped"), (envAttack, "Detonated"),
            };
            var bindingType = Core("SoulShift.Player.SoulSfxBindings");
            // 같은 이벤트를 다른 컴포넌트(예: 용암 피해 필터)도 구독하므로 바인딩이 건 구독만 센다.
            int OwnSubscriptions(Component owner, string eventName)
            {
                var handler = (Delegate)owner.GetType().GetField(eventName, Flags).GetValue(owner);
                return handler == null ? 0 : handler.GetInvocationList().Count(d => d.Target != null && d.Target.GetType() == bindingType);
            }
            foreach (var (owner, eventName) in watched)
                Assert.That(OwnSubscriptions(owner, eventName), Is.EqualTo(1), eventName + " 구독");
            Object.DestroyImmediate(bindings.gameObject);
            foreach (var (owner, eventName) in watched)
                Assert.That(OwnSubscriptions(owner, eventName), Is.Zero, eventName + " 구독 해제");
        }

        // 실제 Main: 배치된 SoulSfxRig의 바인딩이 실제 상점 UI를 구독하고, 실제 상점을 열고·올리고·사면 소리가 난다.
        [UnityTest]
        public IEnumerator RealMain_ShopSounds_FollowTheRealShopUi()
        {
            // 이 시험은 SetUp이 만든 가짜 오브젝트 대신 Main을 쓴다.
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            try
            {
                var realFlow = (Component)Object.FindFirstObjectByType(Core("SoulShift.Core.GameFlow"));
                Call(realFlow, "StartGame");
                yield return new WaitForSecondsRealtime(.8f); // 바인딩의 첫 Scan(0.5초 간격)이 상점 UI를 찾을 시간
                var view = (Component)Object.FindFirstObjectByType(Core("SoulShift.UI.QuickBuyShopView"), FindObjectsInactive.Include);
                Assert.That(view, Is.Not.Null);
                var bindingType = Core("SoulShift.Player.SoulSfxBindings");
                foreach (var name in new[] { "Opened", "ProductHovered", "Purchased" })
                {
                    var handler = (Delegate)view.GetType().GetField(name, Flags).GetValue(view);
                    Assert.That(handler, Is.Not.Null, name);
                    Assert.That(handler.GetInvocationList().Count(d => d.Target != null && d.Target.GetType() == bindingType), Is.EqualTo(1), name + "을(를) 바인딩이 구독");
                }

                accepted.Clear();
                Call(view, "Open");
                yield return null;
                Assert.That(Count("shop.open"), Is.EqualTo(1), "실제 상점이 열릴 때 한 번");
                Call(view, "HoverProduct", "shop.health_potion");
                Assert.That(Count("shop.hover"), Is.EqualTo(1), "상품에 커서를 올릴 때");
                var wallet = Object.FindFirstObjectByType<SoulShift.Skills.CoinWallet>();
                wallet.TryAdd(5000);
                Call(view, "SelectProduct", "shop.health_potion");
                Call(view, "PurchaseSelected");
                yield return null;
                Assert.That(Count("shop.purchase"), Is.EqualTo(1), "구매에 성공했을 때");
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
