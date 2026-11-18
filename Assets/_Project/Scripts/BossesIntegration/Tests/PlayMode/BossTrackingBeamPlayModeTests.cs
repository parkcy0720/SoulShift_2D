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
    /// 영혼 감찰관 추적 광선(#354, 제안, 팀 합의 대기)을 실제 Boss_Mid2·Player 프리팹으로 확인한다.
    /// BossPatternController·BossTrackingBeamPattern·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값으로 돌린다. 기본 공격 어댑터는 격리가 필요한 테스트에서만 꺼 둔다.
    /// </summary>
    public sealed class BossTrackingBeamPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid2.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string HazardTelegraphName = "BossHazardTelegraph";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();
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
            public readonly List<BossPatternKind> Activated = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in TelegraphsNamed(PatternTelegraphName).Concat(TelegraphsNamed(HazardTelegraphName))) Object.Destroy(leftover);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
            assets.Clear();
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

        private static GameObject[] TelegraphsNamed(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).Select(t => t.gameObject).ToArray();

        private static bool HasPatternTelegraph() => TelegraphsNamed(PatternTelegraphName).Any(t => t.activeInHierarchy);

        private GameObject CreatePlayer(Vector2 position, bool bodyForm = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            if (bodyForm)
            {
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                var state = PlayerState();
                Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
                // 큰 피해로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다.
                state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            }

            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private void MovePlayer(Vector2 position)
        {
            var playerBody = player.GetComponent<Rigidbody2D>();
            if (playerBody != null) playerBody.position = position;
            player.transform.position = new Vector3(position.x, position.y, 0f);
        }

        private Boss SpawnBoss(Vector2 position, Transform target, float cooldown = 0.2f, float track = 0.4f, float lockSeconds = 0.3f,
            float fire = 0.6f, float tick = 0.2f, float turn = 360f, bool isolate = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            if (isolate)
            {
                foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
                {
                    if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
                }
            }

            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = Find(instance, "BossPatternController"),
                Module = Find(instance, "BossTrackingBeamPattern")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Mid2에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Mid2에 BossTrackingBeamPattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.TrackingBeam });
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "trackSeconds", track);
            Set(boss.Module, "lockSeconds", lockSeconds);
            Set(boss.Module, "fireSeconds", fire);
            Set(boss.Module, "tickIntervalSeconds", tick);
            Set(boss.Module, "turnSpeedDegrees", turn);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> activated = kind => boss.Activated.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternActivated").AddEventHandler(boss.Controller, activated);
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

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();

        private static int TicksFired(Boss boss) => (int)Get(boss.Module, "TicksFired");

        private static int TicksHit(Boss boss) => (int)Get(boss.Module, "TicksHit");

        private static float Aim(Boss boss) => (float)Get(boss.Module, "AimDegrees");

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

        private static float ExpectedTick() =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 0.5f;

        // ---- 구조 ----

        [Test]
        public void InspectorBossPrefab_HasControllerAndBeamModule_WithBeamInThePatternOrder()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossPatternController"), Is.Not.Null);
            Assert.That(Find(prefab, "BossTrackingBeamPattern"), Is.Not.Null);

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order, Does.Contain(BossPatternKind.TrackingBeam));
            Assert.That(order.Contains(BossPatternKind.Charge), Is.False, "Hunter 전용 모션이 필요한 기본 3패턴은 감찰관 순서에 넣지 않는다");
            Assert.That(order.Contains(BossPatternKind.Radial), Is.False);
            Assert.That(order.Contains(BossPatternKind.Shockwave), Is.False);
        }

        [Test]
        public void BeamModule_IsOnlyOnTheInspectorBoss()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossTrackingBeamPattern"), Is.Null, path);
            }
        }

        [Test]
        public void KindNumbers_AreExplicitInTheInspectorRange()
        {
            Assert.That((int)BossPatternKind.TrackingBeam, Is.EqualTo(300));
            Assert.That((int)BossPatternKind.Charge, Is.Zero, "기존 번호는 바뀌지 않는다");
            Assert.That((int)BossPatternKind.ChainCharge, Is.EqualTo(100));
        }

        // ---- 추적 → 고정 → 발사(틱 판정) ----

        private List<GameObject> CaptureDamageSources()
        {
            var sources = new List<GameObject>();
            var state = PlayerState();
            state.GetType().GetEvent("Damaged").AddEventHandler(state,
                (Action<SoulShift.Combat.PlayerDamageResult>)(result => sources.Add(result.Source)));
            return sources;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_Damage_CarriesTheBossAsAttacker()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var sources = CaptureDamageSources();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(sources.Count, Is.GreaterThan(0), "피해가 들어갔다");
            Assert.That(sources, Is.All.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_TelegraphsFirst_DamagesOnlyWhileFiring_OncePerTick()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            var damagedBeforeFire = false;
            var telegraphSteps = new HashSet<string>();
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                var step = Step(boss);
                if (HasPatternTelegraph()) telegraphSteps.Add(step);
                if ((step == "Track" || step == "Lock") && PlayerHp() < before) damagedBeforeFire = true;
                yield return null;
            }

            Assert.That(telegraphSteps, Is.SupersetOf(new[] { "Track", "Lock", "Fire" }), "추적·고정·발사 내내 빔 표시가 있다");
            Assert.That(damagedBeforeFire, Is.False, "추적·고정 중에는 피해가 없다");
            Assert.That(TicksFired(boss), Is.EqualTo(3), "발사 0.6초 ÷ 틱 0.2초 = 3틱");
            Assert.That(TicksHit(boss), Is.EqualTo(3));
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedTick() * 3f).Within(0.01f), "틱마다 피해 1회(공격력 × 0.5)");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.TrackingBeam }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.TrackingBeam }));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 빔 표시가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        // #517: 기본 예고 프리팹(Telegraph_Charge)의 Animator가 발사 구간 알파(하한 0.85)를 0.35~0.8로 덮어쓰지 못한다.
        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_DefaultTelegraphPrefab_KeepsFiringAlpha_AcrossFrames_AndLeavesSharedPrefabAlone()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 1.0f);
            Assert.That(Get(boss.Module, "telegraphPrefab"), Is.Null, "기본 경로: 모듈 예고 프리팹이 비어 컨트롤러의 Telegraph_Charge를 쓴다");

            yield return WaitUntil(() => Step(boss) == "Fire" && HasPatternTelegraph(), 6f, "발사");
            var telegraph = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy);
            Assert.That(telegraph.GetComponentsInChildren<Animator>(true).All(a => !a.enabled), Is.True,
                "이 모듈이 만든 인스턴스의 Animator는 꺼져 알파를 덮어쓰지 않는다");
            int checkedFrames = 0;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                if (Step(boss) != "Fire" || telegraph == null) break;
                foreach (var renderer in telegraph.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Assert.That(renderer.color.a, Is.GreaterThanOrEqualTo(0.85f), "발사 알파 하한 0.85 유지");
                    Assert.That(renderer.color.g, Is.EqualTo(0.25f).Within(0.01f), "발사 중에는 붉은색");
                }

                checkedFrames++;
            }

            Assert.That(checkedFrames, Is.GreaterThan(5), "여러 프레임을 확인해야 한다");

            // 공유 프리팹은 그대로다: 다른 패턴이 쓰는 Telegraph_Charge는 Animator가 켜져 있다.
            var shared = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab");
            Assert.That(shared.GetComponentsInChildren<Animator>(true).All(a => a.enabled), Is.True);
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_StopsBossDuringThePattern_AndResumesChaseAfter()
        {
            CreatePlayer(new Vector2(8f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform);
            var brain = boss.Lifecycle.Brain;

            yield return WaitUntil(() => Step(boss) == "Track", 3f, "추적 시작");
            Assert.That(brain.enabled, Is.False, "패턴 중에는 추적(EnemyBrain2D)이 꺼진다");
            var body = boss.Object.GetComponent<Rigidbody2D>();
            var startX = body.position.x;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Mathf.Abs(body.position.x - startX), Is.LessThan(0.05f), "빔을 쏘는 동안 보스는 제자리에 선다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            Assert.That(brain.enabled, Is.True, "끝나면 추적이 다시 켜진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_Track_FollowsThePlayer_ThenLockKeepsTheAim_AndMissesAfterTheyMove()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, track: 0.4f, lockSeconds: 0.4f, fire: 0.6f, tick: 0.2f, turn: 2000f);

            yield return WaitUntil(() => Step(boss) == "Track", 3f, "추적 시작");
            MovePlayer(new Vector2(0f, 6f)); // 90도 위
            yield return WaitUntil(() => Step(boss) == "Lock", 3f, "고정");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Aim(boss), 90f)), Is.LessThan(8f), "추적 중에는 플레이어 방향(90도)으로 따라간다");
            var locked = Aim(boss);

            MovePlayer(new Vector2(-6f, 0f)); // 고정된 뒤에 반대편으로 옮겨 간다
            yield return WaitUntil(() => Step(boss) == "Fire", 3f, "발사");
            Assert.That(Aim(boss), Is.EqualTo(locked).Within(0.01f), "고정 뒤에는 방향이 바뀌지 않는다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
            Assert.That(TicksFired(boss), Is.EqualTo(3));
            Assert.That(TicksHit(boss), Is.Zero, "고정 뒤에 빔 밖으로 피한 플레이어는 맞지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "피하면 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_Track_IsLimitedByTurnSpeed()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, track: 0.5f, lockSeconds: 0.3f, fire: 0.4f, tick: 0.2f, turn: 90f);

            yield return WaitUntil(() => Step(boss) == "Track", 3f, "추적 시작");
            MovePlayer(new Vector2(-6f, 0f)); // 180도 반대편
            yield return WaitUntil(() => Step(boss) == "Lock", 3f, "고정");

            var turned = Mathf.Abs(Mathf.DeltaAngle(0f, Aim(boss)));
            Assert.That(turned, Is.GreaterThan(10f), "조금은 따라간다");
            Assert.That(turned, Is.LessThan(75f), "0.5초 × 90도/초 = 45도 안팎까지만 돈다(프레임 여유 포함)");
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_ShorterThanTheDistance_DoesNotReachThePlayer()
        {
            CreatePlayer(new Vector2(14f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Set(boss.Module, "beamLength", 5f);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");
            StopTicking(boss);

            Assert.That(PlayerHp(), Is.EqualTo(before), "빔 길이(5)보다 먼 플레이어는 맞지 않는다");
            Assert.That(TicksFired(boss), Is.EqualTo(3));
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_Pause_FreezesTicksAndTelegraph_ThenResumes()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, track: 0.3f, lockSeconds: 0.2f, fire: 0.6f, tick: 0.2f);

            yield return WaitUntil(() => Step(boss) == "Fire" && TicksFired(boss) >= 1, 4f, "발사 진행");
            Time.timeScale = 0f;
            yield return null;
            var ticks = TicksFired(boss);
            var hp = PlayerHp();
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(Step(boss), Is.EqualTo("Fire"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(TicksFired(boss), Is.EqualTo(ticks), "정지 중에는 틱이 늘지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(hp), "정지 중에는 피해가 없다");
            Assert.That(HasPatternTelegraph(), Is.True, "정지해도 빔 표시는 그대로 있다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "재개 후 끝까지 진행");
            Assert.That(TicksFired(boss), Is.EqualTo(3));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_Death_DuringTrack_RemovesTelegraph_AndNeverFires()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, track: 0.8f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;

            yield return WaitUntil(() => Step(boss) == "Track" && HasPatternTelegraph(), 3f, "추적 중 표시");
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 빔 표시 제거");
            Assert.That(Get(module, "Step").ToString(), Is.EqualTo("Idle"));
            yield return new WaitForSeconds(1.5f);
            Assert.That((int)Get(module, "TicksFired"), Is.Zero, "죽은 보스는 빔을 쏘지 않는다");
            Assert.That(boss.Finished, Is.Empty);
            Assert.That(PlayerHp(), Is.EqualTo(before));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_Death_DuringFire_StopsTicks()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 1.2f, tick: 0.2f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;

            yield return WaitUntil(() => Step(boss) == "Fire" && TicksFired(boss) >= 1, 4f, "발사 시작");
            var hp = PlayerHp();
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            var ticks = (int)Get(module, "TicksFired");
            yield return new WaitForSeconds(1.0f);

            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That((int)Get(module, "TicksFired"), Is.EqualTo(ticks), "죽은 뒤에는 틱이 나오지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(hp), "죽은 뒤에는 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(HasPatternTelegraph(), Is.False);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_GameOverAndRunReset_CancelsPattern_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, track: 1f);
            yield return WaitUntil(() => Step(boss) == "Track" && HasPatternTelegraph(), 4f, "추적 시작");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버 때 빔 표시가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_ComponentDisabled_RemovesTelegraph()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, track: 1f);
            yield return WaitUntil(() => Step(boss) == "Track" && HasPatternTelegraph(), 4f, "추적 시작");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        // ---- 영혼 상태 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_SoulForm_ShowsTelegraphAndFiresButTakesNoDamage()
        {
            CreatePlayer(new Vector2(6f, 0f), bodyForm: false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            var sawTelegraph = false;

            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (HasPatternTelegraph()) sawTelegraph = true;
                yield return null;
            }

            StopTicking(boss);
            Assert.That(sawTelegraph, Is.True, "영혼일 때도 예고는 그대로 진행된다");
            Assert.That(TicksFired(boss), Is.EqualTo(3), "영혼일 때도 판정 틱은 진행된다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        // ---- 기본 공격·환경 공격과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_WithBasicAttackEnabled_StillCompletesAndBossChasesAgain()
        {
            CreatePlayer(new Vector2(2f, 0f)); // 기본 공격 사거리(2.65) 안
            var boss = SpawnBoss(Vector2.zero, player.transform, isolate: false);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "기본 공격이 켜져 있어도 패턴이 끝까지 간다");

            Assert.That(TicksFired(boss), Is.EqualTo(3));
            Assert.That(boss.Lifecycle.Brain.enabled, Is.True, "패턴이 끝나면 추적·기본 공격이 다시 켜진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_RunsTogetherWithEnvironmentHazard_WithoutInterference()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f) });

            CreatePlayer(origin + new Vector2(6f, 0f));
            var boss = SpawnBoss(origin, player.transform);

            var settings = ScriptableObject.CreateInstance<BossHazardSettings>();
            settings.Configure(0, "test", BossHazardKind.Circle, 0.3f, 0.6f, 1, 0.5f, 1.5f, 0.1f, 1.5f, 10f);
            assets.Add(settings);
            var directorObject = new GameObject("HazardDirector");
            spawned.Add(directorObject);
            var director = directorObject.AddComponent(FindType("SoulShift.Bosses.BossEnvironmentHazardDirector"));
            Set(director, "mapBounds", bounds);
            Set(director, "player", PlayerState());
            Set(director, "settings", new[] { settings });
            Set(director, "areaTelegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab"));
            Set(director, "lineTelegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab"));
            var resolved = 0;
            director.GetType().GetEvent("HazardResolved").AddEventHandler(director,
                (Action<int, BossHazardShape, bool>)((_, _, _) => resolved++));
            for (var i = 0; i < 3; i++) yield return null;
            director.GetType().GetMethod("BeginFor").Invoke(director, new object[] { 0, boss.Object });

            var sawBothTelegraphs = false;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (HasPatternTelegraph() && TelegraphsNamed(HazardTelegraphName).Any(t => t.activeInHierarchy)) sawBothTelegraphs = true;
                yield return null;
            }

            StopTicking(boss);
            Assert.That(TicksFired(boss), Is.EqualTo(3), "환경 공격이 있어도 추적 광선은 틱을 모두 채운다");
            Assert.That(resolved, Is.GreaterThan(0), "추적 광선이 진행되는 동안 환경 공격도 정상적으로 터진다");
            Assert.That(sawBothTelegraphs, Is.True, "패턴 예고와 환경 공격 예고는 서로 다른 객체로 동시에 존재한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Beam_NearMapEdge_LengthIsCutAtTheBoundary()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            // 플레이 가능 영역: x 490~510 (보스가 중앙, 오른쪽 경계까지 10)
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(480f, 480f, 40f, 40f), new Rect(490f, 490f, 20f, 20f) });

            CreatePlayer(origin + new Vector2(6f, 0f));
            var boss = SpawnBoss(origin, player.transform, track: 0.6f);
            Set(boss.Module, "beamLength", 30f);

            yield return WaitUntil(() => Step(boss) == "Lock" && HasPatternTelegraph(), 4f, "고정");
            var telegraph = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy);
            // Telegraph_Charge는 Y 방향 길이 = 스케일 Y × 3.59. 경계까지 약 10(보스 위치 오차 포함)으로 잘려야 30이 아니다.
            var length = telegraph.transform.localScale.y * 3.59f;
            Assert.That(length, Is.LessThan(12f), "맵 경계에서 자른다");
            Assert.That(length, Is.GreaterThan(7f));
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
        }
    }
}
#endif
