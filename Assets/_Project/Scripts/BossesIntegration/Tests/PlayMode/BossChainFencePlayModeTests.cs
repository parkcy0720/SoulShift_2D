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
    /// 철쇄 집행관 창살 가두기(#353, 제안, 팀 합의 대기)를 Boss_Final 프리팹에 모듈을 임시로 붙여 확인한다(이 브랜치는 프리팹을 고치지 않는다).
    /// BossPatternController·BossChainFencePattern·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다. 접촉 근접 공격은 꺼서 격리한다.
    /// 보스는 플레이어에서 멀리(14) 두어 울타리와 겹치지 않게 한다. 시간은 짧게 줄인 값으로 돌린다.
    /// </summary>
    public sealed class BossChainFencePlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string AreaTelegraphPath = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string FenceName = "BossChainFence";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject player;
        private Type flowType;
        private Component flow;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Component Module;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in Named(PatternTelegraphName).Concat(Named(FenceName))) Object.Destroy(leftover);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
            flow = null;
        }

        // ---- 도우미 ----

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        private static Component Find(GameObject target, string typeName) =>
            target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);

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

        private static GameObject[] Named(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).Select(t => t.gameObject).ToArray();

        private static bool HasTelegraph() => Named(PatternTelegraphName).Any(t => t.activeInHierarchy);

        private static GameObject LiveFence() => Named(FenceName).FirstOrDefault(t => t.activeInHierarchy);

        private static bool FenceUp() => LiveFence() != null;

        private GameObject CreatePlayer(Vector2 position, bool body)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            if (body)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                var state = PlayerState();
                Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { data }), Is.EqualTo(true));
                state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            }

            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private void FreezePlayerInput()
        {
            // 입력 이동 대신 테스트가 직접 속도를 준다(PlayerMovement가 매 FixedUpdate 속도를 덮어쓰는 것을 막는다).
            var movement = Find(player, "PlayerMovement");
            Assert.That(movement, Is.Not.Null);
            ((Behaviour)movement).enabled = false;
        }

        private Boss SpawnBoss(Vector2 position, Transform target, float cooldown = 0.2f, float telegraph = 0.3f, float fence = 1.2f, bool withTelegraphPrefab = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            var module = instance.AddComponent(FindType("SoulShift.Integration.BossChainFencePattern"));
            var boss = new Boss { Object = instance, Lifecycle = lifecycle, Controller = Find(instance, "BossPatternController"), Module = module };
            Assert.That(boss.Controller, Is.Not.Null);
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.ChainFence });
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(module, "telegraphSeconds", telegraph);
            Set(module, "fenceSeconds", fence);
            if (withTelegraphPrefab) Set(module, "telegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(AreaTelegraphPath));
            // 값과 모듈 목록은 Awake에서 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, finished);
            return boss;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + message);
                yield return null;
            }
        }

        private static void StopTicking(Boss boss) => ((Behaviour)boss.Controller).enabled = false;

        private static int FencesBuilt(Boss boss) => (int)Get(boss.Module, "FencesBuilt");

        private static float Radius(Boss boss) => (float)Get(boss.Module, "Radius");

        private static float Thickness(Boss boss) => (float)Get(boss.Module, "Thickness");

        private IEnumerator CreateFlow()
        {
            flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(((Component)stale).gameObject);
            }

            var go = new GameObject("GameFlow");
            spawned.Add(go);
            flow = go.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        private static IEnumerator DriveRight(Rigidbody2D body, float seconds, float speed)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                body.linearVelocity = new Vector2(speed, 0f);
                yield return new WaitForFixedUpdate();
            }

            body.linearVelocity = Vector2.zero;
        }

        // ---- 구조 ----

        [Test]
        public void ModuleKindAndTiming_AreChainFence203_WithTemporaryValues()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab));
            spawned.Add(go);
            var module = go.AddComponent(FindType("SoulShift.Integration.BossChainFencePattern"));
            Assert.That(module, Is.Not.Null);
            Assert.That((int)(BossPatternKind)Get(module, "Kind"), Is.EqualTo(203));
            var timing = (BossPatternTiming)Get(module, "Timing");
            Assert.That(timing.TelegraphSeconds, Is.EqualTo(1f));
            Assert.That(timing.ActiveSeconds, Is.EqualTo(4f));
            Assert.That((float)Get(module, "Radius"), Is.EqualTo(5.25f));
            Assert.That((float)Get(module, "Thickness"), Is.EqualTo(0.5f));
        }

        [Test]
        public void SetupMethod_IsIdempotent_AddsModuleAndOrderOnce()
        {
            const string temp = "Assets/_Project/Prefabs/Bosses/_TmpFenceSetupCopy.prefab";
            Assert.That(AssetDatabase.CopyAsset(BossPrefab, temp), Is.True);
            try
            {
                var setup = FindType("SoulShift.IntegrationEditor.BossChainFencePrefabSetup").GetMethod("SetupPrefab");
                setup.Invoke(null, new object[] { temp });
                setup.Invoke(null, new object[] { temp });

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(temp);
                Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossChainFencePattern"), Is.EqualTo(1));
                var module = Find(prefab, "BossChainFencePattern");
                Assert.That(Get(module, "telegraphPrefab"), Is.Not.Null, "예고 프리팹이 연결된다");
                var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
                Assert.That(order.Count(k => k == BossPatternKind.ChainFence), Is.EqualTo(1));
                Assert.That(order.Take(3), Is.EqualTo(new[] { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave }), "기존 순서는 그대로");
            }
            finally
            {
                AssetDatabase.DeleteAsset(temp);
            }
        }

        [Test]
        public void ChainFenceModule_IsOnlyOnMid1_AfterInstallMenuRun()
        {
            // 설치 메뉴(Add Chain Fence Pattern)가 병합 뒤 실행돼 Boss_Mid1에만 하나 붙어 있다.
            var mid1 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab");
            Assert.That(mid1.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossChainFencePattern"), Is.EqualTo(1));
            foreach (var path in new[] { BossPrefab, "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab" })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossChainFencePattern"), Is.Null, path);
            }
        }

        // ---- 예고 → 울타리 → 지속 → 제거 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_TelegraphFirst_ThenBuilds_ThenRemovesOnFinish_OnceEach()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            float before = PlayerHp();
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform);

            yield return WaitUntil(HasTelegraph, 2f, "예고");
            Assert.That(FenceUp(), Is.False, "예고 중에는 울타리가 없다");
            Assert.That(FencesBuilt(boss), Is.Zero);

            yield return WaitUntil(FenceUp, 2f, "울타리 생성");
            Assert.That(HasTelegraph(), Is.False, "울타리가 서면 예고는 사라진다");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.ChainFence }));
            Assert.That(FencesBuilt(boss), Is.EqualTo(1));
            Assert.That(LiveFence().transform.childCount, Is.EqualTo(16));

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "종료");
            StopTicking(boss);
            Assert.That(FenceUp(), Is.False, "종료하면 울타리가 즉시 제거된다");
            Assert.That(HasTelegraph(), Is.False);
            Assert.That(boss.Started.Count, Is.EqualTo(1), "예고→울타리→종료 1회씩");
            Assert.That(PlayerHp(), Is.EqualTo(before), "울타리는 피해를 주지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_NoTelegraphPrefab_StillRuns_WithoutTelegraph()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, withTelegraphPrefab: false);

            yield return WaitUntil(FenceUp, 3f, "울타리 생성");
            Assert.That(HasTelegraph(), Is.False);
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "종료");
            StopTicking(boss);
            Assert.That(FenceUp(), Is.False);
        }

        // ---- 육체는 못 넘고 영혼은 통과 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_NoGapsInRing_AndBodyCannotCross()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 2.5f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            var center = (Vector2)Get(boss.Module, "FenceCenter");
            var mask = LayerMask.GetMask("Obstacle");
            float inner = Radius(boss) - Thickness(boss) * 0.5f;
            for (int i = 0; i < 72; i++)
            {
                float rad = i * 5f * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                var hit = Physics2D.Raycast(center, dir, Radius(boss) + 2f, mask);
                Assert.That(hit.collider, Is.Not.Null, $"{i * 5}도 방향에 틈이 있다");
                Assert.That(hit.distance, Is.InRange(inner - 0.2f, inner + 0.2f), $"{i * 5}도 방향 거리");
            }

            FreezePlayerInput();
            var rb = player.GetComponent<Rigidbody2D>();
            yield return DriveRight(rb, 0.8f, 8f);
            Assert.That(Vector2.Distance(player.transform.position, center), Is.LessThan(inner), "육체는 울타리 안쪽에 머문다");
            Assert.That(FenceUp(), Is.True);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_SoulForm_PassesThrough_AndTakesNoDamage()
        {
            CreatePlayer(new Vector2(0f, 0f), false);
            float before = PlayerHp();
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 2.5f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성(영혼도 링 안이면 세운다)");

            FreezePlayerInput();
            var rb = player.GetComponent<Rigidbody2D>();
            yield return DriveRight(rb, 0.8f, 8f);
            var center = (Vector2)Get(boss.Module, "FenceCenter");
            Assert.That(Vector2.Distance(player.transform.position, center), Is.GreaterThan(Radius(boss)), "영혼은 울타리를 통과한다(정책: Obstacle 레이어, 플레이어 코드 무수정)");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            StopTicking(boss);
        }

        // ---- 일반 몹은 울타리 안으로 들어올 수 있다(#626) ----

        private GameObject SpawnMob(Vector2 position, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_Warrior.asset");
            var mob = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(mob);
            Assert.That(mob.GetComponent<EnemyLifecycle2D>().Configure(definition, target), Is.True);
            return mob;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_SegmentsIgnoreOnlyEnemyLayer_ObstacleLayerStays()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 2.5f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            int enemy = LayerMask.GetMask("Enemy");
            foreach (Transform child in LiveFence().transform)
            {
                var box = child.GetComponent<BoxCollider2D>();
                Assert.That(child.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Obstacle")), "울타리는 Obstacle 레이어 그대로");
                Assert.That(box.excludeLayers.value, Is.EqualTo(enemy), "Enemy 레이어만 무시한다");
            }

            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_NormalMob_CrossesIntoRing_WhilePlayerBodyStaysBlocked()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 6f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            var center = (Vector2)Get(boss.Module, "FenceCenter");
            float inner = Radius(boss) - Thickness(boss) * 0.5f;
            var mob = SpawnMob(center + new Vector2(Radius(boss) + 3f, 0f), player.transform);
            Assert.That(Vector2.Distance(mob.transform.position, center), Is.GreaterThan(Radius(boss)), "몹은 링 밖에서 시작한다");

            yield return WaitUntil(() => Vector2.Distance(mob.transform.position, center) < inner - 1f, 4f, "일반 몹이 울타리를 지나 안쪽에 도달");
            Assert.That(FenceUp(), Is.True, "울타리가 서 있는 동안 도달해야 한다");

            // 같은 울타리에서 플레이어(육체)는 여전히 막힌다.
            FreezePlayerInput();
            yield return DriveRight(player.GetComponent<Rigidbody2D>(), 0.8f, 8f);
            Assert.That(Vector2.Distance(player.transform.position, center), Is.LessThan(inner), "육체는 울타리 안쪽에 머문다");
            StopTicking(boss);
        }

        // ---- 플레이어가 피한 경우 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_PlayerDodgesOutOfTelegraph_NoFence_PatternEndsImmediately()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, telegraph: 0.6f, fence: 3f);
            yield return WaitUntil(HasTelegraph, 2f, "예고");

            // 예고 중에 링 밖으로 피한다.
            player.transform.position = new Vector3(-9f, 0f, 0f);
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = new Vector2(-9f, 0f);

            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "울타리 없이 곧바로 종료");
            StopTicking(boss);
            Assert.That(FencesBuilt(boss), Is.Zero, "플레이어가 밖이면 울타리를 세우지 않는다");
            Assert.That(FenceUp(), Is.False);
            Assert.That(HasTelegraph(), Is.False);
        }

        // ---- 맵 경계 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_NearMapBoundary_StaysInsidePlayableArea_AndPlayerIsInside()
        {
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f) });
            var playable = (Rect)bounds.GetType().GetProperty("PlayableArea").GetValue(bounds);

            // 왼쪽 경계에서 2 떨어진 위치.
            var start = new Vector2(playable.xMin + 2f, 500f);
            CreatePlayer(start, true);
            var boss = SpawnBoss(start + new Vector2(14f, 0f), player.transform, fence: 2f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            var center = (Vector2)Get(boss.Module, "FenceCenter");
            Assert.That(center.x, Is.GreaterThan(start.x), "중심이 맵 안쪽으로 보정된다");
            Assert.That(playable.Contains(center), Is.True);
            var fence = LiveFence();
            foreach (Transform child in fence.transform)
            {
                Assert.That(playable.Contains(child.position), Is.True, "조각이 맵 밖에 놓이지 않는다");
            }

            Assert.That(Vector2.Distance(player.transform.position, center), Is.LessThan(Radius(boss) - Thickness(boss) * 0.5f), "플레이어는 링 안쪽");
            var overlaps = new List<Collider2D>();
            player.GetComponent<Collider2D>().Overlap(new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = LayerMask.GetMask("Obstacle") }, overlaps);
            Assert.That(overlaps.Count(c => c != null && c.transform.IsChildOf(fence.transform)), Is.Zero, "플레이어가 울타리 조각에 끼지 않는다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_PlayerHuggingWall_FenceDropsOutsideSegments_AndStillContainsPlayer()
        {
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f) });
            var playable = (Rect)bounds.GetType().GetProperty("PlayableArea").GetValue(bounds);

            var start = new Vector2(playable.xMin + 0.8f, 500f);
            CreatePlayer(start, true);
            var boss = SpawnBoss(start + new Vector2(14f, 0f), player.transform, fence: 2f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            var fence = LiveFence();
            Assert.That(fence.transform.childCount, Is.InRange(1, 15), "맵 밖으로 나가는 조각은 뺀다");
            foreach (Transform child in fence.transform)
            {
                Assert.That(playable.Contains(child.position), Is.True);
            }

            var center = (Vector2)Get(boss.Module, "FenceCenter");
            Assert.That(Vector2.Distance(player.transform.position, center), Is.LessThan(Radius(boss) - Thickness(boss) * 0.5f));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_OverlappingExistingObstacle_DoesNotTrapPlayer_AndIsRemovedCleanly()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var obstacle = new GameObject("TestObstacle") { layer = LayerMask.NameToLayer("Obstacle") };
            spawned.Add(obstacle);
            obstacle.transform.position = new Vector3(3.5f, 0f, 0f); // 링 오른쪽 조각과 겹친다.
            obstacle.AddComponent<BoxCollider2D>().size = new Vector2(2f, 2f);

            var boss = SpawnBoss(new Vector2(14f, 6f), player.transform, fence: 1f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");
            var overlaps = new List<Collider2D>();
            player.GetComponent<Collider2D>().Overlap(new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = LayerMask.GetMask("Obstacle") }, overlaps);
            Assert.That(overlaps.Count(c => c != null), Is.Zero, "플레이어는 어떤 장애물과도 겹치지 않는다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "종료");
            StopTicking(boss);
            Assert.That(FenceUp(), Is.False);
            Assert.That(obstacle != null, Is.True, "기존 장애물은 그대로 남는다");
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_Pause_FreezesDuration_ThenResumes()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 0.8f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(FenceUp(), Is.True, "정지 중에는 지속 시간이 줄지 않는다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "재개 후 종료");
            StopTicking(boss);
            Assert.That(FenceUp(), Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_BossDeath_DuringTelegraph_RemovesTelegraph_AndNeverBuilds()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, telegraph: 0.8f);
            yield return WaitUntil(HasTelegraph, 2f, "예고");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            Assert.That(HasTelegraph(), Is.False, "사망 시 예고 제거");
            yield return new WaitForSeconds(1.2f);
            Assert.That(FenceUp(), Is.False, "죽은 보스는 울타리를 세우지 않는다");
            Assert.That(FencesBuilt(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_BossDeath_WhileFenceStands_RemovesFence()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 5f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;
            Assert.That(FenceUp(), Is.False, "보스 처치 시 울타리가 남지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_GameOverAndRunReset_RemoveFenceAndTelegraph()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 5f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(FenceUp(), Is.False, "게임 오버에서 울타리가 사라진다");
            Assert.That(HasTelegraph(), Is.False);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(FenceUp(), Is.False, "재시작 뒤에도 남지 않는다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_RunResetDuringTelegraph_ClearsTelegraph()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, telegraph: 1f);
            yield return WaitUntil(HasTelegraph, 2f, "예고");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(HasTelegraph(), Is.False);
            Assert.That(FenceUp(), Is.False);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, cooldown: 0.1f, telegraph: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.5f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(FenceUp(), Is.False);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Fence_BossDestroyedWhileFenceStands_RemovesFence()
        {
            CreatePlayer(new Vector2(0f, 0f), true);
            var boss = SpawnBoss(new Vector2(14f, 0f), player.transform, fence: 5f);
            yield return WaitUntil(FenceUp, 3f, "울타리 생성");

            Object.Destroy(boss.Object);
            yield return null;
            yield return null;
            Assert.That(FenceUp(), Is.False, "보스가 파괴돼도 울타리가 남지 않는다");
        }
    }
}
#endif
