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
    /// 최종 보스 공격 예고가 A의 Telegraph 프리팹(Telegraph_Area·Telegraph_Charge)으로 그려지는지 실제 Boss_Final 프리팹으로 확인한다.
    /// BossPatternController·GameFlow는 Assembly-CSharp에 있어 이 어셈블리가 직접 참조할 수 없으므로 리플렉션을 쓴다.
    /// </summary>
    public sealed class BossTelegraphPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string TelegraphName = "BossPatternTelegraph";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private Type flowType;
        private Component flow;
        private GameObject flowObject;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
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
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
            foreach (var leftover in Telegraphs()) Object.Destroy(leftover);
            foreach (var dummy in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "DummyTarget")) Object.Destroy(dummy.gameObject);
            if (flowObject != null) Object.Destroy(flowObject);
            flowObject = null;
        }

        private static GameObject[] Telegraphs()
        {
            return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == TelegraphName).Select(t => t.gameObject).ToArray();
        }

        private static GameObject[] ActiveTelegraphs() => Telegraphs().Where(t => t.activeInHierarchy).ToArray();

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

        private static Transform DummyTarget(Vector2 position)
        {
            return new GameObject("DummyTarget") { transform = { position = position } }.transform;
        }

        private static Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.2f, float telegraph = 0.6f, bool clearPrefabs = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);
            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            var controller = instance.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var boss = new Boss { Object = instance, Lifecycle = lifecycle, Controller = controller };
            Set(controller, "patternOrder", order);
            Set(controller, "cooldownSeconds", cooldown);
            Set(controller, "chargeTelegraphSeconds", telegraph);
            Set(controller, "shockwaveTelegraphSeconds", telegraph);
            if (clearPrefabs)
            {
                Set(controller, "shockwaveTelegraphPrefab", null);
                Set(controller, "chargeTelegraphPrefab", null);
            }

            controller.GetType().GetMethod("Awake", Any).Invoke(controller, null);
            controller.GetType().GetEvent("PatternStarted").AddEventHandler(controller, (Action<BossPatternKind>)(k => boss.Started.Add(k)));
            controller.GetType().GetEvent("PatternFinished").AddEventHandler(controller, (Action<BossPatternKind>)(k => boss.Finished.Add(k)));
            return boss;
        }

        private static bool HasTelegraph(Boss boss) => (bool)Get(boss.Controller, "HasTelegraph");

        private static void StopTicking(Boss boss)
        {
            if (boss.Object != null) ((Behaviour)boss.Controller).enabled = false;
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

        private IEnumerator CreateFlow()
        {
            flowType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);
            flowObject = new GameObject("GameFlow");
            flow = flowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        // ---- 구조 ----

        [Test]
        public void FinalBossPrefab_ReferencesTelegraphPrefabs()
        {
            var controller = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab).GetComponents<Component>()
                .First(c => c != null && c.GetType().Name == "BossPatternController");
            Assert.That(AssetDatabase.GetAssetPath((Object)Get(controller, "shockwaveTelegraphPrefab")), Does.EndWith("Telegraph_Area.prefab"));
            Assert.That(AssetDatabase.GetAssetPath((Object)Get(controller, "chargeTelegraphPrefab")), Does.EndWith("Telegraph_Charge.prefab"));
        }

        // ---- 충격파 ----

        [UnityTest]
        public IEnumerator Shockwave_ShowsAreaPrefab_WithRadiusScale_AndClearsOnAttack()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave });
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "충격파 예고 표시");

            var shown = ActiveTelegraphs();
            Assert.That(shown.Length, Is.EqualTo(1), "예고는 하나만");
            var telegraph = shown[0];
            float expected = (float)Get(boss.Controller, "shockwaveRadius") / BossTelegraphScale.AreaVisibleRadius;
            Assert.That(telegraph.transform.localScale.x, Is.EqualTo(expected).Within(0.001f));
            Assert.That(telegraph.transform.localScale.y, Is.EqualTo(expected).Within(0.001f));
            Assert.That(Vector2.Distance(telegraph.transform.position, boss.Object.transform.position), Is.LessThan(0.05f), "보스 위치에 놓인다");
            Assert.That(Quaternion.Angle(telegraph.transform.rotation, Quaternion.identity), Is.LessThan(0.1f));
            var renderer = telegraph.GetComponentInChildren<SpriteRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.sortingOrder, Is.EqualTo(-20), "예고는 몸 뒤(-20)에 그려진다");
            Assert.That(telegraph.GetComponentInChildren<Animator>(), Is.Not.Null);

            yield return WaitUntil(() => boss.Finished.Count > 0, 3f, "충격파 실행");
            StopTicking(boss);
            yield return null;
            Assert.That(HasTelegraph(boss), Is.False);
            Assert.That(ActiveTelegraphs(), Is.Empty, "공격이 시작되면 예고가 사라진다");
        }

        // ---- 돌진 ----

        [UnityTest]
        public IEnumerator Charge_ShowsChargePrefab_RotatedScaledAndCentered()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(300f, 460f)), new[] { BossPatternKind.Charge });
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "돌진 예고 표시");

            var telegraph = ActiveTelegraphs().Single();
            var direction = new Vector2(0.6f, 0.8f);
            float length = boss.Lifecycle.Definition.MoveSpeed * (float)Get(boss.Controller, "chargeSpeedMultiplier") * (float)Get(boss.Controller, "chargeSeconds");
            // 판정 폭 = 예고 폭: 충돌체가 있으면 돌진 방향에 수직인 충돌체 폭을 쓴다(#247).
            float width = (float)boss.Controller.GetType().GetMethod("ChargeWidth").Invoke(boss.Controller, null);
            Assert.That(width, Is.GreaterThan(0f));
            Assert.That(telegraph.transform.localScale.x, Is.EqualTo(width / BossTelegraphScale.ChargeVisibleWidth).Within(0.001f));
            Assert.That(telegraph.transform.localScale.y, Is.EqualTo(length / BossTelegraphScale.ChargeVisibleLength).Within(0.001f));
            Assert.That(Vector2.Angle(telegraph.transform.up, direction), Is.LessThan(1f), "+Y가 돌진 방향을 향한다");
            var expectedCenter = (Vector2)boss.Object.transform.position + direction * (length * 0.5f);
            Assert.That(Vector2.Distance(telegraph.transform.position, expectedCenter), Is.LessThan(0.2f), "시작·끝 중간에 놓인다");
            Assert.That(telegraph.GetComponentInChildren<SpriteRenderer>().sortingOrder, Is.EqualTo(-20));

            // 돌진(1초)이 끝나서 정리되기 전, 공격 단계에 들어간 바로 그 프레임에 예고가 없어야 한다.
            yield return WaitUntil(() => Get(boss.Controller, "Phase").ToString() == "Active", 3f, "돌진 공격 단계");
            Assert.That(boss.Finished, Is.Empty, "돌진이 아직 진행 중일 때 확인한다");
            Assert.That(HasTelegraph(boss), Is.False);
            Assert.That(ActiveTelegraphs(), Is.Empty, "돌진이 시작되면 예고가 사라진다");
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator Charge_Telegraph_IgnoresSlow_AndStunIsImmune()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Charge });
            var status = boss.Object.GetComponent<EnemyStatusEffects>();
            Assert.That(status.ApplySlow(0.5f, 5f), Is.True);
            Assert.That(status.ApplyStun(2f), Is.False, "보스는 기절 면역");
            Assert.That(status.ApplyKnockback(Vector2.right, 1f), Is.False, "보스는 밀쳐내기 면역");
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "돌진 예고 표시");

            float length = boss.Lifecycle.Definition.MoveSpeed * (float)Get(boss.Controller, "chargeSpeedMultiplier") * (float)Get(boss.Controller, "chargeSeconds");
            var telegraph = ActiveTelegraphs().Single();
            Assert.That(telegraph.transform.localScale.y, Is.EqualTo(length / BossTelegraphScale.ChargeVisibleLength).Within(0.001f), "둔화해도 예고 길이는 그대로");
            StopTicking(boss);
        }

        // ---- 방사형 ----

        [UnityTest]
        public IEnumerator Radial_HasNoTelegraph()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Radial });
            yield return WaitUntil(() => boss.Finished.Count > 0, 2f, "방사형 실행");
            Assert.That(HasTelegraph(boss), Is.False);
            Assert.That(Telegraphs(), Is.Empty, "방사형은 예고를 만들지 않는다(요청 범위 밖)");
            StopTicking(boss);
        }

        // ---- 프리팹 참조 없음 ----

        [UnityTest]
        public IEnumerator EmptyPrefabs_ShowNoTelegraph_ButPatternsStillRun()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)),
                new[] { BossPatternKind.Shockwave, BossPatternKind.Charge }, clearPrefabs: true);
            yield return WaitUntil(() => boss.Started.Count > 0, 2f, "충격파 시작");
            Assert.That(HasTelegraph(boss), Is.False);
            Assert.That(Telegraphs(), Is.Empty);
            yield return WaitUntil(() => boss.Finished.Count >= 2, 5f, "충격파·돌진 모두 실행");
            Assert.That(Telegraphs(), Is.Empty, "참조가 비어도 예외 없이 예고 없이 진행한다");
            StopTicking(boss);
        }

        // ---- 정리 ----

        // ---- 보스 부착 경고 / 지면 고정 경고 (#563) ----

        [UnityTest]
        public IEnumerator Shockwave_Telegraph_FollowsBossUntilAttack()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 0.2f, 1.5f);
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "충격파 예고 표시");
            var telegraph = ActiveTelegraphs().Single();

            boss.Object.transform.position += new Vector3(3f, 2f, 0f);
            yield return null;
            Assert.That(Vector2.Distance(telegraph.transform.position, boss.Object.transform.position), Is.LessThan(0.05f), "예고가 보스를 따라간다");
            Assert.That(Quaternion.Angle(telegraph.transform.rotation, Quaternion.identity), Is.LessThan(0.1f));

            boss.Object.transform.position += new Vector3(-5f, 1f, 0f);
            yield return null;
            Assert.That(Vector2.Distance(telegraph.transform.position, boss.Object.transform.position), Is.LessThan(0.05f));

            yield return WaitUntil(() => boss.Finished.Count > 0, 4f, "충격파 발동");
            StopTicking(boss);
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty, "발동하면 예고가 사라진다");
        }

        [UnityTest]
        public IEnumerator Charge_Telegraph_FollowsBossWithFixedDirection()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(300f, 460f)), new[] { BossPatternKind.Charge }, 0.2f, 1.5f);
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "돌진 예고 표시");
            var telegraph = ActiveTelegraphs().Single();
            var direction = new Vector2(0.6f, 0.8f);
            float length = boss.Lifecycle.Definition.MoveSpeed * (float)Get(boss.Controller, "chargeSpeedMultiplier") * (float)Get(boss.Controller, "chargeSeconds");

            boss.Object.transform.position += new Vector3(4f, -3f, 0f);
            yield return null;
            var expectedCenter = (Vector2)boss.Object.transform.position + direction * (length * 0.5f);
            Assert.That(Vector2.Distance(telegraph.transform.position, expectedCenter), Is.LessThan(0.2f), "시작점이 보스를 따라 움직인다");
            Assert.That(Vector2.Angle(telegraph.transform.up, direction), Is.LessThan(1f), "방향은 예고 시작 때 정한 값을 유지한다");
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator FollowFlag_OnlyBossAttachedTelegraphsMove_GroundFixedStay()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 100f, 0.6f);
            var area = (GameObject)Get(boss.Controller, "AreaTelegraphPrefab");
            Assert.That(area, Is.Not.Null);
            var createAttached = boss.Controller.GetType().GetMethod("CreateAttachedExtraTelegraph", Any);
            var createGround = boss.Controller.GetType().GetMethod("CreateExtraTelegraph", Any);
            var start = boss.Object.transform.position;
            var attached = (GameObject)createAttached.Invoke(boss.Controller, new object[] { area, start + new Vector3(2f, 0f, 0f), Quaternion.identity, Vector3.one });
            var ground = (GameObject)createGround.Invoke(boss.Controller, new object[] { area, start + new Vector3(-2f, 0f, 0f), Quaternion.identity, Vector3.one });
            var groundStart = ground.transform.position;

            boss.Object.transform.position += new Vector3(5f, 4f, 0f);
            yield return null;
            Assert.That(Vector2.Distance(attached.transform.position, boss.Object.transform.position + new Vector3(2f, 0f, 0f)), Is.LessThan(0.05f), "보스 부착 경고는 보스와 같은 간격을 유지한다");
            Assert.That(Vector2.Distance(ground.transform.position, groundStart), Is.LessThan(0.001f), "지면 고정 경고는 제자리에 있다");

            boss.Controller.GetType().GetMethod("RemoveExtraTelegraph", Any).Invoke(boss.Controller, new object[] { attached });
            boss.Object.transform.position += new Vector3(1f, 1f, 0f);
            yield return null;
            Assert.That(attached == null || !attached.activeSelf, Is.True, "지운 경고는 더 이상 쓰이지 않는다");
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator Death_RemovesTelegraph()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 0.2f, 1f);
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "예고 표시");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty, "사망하면 예고가 사라진다");
        }

        [UnityTest]
        public IEnumerator RunReset_RemovesTelegraph()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Charge }, 0.2f, 1.5f);
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "예고 표시");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty, "새 런이면 예고가 사라진다");
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator DisablingController_RemovesTelegraph_AndDestroyingBossToo()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 0.2f, 1.5f);
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "예고 표시");
            ((Behaviour)boss.Controller).enabled = false;
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty, "컴포넌트를 끄면 예고가 사라진다");

            var other = SpawnBoss(new Vector2(40f, 60f), DummyTarget(new Vector2(40f, -60f)), new[] { BossPatternKind.Charge }, 0.2f, 1.5f);
            yield return WaitUntil(() => HasTelegraph(other), 2f, "예고 표시");
            Object.Destroy(other.Object);
            yield return null;
            Assert.That(ActiveTelegraphs(), Is.Empty, "보스가 파괴되면 예고가 사라진다");
        }

        [UnityTest]
        public IEnumerator OnlyOneTelegraphAtATime_AcrossPatterns()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)),
                new[] { BossPatternKind.Shockwave, BossPatternKind.Charge }, 0.1f, 0.3f);
            int max = 0;
            float end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end && boss.Finished.Count < 4)
            {
                max = Mathf.Max(max, ActiveTelegraphs().Length);
                yield return null;
            }

            StopTicking(boss);
            Assert.That(boss.Finished.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(max, Is.EqualTo(1), "예고는 동시에 둘 이상 보이지 않는다");
        }

        // ---- 일시정지 ----

        [UnityTest]
        public IEnumerator Pause_FreezesTelegraphAnimator()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 0.2f, 3f);
            yield return WaitUntil(() => HasTelegraph(boss), 2f, "예고 표시");
            var animator = ActiveTelegraphs().Single().GetComponentInChildren<Animator>();
            yield return new WaitForSeconds(0.3f);
            float playing = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Assert.That(playing, Is.GreaterThan(0f), "재생 중에는 애니메이션이 진행한다");

            Time.timeScale = 0f;
            yield return null;
            float frozen = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(frozen).Within(0.0001f), "일시정지(timeScale 0)에서 Animator가 멈춘다");
            Time.timeScale = 1f;
            StopTicking(boss);
        }
    }
}
#endif
