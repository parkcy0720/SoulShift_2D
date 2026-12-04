#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// #678: 엘리트 4종이 각자 스킬을 쓰고(실제 효과 시점의 AutoSkillBehaviour.SoundRequested 신호와 플레이어 HP 감소로 확인),
    /// 일반 몹은 변화가 없으며, 엘리트 사망 이벤트가 위치·종류와 함께 한 번만 나온다.
    /// MobElite·EliteSkillUser는 Assembly-CSharp에 있어 리플렉션으로 쓴다. 스킬 주기가 길어 Time.timeScale을 올려 돌린다.
    /// </summary>
    public sealed class EliteSkillPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BodyPath = "Assets/_Project/Data/Enemies/Body_Warrior.asset";
        private const float FastTime = 6f;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Type EliteType = Type.GetType("SoulShift.Mobs.MobElite, Assembly-CSharp", true);
        private static readonly Type UserType = Type.GetType("SoulShift.Integration.EliteSkillUser, Assembly-CSharp", true);

        private readonly List<Object> created = new List<Object>();
        private readonly List<string> castIds = new List<string>();
        private readonly List<EliteEnemyDeathInfo> deaths = new List<EliteEnemyDeathInfo>();
        private Component flow;
        private GameObject player;
        private Component playerState;

        public static IEnumerable<string> Kinds => new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" };

        private static readonly Dictionary<string, string> ExpectedSkill = new Dictionary<string, string>
        {
            { "Enemy_Warrior", "knight.sword_wave" },
            { "Enemy_Mage", "mage.wandering_embers" },
            { "Enemy_Assassin", "assassin.fan_daggers" },
            { "Enemy_Golem", "golem.boulder_throw" },
        };

        private static readonly Dictionary<string, EliteEnemyKind> ExpectedKind = new Dictionary<string, EliteEnemyKind>
        {
            { "Enemy_Warrior", EliteEnemyKind.Knight },
            { "Enemy_Mage", EliteEnemyKind.Mage },
            { "Enemy_Assassin", EliteEnemyKind.Assassin },
            { "Enemy_Golem", EliteEnemyKind.Golem },
            { "Mob_ShadowA", EliteEnemyKind.Other },
        };

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            castIds.Clear();
            deaths.Clear();
            AutoSkillBehaviour.SoundRequested += OnSound;
            EliteEnemyEvents.Died += OnEliteDied;

            var flowObject = Track(new GameObject("EliteFlow"));
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            var clockObject = Track(new GameObject("EliteClock"));
            clockObject.SetActive(false);
            var clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            clock.GetType().GetField("gameFlow", Any).SetValue(clock, flow);
            clockObject.SetActive(true);
            Assert.That(flow.GetType().GetMethod("StartGame", Any, null, Type.EmptyTypes, null).Invoke(flow, null), Is.EqualTo(true));

            player = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"),
                new Vector2(1.5f, 0f), Quaternion.identity));
            var receiverType = CoreType("SoulShift.SkillsIntegration.PlayerSkillDamageReceiver");
            if (player.GetComponent(receiverType) == null) player.AddComponent(receiverType);
            playerState = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyPath);
            Assert.That(playerState.GetType().GetMethod("EnterBody").Invoke(playerState, new object[] { body }), Is.EqualTo(true));
            playerState.GetType().GetProperty("CurrentHp").SetValue(playerState, 100000f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            AutoSkillBehaviour.SoundRequested -= OnSound;
            EliteEnemyEvents.Died -= OnEliteDied;
            foreach (var instance in created.Where(o => o != null)) Object.DestroyImmediate(instance);
            created.Clear();
        }

        private void OnSound(string id, Vector3 position, bool impact) => castIds.Add(id);
        private void OnEliteDied(EliteEnemyDeathInfo info) => deaths.Add(info);

        private T Track<T>(T instance) where T : Object
        {
            created.Add(instance);
            return instance;
        }

        private float PlayerHp => (float)playerState.GetType().GetProperty("CurrentHp").GetValue(playerState);

        private EnemyLifecycle2D Spawn(string kind, Vector2 position, bool elite)
        {
            var instance = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + kind + ".prefab"), position, Quaternion.identity));
            var enemy = instance.GetComponent<EnemyLifecycle2D>();
            enemy.SetTarget(player.transform);
            enemy.Brain.enabled = false; // 위치 고정
            if (elite) Assert.That((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { instance }), Is.True);
            return enemy;
        }

        private static Component User(EnemyLifecycle2D enemy) => enemy.GetComponent(UserType);
        private static AutoSkillBehaviour EliteSkillOf(EnemyLifecycle2D enemy) => (AutoSkillBehaviour)UserType.GetProperty("EliteSkill").GetValue(User(enemy));
        private static Transform SkillsRoot(EnemyLifecycle2D enemy) => enemy.transform.Find("Skills");

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + message);
                yield return null;
            }
        }

        private static float IntervalOf(SoulShift.Skills.SkillDefinition definition, int level)
        {
            Assert.That(definition.TryGetEnemyLevelData(level, out var data), Is.True);
            return data.Effects.First(e => e.EffectId == "interval").Value;
        }

        // ---- 구조 ----

        [Test]
        public void Prefabs_AllKindsHaveEliteSkillUser_WithTempCooldown([ValueSource(nameof(Kinds))] string kind)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + kind + ".prefab");
            var user = prefab.GetComponent(UserType);
            Assert.That(user, Is.Not.Null, kind);
            Assert.That((float)UserType.GetProperty("EliteSkillCooldown").GetValue(user), Is.EqualTo(2.5f));
        }

        [Test]
        public void SkillAssets_AreNotChangedByEliteCooldown()
        {
            var asset = AssetDatabase.LoadAssetAtPath<SoulShift.Skills.SkillDefinition>("Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_SwordWave.asset");
            var copy = (SoulShift.Skills.SkillDefinition)Type.GetType("SoulShift.Integration.EliteSkillDefinitions, Assembly-CSharp", true)
                .GetMethod("WithInterval").Invoke(null, new object[] { asset, 2.5f });
            created.Add(copy);

            for (int level = 1; level <= 3; level++)
            {
                Assert.That(IntervalOf(copy, level), Is.EqualTo(2.5f), "사본 레벨 " + level);
                Assert.That(IntervalOf(asset, level), Is.Not.EqualTo(2.5f), "원본 에셋 레벨 " + level);
            }

            Assert.That(copy.Id, Is.EqualTo(asset.Id));
            Assert.That(asset.TryGetEnemyLevelData(1, out var original), Is.True);
            Assert.That(copy.TryGetEnemyLevelData(1, out var changed), Is.True);
            foreach (var effect in original.Effects.Where(e => e.EffectId != "interval"))
            {
                Assert.That(changed.Effects.First(e => e.EffectId == effect.EffectId).Value, Is.EqualTo(effect.Value), effect.EffectId);
            }
        }

        // ---- 엘리트 스킬 ----

        [UnityTest]
        public IEnumerator Elite_UsesItsOwnSkill_AndOnlyThat([ValueSource(nameof(Kinds))] string kind)
        {
            var enemy = Spawn(kind, Vector2.zero, true);
            yield return null;
            yield return null;

            var skill = EliteSkillOf(enemy);
            Assert.That(skill, Is.Not.Null, kind);
            Assert.That(skill.ConfiguredDefinition.Id, Is.EqualTo(ExpectedSkill[kind]));
            Assert.That(enemy.GetComponentsInChildren<AutoSkillBehaviour>(true).Length, Is.EqualTo(1), "그 종류의 스킬 1종만");
            Assert.That(skill.TryGetCooldown(out _, out var interval), Is.True);
            Assert.That(interval, Is.EqualTo(2.5f).Within(0.001f), "엘리트 쿨타임 2.5초(임시값, A 수치와 맞출 것)");

            Time.timeScale = FastTime;
            yield return WaitUntil(() => castIds.Contains(ExpectedSkill[kind]), 12f, kind + " 스킬 발동 신호");
            Time.timeScale = 1f;

            Assert.That(castIds.All(id => id == ExpectedSkill[kind]), Is.True, "다른 스킬은 쓰지 않는다: " + string.Join(",", castIds));
        }

        [UnityTest]
        public IEnumerator Elite_SkillDamagesPlayer([ValueSource(nameof(Kinds))] string kind)
        {
            Spawn(kind, Vector2.zero, true);
            float before = PlayerHp;
            Time.timeScale = FastTime;

            yield return WaitUntil(() => PlayerHp < before, 15f, kind + " 스킬 피해");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator NonElite_UsesNoSkill_AndStaysUnchanged([ValueSource(nameof(Kinds))] string kind)
        {
            var enemy = Spawn(kind, Vector2.zero, false);
            float before = PlayerHp;
            Time.timeScale = FastTime;

            yield return new WaitForSeconds(1.5f); // 게임 시간 약 9초 > 엘리트 쿨타임 2.5초의 3배 이상

            Time.timeScale = 1f;
            Assert.That(EliteSkillOf(enemy), Is.Null);
            Assert.That(SkillsRoot(enemy), Is.Null, "일반 몹은 기본 공격만 쓴다(AD-Q09)");
            Assert.That(castIds, Is.Empty);
            Assert.That(PlayerHp, Is.EqualTo(before));
            Assert.That(((Behaviour)enemy.GetComponent("EnemyStatusAwareSkillSource")).enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Elite_GenericMob_HasNoSkill()
        {
            var enemy = Spawn("Mob_ShadowA", Vector2.zero, true);
            Time.timeScale = FastTime;

            yield return new WaitForSeconds(1.0f);

            Time.timeScale = 1f;
            Assert.That(EliteSkillOf(enemy), Is.Null);
            Assert.That(SkillsRoot(enemy), Is.Null);
            Assert.That(castIds, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Elite_MadeTwice_InstallsSkillOnce()
        {
            var enemy = Spawn("Enemy_Warrior", Vector2.zero, true);
            yield return null;
            Assert.That((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { enemy.gameObject }), Is.True);
            yield return null;

            Assert.That(enemy.GetComponentsInChildren<AutoSkillBehaviour>(true).Length, Is.EqualTo(1));
            Assert.That(enemy.transform.Cast<Transform>().Count(t => t.name == "Skills"), Is.EqualTo(1));
        }

        // ---- 사망 이벤트 ----

        [UnityTest]
        public IEnumerator EliteDeath_RaisesOnce_WithPositionAndKind([ValueSource(nameof(Kinds))] string kind)
        {
            var enemy = Spawn(kind, new Vector2(7.25f, -3.5f), true);
            yield return null;

            Assert.That(enemy.ApplyDamage(1e9f), Is.True);
            enemy.ApplyDamage(1e9f); // 이미 죽은 적에게 다시 피해: 이벤트가 또 나오지 않는다.
            yield return null;
            yield return null;

            Assert.That(deaths.Count, Is.EqualTo(1));
            Assert.That(deaths[0].Kind, Is.EqualTo(ExpectedKind[kind]));
            Assert.That(deaths[0].IsElite, Is.True);
            Assert.That(deaths[0].Position.x, Is.EqualTo(7.25f).Within(0.01f));
            Assert.That(deaths[0].Position.y, Is.EqualTo(-3.5f).Within(0.01f));
            Assert.That(deaths[0].EnemyId, Is.EqualTo(enemy.Definition.Id));
        }

        [UnityTest]
        public IEnumerator EliteDeath_GenericMob_IsOtherKind()
        {
            var enemy = Spawn("Mob_ShadowA", new Vector2(2f, 2f), true);
            yield return null;

            enemy.ApplyDamage(1e9f);

            Assert.That(deaths.Count, Is.EqualTo(1));
            Assert.That(deaths[0].Kind, Is.EqualTo(EliteEnemyKind.Other));
        }

        [UnityTest]
        public IEnumerator NonEliteDeath_RaisesNothing([ValueSource(nameof(Kinds))] string kind)
        {
            var enemy = Spawn(kind, Vector2.zero, false);
            yield return null;

            enemy.ApplyDamage(1e9f);
            yield return null;

            Assert.That(deaths, Is.Empty);
        }

        [UnityTest]
        public IEnumerator EliteDeath_WithoutSubscribers_DoesNotThrow()
        {
            EliteEnemyEvents.Died -= OnEliteDied;
            var enemy = Spawn("Enemy_Mage", Vector2.zero, true);
            yield return null;

            Assert.DoesNotThrow(() => enemy.ApplyDamage(1e9f));
        }

        [UnityTest]
        public IEnumerator EliteDeath_ThrowingSubscriberDoesNotBlockOthers()
        {
            Action<EliteEnemyDeathInfo> bad = _ => throw new InvalidOperationException("구독자 오류(시험용)");
            EliteEnemyEvents.Died += bad;
            var enemy = Spawn("Enemy_Warrior", Vector2.zero, true);
            yield return null;

            LogAssert.Expect(LogType.Exception, "InvalidOperationException: 구독자 오류(시험용)");
            enemy.ApplyDamage(1e9f);
            EliteEnemyEvents.Died -= bad;

            Assert.That(deaths.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Restart_NewEliteReportsItsOwnDeath_AndOldOneDoesNot()
        {
            var first = Spawn("Enemy_Golem", Vector2.zero, true);
            yield return null;
            first.ApplyDamage(1e9f);
            Assert.That(deaths.Count, Is.EqualTo(1));

            // 새 런: 게임 오버 → 시작. 이전 적 정리 후 새 엘리트가 자기 죽음을 한 번 보고한다.
            Object.DestroyImmediate(first.gameObject);
            var flowType = flow.GetType();
            flowType.GetMethod("GameOver", Any, null, Type.EmptyTypes, null).Invoke(flow, null);
            Assert.That(flowType.GetMethod("StartGame", Any, null, Type.EmptyTypes, null).Invoke(flow, null), Is.EqualTo(true));
            var second = Spawn("Enemy_Assassin", new Vector2(-4f, 1f), true);
            yield return null;
            second.ApplyDamage(1e9f);
            second.ApplyDamage(1e9f);

            Assert.That(deaths.Count, Is.EqualTo(2));
            Assert.That(deaths[1].Kind, Is.EqualTo(EliteEnemyKind.Assassin));
            Assert.That(deaths[1].Position.x, Is.EqualTo(-4f).Within(0.01f));
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }
    }
}
#endif
