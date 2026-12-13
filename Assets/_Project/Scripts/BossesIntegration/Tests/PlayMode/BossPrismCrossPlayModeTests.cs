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
    /// 영혼 감찰관 교차 광선(PrismCross, 제안, 팀 합의 대기)을 실제 Boss_Mid2·Player 프리팹으로 확인한다.
    /// BossPatternController·BossPrismCrossPattern·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값으로 돌린다(예고 0.4초, 발사 0.6초). 기본 공격 어댑터는 격리가 필요한 테스트에서만 꺼 둔다.
    /// 플레이어는 Player.prefab의 Rigidbody를 쓰므로 보스(원점)에서 5~6칸 떨어진 곳에 두어 보스 충돌체의 밀어냄과 겹치지 않게 한다.
    /// </summary>
    public sealed class BossPrismCrossPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid2.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string HazardTelegraphName = "BossHazardTelegraph";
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

        private static GameObject[] ActivePatternTelegraphs() => TelegraphsNamed(PatternTelegraphName).Where(t => t.activeInHierarchy).ToArray();

        private static bool HasPatternTelegraph() => ActivePatternTelegraphs().Length > 0;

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

        private static Vector2 Polar(float degrees, float distance) => (Vector2)BossBeamMath.Direction(degrees) * distance;

        private Boss SpawnBoss(Vector2 position, Transform target, float cooldown = 0.2f, float telegraph = 0.4f, float fire = 0.6f,
            float rotation = 45f, bool isolate = true)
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
                Module = Find(instance, "BossPrismCrossPattern")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Mid2에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Mid2에 BossPrismCrossPattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.PrismCross });
            Set(boss.Controller, "cooldownSeconds", cooldown);
            // 기존 보조선 기하/알파 시험은 끝 방향 안내를 명시적으로 켠다. 기본 4갈래는 별도 검증한다.
            Set(boss.Module, "showEndDirectionGuide", true);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "fireSeconds", fire);
            Set(boss.Module, "rotationDegrees", rotation);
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

        private static int HitCount(Boss boss) => (int)Get(boss.Module, "HitCount");

        private static float Angle(Boss boss) => (float)Get(boss.Module, "AngleDegrees");

        private static int Direction(Boss boss) => (int)Get(boss.Module, "RotationDirection");

        private static Vector2 CenterOf(Boss boss) => (Vector2)Get(boss.Module, "Center");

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

        private float ExpectedHit(Boss boss, float multiplier = 1f) =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * multiplier * boss.Lifecycle.DamageMultiplier;

        private List<GameObject> CaptureDamageSources()
        {
            var sources = new List<GameObject>();
            var state = PlayerState();
            state.GetType().GetEvent("Damaged").AddEventHandler(state,
                (Action<SoulShift.Combat.PlayerDamageResult>)(result => sources.Add(result.Source)));
            return sources;
        }

        // ---- 구조 (f: 스케줄러 순서) ----

        [Test]
        public void InspectorBossPrefab_HasPrismCross_AtTheEndOfTheOrder_ExistingOrderUnchanged()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossPrismCrossPattern"), Is.Not.Null);
            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order, Is.EqualTo(new[]
            {
                BossPatternKind.TrackingBeam, BossPatternKind.WatcherEyes, BossPatternKind.HomingBarrage, BossPatternKind.Teleport,
                BossPatternKind.PrismCross
            }), "기존 4개 순서는 그대로, 교차 광선은 끝에 추가");
            Assert.That(Find(prefab, "BossTrackingBeamPattern"), Is.Not.Null, "기존 모듈은 그대로 있다");
        }

        [Test]
        public void PrismCrossModule_IsOnlyOnTheInspectorBoss()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossPrismCrossPattern"), Is.Null, path);
            }
        }

        [Test]
        public void KindNumber_IsExplicit_AndExistingNumbersAreUnchanged()
        {
            Assert.That((int)BossPatternKind.PrismCross, Is.EqualTo(304));
            Assert.That((int)BossPatternKind.TrackingBeam, Is.EqualTo(300));
            Assert.That((int)BossPatternKind.WatcherEyes, Is.EqualTo(301));
            Assert.That((int)BossPatternKind.Teleport, Is.EqualTo(302));
            Assert.That((int)BossPatternKind.HomingBarrage, Is.EqualTo(303));
        }

        [Test]
        public void SetupMenu_IsIdempotent_NoSecondModuleNoDuplicateOrderEntry()
        {
            var setup = FindType("SoulShift.IntegrationEditor.BossPrismCrossPatternSetup");
            setup.GetMethod("Setup", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossPrismCrossPattern"), Is.EqualTo(1));
            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Count(k => k == BossPatternKind.PrismCross), Is.EqualTo(1));
        }

        // ---- (a) 예고 → 판정 → 종료 1회, 판정 구간 밖 피해 없음 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_TelegraphsFirst_DamagesOnlyWhileFiring_ExactlyOnce()
        {
            CreatePlayer(Polar(0f, 6f)); // 첫 광선(0도) 위
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            var damagedBeforeFire = false;
            var sawTelegraphStep = false;
            var sawFireWithVisuals = false;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                var step = Step(boss);
                if (step == "Telegraph")
                {
                    sawTelegraphStep |= HasPatternTelegraph();
                    if (PlayerHp() < before) damagedBeforeFire = true;
                }

                if (step == "Fire" && HasPatternTelegraph()) sawFireWithVisuals = true;
                yield return null;
            }

            Assert.That(sawTelegraphStep, Is.True, "예고 중 십자 예고선이 보인다");
            Assert.That(damagedBeforeFire, Is.False, "예고 중에는 피해가 없다");
            Assert.That(sawFireWithVisuals, Is.True, "발사 중 광선 표시가 있다");
            Assert.That(HitCount(boss), Is.EqualTo(1), "첫 광선에 한 번만 맞는다(둘째 광선은 90도라 닿지 않는다)");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit(boss)).Within(0.01f), "피해는 공격력 × 1.0 한 번");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.PrismCross }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.PrismCross }));
            Assert.That(boss.Finished, Is.EqualTo(new[] { BossPatternKind.PrismCross }));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 표시가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_AfterFinish_NoFurtherDamageWhilePlayerStaysOnTheOldBeam()
        {
            CreatePlayer(Polar(0f, 6f));
            var boss = SpawnBoss(Vector2.zero, player.transform, rotation: 0f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");
            float hp = PlayerHp();
            yield return new WaitForSeconds(0.6f);

            Assert.That(PlayerHp(), Is.EqualTo(hp), "종료 뒤에는 피해가 없다");
            Assert.That(HitCount(boss), Is.LessThanOrEqualTo(1));
        }

        // ---- (g) 고유 규칙 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_TwoBeamsArePerpendicular_AndRotateWithinFortyFiveDegrees()
        {
            CreatePlayer(new Vector2(30f, 30f)); // 맞지 않는 곳
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 0.8f, rotation: 45f);

            yield return WaitUntil(() => Step(boss) == "Fire", 4f, "발사 시작");
            float first = Angle(boss);
            var minAngle = first;
            var maxAngle = first;
            var perpendicular = true;
            var sawTwoBeams = false;
            var last = first;
            var monotonic = true;
            var end = Time.realtimeSinceStartup + 4f;
            while (boss.Finished.Count == 0 && Time.realtimeSinceStartup < end)
            {
                var angle = Angle(boss);
                minAngle = Mathf.Min(minAngle, angle);
                maxAngle = Mathf.Max(maxAngle, angle);
                if (angle < last - 0.0001f) monotonic = false;
                last = angle;
                var beams = ActivePatternTelegraphs();
                if (beams.Length == 2)
                {
                    sawTwoBeams = true;
                    float difference = Mathf.Abs(Mathf.DeltaAngle(beams[0].transform.eulerAngles.z, beams[1].transform.eulerAngles.z));
                    if (Mathf.Abs(difference - 90f) > 1f) perpendicular = false;
                }

                yield return null;
            }

            StopTicking(boss);
            Assert.That(first, Is.EqualTo(0f).Within(1f), "발사는 시작 각도에서 출발한다");
            Assert.That(maxAngle - minAngle, Is.LessThanOrEqualTo(45.01f), "회전 총량은 45도를 넘지 않는다");
            Assert.That(maxAngle - minAngle, Is.GreaterThan(25f), "실제로 회전한다");
            Assert.That(monotonic, Is.True, "한 방향으로만 돈다");
            Assert.That(sawTwoBeams, Is.True, "발사 중 광선 표시가 두 줄이다");
            Assert.That(perpendicular, Is.True, "두 광선은 수직(십자)이다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_RotationDirectionAlternatesPerCast_AndIsKnownDuringTelegraph()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f, telegraph: 0.2f, fire: 0.3f);

            yield return WaitUntil(() => Step(boss) == "Telegraph", 4f, "첫 예고");
            int first = Direction(boss);
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "첫 패턴 종료");
            yield return WaitUntil(() => Step(boss) == "Telegraph", 4f, "둘째 예고");
            int second = Direction(boss);
            StopTicking(boss);

            Assert.That(first, Is.EqualTo(1), "첫 시전은 반시계");
            Assert.That(second, Is.EqualTo(-1), "다음 시전은 시계(번갈아)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_SafeQuadrantBehindTheArms_TakesNoDamage_PlayerAheadOfTheSweepIsHitOncePerBeam()
        {
            // 반시계 0 → 45도: 첫 광선이 쓸고 가는 쪽(+25도)은 맞고, 뒤쪽(-30도)은 안전 칸이다.
            CreatePlayer(Polar(-30f, 5f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(PlayerHp(), Is.EqualTo(before), "사분면 안전 칸에서는 피해가 없다");
            Assert.That(HitCount(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_SweepingBeamHitsPlayerAheadOfIt_OnlyOnce()
        {
            CreatePlayer(Polar(25f, 5f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 0.9f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(HitCount(boss), Is.EqualTo(1), "광선당 같은 플레이어에게 1번");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit(boss)).Within(0.01f), "회전하며 계속 겹쳐도 피해는 한 번");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_TelegraphFollowsBoss_AndCenterIsFixedAtFire()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var origin = new Vector2(3f, -2f);
            var boss = SpawnBoss(origin, player.transform);

            yield return WaitUntil(() => Step(boss) == "Telegraph", 4f, "예고 시작");
            Assert.That(Vector2.Distance(CenterOf(boss), boss.Object.transform.position), Is.LessThan(0.1f), "예고 시작 때 중심은 보스 위치다");

            // 보스 부착 경고(#563): 예고 중 보스가 움직이면 예고선이 따라가고, 발사 순간의 보스 위치가 중심으로 고정된다.
            var moved = origin + new Vector2(5f, 5f);
            var body = boss.Object.GetComponent<Rigidbody2D>();
            body.position = moved;
            boss.Object.transform.position = moved;
            yield return null;
            Assert.That(Step(boss), Is.EqualTo("Telegraph"), "아직 예고 중이어야 한다");
            foreach (var line in ActivePatternTelegraphs())
            {
                Assert.That(Vector2.Distance(line.transform.position, moved), Is.LessThan(0.05f), "예고선이 보스를 따라간다");
            }

            yield return WaitUntil(() => Step(boss) == "Fire", 4f, "발사");
            var center = CenterOf(boss);
            Assert.That(Vector2.Distance(center, moved), Is.LessThan(0.1f), "발사 순간의 보스 위치가 중심이다(판정과 경고 일치)");
            yield return null;
            Assert.That(CenterOf(boss), Is.EqualTo(center), "발사 중에는 중심이 같다");
            foreach (var beam in ActivePatternTelegraphs())
            {
                // 맵 경계가 없으면 양쪽 팔 길이가 같아 광선 표시의 중심이 곧 십자 중심이다.
                Assert.That(Vector2.Distance(beam.transform.position, center), Is.LessThan(0.05f));
            }

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_BeamsEndAtTheMapBoundary_OnBothSides()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            // 플레이 가능 영역: x 490~510, y 490~510 (보스가 중앙)
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(480f, 480f, 40f, 40f), new Rect(490f, 490f, 20f, 20f) });

            CreatePlayer(origin + new Vector2(30f, 30f));
            var boss = SpawnBoss(origin, player.transform);
            Set(boss.Module, "beamLength", 60f);

            yield return WaitUntil(() => Step(boss) == "Telegraph" && ActivePatternTelegraphs().Length >= 2, 4f, "예고");
            // Telegraph_Charge는 Y 방향 길이 = 스케일 Y × 3.59. 두 팔을 합친 길이가 경계 사이(약 20, 대각 안내선은 최대 약 28)다. 경계가 없으면 120이다.
            var lengths = ActivePatternTelegraphs().Select(t => t.transform.localScale.y * 3.59f).OrderBy(v => v).ToArray();
            Assert.That(lengths.Max(), Is.LessThan(30f), "맵 경계에서 자른다");
            Assert.That(lengths.Min(), Is.EqualTo(20f).Within(1.5f), "십자 한 줄 = 좌우(또는 상하) 경계 사이");
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
        }

        // #563 리뷰: 보스가 맵 경계 근처로 움직여 팔 길이가 좌우로 다를 때도 예고선(오브젝트·그림 선)이 경계에서 끊기고, 발동 뒤 판정 중심과 같아야 한다.
        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_TelegraphKeepsArmOffsetNearMapEdge_WhileFollowingBoss()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            // 플레이 가능 영역: x 490~510, y 490~510
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(480f, 480f, 40f, 40f), new Rect(490f, 490f, 20f, 20f) });

            CreatePlayer(origin + new Vector2(30f, 30f));
            var boss = SpawnBoss(origin, player.transform, telegraph: 1.5f);
            Set(boss.Module, "beamLength", 60f);

            yield return WaitUntil(() => Step(boss) == "Telegraph" && ActivePatternTelegraphs().Length >= 2, 4f, "예고");

            // 오른쪽 경계 근처로 옮긴다: 가로 선은 오른쪽 팔 5, 왼쪽 팔 15로 중심이 보스에서 어긋난다.
            var moved = new Vector2(505f, 500f);
            var body = boss.Object.GetComponent<Rigidbody2D>();
            body.position = moved;
            boss.Object.transform.position = moved;
            yield return null;
            yield return null;
            Assert.That(Step(boss), Is.EqualTo("Telegraph"), "아직 예고 중이어야 한다");
            Assert.That(Vector2.Distance(CenterOf(boss), moved), Is.LessThan(0.1f), "예고 중 중심이 보스를 따라간다");

            var checkedHorizontal = false;
            var checkedVertical = false;
            foreach (var telegraph in ActivePatternTelegraphs())
            {
                var axis = (Vector2)telegraph.transform.up;
                var half = telegraph.transform.localScale.y * 3.59f * 0.5f;
                var position = (Vector2)telegraph.transform.position;
                if (Mathf.Abs(axis.x) > 0.99f)
                {
                    checkedHorizontal = true;
                    Assert.That(position.x - half, Is.EqualTo(490f).Within(0.5f), "가로 선의 왼쪽 끝이 경계에 닿는다");
                    Assert.That(position.x + half, Is.EqualTo(510f).Within(0.5f), "가로 선의 오른쪽 끝이 경계에 닿는다");
                }
                else if (Mathf.Abs(axis.y) > 0.99f)
                {
                    checkedVertical = true;
                    Assert.That(position.x, Is.EqualTo(moved.x).Within(0.05f), "세로 선은 보스 x에 있다");
                    Assert.That(position.y - half, Is.EqualTo(490f).Within(0.5f), "세로 선의 아래 끝이 경계에 닿는다");
                    Assert.That(position.y + half, Is.EqualTo(510f).Within(0.5f), "세로 선의 위 끝이 경계에 닿는다");
                }

                // 그림 선은 월드 좌표라 따로 따라가야 한다. 그림이 있으면 같은 경계에서 끊긴다.
                var line = telegraph.GetComponentInChildren<LineRenderer>(true);
                if (line != null && line.enabled && line.positionCount == 2 && Mathf.Abs(axis.x) > 0.99f)
                {
                    var xs = new[] { line.GetPosition(0).x, line.GetPosition(1).x };
                    Assert.That(Mathf.Min(xs), Is.EqualTo(490f).Within(0.5f), "그림 선의 왼쪽 끝도 경계에 닿는다");
                    Assert.That(Mathf.Max(xs), Is.EqualTo(510f).Within(0.5f), "그림 선의 오른쪽 끝도 경계에 닿는다");
                }
            }

            Assert.That(checkedHorizontal && checkedVertical, Is.True, "가로·세로 예고선을 모두 확인했다");

            yield return WaitUntil(() => Step(boss) == "Fire", 4f, "발사");
            Assert.That(Vector2.Distance(CenterOf(boss), moved), Is.LessThan(0.1f), "발사 중심은 발동 순간의 보스 위치다(경고와 판정 일치)");
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
        }

        private static float[] TelegraphAlphas() =>
            // 프리즘 그림(PrismCrossHub)은 광선 농도가 아니므로 뺀다(#504 연출).
            ActivePatternTelegraphs().SelectMany(t => t.GetComponentsInChildren<SpriteRenderer>(true)).Where(r => r.gameObject.name != "PrismCrossHub").Select(r => r.color.a).OrderBy(a => a).ToArray();

        // 연출 그림(#504): 예고는 얇은 예고선 한 장 늘리기(Clamp), 발사는 본체 타일 반복(Repeat)·폭 0.6, 프리즘은 첫 광선에 하나. 끝나면 모두 지워진다.
        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_Art_WarningStretchedThenBeamTiled_HubAnimates_AndCleansUp()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, telegraph: 1.0f, fire: 1.0f);

            yield return WaitUntil(() => Step(boss) == "Telegraph" && ActivePatternTelegraphs().Length == 4, 4f, "예고");
            var warningLines = ActivePatternTelegraphs().Select(t => t.GetComponentInChildren<LineRenderer>(true)).ToArray();
            Assert.That(warningLines.All(l => l != null), Is.True, "예고선 4개 모두 선 그림");
            Assert.That(warningLines.All(l => l.sharedMaterial.mainTexture.name == "PrismCross_Warning_v1" && l.textureMode == LineTextureMode.Stretch), Is.True);
            Assert.That(warningLines.All(l => Mathf.Abs(l.startWidth - 0.6f * 0.35f) < 0.001f), Is.True, "예고선 폭 = 광선 폭 x 0.35");
            Assert.That(warningLines.Select(l => l.sharedMaterial.mainTexture.wrapModeU).All(w => w == TextureWrapMode.Clamp), Is.True);
            var hubs = ActivePatternTelegraphs().SelectMany(t => t.GetComponentsInChildren<SpriteRenderer>(true)).Where(r => r.gameObject.name == "PrismCrossHub").ToArray();
            Assert.That(hubs.Length, Is.EqualTo(1), "프리즘은 하나");
            Assert.That(Vector2.Distance(hubs[0].transform.position, (Vector2)Get(boss.Module, "Center")), Is.LessThan(0.01f), "프리즘은 고정 중심");
            Assert.That(ActivePatternTelegraphs().SelectMany(t => t.GetComponentsInChildren<SpriteRenderer>(true)).Where(r => r.gameObject.name != "PrismCrossHub").All(r => !r.enabled), Is.True,
                "기존 예고 프리팹 그림은 숨는다");
            var firstFrame = hubs[0].sprite;
            // 프리즘은 12프레임/초라 약 0.1초 뒤에는 다음 그림이다. 예고(1초) 안에서 실제 시간으로 기다린다.
            float until = Time.realtimeSinceStartup + 0.6f;
            while (hubs[0] != null && hubs[0].sprite == firstFrame && Step(boss) == "Telegraph" && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(hubs[0] != null && (hubs[0].sprite != firstFrame || Step(boss) != "Telegraph"), Is.True, "프리즘 프레임이 바뀐다");

            yield return WaitUntil(() => Step(boss) == "Fire" && ActivePatternTelegraphs().Length == 2, 4f, "발사");
            var beamLines = ActivePatternTelegraphs().Select(t => t.GetComponentInChildren<LineRenderer>(true)).ToArray();
            Assert.That(beamLines.All(l => l != null && l.textureMode == LineTextureMode.Tile), Is.True, "발사 광선은 타일 반복");
            Assert.That(beamLines.All(l => l.sharedMaterial.mainTexture.name == "PrismCross_BeamTile_v1" && l.sharedMaterial.mainTexture.wrapModeU == TextureWrapMode.Repeat), Is.True);
            Assert.That(beamLines.All(l => Mathf.Abs(l.startWidth - 0.6f) < 0.001f), Is.True, "광선 폭 0.6 유지");
            Assert.That(beamLines.All(l => l.sharedMaterial.mainTextureScale.x > 0f), Is.True);
            Assert.That(beamLines.All(l => l.startColor.r > 0.99f && l.startColor.g > 0.99f), Is.True, "광선 그림은 붉게 물들이지 않는다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            yield return null;
            Assert.That(TelegraphsNamed("PrismCrossLine").Length + TelegraphsNamed("PrismCrossHub").Length, Is.EqualTo(0), "끝나면 그림이 남지 않는다");
            StopTicking(boss);
        }

        // 기본 예고 프리팹(Telegraph_Charge)의 Animator가 알파를 덮어쓰지 못해 안내선 농도 비율과 발사 알파가 여러 프레임 뒤에도 유지된다.
        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_DefaultTelegraphPrefab_KeepsGuideAlphaRatioAndFiringAlpha_AcrossFrames()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, telegraph: 1.0f, fire: 1.0f);
            Assert.That(Get(boss.Module, "telegraphPrefab"), Is.Null, "기본 경로: 모듈 예고 프리팹이 비어 컨트롤러의 Telegraph_Charge를 쓴다");
            float guideAlpha = (float)Get(boss.Module, "endGuideAlpha");

            yield return WaitUntil(() => Step(boss) == "Telegraph" && ActivePatternTelegraphs().Length == 4, 4f, "예고(십자 2 + 끝 안내선 2)");
            Assert.That(ActivePatternTelegraphs().SelectMany(t => t.GetComponentsInChildren<Animator>(true)).All(a => !a.enabled), Is.True,
                "이 모듈이 만든 인스턴스의 Animator는 꺼져 알파를 덮어쓰지 않는다");
            for (int i = 0; i < 20; i++) yield return null; // Animator가 켜져 있었다면 알파가 0.35~0.8로 흔들렸을 시간
            var alphas = TelegraphAlphas();
            Assert.That(alphas.Length, Is.EqualTo(4));
            Assert.That(alphas[0] / alphas[3], Is.EqualTo(guideAlpha).Within(0.01f), "끝 안내선 대 현재 선 농도 비율 = endGuideAlpha");
            Assert.That(alphas[0], Is.EqualTo(alphas[1]).Within(0.0001f));
            Assert.That(alphas[2], Is.EqualTo(alphas[3]).Within(0.0001f));
            float steady = alphas[3];
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(TelegraphAlphas()[3], Is.EqualTo(steady).Within(0.0001f), "프레임이 지나도 알파가 변하지 않는다");

            yield return WaitUntil(() => Step(boss) == "Fire" && ActivePatternTelegraphs().Length == 2, 4f, "발사");
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                if (Step(boss) != "Fire") break;
                foreach (var a in TelegraphAlphas()) Assert.That(a, Is.GreaterThanOrEqualTo(0.85f), "발사 알파 하한 0.85 유지");
            }

            // 공유 프리팹은 그대로다: 다른 패턴이 쓰는 Telegraph_Charge는 Animator가 켜져 있다.
            var shared = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab");
            Assert.That(shared.GetComponentsInChildren<Animator>(true).All(a => a.enabled), Is.True);
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_BeyondBeamLength_IsNotHit()
        {
            CreatePlayer(Polar(0f, 14f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Set(boss.Module, "beamLength", 5f);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");
            StopTicking(boss);

            Assert.That(PlayerHp(), Is.EqualTo(before), "광선 길이(5)보다 먼 플레이어는 맞지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_BackwardArm_AlsoHits()
        {
            // 십자는 중심 양쪽으로 뻗는다: 첫 광선의 반대편(180도)도 맞는다.
            CreatePlayer(Polar(180f, 6f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, rotation: 0f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(HitCount(boss), Is.EqualTo(1));
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit(boss)).Within(0.01f));
        }

        // ---- (e) 피해 배율·공격자 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_Damage_UsesDamageMultiplier_AndCarriesTheBossAsAttacker()
        {
            CreatePlayer(Polar(0f, 6f));
            var sources = CaptureDamageSources();
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, rotation: 0f);
            Set(boss.Lifecycle, "damageMultiplier", 2f);
            Assert.That(boss.Lifecycle.DamageMultiplier, Is.EqualTo(2f));
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(sources.Count, Is.EqualTo(1), "피해는 한 번만 들어간다");
            Assert.That(sources, Is.All.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit(boss)).Within(0.01f), "난이도 배율(DamageMultiplier ×2)이 반영된다");
        }

        // ---- (b) 정지·재개 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_Pause_FreezesRotationAndHits_ThenResumes()
        {
            CreatePlayer(Polar(25f, 5f));
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 1.0f);

            yield return WaitUntil(() => Step(boss) == "Fire", 4f, "발사 진행");
            Time.timeScale = 0f;
            yield return null;
            var angle = Angle(boss);
            var hits = HitCount(boss);
            var hp = PlayerHp();
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(Step(boss), Is.EqualTo("Fire"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(Angle(boss), Is.EqualTo(angle), "정지 중에는 회전하지 않는다");
            Assert.That(HitCount(boss), Is.EqualTo(hits));
            Assert.That(PlayerHp(), Is.EqualTo(hp), "정지 중에는 피해가 없다");
            Assert.That(HasPatternTelegraph(), Is.True, "정지해도 광선 표시는 그대로 있다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "재개 후 끝까지 진행");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_PauseDuringTelegraph_FreezesTheTelegraphTimer()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, telegraph: 0.6f);

            yield return WaitUntil(() => Step(boss) == "Telegraph", 4f, "예고");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(Step(boss), Is.EqualTo("Telegraph"), "정지 중에는 예고가 끝나지 않는다");
            Assert.That(boss.Activated, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "재개 후 끝까지 진행");
            StopTicking(boss);
        }

        // ---- (c) 정리 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_Death_DuringTelegraph_RemovesVisuals_AndNeverFires()
        {
            CreatePlayer(Polar(0f, 6f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, telegraph: 0.8f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;

            yield return WaitUntil(() => Step(boss) == "Telegraph" && HasPatternTelegraph(), 3f, "예고 중 표시");
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 표시 제거");
            Assert.That(Get(module, "Step").ToString(), Is.EqualTo("Idle"));
            yield return new WaitForSeconds(1.5f);
            Assert.That((int)Get(module, "HitCount"), Is.Zero, "죽은 보스는 광선을 쏘지 않는다");
            Assert.That(boss.Finished, Is.Empty);
            Assert.That(PlayerHp(), Is.EqualTo(before));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_Death_DuringFire_RemovesBeams_AndStopsHits()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 1.2f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;

            yield return WaitUntil(() => Step(boss) == "Fire", 4f, "발사 시작");
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "죽은 뒤에는 광선 표시가 없다");
            Assert.That(Get(module, "Step").ToString(), Is.EqualTo("Idle"));
            // 죽은 뒤 플레이어를 광선이 있던 자리로 옮겨도 맞지 않는다.
            var playerBody = player.GetComponent<Rigidbody2D>();
            if (playerBody != null) playerBody.position = Polar(0f, 5f);
            player.transform.position = Polar(0f, 5f);
            var hp = PlayerHp();
            yield return new WaitForSeconds(1.0f);
            Assert.That(PlayerHp(), Is.EqualTo(hp), "죽은 뒤에는 피해가 없다");
            Assert.That((int)Get(module, "HitCount"), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_GameOverAndRunReset_CancelsPattern_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, telegraph: 1f);
            yield return WaitUntil(() => Step(boss) == "Telegraph" && HasPatternTelegraph(), 4f, "예고 시작");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버 때 표시가 남지 않는다");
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
        public IEnumerator PrismCross_ComponentDisabled_DuringFire_RemovesBeams()
        {
            CreatePlayer(new Vector2(30f, 30f));
            var boss = SpawnBoss(Vector2.zero, player.transform, fire: 1.2f);
            yield return WaitUntil(() => Step(boss) == "Fire" && HasPatternTelegraph(), 4f, "발사 시작");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        // ---- (d) 영혼 상태 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_SoulForm_ShowsTelegraphAndFiresButTakesNoDamage()
        {
            CreatePlayer(Polar(0f, 6f), bodyForm: false);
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
            Assert.That(HitCount(boss), Is.EqualTo(1), "영혼일 때도 판정은 진행된다(맞은 것으로 센다)");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        // ---- 보스 몸·다른 기능과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_StopsBossDuringThePattern_AndResumesChaseAfter()
        {
            CreatePlayer(new Vector2(8f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform);
            var brain = boss.Lifecycle.Brain;

            yield return WaitUntil(() => Step(boss) == "Telegraph", 3f, "예고 시작");
            Assert.That(brain.enabled, Is.False, "패턴 중에는 추적(EnemyBrain2D)이 꺼진다");
            var body = boss.Object.GetComponent<Rigidbody2D>();
            var startX = body.position.x;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Mathf.Abs(body.position.x - startX), Is.LessThan(0.05f), "시전 중 보스는 제자리에 선다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            Assert.That(brain.enabled, Is.True, "끝나면 추적이 다시 켜진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrismCross_WithBasicAttackEnabled_StillCompletes()
        {
            CreatePlayer(new Vector2(2f, 0f)); // 기본 공격 사거리 안
            var boss = SpawnBoss(Vector2.zero, player.transform, isolate: false);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "기본 공격이 켜져 있어도 패턴이 끝까지 간다");

            Assert.That(boss.Lifecycle.Brain.enabled, Is.True, "패턴이 끝나면 추적·기본 공격이 다시 켜진다");
            StopTicking(boss);
        }
    }
}
#endif
