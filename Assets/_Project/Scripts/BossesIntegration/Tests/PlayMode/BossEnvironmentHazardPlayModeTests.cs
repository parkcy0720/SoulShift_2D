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
            // 앞선 테스트의 GameFlow가 아직 남아 있으면 싱글턴 중복으로 새 인스턴스가 파괴되므로 먼저 지운다.
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(((Component)stale).gameObject);
            }

            var go = new GameObject("GameFlow");
            spawned.Add(go);
            flow = go.AddComponent(flowType);
            Assert.That(flowType.GetProperty("Instance").GetValue(null), Is.SameAs(flow), "새 GameFlow가 싱글턴이어야 한다(남은 인스턴스 없음)");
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

        // ---- 보스 부착 경고 / 지면 고정 경고 (#563) ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Rift_TelegraphFollowsBoss_KeepsDirection_AndDetonatesAtBossPosition()
        {
            var settings = MakeSettings(BossHazardKind.Rift, 0.3f, 1.2f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            var telegraph = ActiveTelegraphs().Single();
            var direction = (Vector2)telegraph.transform.up;

            setup.Boss.transform.position += new Vector3(0f, 6f, 0f); // 예고 중 보스가 움직인다
            yield return null;
            var bossPosition = (Vector2)setup.Boss.transform.position;
            Assert.That(Vector2.Distance(telegraph.transform.position, bossPosition + direction * (settings.Length * 0.5f)), Is.LessThan(0.05f),
                "균열 예고의 시작점이 보스를 따라간다");
            Assert.That(Vector2.Angle(telegraph.transform.up, direction), Is.LessThan(0.5f), "방향은 예고 시작 때 정한 값을 유지한다");

            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "예고 끝 폭발");
            var shape = setup.Resolved[0].Shape;
            Assert.That(Vector2.Distance(shape.Center, bossPosition + direction * (settings.Length * 0.5f)), Is.LessThan(0.1f),
                "발동 순간의 보스 위치·방향이 판정 범위다(경고와 판정 일치)");
            Assert.That(Vector2.Angle(shape.Direction, direction), Is.LessThan(0.5f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Circle_TelegraphIsGroundFixed_DoesNotFollowBoss()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.3f, 1.0f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "환경 공격 시작");
            var telegraph = ActiveTelegraphs().Single();
            var start = telegraph.transform.position;

            setup.Boss.transform.position += new Vector3(7f, 3f, 0f);
            yield return null;
            Assert.That(Vector2.Distance(telegraph.transform.position, start), Is.LessThan(0.001f), "플레이어 근처 맵 위치로 정한 지면 고정 경고는 보스를 따라가지 않는다");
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

        // ---- 치명타 정리 경로 (PR #307 리뷰) ----

        private BossHazardSettings MakeSettingsAt(int spawnIndex, float interval, float telegraph, int max)
        {
            var settings = ScriptableObject.CreateInstance<BossHazardSettings>();
            settings.Configure(spawnIndex, "test" + spawnIndex, BossHazardKind.Circle, interval, telegraph, max, 0.5f, 1.5f, 0.1f, 1.5f, 10f);
            assets.Add(settings);
            return settings;
        }

        private static void SetHp(GameObject player, float hp)
        {
            var state = StateOf(player);
            state.GetType().GetProperty("CurrentHp").SetValue(state, hp);
        }

        /// <summary>진행 중인 모든 예고의 남은 시간을 거의 0으로 맞춰 같은 프레임에 한꺼번에 터지게 한다.</summary>
        private static void ExpireAllHazards(Component director)
        {
            var runners = (System.Collections.IEnumerable)director.GetType().GetField("runners", Any).GetValue(director);
            foreach (var runner in runners)
            {
                var hazards = (System.Collections.IEnumerable)runner.GetType().GetField("Hazards").GetValue(runner);
                foreach (var hazard in hazards) hazard.GetType().GetField("Remaining").SetValue(hazard, 0.001f);
            }
        }

        /// <summary>
        /// #620 이후 HP 0은 게임 오버가 아니라 영혼 복귀다. 이 시험의 목적(게임 오버 뒤 환경 공격 정리)을 유지하려고
        /// 치명타로 영혼이 된 뒤 영혼 시간을 바로 만료시켜 게임 오버로 이어 준다(부활권 없음).
        /// </summary>
        private IEnumerator ExpireSoulAfterFatal(GameObject player)
        {
            var state = StateOf(player);
            yield return WaitUntil(() => state.GetType().GetProperty("Form").GetValue(state).ToString() == "Soul", 3f, "치명타로 영혼 복귀");
            state.GetType().GetField("soulTimeRemaining", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(state, 0.05f);
            yield return WaitUntil(() => flowType.GetProperty("State").GetValue(flow).ToString() == "GameOver", 3f, "영혼 시간 만료 게임 오버");
        }

        private IEnumerator AssertCleanAfterFatal(Setup setup)
        {
            LogAssert.ignoreFailingMessages = false; // 예외·오류 로그가 하나라도 찍히면 이 테스트는 실패한다(Unity 기본 동작을 명시)
            Assert.That(flowType.GetProperty("State").GetValue(flow).ToString(), Is.EqualTo("GameOver"), "치명타로 게임 오버");
            Assert.That(ActiveCount(setup), Is.EqualTo(0));
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(0));
            yield return null;
            Assert.That(Telegraphs().Where(t => t.activeInHierarchy), Is.Empty, "게임 오버 뒤 예고가 없다");
            yield return new WaitForSecondsRealtime(0.8f); // 게임 오버는 timeScale 0이라 실시간으로 기다린다. 예전에는 Update로 돌아가 Begin이 예고를 새로 만들었다
            Assert.That(Telegraphs().Where(t => t.activeInHierarchy), Is.Empty, "게임 오버 화면 동안에도 예고가 생기지 않는다");

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return new WaitForSeconds(0.8f);
            Assert.That(ActiveCount(setup), Is.EqualTo(0), "재시작 뒤에도 환경 공격이 다시 시작하지 않는다");
            Assert.That(Telegraphs().Where(t => t.activeInHierarchy), Is.Empty, "재시작 뒤에도 예고가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator FatalHit_WithTwoConcurrentTelegraphs_NoExceptionAndNothingLeft()
        {
            yield return CreateFlow();
            var settings = MakeSettings(BossHazardKind.Circle, 0.1f, 1.0f, 2);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) == 2, 3f, "동시 예고 2개");

            SetHp(setup.Player, 1f); // 다음 피해가 치명타
            ExpireAllHazards((Component)setup.Director);
            yield return ExpireSoulAfterFatal(setup.Player);

            yield return AssertCleanAfterFatal(setup);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator FatalHit_WithTwoActiveBosses_NoExceptionAndNothingLeft()
        {
            yield return CreateFlow();
            var first = MakeSettingsAt(0, 0.1f, 1.0f, 2);
            var second = MakeSettingsAt(1, 0.1f, 1.0f, 2);
            var setup = new Setup();
            yield return Build(setup, first, true);
            Set(setup.Director, "settings", new[] { first, second });
            var boss2 = CreateBoss(Origin + new Vector2(-20f, 5f), setup.Player.transform, out _);
            setup.Director.GetType().GetMethod("BeginFor").Invoke(setup.Director, new object[] { 1, boss2 });
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(2));
            yield return WaitUntil(() => ActiveCount(setup) >= 4, 3f, "두 보스의 동시 예고");

            SetHp(setup.Player, 1f);
            ExpireAllHazards((Component)setup.Director);
            yield return ExpireSoulAfterFatal(setup.Player);

            yield return AssertCleanAfterFatal(setup);
        }

        // ---- 등장 연출 중 보류 (PR #307 리뷰, #309) ----

        private const string EntranceType = "SoulShift.Integration.BossEntrance";

        /// <summary>보스에 BossEntrance를 달아 연출을 시작한다. holdOpen이 true인 동안 연출이 끝나지 않는다.</summary>
        private static Component StartEntrance(GameObject boss, bool[] holdOpen)
        {
            var type = FindType(EntranceType);
            var entrance = boss.GetComponent(type) ?? boss.AddComponent(type);
            Assert.That(entrance.GetType().GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));
            entrance.GetType().GetMethod("HoldCombatWhile").Invoke(entrance, new object[] { (Func<bool>)(() => holdOpen[0]) });
            return entrance;
        }

        private static bool IsPlaying(Component entrance) => (bool)Get(entrance, "IsPlaying");

        [UnityTest, Timeout(30000)]
        public IEnumerator EntrancePlaying_HoldsCadence_ThenStartsAfterIntervalWhenFinished()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 1.0f, 0.5f, 1);
            var setup = new Setup();
            var hold = new[] { true };
            Component entrance = null;
            yield return Build(setup, settings, true, s => entrance = StartEntrance(s.Boss, hold));
            var hpBefore = HpOf(setup.Player);

            yield return new WaitForSeconds(2.5f); // 주기(1초)의 두 배 이상 연출이 이어진다
            Assert.That(IsPlaying(entrance), Is.True, "연출은 아직 진행 중");
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(1), "환경 공격은 등록돼 있다");
            Assert.That(ActiveCount(setup), Is.EqualTo(0), "연출 중에는 예고가 생기지 않는다");
            Assert.That(Telegraphs(), Is.Empty);
            Assert.That(setup.Resolved, Is.Empty);
            Assert.That(HpOf(setup.Player), Is.EqualTo(hpBefore), "연출 중에는 피해가 없다");

            hold[0] = false;
            yield return WaitUntil(() => !IsPlaying(entrance), 2f, "연출 종료");
            var finishedAt = Time.time;
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "연출 뒤 첫 예고");
            Assert.That(Time.time - finishedAt, Is.GreaterThan(0.7f), "연출이 끝난 시점부터 주기를 센다(그동안 쌓이지 않았다)");
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "연출 뒤 첫 폭발");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossWithoutEntranceComponent_StartsAsBefore()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.3f, 0.5f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true, s => Object.DestroyImmediate(s.Boss.GetComponent(FindType(EntranceType))));
            Assert.That(setup.Boss.GetComponent(FindType(EntranceType)), Is.Null, "연출 없는 보스");
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "연출 없는 보스는 바로 시작");
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "폭발");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator EntranceHold_ThenRunEnds_CleansUpWithoutHazards()
        {
            yield return CreateFlow();
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 0.5f, 1);
            var setup = new Setup();
            var hold = new[] { true };
            yield return Build(setup, settings, true, s => StartEntrance(s.Boss, hold));
            yield return new WaitForSeconds(0.6f);
            Assert.That(ActiveCount(setup), Is.EqualTo(0));

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(Get(setup.Director, "RunnerCount"), Is.EqualTo(0), "연출 중 런이 끝나면 정리 경로가 그대로 동작한다");
            hold[0] = false;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Telegraphs().Where(t => t.activeInHierarchy), Is.Empty);
            Assert.That(setup.Resolved, Is.Empty);
        }

        // ---- 얼림 중 정지 (PR #452 리뷰, #418) ----

        private static EnemyStatusEffects StatusOf(Setup setup) => setup.Boss.GetComponent<EnemyStatusEffects>();

        [UnityTest, Timeout(30000)]
        public IEnumerator FrozenBoss_HoldsCadenceAndNoNewTelegraph_ThenResumesAfterRelease()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 0.2f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true, s => Assert.That(StatusOf(s).ApplyFreeze(5f), Is.True));
            Assert.That(StatusOf(setup).IsFrozen, Is.True);
            var hpBefore = HpOf(setup.Player);

            yield return new WaitForSeconds(0.8f); // 주기·예고 각 0.2초의 여러 배
            Assert.That(StatusOf(setup).IsFrozen, Is.True);
            Assert.That(setup.Resolved, Is.Empty, "얼린 동안 환경 공격이 발동하지 않는다");
            Assert.That(ActiveCount(setup), Is.EqualTo(0), "얼린 동안 새 예고가 생기지 않는다");
            Assert.That(HpOf(setup.Player), Is.EqualTo(hpBefore));

            StatusOf(setup).ReleaseFreeze();
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "해제 뒤 환경 공격 재개");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator FreezeDuringTelegraph_PausesTelegraphTimer_ThenFinishesAfterRelease()
        {
            var settings = MakeSettings(BossHazardKind.Circle, 0.2f, 0.6f, 1);
            var setup = new Setup();
            yield return Build(setup, settings, true);
            yield return WaitUntil(() => ActiveCount(setup) > 0, 3f, "예고 시작");

            Assert.That(StatusOf(setup).ApplyFreeze(5f), Is.True);
            yield return new WaitForSeconds(1.0f); // 예고 시간(0.6초)보다 길게 얼림
            Assert.That(setup.Resolved, Is.Empty, "얼리면 진행 중이던 예고도 멈춘다");
            Assert.That(ActiveCount(setup), Is.EqualTo(1), "예고는 화면에 남아 있다");

            StatusOf(setup).ReleaseFreeze();
            yield return WaitUntil(() => setup.Resolved.Count > 0, 3f, "해제 뒤 남은 예고 시간 후 폭발");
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
