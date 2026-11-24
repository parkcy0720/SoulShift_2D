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
    /// 보스 패턴 실행음(#284 리뷰): 실행 시간이 0초인 방사형·충격파도 실행 시작 이벤트(PatternActivated)로 소리가 한 번 난다.
    /// SoulSfx·SoulEnemySfx·GameFlow는 Assembly-CSharp에 있어 리플렉션을 쓴다.
    /// </summary>
    public sealed class BossPatternSfxPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<GameObject> spawned = new List<GameObject>();

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        private static string Call(string method, BossPatternKind kind) =>
            (string)FindType("SoulShift.Player.SoulEnemySfx").GetMethod(method, BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { kind });

        private static BossPatternKind[] ModuleKinds() =>
            Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>().Where(k => (int)k >= 100 && k != BossPatternKind.InputReversal).ToArray(); // InputReversal(#555)은 효과음 연결(#566) 전까지 제외

        // #372: 모듈 패턴(입력 반전 제외 16종, #554 도약 착지 포함)은 모두 서로 다른 소리 ID가 매핑돼야 한다.
        [Test]
        public void PatternSoundId_BasePatternsKeepIds_AllModulePatternsAreMappedAndDistinct()
        {
            Assert.That(Call("PatternSoundId", BossPatternKind.Charge), Is.EqualTo("boss.charge"));
            Assert.That(Call("PatternSoundId", BossPatternKind.Radial), Is.EqualTo("boss.radial"));
            Assert.That(Call("PatternSoundId", BossPatternKind.Shockwave), Is.EqualTo("boss.shockwave"));
            var modules = ModuleKinds();
            Assert.That(modules.Length, Is.GreaterThanOrEqualTo(16));
            var ids = modules.Select(k => Call("PatternSoundId", k)).ToArray();
            foreach (var kind in modules) Assert.That(Call("PatternSoundId", kind), Is.Not.Null.And.Not.Empty, kind + "은 실행음 ID가 있어야 한다.");
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length), string.Join(",", ids));
            CollectionAssert.DoesNotContain(ids, "boss.charge");
            CollectionAssert.DoesNotContain(ids, "boss.radial");
            CollectionAssert.DoesNotContain(ids, "boss.shockwave");
            Assert.That(Call("PatternSoundId", (BossPatternKind)999), Is.Null, "알 수 없는 종류는 소리 없음");
        }

        [Test]
        public void PatternWarningSoundId_ModulesAreDistinctPerPattern_BasePatternsKeepCommonWarning()
        {
            foreach (var kind in new[] { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, (BossPatternKind)999 })
                Assert.That(Call("PatternWarningSoundId", kind), Is.EqualTo("boss.warning"), kind.ToString());
            var ids = ModuleKinds().Select(k => Call("PatternWarningSoundId", k)).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length), string.Join(",", ids));
            CollectionAssert.DoesNotContain(ids, "boss.warning");
            var execution = ModuleKinds().Select(k => Call("PatternSoundId", k));
            Assert.That(ids.Intersect(execution), Is.Empty, "예고음 ID와 실행음 ID는 겹치지 않는다");
        }

        [Test]
        public void EveryModulePatternSoundId_ResolvesToAnExistingClip_DedicatedOrTemporary()
        {
            var aliases = (IReadOnlyDictionary<string, string>)
                FindType("SoulShift.Player.SoulSfxTemporaryClips").GetProperty("All", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            const string folder = "Assets/_Project/Audio/Resources/SoulSfx/";
            foreach (var kind in ModuleKinds())
                foreach (var id in new[] { Call("PatternSoundId", kind), Call("PatternWarningSoundId", kind) })
                {
                    var clipId = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + id + ".wav") != null ? id : aliases.TryGetValue(id, out var temp) ? temp : null;
                    Assert.That(clipId, Is.Not.Null, id + "에 전용 클립도 임시 클립도 없다");
                    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(folder + clipId + ".wav"), Is.Not.Null, id + " → " + clipId);
                }
            foreach (var pair in aliases)
                Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(folder + pair.Value + ".wav"), Is.Not.Null, pair.Key + " → " + pair.Value);
        }

        [Test]
        public void IsPatternSound_CoversPatternWarningAndExecutionIds_ButNotDeathRewardOrBasicAttack()
        {
            var isPattern = FindType("SoulShift.Player.SoulEnemySfx").GetMethod("IsPatternSound", BindingFlags.Public | BindingFlags.Static);
            bool IsPattern(string id) => (bool)isPattern.Invoke(null, new object[] { id });
            foreach (var kind in Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>())
            {
                Assert.That(IsPattern(Call("PatternWarningSoundId", kind)), Is.True, kind.ToString());
                var id = Call("PatternSoundId", kind);
                if (id != null) Assert.That(IsPattern(id), Is.True, kind.ToString());
            }
            foreach (var other in new[] { "boss.death", "boss.reward", "boss.hurt", "boss.warden.attack", "boss.charge_hit", "ui.confirm", "", null })
                Assert.That(IsPattern(other), Is.False, other ?? "null");
        }

        // ── #566 타격음 ──────────────────────────────────────────
        private static bool PatternHit(BossPatternKind kind) =>
            (bool)FindType("SoulShift.Player.SoulEnemySfx").GetMethod("PatternHit", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { kind, .5f });

        private static void ResetHitLimits() =>
            FindType("SoulShift.Player.SoulEnemySfx").GetMethod("ResetPatternHitLimits", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);

        private static string Snake(BossPatternKind kind) =>
            System.Text.RegularExpressions.Regex.Replace(kind.ToString(), "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

        [Test]
        public void PatternHitSoundId_EveryPatternWithDamageHasUniqueBossSnakeHitId_AndFenceHasNone()
        {
            var ids = new List<string>();
            foreach (var kind in Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>())
            {
                var id = Call("PatternHitSoundId", kind);
                // 입력 반전(#555)도 피해 없이 이동 입력만 뒤집는 상태 이상이라 타격음이 없다. 소리 전체 연결은 #566에서 다룬다.
                if (kind == BossPatternKind.ChainFence) { Assert.That(id, Is.Null, "울타리는 피해가 없어 타격음도 없다"); continue; }
                if (kind == BossPatternKind.InputReversal) { Assert.That(id, Is.Null, "입력 반전은 피해가 없어 타격음도 없다"); continue; }
                Assert.That(id, Is.EqualTo("boss." + Snake(kind) + "_hit"), kind.ToString());
                ids.Add(id);
            }
            Assert.That(ids.Count, Is.GreaterThanOrEqualTo(18)); // 도약 착지(#554) 포함
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), string.Join(",", ids));
            Assert.That(Call("PatternHitSoundId", BossPatternKind.Charge), Is.EqualTo("boss.charge_hit"), "기존 기본 돌진 타격음 ID 유지");
            Assert.That(Call("PatternHitSoundId", (BossPatternKind)999), Is.Null);
            foreach (var kind in Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>())
            {
                var hit = Call("PatternHitSoundId", kind);
                if (hit == null) continue;
                Assert.That(hit, Is.Not.EqualTo(Call("PatternSoundId", kind)));
                Assert.That(hit, Is.Not.EqualTo(Call("PatternWarningSoundId", kind)));
            }
        }

        [Test]
        public void NewDedicatedClips_AllWarningAndHitIdsHaveTheirOwnWav_AndAreNotInTheTemporaryTable()
        {
            const string folder = "Assets/_Project/Audio/Resources/SoulSfx/";
            var aliases = (IReadOnlyDictionary<string, string>)
                FindType("SoulShift.Player.SoulSfxTemporaryClips").GetProperty("All", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var kinds = Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>().ToArray();
            foreach (var kind in kinds.Where(k => (int)k >= 100))
            {
                var warning = Call("PatternWarningSoundId", kind);
                Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(folder + warning + ".wav"), Is.Not.Null, warning + " 전용 예고음 클립");
                Assert.That(aliases.ContainsKey(warning), Is.False, warning + "은 전용 클립이 있으니 임시 표에 없어야 한다");
            }
            foreach (var kind in kinds)
            {
                var hit = Call("PatternHitSoundId", kind);
                if (hit == null || kind == BossPatternKind.Charge) continue;
                Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(folder + hit + ".wav"), Is.Not.Null, hit + " 타격음 클립");
            }
            Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "boss.charge_hit.wav"), Is.Not.Null);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PatternHit_TickPatternsAreRateLimited_AndFrameCapLimitsOverlappingHits()
        {
            StartFlowAndBank(out var bankType, out _);
            yield return null;
            ResetHitLimits();
            var played = new List<string>();
            var accepted = bankType.GetEvent("Accepted");
            Action<string> record = id => played.Add(id);
            accepted.AddEventHandler(null, record);
            try
            {
                // 틱 피해(빔): 첫 타격은 울리고, 같은 간격 안의 반복 호출은 소리 없음.
                Assert.That(PatternHit(BossPatternKind.TrackingBeam), Is.True, "첫 타격은 울린다");
                yield return null;
                for (var i = 0; i < 5; i++) { Assert.That(PatternHit(BossPatternKind.TrackingBeam), Is.False, "틱 간격 안의 반복은 무음"); yield return null; }
                Assert.That(played.Count(id => id == "boss.tracking_beam_hit"), Is.EqualTo(1));
                // 틱 간격이 지나면 다시 울린다(같은 ID 0.14초 제한과는 별개로 더 길게 제한한다).
                var wait = Time.unscaledTime + 0.75f;
                while (Time.unscaledTime < wait) yield return null;
                Assert.That(PatternHit(BossPatternKind.TrackingBeam), Is.True, "간격 뒤에는 다시 울린다");
                yield return null;
                Assert.That(PatternHit(BossPatternKind.SoulAbsorb), Is.True, "다른 틱 패턴은 독립 간격");
                yield return null;
                Assert.That(PatternHit(BossPatternKind.SoulAbsorb), Is.False);

                // 같은 프레임에 서로 다른 타격음이 겹쳐도 상한(2)까지만.
                ResetHitLimits();
                played.Clear();
                yield return null;
                var results = new[] { BossPatternKind.ChainPull, BossPatternKind.GroundSlam, BossPatternKind.Teleport, BossPatternKind.PrismCross }
                    .Select(PatternHit).ToArray();
                Assert.That(results.Count(r => r), Is.EqualTo(2), "한 프레임 타격음 상한: " + string.Join(",", played));
                Assert.That(played.Count, Is.EqualTo(2));
            }
            finally { accepted.RemoveEventHandler(null, record); }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WarningStillPlaysWhenPoolIsFullOfHitSounds_AndNonPriorityHitIsDropped()
        {
            StartFlowAndBank(out var bankType, out var bank);
            yield return null;
            ResetHitLimits();
            var ids = Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>()
                .Select(k => Call("PatternHitSoundId", k)).Where(id => id != null).ToArray();
            var accepted = 0;
            foreach (var id in ids) if (PlayId(bankType, id, false)) accepted++;
            var voices = Voices(bankType, bank);
            Assert.That(accepted, Is.EqualTo(voices), "동시 재생 수는 음성 풀 크기까지만(넘치면 새 타격음은 생략)");
            Assert.That(voices, Is.LessThan(ids.Length), "타격음 18종을 한꺼번에 울려도 풀을 넘지 않는다");
            Assert.That(PlayId(bankType, Call("PatternWarningSoundId", BossPatternKind.GroundSlam), true), Is.True,
                "풀이 가득 차도 예고음은 우선 재생된다(타격음을 밀어낸다)");
            Assert.That(Voices(bankType, bank), Is.EqualTo(voices), "풀 크기는 그대로");
        }
        private object StartFlowAndBank(out Type bankType, out object bank)
        {
            var flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(((Component)stale).gameObject);
            var flowObject = new GameObject("GameFlow");
            spawned.Add(flowObject);
            var flow = flowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            var bankObject = new GameObject("SfxBank");
            spawned.Add(bankObject);
            bankType = FindType("SoulShift.Player.SoulSfx");
            bank = bankObject.AddComponent(bankType);
            return flow;
        }

        private static bool PlayId(Type bankType, string id, bool priority) =>
            (bool)bankType.GetMethod(priority ? "PlayPriority" : "Play", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, priority ? new object[] { id, .4f } : new object[] { id, .5f, false });

        private static int Voices(Type bankType, object bank) => (int)bankType.GetProperty("ActiveVoiceCount").GetValue(bank);

        [UnityTest, Timeout(30000)]
        public IEnumerator UnknownSoundId_IsSilentWithoutException_AndStopMatchingKeepsOtherSounds()
        {
            StartFlowAndBank(out var bankType, out var bank);
            yield return null;

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("SFX not found: boss\\.no_such_pattern"));
            Assert.That(PlayId(bankType, "boss.no_such_pattern", false), Is.False, "없는 ID는 무음");
            Assert.That(Voices(bankType, bank), Is.EqualTo(0));

            Assert.That(PlayId(bankType, Call("PatternWarningSoundId", BossPatternKind.GroundSlam), true), Is.True);
            Assert.That(PlayId(bankType, Call("PatternSoundId", BossPatternKind.GroundSlam), false), Is.True);
            Assert.That(PlayId(bankType, "boss.death", false), Is.True);
            Assert.That(Voices(bankType, bank), Is.EqualTo(3));

            var isPattern = FindType("SoulShift.Player.SoulEnemySfx").GetMethod("IsPatternSound", BindingFlags.Public | BindingFlags.Static);
            bankType.GetMethod("StopMatching", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { (Func<string, bool>)(id => (bool)isPattern.Invoke(null, new object[] { id })) });
            Assert.That(Voices(bankType, bank), Is.EqualTo(1), "패턴 소리만 끊고 사망음은 남는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeathAndDisable_StopPatternSounds_ButKeepDeathSound_AndNewRunClearsAll()
        {
            var flow = StartFlowAndBank(out var bankType, out var bank);
            yield return null;
            var target = new GameObject("DummyTarget") { transform = { position = new Vector2(0f, -50f) } };
            spawned.Add(target);
            var boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), new Vector2(0f, 50f), Quaternion.identity);
            spawned.Add(boss);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target.transform), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name is "BossPatternController" or "BossEntrance" or "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            boss.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static; // 발걸음 소리가 섞이지 않게
            var sfx = boss.AddComponent(FindType("SoulShift.Player.SoulEnemySfx"));
            yield return null;
            bankType.GetMethod("StopAll").Invoke(bank, null);
            Assert.That(Voices(bankType, bank), Is.Zero);

            // (1) 처치: Died 처리가 진행 중이던 패턴 소리를 끊고 사망음만 남긴다.
            Assert.That(PlayId(bankType, Call("PatternWarningSoundId", BossPatternKind.TrackingBeam), true), Is.True);
            Assert.That(PlayId(bankType, Call("PatternSoundId", BossPatternKind.TrackingBeam), false), Is.True);
            Assert.That(Voices(bankType, bank), Is.EqualTo(2));
            sfx.GetType().GetMethod("Died", Any).Invoke(sfx, new object[] { default(EnemyDeathInfo) });
            Assert.That(Voices(bankType, bank), Is.EqualTo(1), "패턴 소리 2개는 끊기고 boss.death 1개만 재생");

            // (2) 비활성(보스 제거·씬 정리): 패턴 소리가 남지 않는다.
            Assert.That(PlayId(bankType, Call("PatternSoundId", BossPatternKind.Teleport), false), Is.True);
            Assert.That(Voices(bankType, bank), Is.EqualTo(2));
            ((Behaviour)sfx).enabled = false;
            Assert.That(Voices(bankType, bank), Is.EqualTo(1), "비활성 뒤 패턴 소리는 없고 사망음만 남는다");

            // (3) 새 판: 게임 오버 → 시작(RunResetRequested)이면 전부 정리된다.
            yield return null;
            Assert.That(PlayId(bankType, Call("PatternWarningSoundId", BossPatternKind.WatcherEyes), true), Is.True);
            Assert.That(flow.GetType().GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(Voices(bankType, bank), Is.Zero, "새 판 시작 뒤 재생 중인 소리가 남지 않는다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator FinalBossAllSevenPatterns_EachWarnAndExecuteOnce_WithMatchingSounds()
        {
            StartFlowAndBank(out var bankType, out _);
            yield return null;
            var target = new GameObject("DummyTarget") { transform = { position = new Vector2(0f, -50f) } };
            spawned.Add(target);
            var boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), new Vector2(0f, 50f), Quaternion.identity);
            spawned.Add(boss);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target.transform), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;

            var controller = boss.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var type = controller.GetType();
            var order = (BossPatternKind[])type.GetField("patternOrder", Any).GetValue(controller);
            Assert.That(order.Length, Is.GreaterThanOrEqualTo(7), "최종 보스: 기본 3 + 사냥꾼 모듈(4개 이상)");
            type.GetField("cooldownSeconds", Any).SetValue(controller, 1.0f); // 4배속에서도 같은 ID 반복 제한(0.14초)에 걸리지 않게
            type.GetMethod("Awake", Any).Invoke(controller, null);

            var started = new List<BossPatternKind>();
            var activated = new List<BossPatternKind>();
            type.GetEvent("PatternStarted").AddEventHandler(controller, (Action<BossPatternKind>)(k => started.Add(k)));
            type.GetEvent("PatternActivated").AddEventHandler(controller, (Action<BossPatternKind>)(k => activated.Add(k)));
            var played = new List<string>();
            var accepted = bankType.GetEvent("Accepted");
            Action<string> record = id => played.Add(id);
            accepted.AddEventHandler(null, record);
            Time.timeScale = 4f;
            try
            {
                boss.AddComponent(FindType("SoulShift.Player.SoulEnemySfx"));
                var end = Time.realtimeSinceStartup + 50f;
                while (activated.Count < order.Length)
                {
                    if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + string.Join(",", activated) + " / " + string.Join(",", played));
                    yield return null;
                }
                ((Behaviour)controller).enabled = false;
            }
            finally { accepted.RemoveEventHandler(null, record); Time.timeScale = 1f; }

            var firstCycleStarted = started.Take(order.Length).ToArray();
            Assert.That(firstCycleStarted, Is.EqualTo(order), "예고(시작) 이벤트는 패턴마다 한 번씩, 순서대로");
            Assert.That(activated.Take(order.Length).ToArray(), Is.EqualTo(order), "실행 이벤트는 패턴마다 한 번씩, 순서대로");
            foreach (var kind in order)
            {
                var warning = Call("PatternWarningSoundId", kind);
                var execution = Call("PatternSoundId", kind);
                // 같은 ID는 기본 3종 공통 예고음(boss.warning) 때문에 세 번, 나머지는 한 번이다.
                var expectedWarnings = warning == "boss.warning" ? order.Count(k => Call("PatternWarningSoundId", k) == "boss.warning") : 1;
                Assert.That(played.Count(id => id == warning), Is.EqualTo(expectedWarnings), kind + " 예고음 " + warning + " / " + string.Join(",", played));
                Assert.That(played.Count(id => id == execution), Is.EqualTo(1), kind + " 실행음 " + execution + " / " + string.Join(",", played));
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ZeroLengthRadialAndShockwave_EachPlayExecutionSoundOnce()
        {
            var flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(((Component)stale).gameObject);
            var flowObject = new GameObject("GameFlow");
            spawned.Add(flowObject);
            var flow = flowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));

            var bankObject = new GameObject("SfxBank");
            spawned.Add(bankObject);
            bankObject.AddComponent(FindType("SoulShift.Player.SoulSfx"));
            yield return null;

            var target = new GameObject("DummyTarget") { transform = { position = new Vector2(0f, -50f) } };
            spawned.Add(target);
            var boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), new Vector2(0f, 50f), Quaternion.identity);
            spawned.Add(boss);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target.transform), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;

            var controller = boss.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var type = controller.GetType();
            type.GetField("patternOrder", Any).SetValue(controller, new[] { BossPatternKind.Radial, BossPatternKind.Shockwave });
            type.GetField("cooldownSeconds", Any).SetValue(controller, 0.2f);
            type.GetField("shockwaveTelegraphSeconds", Any).SetValue(controller, 0.3f);
            type.GetMethod("Awake", Any).Invoke(controller, null);

            var activated = new List<BossPatternKind>();
            type.GetEvent("PatternActivated").AddEventHandler(controller, (Action<BossPatternKind>)(k => activated.Add(k)));
            var played = new List<string>();
            var accepted = FindType("SoulShift.Player.SoulSfx").GetEvent("Accepted");
            Action<string> record = id => played.Add(id);
            accepted.AddEventHandler(null, record);
            try
            {
                boss.AddComponent(FindType("SoulShift.Player.SoulEnemySfx"));
                var end = Time.realtimeSinceStartup + 15f;
                // 실행 시간 0초 패턴은 Phase=Active가 한 프레임도 보이지 않는다. 실행 시작 이벤트로만 소리가 나야 한다.
                while (activated.Count < 2)
                {
                    if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: 방사형·충격파 실행");
                    yield return null;
                }
                ((Behaviour)controller).enabled = false;
            }
            finally { accepted.RemoveEventHandler(null, record); }

            Assert.That(activated, Is.EqualTo(new[] { BossPatternKind.Radial, BossPatternKind.Shockwave }));
            Assert.That(played.Count(id => id == "boss.warning"), Is.GreaterThanOrEqualTo(1), string.Join(",", played));
            Assert.That(played.Count(id => id == "boss.radial"), Is.EqualTo(1), string.Join(",", played));
            Assert.That(played.Count(id => id == "boss.shockwave"), Is.EqualTo(1), string.Join(",", played));
        }
    }
}
#endif
