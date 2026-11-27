#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// #290(AD-E01, AD-Q09 임시안·팀 합의 대기): 기본 설정에서는 적 4종이 스킬을 설치하지 않고(기본 공격만), 허용 목록에 스킬 ID를 넣으면
    /// 그 스킬만 설치된다. 피해·레벨·정책 시험은 허용 목록에 종류별 3개를 모두 넣은 적(SpawnKind)으로 실제 PlayerStateController 피해를 확인한다.
    /// GameFlow·RunClock·Player·B의 통합 클래스는 Assembly-CSharp에 있어 리플렉션으로 만든다.
    /// 스킬 주기가 길어(최대 8초) Time.timeScale을 올려 빠르게 돌린다.
    /// PlayerSkillDamageReceiver는 Player 프리팹(#202)의 것을 쓰고, 없을 때만 테스트에서 붙인다.
    /// </summary>
    public sealed class EnemySkillAttachPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const string BodyPath = "Assets/_Project/Data/Enemies/Body_Warrior.asset";
        private const float FastTime = 6f;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Component clock;
        private GameObject player;
        private Component playerState;

        public static IEnumerable<string> Kinds => new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" };

        private static readonly Dictionary<string, string[]> ExpectedSkills = new Dictionary<string, string[]>
        {
            { "Enemy_Warrior", new[] { "KnightWaveSkill", "OrbitingSwordsSkill", "FallingSwordsSkill" } },
            { "Enemy_Mage", new[] { "MageChainLightningSkill", "MageWanderingEmbersSkill", "MageFrostFieldSkill" } },
            { "Enemy_Assassin", new[] { "FanDaggersSkill", "ShadowPursuitSkill", "DeathMarkSkill" } },
            { "Enemy_Golem", new[] { "GolemPulseSkill", "SeismicDiveSkill", "BoulderThrowSkill" } },
        };

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var flowObject = Track(new GameObject("AttachFlow"));
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            var clockObject = Track(new GameObject("AttachClock"));
            clockObject.SetActive(false);
            clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            Field(clock, "gameFlow").SetValue(clock, flow);
            clockObject.SetActive(true);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));

            player = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"),
                new Vector2(1.5f, 0f), Quaternion.identity));
            // 피해 수신부는 Player 프리팹에 이미 있다(#202). 없는 구성에서만 붙인다.
            var receiverType = CoreType("SoulShift.SkillsIntegration.PlayerSkillDamageReceiver");
            if (player.GetComponent(receiverType) == null) player.AddComponent(receiverType);
            playerState = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            EnterBody();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            // GameFlow는 싱글턴이라 다음 테스트 전에 즉시 지운다.
            foreach (var instance in created.Where(o => o != null)) Object.DestroyImmediate(instance);
            created.Clear();
        }

        private T Track<T>(T instance) where T : Object
        {
            created.Add(instance);
            return instance;
        }

        private void EnterBody()
        {
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyPath);
            Assert.That(playerState.GetType().GetMethod("EnterBody").Invoke(playerState, new object[] { body }), Is.EqualTo(true));
            // 큰 피해로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다.
            playerState.GetType().GetProperty("CurrentHp").SetValue(playerState, 100000f);
        }

        private float PlayerHp => (float)playerState.GetType().GetProperty("CurrentHp").GetValue(playerState);

        private void SetElapsed(float seconds) => clock.GetType().GetProperty("Elapsed").SetValue(clock, seconds);

        private EnemyLifecycle2D Spawn(string path, Vector2 position)
        {
            var instance = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), position, Quaternion.identity));
            var enemy = instance.GetComponent<EnemyLifecycle2D>();
            enemy.SetTarget(player.transform);
            enemy.Brain.enabled = false; // 위치를 고정한다(기본 공격·추적은 이 시험의 대상이 아니다).
            return enemy;
        }

        // 기본값(허용 목록 비어 있음)으로 만든다. 스킬이 설치되지 않는다.
        private EnemyLifecycle2D SpawnDefault(string kind) => Spawn(EnemyRoot + kind + ".prefab", Vector2.zero);

        // 허용 목록을 채운 채로 만든다. 비활성 보관소 아래에서 만들어 설치기 Awake 전에 목록을 넣는다. allowed가 null이면 종류별 3개 전부.
        private EnemyLifecycle2D SpawnKind(string kind, string[] allowed = null)
        {
            var instance = Track(EnemySkillTestSpawn.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + kind + ".prefab"), Vector2.zero, Quaternion.identity, allowed));
            var enemy = instance.GetComponent<EnemyLifecycle2D>();
            enemy.SetTarget(player.transform);
            enemy.Brain.enabled = false;
            return enemy;
        }

        // 종류별 스킬 세트 프리팹(표의 첫 항목 기준)의 스킬 정의 ID. 같은 세트를 4종이 각자 다른 항목으로 가진다.
        private static string[] AllIds(string kind)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + kind + ".prefab");
            var entries = new SerializedObject(prefab.GetComponent("EnemySkillSetInstaller")).FindProperty("entries");
            var definitionPath = "Assets/_Project/Data/Enemies/" + kind + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<Object>(definitionPath);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("definition").objectReferenceValue != definition) continue;
                var set = (GameObject)entry.FindPropertyRelative("skillSet").objectReferenceValue;
                return set.GetComponentsInChildren<AutoSkillBehaviour>(true).Select(k => k.ConfiguredDefinition.Id).ToArray();
            }

            Assert.Fail(kind + " 항목 없음");
            return null;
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

        private static AutoSkillBehaviour[] SkillsOf(GameObject enemy) => enemy.GetComponentsInChildren<AutoSkillBehaviour>(true);

        // ---- 구조 ----

        [Test]
        public void Warrior_HasInstallerAndReceivers_WithAllFourKinds()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + "Enemy_Warrior.prefab");
            var installer = prefab.GetComponents<Component>().First(c => c.GetType().Name == "EnemySkillSetInstaller");
            var entries = new SerializedObject(installer).FindProperty("entries");
            Assert.That(entries.arraySize, Is.EqualTo(4));
            foreach (var name in new[] { "EnemyStatusAwareSkillSource", "EnemyStunSkillReceiver", "EnemySlowSkillReceiver", "EnemyKnockbackSkillReceiver" })
            {
                Assert.That(prefab.GetComponents<Component>().Any(c => c != null && c.GetType().Name == name), Is.True, name);
            }
        }

        [Test]
        public void Default_EachKind_InstallsNoSkills([ValueSource(nameof(Kinds))] string kind)
        {
            var enemy = SpawnDefault(kind);

            Assert.That(SkillsOf(enemy.gameObject), Is.Empty, "기본 설정은 기본 공격만 쓴다(AD-Q09 임시안, 팀 합의 대기)");
            Assert.That(enemy.transform.Find("Skills"), Is.Null);
            Assert.That(enemy.GetComponent("EnemySkillSetInstaller"), Is.Not.Null);
            Assert.That(((Behaviour)enemy.GetComponent("EnemyStatusAwareSkillSource")).enabled, Is.False, "스킬이 없으면 소스를 꺼 둔다");
            Assert.That(enemy.GetComponent("SkillLeapAdapter"), Is.Null);
            foreach (var name in new[] { "EnemyStunSkillReceiver", "EnemySlowSkillReceiver", "EnemyKnockbackSkillReceiver" })
            {
                Assert.That(enemy.GetComponent(name), Is.Not.Null, name);
            }
        }

        [Test]
        public void AllowedList_OneId_InstallsOnlyThatSkill([ValueSource(nameof(Kinds))] string kind)
        {
            var one = AllIds(kind)[0];
            var enemy = SpawnKind(kind, new[] { one });

            var skills = SkillsOf(enemy.gameObject);
            Assert.That(skills.Length, Is.EqualTo(1));
            Assert.That(skills[0].ConfiguredDefinition.Id, Is.EqualTo(one));
            Assert.That(enemy.transform.Find("Skills"), Is.Not.Null);
            Assert.That(((Behaviour)enemy.GetComponent("EnemyStatusAwareSkillSource")).enabled, Is.True);
        }

        [Test]
        public void AllowedList_AllIds_InstallsKindsOwnThreeSkills([ValueSource(nameof(Kinds))] string kind)
        {
            var enemy = SpawnKind(kind);

            var names = SkillsOf(enemy.gameObject).Select(s => s.GetType().Name).OrderBy(n => n).ToArray();
            Assert.That(names, Is.EqualTo(ExpectedSkills[kind].OrderBy(n => n).ToArray()), "자기 종류의 스킬만 설치된다");
        }

        [Test]
        public void AllowedList_UnknownId_InstallsNothing()
        {
            var enemy = SpawnKind("Enemy_Warrior", new[] { "no_such_skill" });

            Assert.That(SkillsOf(enemy.gameObject), Is.Empty);
            Assert.That(enemy.transform.Find("Skills"), Is.Null);
            Assert.That(((Behaviour)enemy.GetComponent("EnemyStatusAwareSkillSource")).enabled, Is.False);
        }

        [Test]
        public void AllowedList_GolemWithoutSeismicDive_HasNoLeapAdapter()
        {
            var ids = AllIds("Enemy_Golem");
            var skills = SkillsOf(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/GolemAutomaticSkills.prefab"));
            var pulse = skills.First(k => k.GetType().Name == "GolemPulseSkill").ConfiguredDefinition.Id;
            Assert.That(ids, Does.Contain(pulse));

            var enemy = SpawnKind("Enemy_Golem", new[] { pulse });

            Assert.That(SkillsOf(enemy.gameObject).Length, Is.EqualTo(1));
            Assert.That(enemy.GetComponent("SkillLeapAdapter"), Is.Null, "도약 어댑터는 진동 강하가 있을 때만 생긴다");
        }

        [Test]
        public void BossesAndMob_GetNoSkills()
        {
            foreach (var path in new[] { BossRoot + "Boss_Mid1.prefab", BossRoot + "Boss_Mid2.prefab", BossRoot + "Boss_Final.prefab", EnemyRoot + "Mob_ShadowA.prefab" })
            {
                var instance = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path)));
                Assert.That(SkillsOf(instance), Is.Empty, path);
                var source = instance.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusAwareSkillSource");
                Assert.That(((Behaviour)source).enabled, Is.False, path + ": 스킬이 없으면 소스를 꺼 둔다");
            }
        }

        [Test]
        public void NoEnemyOrBossColliderIsOnTheDefaultLayer()
        {
            // 스킬 대상 레이어가 임시로 Default라서, 플레이어 외에 Default 레이어의 IDamageable이 없어야 한다.
            foreach (var path in new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem", "Mob_ShadowA" }
                         .Select(n => EnemyRoot + n + ".prefab").Concat(new[] { BossRoot + "Boss_Mid1.prefab", BossRoot + "Boss_Mid2.prefab", BossRoot + "Boss_Final.prefab" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var collider in prefab.GetComponentsInChildren<Collider2D>(true))
                {
                    Assert.That(collider.gameObject.layer, Is.Not.EqualTo(0), path + "/" + collider.name);
                }
            }
        }

        // ---- 플레이어 피해 (4종 × 레벨 1·2·3) ----

        private static readonly float[] LevelElapsed = { 0f, 300f, 600f };

        [UnityTest]
        public IEnumerator Skills_DamageRealPlayer_AtEachLevel([ValueSource(nameof(Kinds))] string kind, [Values(1, 2, 3)] int level)
        {
            SetElapsed(LevelElapsed[level - 1]);
            var enemy = SpawnKind(kind);
            // 시간별 피해 배율은 스킬 피해에 곱해지지 않는다(플레이어와 같은 수치). 곱해지면 아래 상한을 크게 넘는다.
            enemy.ApplyDifficulty(1f, 100f);
            float before = PlayerHp;
            Time.timeScale = FastTime;

            yield return WaitUntil(() => PlayerHp < before, 10f, kind + " 레벨 " + level + " 스킬 피해");

            float drop = before - PlayerHp;
            Time.timeScale = 1f;
            var source = (AutoSkillSource)enemy.GetComponent("EnemyStatusAwareSkillSource");
            Assert.That(source.TryGetSkillLevel(out var actual), Is.True);
            Assert.That(actual, Is.EqualTo(level), "시간(RunClock)에 따른 레벨");

            float maxDamage = 0f;
            foreach (var skill in SkillsOf(enemy.gameObject))
            {
                Assert.That(skill.ConfiguredDefinition.TryGetLevelData(level, out var data), Is.True);
                foreach (var effect in data.Effects) if (effect.EffectId == "damage") maxDamage = Mathf.Max(maxDamage, effect.Value);
            }

            Assert.That(drop, Is.GreaterThan(0f));
            Assert.That(drop, Is.LessThan(8f * maxDamage), "한 번에 들어온 피해가 해당 레벨의 스킬 피해 범위 안이다(×100 배율이 곱해지지 않았다)");
        }

        // ---- 플레이어 규칙 ----

        [UnityTest]
        public IEnumerator SoulPlayer_TakesNoSkillDamage()
        {
            playerState.GetType().GetMethod("LeaveBody").Invoke(playerState, new object[] { Enum.ToObject(playerState.GetType().Assembly.GetType("SoulShift.Player.BodyLeaveReason"), 1) });
            SpawnKind("Enemy_Warrior");
            Time.timeScale = FastTime;

            yield return new WaitForSeconds(2f);

            Time.timeScale = 1f;
            Assert.That(PlayerHp, Is.EqualTo(0f), "영혼은 스킬 피해를 받지 않는다");
        }

        [UnityTest]
        public IEnumerator PausedGame_DoesNotDamagePlayer()
        {
            SpawnKind("Enemy_Warrior");
            Call(flow, "Pause");
            float before = PlayerHp;

            yield return new WaitForSecondsRealtime(1.5f);

            Assert.That(PlayerHp, Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator DeadPlayer_IsNotDamagedAgain()
        {
            playerState.GetType().GetProperty("CurrentHp").SetValue(playerState, 1f);
            SpawnKind("Enemy_Warrior");
            Time.timeScale = FastTime;

            yield return WaitUntil(() => PlayerHp <= 0f, 10f, "첫 피해로 육체 HP 0");

            // 사망 슬로우(#625) 뒤에 게임 오버가 되면 시간이 멈추므로, 그 뒤에 시간을 다시 흘려 확인한다.
            yield return WaitUntil(() => flow.GetType().GetProperty("State").GetValue(flow).ToString() == "GameOver", 5f, "사망 슬로우 뒤 게임 오버");
            Assert.That(PlayerHp, Is.EqualTo(0f), "사망 슬로우 중에도 더 깎이지 않는다");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1f);
            Assert.That(PlayerHp, Is.EqualTo(0f), "게임 오버 요청 뒤에는 더 깎이지 않는다");
        }

        [UnityTest]
        public IEnumerator NewRun_ResetsLevelAndCooldown()
        {
            SetElapsed(600f);
            var enemy = SpawnKind("Enemy_Warrior");
            var source = (AutoSkillSource)enemy.GetComponent("EnemyStatusAwareSkillSource");
            yield return null;
            Assert.That(source.TryGetSkillLevel(out var level), Is.True);
            Assert.That(level, Is.EqualTo(3));

            Call(flow, "GameOver");
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;

            Assert.That(source.TryGetSkillLevel(out level), Is.True);
            Assert.That(level, Is.EqualTo(1), "새 런은 1레벨로 돌아간다");
        }

        // ---- 기절 정책과의 조합, 재사용 ----

        [UnityTest]
        public IEnumerator StunnedEnemy_DoesNotDamage_ThenResumes()
        {
            var enemy = SpawnKind("Enemy_Assassin");
            enemy.GetComponent<EnemyStatusEffects>().ApplyStun(4f);
            float before = PlayerHp;
            Time.timeScale = FastTime;

            yield return new WaitForSeconds(3f);   // 배속 때문에 실제 약 0.5초 = 게임 시간 3초
            Assert.That(PlayerHp, Is.EqualTo(before), "기절 중에는 스킬 피해가 없다");

            yield return WaitUntil(() => PlayerHp < before, 10f, "기절이 풀리면 다시 피해");
        }

        [UnityTest]
        public IEnumerator DisabledThenEnabledEnemy_ResumesCasting()
        {
            var enemy = SpawnKind("Enemy_Mage");
            enemy.gameObject.SetActive(false);
            yield return null;
            enemy.gameObject.SetActive(true);
            float before = PlayerHp;
            Time.timeScale = FastTime;

            yield return WaitUntil(() => PlayerHp < before, 10f, "껐다 켠 뒤 다시 피해");
        }

        [UnityTest]
        public IEnumerator DestroyedEnemy_LeavesNoSkillEffectAndNextEnemyWorks()
        {
            var first = SpawnKind("Enemy_Golem");
            Time.timeScale = FastTime;
            yield return new WaitForSeconds(2f);
            Object.Destroy(first.gameObject);
            yield return null;

            var second = SpawnKind("Enemy_Golem");
            float before = PlayerHp;
            yield return WaitUntil(() => PlayerHp < before, 10f, "새로 만든 적의 스킬 피해");
            Assert.That(second, Is.Not.Null);
        }

        // ---- #290: 플레이어·재시작 ----

        [Test]
        public void PlayerSkills_AreUntouchedByEnemyLimit()
        {
            // 플레이어와 같은 스킬 세트 프리팹은 적 제한과 무관하게 그대로 3개를 가지고, 적 생성이 플레이어 스킬을 바꾸지 않는다.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/KnightAutomaticSkills.prefab");
            Assert.That(prefab.GetComponentsInChildren<AutoSkillBehaviour>(true).Length, Is.EqualTo(3));
            int before = SkillsOf(player).Length;
            SpawnDefault("Enemy_Warrior");
            SpawnKind("Enemy_Warrior");
            Assert.That(SkillsOf(player).Length, Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator Restart_LeavesNoPreviousRunEnemySkillObjects()
        {
            var enemy = SpawnKind("Enemy_Mage");
            Assert.That(SkillsOf(enemy.gameObject).Length, Is.EqualTo(3));
            yield return null;

            Call(flow, "GameOver");
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Object.Destroy(enemy.gameObject);
            yield return null;

            Assert.That(Object.FindObjectsByType<AutoSkillBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(k => k.GetComponentInParent<EnemyLifecycle2D>(true) != null), Is.False, "이전 런 적의 스킬 오브젝트가 남지 않는다");
        }

        // ---- 성능 ----

        [UnityTest]
        public IEnumerator FortyEnemies_RunSkillsWithoutErrors_AndLogFrameTime()
        {
            var random = new System.Random(7);
            for (int i = 0; i < 40; i++)
            {
                var kind = Kinds.ElementAt(i % 4);
                var enemy = SpawnKind(kind);
                enemy.transform.position = new Vector2((float)random.NextDouble() * 6f - 3f, (float)random.NextDouble() * 6f - 3f);
            }

            yield return null;
            var watch = Stopwatch.StartNew();
            int frames = 0;
            float end = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < end)
            {
                frames++;
                yield return null;
            }

            watch.Stop();
            float averageMs = (float)watch.Elapsed.TotalMilliseconds / Mathf.Max(1, frames);
            Debug.Log($"[성능] 적 40마리 스킬 동시 실행 평균 프레임 {averageMs:F2}ms ({frames}프레임, 헤드리스)");
            Assert.That(averageMs, Is.LessThan(100f));
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }

        private static FieldInfo Field(object target, string name)
        {
            var info = target.GetType().GetField(name, Any);
            Assert.That(info, Is.Not.Null, name);
            return info;
        }

        private static object Call(object target, string method)
        {
            return target.GetType().GetMethod(method, Any, null, Type.EmptyTypes, null).Invoke(target, null);
        }
    }
}
#endif
