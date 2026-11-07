#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 환경 공격(#286, AD-B03)을 실제 Boss_Mid1·Player 프리팹과 예고 프리팹으로 확인한다.
    /// 예고 전 피해 없음, 예고 후 범위 안에서만 피해, 영혼 무피해, 처치·재시작·게임 오버 뒤 정리, 일시정지 정지, 동시 수 제한.
    /// BossEnvironmentHazardDirector·GameFlow·MapBounds·플레이어는 Assembly-CSharp에 있어 리플렉션을 쓴다.
    /// </summary>
    public sealed class BossEnvironmentHazardPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid1.asset";
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string BodyPath = "Assets/_Project/Data/Enemies/Body_Warrior.asset";
        private const string AreaPrefab = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab";
        private const string LinePrefab = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab";
        private const string TelegraphName = "BossHazardTelegraph";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Vector2 Origin = new Vector2(500f, 500f);

        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();
        private Type flowType;
        private Component flow;

        private sealed class Resolved
        {
            public int Index;
            public BossHazardShape Shape;
            public bool Hit;
        }

        private sealed class Setup
        {
            public Component Director;
            public GameObject Boss;
            public EnemyLifecycle2D Lifecycle;
            public GameObject Player;
            public readonly List<Resolved> Resolved = new List<Resolved>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
            assets.Clear();
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in Telegraphs()) Object.Destroy(leftover);
            flow = null;
        }

        // ---- 도우미 ----

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        private static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Any);
            return property != null ? property.GetValue(target) : type.GetField(member, Any).GetValue(target);
        }

        private static GameObject[] Telegraphs() =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == TelegraphName).Select(t => t.gameObject).ToArray();

        private static GameObject[] ActiveTelegraphs() => Telegraphs().Where(t => t.activeInHierarchy).ToArray();

        private BossHazardSettings MakeSettings(BossHazardKind kind, float interval, float telegraph, int max, float radius = 1.5f)
        {
            var settings = ScriptableObject.CreateInstance<BossHazardSettings>();
            // scatter를 최소로 줄여 중심이 플레이어 바로 근처에 놓이게 한다(범위 안 판정을 안정적으로 확인).
            settings.Configure(0, "test", kind, interval, telegraph, max, 0.5f, radius, 0.1f, 1.5f, 10f);
            assets.Add(settings);
            return settings;
        }

        private IEnumerator CreateFlow()
        {
            flowType = FindType("SoulShift.Core.GameFlow");
            var go = new GameObject("GameFlow");
            spawned.Add(go);
            flow = go.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        private GameObject CreatePlayer(Vector2 position, bool enterBody)
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), position, Quaternion.identity);
            spawned.Add(player);
            if (enterBody)
            {
                var state = StateOf(player);
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyPath);
                Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
                state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            }

            return player;
        }

        private static Component StateOf(GameObject player) =>
            player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private static float HpOf(GameObject player)
        {
            var state = StateOf(player);
            return (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
        }

        private GameObject CreateBoss(Vector2 position, Transform target, out EnemyLifecycle2D lifecycle)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), position, Quaternion.identity);
            spawned.Add(instance);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);
            // 보스 자신의 추적·근접 공격이 플레이어 HP를 건드리지 않게 끈다.
            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyBrain2D" or "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence")
                {
                    behaviour.enabled = false;
                }
            }

            return instance;
        }

        /// <summary>플레이어·보스·MapBounds·환경 공격 디렉터를 만든다. 보스 시작은 BeginFor로 호출한다.</summary>
        private IEnumerator Build(Setup setup, BossHazardSettings settings, bool enterBody, Action<Setup> afterBuild = null)
        {
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f) });

            setup.Player = CreatePlayer(Origin, enterBody);
            setup.Boss = CreateBoss(Origin + new Vector2(-20f, 0f), setup.Player.transform, out setup.Lifecycle);

            var directorObject = new GameObject("HazardDirector");
            spawned.Add(directorObject);
            setup.Director = directorObject.AddComponent(FindType("SoulShift.Bosses.BossEnvironmentHazardDirector"));
            Set(setup.Director, "mapBounds", bounds);
            Set(setup.Director, "player", StateOf(setup.Player));
            Set(setup.Director, "settings", new[] { settings });
            Set(setup.Director, "areaTelegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(AreaPrefab));
            Set(setup.Director, "lineTelegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(LinePrefab));
            var captured = setup;
            setup.Director.GetType().GetEvent("HazardResolved").AddEventHandler(setup.Director,
                (Action<int, BossHazardShape, bool>)((i, s, h) => captured.Resolved.Add(new Resolved { Index = i, Shape = s, Hit = h })));
            afterBuild?.Invoke(setup);

            for (var i = 0; i < 3; i++) yield return null; // 생성 직후 deltaTime 튐을 넘긴다
            setup.Director.GetType().GetMethod("BeginFor").Invoke(setup.Director, new object[] { 0, setup.Boss });
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            var end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과: " + message);
                yield return null;
            }
        }

        private static int ActiveCount(Setup setup) => (int)Get(setup.Director, "ActiveHazardCount");

        private float ExpectedDamage(Setup setup, BossHazardSettings settings) =>
            setup.Lifecycle.Definition.AttackDamage * settings.DamageMultiplier * setup.Lifecycle.DamageMultiplier;

        // ---- 예고·피해 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Circle_NoDamageBeforeTelegraphEnds_ThenOneDamageInRange_AndTelegraphMatchesRadius()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.3f, 1.0f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            var hpBefore = HpOf(setup.Player);

            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            var telegraph = ActiveTelegraphs().Single();
            Assert.That(telegraph.transform.localScale.x, Is.EqualTo(settings.Radius / BossTelegraphScale.AreaVisibleRadius).Within(0.001f), "예고 반경 = 판정 반경");
            Assert.That(Vector2.Distance(telegraph.transform.position, Origin), Is.LessThan(0.5f), "플레이어 근처에 놓인다");
            Assert.That(setup.Resolved, Is.Empty);

            yield return new WaitForSeconds(0.5f);
            Assert.That(HpOf(setup.Player), Is.EqualTo(hpBefore), "예고 시간이 지나기 전에는 피해가 없다");
            Assert.That(setup.Resolved, Is.Empty);

            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "예고 끝 폭발");
            Assert.That(setup.Resolved[0].Hit, Is.True);
            Assert.That(hpBefore - HpOf(setup.Player), Is.EqualTo(ExpectedDamage(setup, settings)).Within(0.001f), "AttackDamage × 0.5 한 번");
            yield return null;
            Assert.That(ActiveTelegraphs().Length, Is.LessThanOrEqualTo(1), "폭발한 예고는 사라진다(동시 수 1)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PlayerOutsideRangeAtDetonation_TakesNoDamage()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.3f, 0.8f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            var hpBefore = HpOf(setup.Player);

            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            setup.Player.transform.position = Origin + new Vector2(30f, 0f); // 예고 범위 밖으로 피한다
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "예고 끝 폭발");
            Assert.That(setup.Resolved[0].Hit, Is.False);
            Assert.That(HpOf(setup.Player), Is.EqualTo(hpBefore), "범위 밖이면 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator SoulForm_TakesNoDamage()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.3f, 0.6f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, false);
            var state = StateOf(setup.Player);
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            var hpBefore = HpOf(setup.Player);

            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "폭발");
            Assert.That(setup.Resolved[0].Hit, Is.False, "영혼은 피해를 받지 않는다(FR-P04)");
            Assert.That(HpOf(setup.Player), Is.EqualTo(hpBefore));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Band_TelegraphIsRotatedScaledLine_AndHitsPlayerHeight()
        {
            var settings = MakeSettings(BossHazardKind.Band, 0.3f, 0.8f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            var hpBefore = HpOf(setup.Player);

            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            var telegraph = ActiveTelegraphs().Single();
            Assert.That(telegraph.transform.localScale.x, Is.EqualTo(settings.Width / BossTelegraphScale.ChargeVisibleWidth).Within(0.001f));
            Assert.That(telegraph.transform.localScale.y, Is.EqualTo(settings.Length / BossTelegraphScale.ChargeVisibleLength).Within(0.001f));
            Assert.That(Vector2.Angle(telegraph.transform.up, Vector2.right), Is.LessThan(1f), "가로 띠");

            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "광선 폭발");
            Assert.That(setup.Resolved[0].Hit, Is.True);
            Assert.That(hpBefore - HpOf(setup.Player), Is.EqualTo(ExpectedDamage(setup, settings)).Within(0.001f));
        }

        // ---- 동시 수·주기 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator ConcurrentHazards_NeverExceedMax_AndReachMax()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.1f, 1.0f, 2);
            var setup = new Setup();
            yield return Build(setup, settings, false);

            var max = 0;
            var end = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < end)
            {
                max = Mathf.Max(max, ActiveCount(setup));
                Assert.That(ActiveTelegraphs().Length, Is.LessThanOrEqualTo(2), "화면의 예고도 2개를 넘지 않는다");
                yield return null;
            }

            Assert.That(max, Is.EqualTo(2));
        }

        // ---- 일시정지 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesCadenceAndTelegraphTimer()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.3f, 0.8f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            var hpBefore = HpOf(setup.Player);

            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(1.2f); // 예고 시간(0.8초)을 한참 지나는 실시간
            Assert.That(setup.Resolved, Is.Empty, "일시정지 중에는 폭발하지 않는다");
            Assert.That(HpOf(setup.Player), Is.EqualTo(hpBefore));
            Assert.That(ActiveTelegraphs().Length, Is.EqualTo(1), "예고는 그대로 남는다");

            Time.timeScale = 1f;
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "재개 후 폭발");
            Assert.That(setup.Resolved.Count, Is.EqualTo(1), "재개 후 한 번만");
        }

        // ---- 정리 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDefeatedEvent_StopsThatBoss_AndRemovesTelegraphs()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 1.5f, 2);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            Assert.That(ActiveTelegraphs(), Is.Not.Empty);

            // BossDirector의 처치 이벤트를 흉내 낸다. 디렉터가 BossDefeated로 멈추는지 본다.
            var bossDirectorType = FindType("SoulShift.Bosses.BossDirector");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Inspector"));
            var bossDirector = new GameObject("TestBossDirector").AddComponent(bossDirectorType);
            spawned.Add(bossDirector.gameObject);
            Set(setup.Director, "bossDirector", bossDirector);
            // 새로 연결했으므로 구독을 다시 하도록 OnDisable/OnEnable을 거친다.
            var director = (Behaviour)setup.Director;
            director.enabled = false;
            director.enabled = true;
            setup.Director.GetType().GetMethod("BeginFor").Invoke(setup.Director, new object[] { 0, setup.Boss });
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "다시 시작");

            RaiseEvent(bossDirector, "BossDefeated", 0, 0, 0);
            Assert.That(ActiveCount(setup), Is.EqualTo(0));
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(0));
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty, "처치하면 예고가 남지 않는다");

            var resolvedBefore = setup.Resolved.Count;
            yield return new WaitForSeconds(0.8f);
            Assert.That(setup.Resolved.Count, Is.EqualTo(resolvedBefore), "처치 뒤 새 판정이 없다");
            Assert.That(ActiveCount(setup), Is.EqualTo(0));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossSpawnedEvent_StartsHazards()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 0.6f, 1);
            var setup = new Setup();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Inspector"));
            var bossDirector = new GameObject("TestBossDirector").AddComponent(FindType("SoulShift.Bosses.BossDirector"));
            spawned.Add(bossDirector.gameObject);
            yield return Build(setup, settings, false, s => Set(s.Director, "bossDirector", bossDirector));
            // Build가 BeginFor로 시작한 것을 지우고 이벤트로 다시 시작한다.
            setup.Director.GetType().GetMethod("StopAll").Invoke(setup.Director, null);
            var director = (Behaviour)setup.Director;
            director.enabled = false;
            director.enabled = true;
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(0));

            RaiseEvent(bossDirector, "BossSpawned", 0, setup.Boss);
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(1), "BossSpawned로 시작한다");
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "환경 공격 폭발");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_StopsHazards()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 1.5f, 2);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");

            Assert.That(setup.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;
            Assert.That(ActiveCount(setup), Is.EqualTo(0), "보스가 죽으면 진행 중인 환경 공격이 사라진다");
            Assert.That(ActiveTelegraphs(), Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator GameOver_AndRunReset_RemoveTelegraphsAndStop()
        {
            yield return CreateFlow();
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 1.5f, 2);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            Assert.That(ActiveTelegraphs(), Is.Not.Empty);

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(ActiveCount(setup), Is.EqualTo(0), "게임 오버에서 즉시 멈춘다");
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return new WaitForSeconds(0.8f);
            Assert.That(ActiveCount(setup), Is.EqualTo(0), "새 런에서 이전 보스의 환경 공격이 다시 시작하지 않는다");
            Assert.That(ActiveTelegraphs(), Is.Empty);
            Assert.That(setup.Resolved, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DisablingDirector_RemovesTelegraphs()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 1.5f, 2);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");

            ((Behaviour)setup.Director).enabled = false;
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossWithoutSettings_StartsNothing()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 0.6f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, false);
            setup.Director.GetType().GetMethod("StopAll").Invoke(setup.Director, null);
            setup.Director.GetType().GetMethod("BeginFor").Invoke(setup.Director, new object[] { 7, setup.Boss });
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(0), "설정이 없는 보스는 환경 공격이 없다");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Telegraphs(), Is.Empty);
        }

        private static void RaiseEvent(object source, string eventName, params object[] args)
        {
            var field = source.GetType().GetField(eventName, Any);
            Assert.That(field, Is.Not.Null, eventName);
            var handler = (Delegate)field.GetValue(source);
            Assert.That(handler, Is.Not.Null, eventName + " 구독자 없음");
            handler.DynamicInvoke(args);
        }
    }
}
#endif
