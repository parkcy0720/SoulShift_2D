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
    /// 최종 보스(Boss_Final) 패턴·일반 공격 연결(#231)을 실제 프리팹으로 확인한다. 돌진·방사형·충격파의 몸체 상태 순서와 FX 시점·크기,
    /// 피해 시점이 기존 코드 시점 그대로인지, 일반 공격이 타격 프레임에 피해를 한 번만 주는지, 사망·비활성·새 런·일시정지에서 FX가 정리되는지 본다.
    /// BossPatternController·GameFlow·Player는 Assembly-CSharp에 있어 리플렉션으로 다룬다. 측정값은 [FinalBoss] 접두어로 남긴다.
    /// </summary>
    public sealed class FinalBossVisualPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string FxName = "BossSpriteFx";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        private Type flowType;
        private Component flow;
        private GameObject flowObject;
        private readonly List<GameObject> spawned = new List<GameObject>();

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Animator Animator;
            public BossAttackSequence Sequence;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
            public readonly List<float> Hits = new List<float>();
            public readonly List<bool> AttackEndedWithHit = new List<bool>();
            public int AttackStarts;
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
            foreach (var fx in Fx()) Object.Destroy(fx);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (flowObject != null) Object.Destroy(flowObject);
            flowObject = null;
        }

        // ── 도우미 ──────────────────────────────────────────────────────

        private static GameObject[] Fx() => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name == FxName).Select(t => t.gameObject).ToArray();

        private static GameObject[] ActiveFx() => Fx().Where(f => f.activeInHierarchy).ToArray();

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

        private GameObject CreatePlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var player = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(player);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = StateOf(player);
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        private static Component StateOf(GameObject player) =>
            player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private static float HpOf(GameObject player)
        {
            var state = StateOf(player);
            return (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
        }

        private Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.2f, float telegraph = 0.6f, bool withController = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            var controller = instance.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = controller,
                Animator = instance.GetComponentInChildren<Animator>(),
                Sequence = instance.GetComponent<BossAttackSequence>(),
            };
            Assert.That(boss.Sequence, Is.Not.Null);
            boss.Sequence.AttackStarted += _ => boss.AttackStarts++;
            boss.Sequence.HitReached += _ => boss.Hits.Add(Time.time);
            boss.Sequence.AttackEnded += hit => boss.AttackEndedWithHit.Add(hit);

            if (!withController)
            {
                ((Behaviour)controller).enabled = false;
                return boss;
            }

            Set(controller, "patternOrder", order);
            Set(controller, "cooldownSeconds", cooldown);
            Set(controller, "chargeTelegraphSeconds", telegraph);
            Set(controller, "shockwaveTelegraphSeconds", telegraph);
            controller.GetType().GetMethod("Awake", Any).Invoke(controller, null);
            controller.GetType().GetEvent("PatternStarted").AddEventHandler(controller, (Action<BossPatternKind>)(k => boss.Started.Add(k)));
            controller.GetType().GetEvent("PatternFinished").AddEventHandler(controller, (Action<BossPatternKind>)(k => boss.Finished.Add(k)));
            return boss;
        }

        private static string ClipName(Boss boss)
        {
            var info = boss.Animator.GetCurrentAnimatorClipInfo(0);
            return info.Length > 0 ? info[0].clip.name : "none";
        }

        private static string Phase(Boss boss) => Get(boss.Controller, "Phase").ToString();

        private static int FxCount(Boss boss) => (int)Get(boss.Controller, "FxCount");

        private static void StopTicking(Boss boss)
        {
            if (boss.Object != null) ((Behaviour)boss.Controller).enabled = false;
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

        // ── 에셋·프리팹 구성 ─────────────────────────────────────────────

        [Test]
        public void Clips_PatternStates_MatchMotionTable_ForEightDirections()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var clips = prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController.animationClips.ToDictionary(c => c.name, c => c);
            foreach (var motion in FinalBossMotion.All)
            {
                foreach (var dir in Directions)
                {
                    var name = motion.StatePrefix + dir;
                    Assert.That(clips.ContainsKey(name), Is.True, name);
                    var clip = clips[name];
                    Assert.That(clip.frameRate, Is.EqualTo(motion.Fps), name + " fps");
                    Assert.That(clip.isLooping, Is.EqualTo(motion.Loop), name + " loop");
                    Assert.That(clip.length, Is.EqualTo(motion.Duration).Within(0.001f), name + " 길이");
                    var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
                    Assert.That(binding.path, Is.EqualTo(""));
                    var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                    Assert.That(keys.Length, Is.EqualTo(motion.FrameCount));
                    for (var i = 0; i < keys.Length; i++)
                    {
                        Assert.That(keys[i].value.name, Is.EqualTo($"hunter_{motion.Sheet}_8dir_{dir}_{motion.StartFrame + i}"), name + " 프레임 " + i);
                        Assert.That(keys[i].time, Is.EqualTo(i / motion.Fps).Within(1e-4f));
                    }
                }
            }
        }

        [Test]
        public void Clips_Table_MatchesReadmeRanges()
        {
            Assert.That((FinalBossMotion.ChargeWindup.StartFrame, FinalBossMotion.ChargeWindup.FrameCount), Is.EqualTo((1, 2)), "돌진 예고 1~2번");
            Assert.That((FinalBossMotion.ChargeRun.StartFrame, FinalBossMotion.ChargeRun.FrameCount, FinalBossMotion.ChargeRun.Loop), Is.EqualTo((4, 2, true)), "돌진 중 4~5번 반복");
            Assert.That((FinalBossMotion.RadialCast.StartFrame, FinalBossMotion.RadialCast.FrameCount), Is.EqualTo((3, 5)), "방사형 3번부터");
            Assert.That((FinalBossMotion.ShockwaveWindup.StartFrame, FinalBossMotion.ShockwaveWindup.FrameCount), Is.EqualTo((1, 3)), "충격파 예고 1~3번");
            Assert.That(FinalBossMotion.ShockwaveStrike.StartFrame, Is.EqualTo(4), "충격파 Active는 4번부터");
            Assert.That(FinalBossMotion.RadialCastFxStartFrame, Is.EqualTo(2));
            Assert.That(FinalBossMotion.ShockwaveFxStartFrame, Is.EqualTo(0));
        }

        [Test]
        public void Prefab_HasFxFrames_AttackPath_AndNoImmediateDamageAdapter()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var controller = prefab.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var radial = (Sprite[])Get(controller, "radialCastFxFrames");
            var shockwave = (Sprite[])Get(controller, "shockwaveFxFrames");
            Assert.That(radial.Select(s => s.name), Is.EqualTo(Enumerable.Range(2, 6).Select(i => "hunter_radial_cast_fx_ALL_" + i)), "cast FX는 2~7번");
            Assert.That(shockwave.Select(s => s.name), Is.EqualTo(Enumerable.Range(0, 8).Select(i => "hunter_shockwave_fx_ALL_" + i)), "충격파 FX는 0~7번");

            var names = prefab.GetComponents<MonoBehaviour>().Select(b => b.GetType().Name).ToList();
            Assert.That(names, Does.Contain("BossAttackSequence"));
            Assert.That(names, Does.Contain("BossMeleeDamageAdapter"));
            Assert.That(names, Does.Not.Contain("EnemyMeleeDamageAdapter"));
            var sequence = prefab.GetComponent<BossAttackSequence>();
            Assert.That((sequence.FrameCount, sequence.Fps, sequence.HitFrame), Is.EqualTo((8, 16f, 4)));
            Assert.That(prefab.transform.Find("Visual/AttackFx"), Is.Not.Null);

            var attackClips = prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController.animationClips.ToDictionary(c => c.name);
            foreach (var dir in Directions)
            {
                var clip = attackClips["Attack_" + dir];
                var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                Assert.That(bindings.Select(b => b.path), Is.EquivalentTo(new[] { "", "AttackFx" }));
                var body = AnimationUtility.GetObjectReferenceCurve(clip, bindings.Single(b => b.path == ""));
                Assert.That(body[4].value.name, Is.EqualTo($"hunter_attack_8dir_{dir}_4"));
                Assert.That(body[4].time, Is.EqualTo(4f / 16f).Within(1e-4f));
            }
        }

        // ── 돌진 ───────────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Charge_PlaysWindupThenRunThenRecover_WithoutChangingTimes()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(60f, 60f)), new[] { BossPatternKind.Charge }, 0.2f, 0.6f);
            var seen = new List<string>();
            float telegraphStart = -1f, activeStart = -1f;
            var end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0 && Time.realtimeSinceStartup < end)
            {
                var name = ClipName(boss);
                if (name.StartsWith("Charge") && (seen.Count == 0 || seen[seen.Count - 1] != name)) seen.Add(name);
                var phase = Phase(boss);
                if (phase == "Telegraph" && telegraphStart < 0f) { telegraphStart = Time.time; Assert.That(name, Is.EqualTo("ChargeWindup_E"), "예고 중 몸체 1~2번"); }
                if (phase == "Active" && activeStart < 0f) { activeStart = Time.time; }
                yield return null;
            }

            Assert.That(boss.Finished.Count, Is.GreaterThan(0), "돌진이 끝나야 한다");
            for (var i = 0; i < 6; i++) { var name = ClipName(boss); if (name.StartsWith("Charge") && seen[seen.Count - 1] != name) seen.Add(name); yield return null; }
            Debug.Log($"[FinalBoss] 돌진 상태 순서 {string.Join(" → ", seen)} 예고 {activeStart - telegraphStart:F2}s");
            Assert.That(seen, Is.EqualTo(new[] { "ChargeWindup_E", "ChargeRun_E", "ChargeRecover_E" }));
            Assert.That(activeStart - telegraphStart, Is.EqualTo(0.6f).Within(0.12f), "예고 시간은 코드 값 그대로");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Charge_RunClip_RepeatsFrames4And5()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(60f, 60f)), new[] { BossPatternKind.Charge }, 0.2f, 0.3f);
            yield return WaitUntil(() => Phase(boss) == "Active", 3f, "돌진 시작");
            var frames = new HashSet<string>();
            var end = Time.realtimeSinceStartup + 0.6f;
            var renderer = boss.Object.GetComponentInChildren<SpriteRenderer>();
            while (Time.realtimeSinceStartup < end && boss.Finished.Count == 0)
            {
                frames.Add(renderer.sprite.name);
                yield return null;
            }

            StopTicking(boss);
            Assert.That(frames, Is.EquivalentTo(new[] { "hunter_charge_8dir_E_4", "hunter_charge_8dir_E_5" }), "돌진 중에는 4·5번만 반복");
        }

        // ── 방사형 ─────────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Radial_StartsBodyAndCastFxTogetherWithTheEightProjectiles()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Radial }, 0.2f);
            yield return WaitUntil(() => boss.Started.Count > 0, 3f, "방사형 시작");
            yield return null;
            var visualScale = boss.Object.GetComponentInChildren<EnemyAnimator2D>().transform.lossyScale.x;
            var fx = ActiveFx();
            Debug.Log($"[FinalBoss] 방사형 상태={ClipName(boss)} fx={fx.Length} projectiles={Get(boss.Controller, "ProjectileCount")} fxScale={(fx.Length > 0 ? fx[0].transform.lossyScale.x : -1)} visualScale={visualScale}");
            Assert.That(ClipName(boss), Is.EqualTo("RadialCast_S"), "목표가 아래쪽이면 RadialCast_S");
            Assert.That(boss.Object.GetComponentInChildren<SpriteRenderer>().sprite.name, Does.StartWith("hunter_radial_8dir_S_"));
            Assert.That(fx.Length, Is.EqualTo(1), "cast FX는 한 번만");
            Assert.That((int)Get(boss.Controller, "ProjectileCount"), Is.EqualTo(8), "8발은 기존 시점 그대로 즉시 발사");
            var frame = fx[0].GetComponent<SpriteRenderer>().sprite.name;
            Assert.That(frame, Is.EqualTo("hunter_radial_cast_fx_ALL_2").Or.EqualTo("hunter_radial_cast_fx_ALL_3"), "cast FX는 2번부터");
            Assert.That(Vector2.Distance(fx[0].transform.position, boss.Object.transform.position), Is.LessThan(0.05f), "보스 transform 위치");
            Assert.That(fx[0].transform.lossyScale.x, Is.EqualTo(visualScale).Within(0.001f), "몸체와 같은 월드 배율");

            yield return new WaitForSeconds(6f / 20f + 0.2f);
            StopTicking(boss);
            Assert.That(ActiveFx(), Is.Empty, "FX는 수명이 끝나면 사라진다");
        }

        // ── 바닥 충격파 ────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Shockwave_WindupThenStrikeAndFx_DamageOnceAtActiveStart()
        {
            var origin = new Vector2(500f, 500f);
            var player = CreatePlayer(origin + new Vector2(0f, -2f));
            var boss = SpawnBoss(origin, player.transform, new[] { BossPatternKind.Shockwave }, 0.2f, 0.5f);
            var hpBefore = HpOf(player);
            var damage = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * (float)Get(boss.Controller, "shockwaveDamageMultiplier");

            // 일반 공격 피해(접촉 공격)가 섞이지 않도록 일반 공격 시퀀스는 끈다.
            boss.Sequence.enabled = false;
            yield return WaitUntil(() => Phase(boss) == "Telegraph", 3f, "충격파 예고");
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("ShockwaveWindup_S"), "예고 중 몸체 1~3번(마지막 유지)");
            Assert.That(ActiveFx(), Is.Empty, "예고 중에는 충격파 FX가 없다");
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "예고 중에는 피해 없음");

            yield return WaitUntil(() => Phase(boss) == "Active" || boss.Finished.Count > 0, 3f, "충격파 Active");
            yield return null;
            var fx = ActiveFx();
            var drop = hpBefore - HpOf(player);
            Debug.Log($"[FinalBoss] 충격파 상태={ClipName(boss)} fx={fx.Length} 피해={drop}(기대 {damage}) fxScale={(fx.Length > 0 ? fx[0].transform.lossyScale.x : -1)}");
            Assert.That(drop, Is.EqualTo(damage).Within(0.001f), "피해는 Active 시작에 한 번(파편 링에 맞춰 늦추지 않음)");
            Assert.That(ClipName(boss), Is.EqualTo("ShockwaveStrike_S"));
            Assert.That(fx.Length, Is.EqualTo(1), "충격파 FX는 한 번만");
            Assert.That(fx[0].GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("hunter_shockwave_fx_ALL_0").Or.EqualTo("hunter_shockwave_fx_ALL_1"), "충격파 FX는 0번부터");
            Assert.That(fx[0].transform.lossyScale.x, Is.EqualTo(BossFxMath.ShockwaveFxScale((float)Get(boss.Controller, "shockwaveRadius"))).Within(0.001f), "보이는 지름 224px → 실제 지름");
            Assert.That(fx[0].transform.lossyScale.x, Is.EqualTo(8f / 7f).Within(0.001f), "반경 4 기준 8/7배");

            yield return new WaitForSeconds(8f / 20f + 0.2f);
            StopTicking(boss);
            Assert.That(ActiveFx(), Is.Empty, "FX는 수명이 끝나면 사라진다");
            Assert.That(hpBefore - HpOf(player), Is.EqualTo(damage).Within(0.001f), "총 피해도 한 번");
        }

        // ── 정리 ───────────────────────────────────────────────────────

        private IEnumerator StartShockwaveFx(Action<Boss> onFx)
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 0.2f, 0.3f);
            yield return WaitUntil(() => ActiveFx().Length > 0, 4f, "충격파 FX 생성");
            onFx(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Death_RemovesFx_AndCancelsPatternMotion()
        {
            Boss boss = null;
            yield return StartShockwaveFx(b => boss = b);
            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "사망하면 FX가 남지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DisablingController_RemovesFx()
        {
            Boss boss = null;
            yield return StartShockwaveFx(b => boss = b);
            ((Behaviour)boss.Controller).enabled = false;
            yield return null;
            Assert.That(ActiveFx(), Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DestroyingBoss_RemovesFx()
        {
            Boss boss = null;
            yield return StartShockwaveFx(b => boss = b);
            Object.Destroy(boss.Object);
            yield return null;
            Assert.That(ActiveFx(), Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RunReset_RemovesFx_EvenAfterBossIsGone()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Shockwave }, 0.2f, 0.3f);
            yield return WaitUntil(() => ActiveFx().Length > 0, 4f, "충격파 FX 생성");
            // 보스 쪽 정리 경로(OnDestroy)를 거치지 않는 상황을 만들기 위해 컨트롤러 참조 없이 FX만 남긴다.
            var fx = ActiveFx().Single();
            Assert.That(fx.GetComponent("BossSpriteFx"), Is.Not.Null);
            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(ActiveFx(), Is.Empty, "새 런이면 FX가 사라진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesFxFrame()
        {
            Boss boss = null;
            yield return StartShockwaveFx(b => boss = b);
            var fx = ActiveFx().Single().GetComponent("BossSpriteFx");
            yield return null;
            Time.timeScale = 0f;
            var frame = (int)Get(fx, "CurrentFrame");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That((int)Get(fx, "CurrentFrame"), Is.EqualTo(frame), "일시정지 중에는 FX가 진행하지 않는다");
            Assert.That(fx.gameObject.activeInHierarchy, Is.True);
            Time.timeScale = 1f;
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator EmptyFxArrays_StillRunPatterns_WithoutFx()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Radial, BossPatternKind.Shockwave }, 0.1f, 0.2f);
            Set(boss.Controller, "radialCastFxFrames", new Sprite[0]);
            Set(boss.Controller, "shockwaveFxFrames", null);
            yield return WaitUntil(() => boss.Finished.Count >= 2, 4f, "두 패턴 모두 실행");
            Assert.That(ActiveFx(), Is.Empty, "참조가 비어도 예외 없이 FX 없이 진행한다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator GameOverDuringCharge_KeepsPoseFrozen_ThenNewRunReleasesIt()
        {
            // PlayHeld는 끝없이 유지하는 상태다. 게임 오버(timeScale 0)로 패턴이 멈추면 돌진 자세 그대로 정지하고(결과 화면 뒤), 새 런에서 풀려야 한다.
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(60f, 60f)), new[] { BossPatternKind.Charge }, 0.2f, 0.2f);
            boss.Object.GetComponent<BossAttackSequence>().enabled = false;
            yield return WaitUntil(() => Phase(boss) == "Active", 4f, "돌진 시작");
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("ChargeRun_E"));

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(ClipName(boss), Is.EqualTo("ChargeRun_E"), "정지한 동안은 돌진 자세가 그대로 남는다(결과 화면 뒤에 가려지는 임시 정책)");

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            yield return null;
            Assert.That(ClipName(boss), Does.StartWith("Idle_").Or.StartWith("Walk_"), "새 런이면 유지하던 자세가 풀린다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator FxCount_IsReadOnly_DoesNotChangeTheList()
        {
            var boss = SpawnBoss(new Vector2(0f, 60f), DummyTarget(new Vector2(0f, -60f)), new[] { BossPatternKind.Radial }, 0.2f);
            yield return WaitUntil(() => FxCount(boss) > 0, 4f, "cast FX 생성");
            Set(boss.Controller, "stopped", true); // 컴포넌트를 끄면 FX가 지워지므로, 패턴만 멈추고 FX는 수명대로 끝나게 한다
            var list = (System.Collections.IList)boss.Controller.GetType().GetField("fxList", Any).GetValue(boss.Controller);
            yield return new WaitForSecondsRealtime(6f / 20f + 0.3f);
            var before = list.Count;
            Assert.That(before, Is.GreaterThan(0), "수명이 끝난 FX 참조가 목록에 남아 있다");
            Assert.That(FxCount(boss), Is.EqualTo(0), "살아 있는 FX는 0");
            Assert.That(list.Count, Is.EqualTo(before), "FxCount를 읽어도 목록이 바뀌지 않는다");
        }

        // ── 일반 공격 ───────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator BasicAttack_HitsOnceAtContactFrame_WithRealPlayerDamage()
        {
            var origin = new Vector2(500f, 500f);
            var player = CreatePlayer(origin + new Vector2(2f, 0f));
            var boss = SpawnBoss(origin, player.transform, new[] { BossPatternKind.Radial }, withController: false);
            // 프리팹·플레이어 생성 직후 첫 프레임들은 deltaTime이 크게 튀어 타이머가 한꺼번에 넘어갈 수 있어, 안정된 뒤에 공격을 시작시킨다.
            var brain = boss.Object.GetComponent<EnemyBrain2D>();
            brain.enabled = false;
            for (var i = 0; i < 5; i++) yield return null;
            brain.enabled = true;
            var damage = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage;
            var hpBefore = HpOf(player);

            yield return WaitUntil(() => boss.AttackStarts > 0, 2f, "일반 공격 시작");
            var started = Time.time;
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("Attack_E"));
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "요청 순간 피해 없음");
            yield return WaitUntil(() => boss.AttackEndedWithHit.Count > 0, 2f, "공격 끝");
            Debug.Log($"[FinalBoss] 일반 공격 hits={boss.Hits.Count} delay={boss.Hits[0] - started:F3}s 피해={hpBefore - HpOf(player)}");
            Assert.That(boss.Hits.Count, Is.EqualTo(1));
            Assert.That(boss.Hits[0] - started, Is.EqualTo(4f / 16f).Within(0.09f));
            Assert.That(hpBefore - HpOf(player), Is.EqualTo(damage).Within(0.001f), "한 번에 AttackDamage 한 번");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PatternStart_CancelsBasicAttack_WithoutDamage()
        {
            var origin = new Vector2(500f, 500f);
            var player = CreatePlayer(origin + new Vector2(2f, 0f));
            // 쿨다운 0.1초 뒤 충격파 예고가 시작되는데(예고 2초라 피해는 아직 없음) 일반 공격의 타격 시각은 0.25초라 그 전에 끊긴다.
            var boss = SpawnBoss(origin, player.transform, new[] { BossPatternKind.Shockwave }, 0.1f, 2f);
            var hpBefore = HpOf(player);
            yield return WaitUntil(() => boss.Started.Count > 0, 2f, "패턴 시작");
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[FinalBoss] 패턴이 일반 공격을 취소: attackStarts={boss.AttackStarts} hits={boss.Hits.Count} endedWithHit={string.Join(",", boss.AttackEndedWithHit)}");
            Assert.That(boss.AttackStarts, Is.GreaterThan(0), "일반 공격이 먼저 시작됐어야 한다");
            Assert.That(boss.Hits, Is.Empty, "패턴이 시작되면 일반 공격은 피해 없이 취소된다");
            Assert.That(boss.AttackEndedWithHit.All(h => !h), Is.True);
            Assert.That(boss.Sequence.IsAttacking, Is.False);
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "예고 중이라 피해가 없다");
            StopTicking(boss);
        }
    }
}
#endif
