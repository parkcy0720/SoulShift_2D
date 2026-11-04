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
    /// 보스 돌진 FX(dash_launch·dash_brake)와 집행관 등장 걸음 먼지(heavy_footstep_dust) 연결(#248)을 실제 Boss_Final·Boss_Mid1·Boss_Mid2 프리팹으로 확인한다.
    /// 이벤트 시점에 한 번만 생성되는지(반복 생성 없음), 방향 행을 고르되 회전하지 않는지, 발 위치·배율, 수명 뒤 정리, 사망·비활성·일시정지·새 런 정리.
    /// BossPatternController·BossEntrance·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 다룬다. 측정값은 [BossDust] 접두어로 남긴다.
    /// 각 테스트에 시간 상한을 둬 멈춰도 한 테스트가 30초 안에 실패로 끝나게 한다.
    /// </summary>
    public sealed class BossDustFxPlayModeTests
    {
        private const string Folder = "Assets/_Project/Prefabs/Bosses/";
        private const string FxName = "BossSpriteFx";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        private readonly List<GameObject> spawned = new List<GameObject>();
        private Type flowType;
        private Component flow;
        private GameObject flowObject;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Component Entrance;
            public Transform Visual;
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var fx in AllFx()) Object.Destroy(fx);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (flowObject != null) Object.Destroy(flowObject);
            flowObject = null;
        }

        // ── 도우미 ──────────────────────────────────────────────────────

        private static GameObject[] AllFx() => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name == FxName).Select(t => t.gameObject).ToArray();

        private static GameObject[] ActiveFx() => AllFx().Where(f => f.activeInHierarchy).ToArray();

        private static string SpriteOf(GameObject fx) => fx.GetComponent<SpriteRenderer>().sprite.name;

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

        private Transform DummyTarget(Vector2 position)
        {
            var go = new GameObject("DummyTarget") { transform = { position = position } };
            spawned.Add(go);
            return go.transform;
        }

        private Boss SpawnBoss(string name, Vector2 position, Transform target, bool controllerOn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);
            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = instance.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossPatternController"),
                Entrance = instance.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossEntrance"),
                Visual = instance.GetComponentInChildren<EnemyAnimator2D>(true).transform,
            };
            var sequence = instance.GetComponent<BossAttackSequence>();
            if (sequence != null) sequence.enabled = false;
            if (boss.Controller != null && !controllerOn) ((Behaviour)boss.Controller).enabled = false;
            return boss;
        }

        private static void ArmCharge(Boss boss, float telegraph, float chargeSeconds)
        {
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Charge });
            Set(boss.Controller, "cooldownSeconds", 0.2f);
            Set(boss.Controller, "chargeTelegraphSeconds", telegraph);
            Set(boss.Controller, "chargeSeconds", chargeSeconds);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => boss.Finished.Add(k)));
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

        private IEnumerator CreateFlow()
        {
            flowType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);
            flowObject = new GameObject("GameFlow");
            flow = flowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        /// <summary>프레임마다 새로 나타난 FX를 접두어별로 모아 "몇 개가 만들어졌는지"를 센다(반복 생성 검사).</summary>
        private static void Collect(HashSet<int> seen, Dictionary<string, int> counts)
        {
            foreach (var fx in ActiveFx())
            {
                if (!seen.Add(fx.GetInstanceID())) continue;
                var sprite = SpriteOf(fx);
                var prefix = sprite.StartsWith("dash_launch") ? "launch" : sprite.StartsWith("dash_brake") ? "brake" : sprite.StartsWith("heavy_footstep") ? "step" : "other";
                counts[prefix] = counts.TryGetValue(prefix, out var n) ? n + 1 : 1;
            }
        }

        // ── 프리팹 구성 ─────────────────────────────────────────────────

        [Test]
        public void Prefabs_HaveDashAndStepDustFrames_InSheetOrder()
        {
            var final = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Boss_Final.prefab").GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossMovementFx");
            foreach (var (field, sheet) in new[] { ("dashLaunchFrames", "dash_launch_8dir"), ("dashBrakeFrames", "dash_brake_8dir") })
            {
                var frames = (Sprite[])Get(final, field);
                Assert.That(frames.Length, Is.EqualTo(48), field);
                for (var d = 0; d < 8; d++)
                    for (var i = 0; i < 6; i++)
                        Assert.That(frames[BossDustFxMath.RowStart(d) + i].name, Is.EqualTo($"{sheet}_{Directions[d]}_{i}"), field + " " + d + "," + i);
            }

            Assert.That(((Sprite[])Get(final, "stepDustFrames") ?? new Sprite[0]).Length, Is.EqualTo(0), "최종 보스는 걸음 먼지 없음");

            var mid1 = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Boss_Mid1.prefab").GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossMovementFx");
            Assert.That(((Sprite[])Get(mid1, "stepDustFrames")).Select(s => s.name), Is.EqualTo(Enumerable.Range(0, 6).Select(i => "heavy_footstep_dust_ALL_" + i)));
            Assert.That(((Sprite[])Get(mid1, "dashLaunchFrames") ?? new Sprite[0]).Length, Is.EqualTo(0));

            var mid2 = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Boss_Mid2.prefab");
            Assert.That(mid2.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "BossMovementFx"), Is.False, "감찰관은 이번 FX가 없다");
        }

        // ── 돌진 FX ─────────────────────────────────────────────────────

        public static readonly string[] ChargeRows = { "E", "N", "SW" };

        private static Vector2 OffsetFor(string row) => row == "E" ? new Vector2(60f, 0f) : row == "N" ? new Vector2(0f, 60f) : new Vector2(-60f, -60f);

        [UnityTest, Timeout(30000)]
        public IEnumerator Charge_SpawnsLaunchOnceAtStart_AndBrakeOnceAtEnd_FeetAnchoredAndNotRotated([ValueSource(nameof(ChargeRows))] string row)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + OffsetFor(row)), controllerOn: true);
            ArmCharge(boss, 0.4f, 0.5f);
            var seen = new HashSet<int>();
            var counts = new Dictionary<string, int>();
            GameObject launch = null, brake = null;
            var launchAt = -1f;
            var activeAt = -1f;
            var end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0 && Time.realtimeSinceStartup < end)
            {
                var phase = Get(boss.Controller, "Phase").ToString();
                if (phase == "Telegraph") Assert.That(ActiveFx().Length, Is.EqualTo(0), "예고 중에는 돌진 FX가 없다");
                if (phase == "Active" && activeAt < 0f) activeAt = Time.time;
                Collect(seen, counts);
                if (launch == null) launch = ActiveFx().FirstOrDefault(f => SpriteOf(f).StartsWith("dash_launch"));
                if (launch != null && launchAt < 0f) launchAt = Time.time;
                yield return null;
            }

            Assert.That(boss.Finished.Count, Is.GreaterThan(0), "돌진이 끝나야 한다");
            for (var i = 0; i < 4; i++)
            {
                Collect(seen, counts);
                brake = brake ?? ActiveFx().FirstOrDefault(f => SpriteOf(f).StartsWith("dash_brake"));
                yield return null;
            }

            Debug.Log($"[BossDust] 돌진 {row}: launch={(counts.ContainsKey("launch") ? counts["launch"] : 0)} brake={(counts.ContainsKey("brake") ? counts["brake"] : 0)} (프레임 반복 생성이 없어야 각 1)");
            Assert.That(counts.ContainsKey("launch") ? counts["launch"] : 0, Is.EqualTo(1), "돌진 시작 FX는 한 번만");
            Assert.That(counts.ContainsKey("brake") ? counts["brake"] : 0, Is.EqualTo(1), "돌진 종료 FX는 한 번만");
            Assert.That(launchAt, Is.GreaterThanOrEqualTo(0f), "돌진 시작 FX가 관측돼야 한다");
            Assert.That(launchAt - activeAt, Is.LessThan(0.1f), "돌진(Active) 시작 시점에 생성");
            Assert.That(brake, Is.Not.Null);
            Assert.That(counts.ContainsKey("other") ? counts["other"] : 0, Is.EqualTo(0));
            Assert.That(brake.GetComponent<SpriteRenderer>().sprite.name, Does.StartWith($"dash_brake_8dir_{row}_"), "방향 행은 돌진 방향");
            Assert.That(Quaternion.Angle(brake.transform.rotation, Quaternion.identity), Is.LessThan(0.01f), "행에 방향이 반영돼 있으므로 회전하지 않는다");
            Assert.That(brake.transform.lossyScale.x, Is.EqualTo(boss.Visual.lossyScale.x).Within(0.001f), "몸체와 같은 월드 배율");
            Assert.That(brake.GetComponent<SpriteRenderer>().sortingOrder, Is.LessThan(boss.Visual.GetComponent<SpriteRenderer>().sortingOrder), "바닥이라 몸 아래");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Charge_Launch_StartsAtFeet_NamesRowAndExpiresAfterItsLifetime()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + new Vector2(60f, 0f)), controllerOn: true);
            ArmCharge(boss, 0.2f, 0.8f);
            yield return WaitUntil(() => ActiveFx().Any(f => SpriteOf(f).StartsWith("dash_launch")), 4f, "돌진 시작 FX");
            var fx = ActiveFx().First(f => SpriteOf(f).StartsWith("dash_launch"));
            var born = Time.time;
            Assert.That(SpriteOf(fx), Does.StartWith("dash_launch_8dir_E_"));
            Assert.That(Vector2.Distance(fx.transform.position, boss.Visual.position), Is.LessThan(boss.Visual.lossyScale.x * 3f), "발 위치(Visual 기준점) 근처에서 시작");
            Assert.That(Vector2.Distance(fx.transform.position, boss.Visual.position), Is.GreaterThanOrEqualTo(0f));
            yield return WaitUntil(() => fx == null, 2f, "수명 뒤 정리");
            Assert.That(Time.time - born, Is.EqualTo(6f / 18f).Within(0.15f), "6프레임 18FPS 수명");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Charge_Death_RemovesFx_AndNoBrakeIsSpawned()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + new Vector2(60f, 0f)), controllerOn: true);
            ArmCharge(boss, 0.2f, 1.0f);
            yield return WaitUntil(() => ActiveFx().Any(f => SpriteOf(f).StartsWith("dash_launch")), 4f, "돌진 시작 FX");
            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "사망하면 FX가 남지 않는다");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(AllFx().Count(f => f.activeInHierarchy && SpriteOf(f).StartsWith("dash_brake")), Is.EqualTo(0), "죽은 보스는 정지 FX를 만들지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DisablingController_ClearsFx_AndDestroyingBossToo()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + new Vector2(60f, 0f)), controllerOn: true);
            ArmCharge(boss, 0.2f, 1.0f);
            yield return WaitUntil(() => ActiveFx().Any(f => SpriteOf(f).StartsWith("dash_launch")), 4f, "돌진 시작 FX");
            var movementFx = boss.Object.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossMovementFx");
            ((Behaviour)movementFx).enabled = false;
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "컴포넌트를 끄면 FX가 사라진다");
            ((Behaviour)boss.Controller).enabled = false;

            var other = SpawnBoss("Boss_Final", origin + new Vector2(80f, 0f), DummyTarget(origin + new Vector2(140f, 0f)), controllerOn: true);
            ArmCharge(other, 0.2f, 1.0f);
            yield return WaitUntil(() => ActiveFx().Any(f => SpriteOf(f).StartsWith("dash_launch")), 4f, "두 번째 돌진 시작 FX");
            Object.Destroy(other.Object);
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "보스가 파괴되면 FX가 사라진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RunReset_ClearsFx()
        {
            yield return CreateFlow();
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + new Vector2(60f, 0f)), controllerOn: true);
            ArmCharge(boss, 0.2f, 1.0f);
            yield return WaitUntil(() => ActiveFx().Any(f => SpriteOf(f).StartsWith("dash_launch")), 4f, "돌진 시작 FX");
            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "새 런이면 FX가 사라진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesDashFx()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + new Vector2(60f, 0f)), controllerOn: true);
            ArmCharge(boss, 0.2f, 1.0f);
            yield return WaitUntil(() => ActiveFx().Any(f => SpriteOf(f).StartsWith("dash_launch")), 4f, "돌진 시작 FX");
            var fx = ActiveFx().First(f => SpriteOf(f).StartsWith("dash_launch")).GetComponent("BossSpriteFx");
            yield return null;
            Time.timeScale = 0f;
            var frame = (int)Get(fx, "CurrentFrame");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That((int)Get(fx, "CurrentFrame"), Is.EqualTo(frame), "일시정지 중에는 진행하지 않는다");
            Assert.That(((Component)fx).gameObject.activeInHierarchy, Is.True);
            Time.timeScale = 1f;
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator EmptyFrameArrays_StillRunCharge_WithoutFx()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Final", origin, DummyTarget(origin + new Vector2(60f, 0f)), controllerOn: true);
            var movementFx = boss.Object.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossMovementFx");
            Set(movementFx, "dashLaunchFrames", null);
            Set(movementFx, "dashBrakeFrames", new Sprite[0]);
            ArmCharge(boss, 0.2f, 0.4f);
            yield return WaitUntil(() => boss.Finished.Count > 0, 5f, "돌진 끝");
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "배열이 비면 예외 없이 FX 없이 진행한다");
            StopTicking(boss);
        }

        // ── 집행관 등장 걸음 먼지 ───────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator WardenEntrance_SpawnsHeavyStepDustOnce_AtStepFrame_AtFeet()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Mid1", origin, DummyTarget(origin + new Vector2(30f, 0f)), controllerOn: false);
            boss.Object.GetComponent<EnemyBrain2D>().enabled = false;
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That((bool)boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { Vector2.right }), Is.True);
            var started = Time.time;
            var seen = new HashSet<int>();
            var counts = new Dictionary<string, int>();
            float stepAt = -1f;
            GameObject dust = null;
            var dustPosition = Vector3.zero;
            var dustScale = 0f;
            while ((bool)Get(boss.Entrance, "IsPlaying"))
            {
                Collect(seen, counts);
                dust = dust ?? ActiveFx().FirstOrDefault(f => SpriteOf(f).StartsWith("heavy_footstep"));
                if (dust != null && stepAt < 0f)
                {
                    stepAt = Time.time;
                    dustPosition = dust.transform.position;
                    dustScale = dust.transform.lossyScale.x;
                }

                Assert.That(Time.time - started, Is.LessThan(3f), "등장이 끝나야 한다");
                yield return null;
            }

            Debug.Log($"[BossDust] 집행관 등장 걸음 먼지 count={(counts.ContainsKey("step") ? counts["step"] : 0)} at={stepAt - started:F2}s(기대 {7f / 12f:F2})");
            Assert.That(counts.ContainsKey("step") ? counts["step"] : 0, Is.EqualTo(1), "걸음 먼지는 한 번만");
            Assert.That(stepAt - started, Is.EqualTo(7f / 12f).Within(0.12f), "등장 7번 프레임 시각");
            Assert.That(Vector2.Distance(dustPosition, boss.Visual.position), Is.LessThan(0.05f), "발 위치(Visual 기준점)");
            Assert.That(dustScale, Is.EqualTo(boss.Visual.lossyScale.x).Within(0.001f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InspectorEntrance_HasNoStepDust()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Mid2", origin, DummyTarget(origin + new Vector2(30f, 0f)), controllerOn: false);
            boss.Object.GetComponent<EnemyBrain2D>().enabled = false;
            for (var i = 0; i < 5; i++) yield return null;
            boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { Vector2.right });
            var seen = new HashSet<int>();
            var counts = new Dictionary<string, int>();
            var end = Time.realtimeSinceStartup + 4f;
            while ((bool)Get(boss.Entrance, "IsPlaying") && Time.realtimeSinceStartup < end)
            {
                Collect(seen, counts);
                yield return null;
            }

            Assert.That(counts.ContainsKey("step") ? counts["step"] : 0, Is.EqualTo(0));
        }

        private static void StopTicking(Boss boss)
        {
            if (boss.Object != null && boss.Controller != null) ((Behaviour)boss.Controller).enabled = false;
        }
    }
}
#endif
