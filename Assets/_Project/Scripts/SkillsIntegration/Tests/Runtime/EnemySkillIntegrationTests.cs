using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class EnemyProbeSkill : AutoSkillBehaviour
    {
        public int Casts;
        public int Level;
        public float Damage;
        protected override void Cast(int level)
        {
            Casts++;
            Level = level;
            TryRead(level, "damage", out Damage);
        }
    }
    public sealed class TestEnemyLevel : MonoBehaviour, IEnemySkillLevelSource
    {
        public int Level = 1;
        public int CurrentSkillLevel => Level;
    }
    public sealed class TestEnemyHealth : MonoBehaviour, IDamageable
    {
        public bool Alive = true;
        public bool IsAlive => Alive;
        public float CurrentHealth => Alive ? 100 : 0;
        public float MaxHealth => 100;
        public bool TryTakeDamage(DamageInfo damage) => false;
    }

    public sealed class EnemySkillIntegrationTests
    {
        private readonly List<Object> objects = new List<Object>();
        private GameObject enemy;
        private GameObject flowObject;
        private Component flow;
        private AutoSkillSource source;
        private TestEnemyLevel level;
        private TestEnemyHealth health;

        [SetUp] public void Setup()
        {
            flowObject = NewObject("EnemySkillTestFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            enemy = NewObject("EnemySkillTestEnemy");
            health = enemy.AddComponent<TestEnemyHealth>();
            level = enemy.AddComponent<TestEnemyLevel>();
            source = (AutoSkillSource)enemy.AddComponent(GameType("SoulShift.SkillsIntegration.EnemyAutoSkillSource"));
            Configure(flow);
        }
        [TearDown] public void Teardown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Time.timeScale = 1;
        }
        [TestCase(0f, 1)] [TestCase(300f, 2)] [TestCase(600f, 3)]
        public void ActualBLevelProviderFeedsSkillExecution(float elapsed, int expected)
        {
            Object.DestroyImmediate(level);
            var clockObject = NewObject("EnemySkillClock");
            clockObject.SetActive(false);
            var clock = clockObject.AddComponent(GameType("SoulShift.Core.RunClock"));
            clock.GetType().GetField("gameFlow", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(clock, flow);
            clockObject.SetActive(true);
            var provider = enemy.AddComponent(GameType("SoulShift.Integration.EnemySkillLevel"));
            provider.GetType().GetMethod("SetRunClock").Invoke(provider, new object[] { clock });
            Flow("StartGame");
            clock.GetType().GetProperty("Elapsed").SetValue(clock, elapsed);
            var definition = ScriptableObject.CreateInstance<SkillDefinition>();
            objects.Add(definition);
            var levels = new List<string>();
            for (var i = 1; i <= SkillDefinition.MaxLevel; i++)
                levels.Add("{\"effects\":[{\"effectId\":\"interval\",\"value\":1},{\"effectId\":\"damage\",\"value\":" + i * 10 + "}]}");
            JsonUtility.FromJsonOverwrite("{\"id\":\"enemy-probe\",\"levels\":[" + string.Join(",", levels) + "]}", definition);
            var skill = enemy.AddComponent<EnemyProbeSkill>();
            skill.Configure(null, source, definition);
            skill.Step(1);
            Assert.AreEqual(1, skill.Casts);
            Assert.AreEqual(expected, skill.Level);
            Assert.AreEqual(expected * 10, skill.Damage);
            Flow("GameOver");
            Flow("StartGame");
            skill.Step(0.5f);
            Assert.AreEqual(1, skill.Casts, "New run must reset the full cooldown.");
            skill.Step(0.5f);
            Assert.AreEqual(1, skill.Level, "New run reads B's reset level.");
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void EnemyReadsCurrentLevelWithoutSlots(int value)
        {
            level.Level = value;
            Assert.IsTrue(source.UsesExternalSkillLevel);
            Assert.IsTrue(source.TryGetSkillLevel(out var actual));
            Assert.AreEqual(value, actual);
            level.Level = value == 3 ? 1 : value + 1;
            Assert.IsTrue(source.TryGetSkillLevel(out actual));
            Assert.AreEqual(level.Level, actual);
        }
        [TestCase(0)] [TestCase(4)]
        public void EnemyRejectsOutOfRangeLevel(int value)
        {
            level.Level = value;
            Assert.IsFalse(source.TryGetSkillLevel(out var actual));
            Assert.AreEqual(0, actual);
        }
        [Test] public void MissingDisabledAndLateLevelProvider()
        {
            level.enabled = false;
            Assert.IsFalse(source.TryGetSkillLevel(out _));
            Object.DestroyImmediate(level);
            Assert.IsFalse(source.TryGetSkillLevel(out _));
            level = enemy.AddComponent<TestEnemyLevel>();
            Assert.IsTrue(source.TryGetSkillLevel(out _));
        }
        [Test] public void EnemyUsesParentProviderAndHealth()
        {
            var child = NewObject("Skill source child");
            child.transform.SetParent(enemy.transform);
            var nested = (AutoSkillSource)child.AddComponent(source.GetType());
            nested.GetType().GetMethod("Configure").Invoke(nested, new object[] { flow, null });
            Flow("StartGame");
            Assert.IsTrue(nested.TryGetSkillLevel(out _));
            Assert.IsTrue(nested.CanSimulate);
        }
        [Test] public void EnemyGatesPlayPauseDeathDisableAndMissingFlow()
        {
            Assert.IsFalse(source.CanSimulate);
            Flow("StartGame");
            Assert.IsTrue(source.CanSimulate);
            Flow("Pause"); Assert.IsFalse(source.CanSimulate);
            Flow("Resume"); Assert.IsTrue(source.CanSimulate);
            Time.timeScale = 0; Assert.IsFalse(source.CanSimulate);
            Time.timeScale = 1;
            health.Alive = false; Assert.IsFalse(source.CanSimulate);
            health.Alive = true;
            health.enabled = false; Assert.IsFalse(source.CanSimulate);
            health.enabled = true;
            source.enabled = false; Assert.IsFalse(source.CanSimulate);
            source.enabled = true;
            Configure(null); Assert.IsFalse(source.CanSimulate);
        }
        [TestCase(false)]
        [TestCase(true)]
        public void BaseEnemyDeathClearsFiredWaveWithoutBDeathSubscription(bool paused)
        {
            Flow("StartGame");
            var target = NewObject("BaseSourceWaveTarget");
            target.transform.position = new Vector2(3, 0);
            target.AddComponent<CircleCollider2D>();
            target.AddComponent<TestEnemyHealth>();
            var definition = ScriptableObject.CreateInstance<SkillDefinition>();
            objects.Add(definition);
            var data = "{\"effects\":[{\"effectId\":\"interval\",\"value\":1},{\"effectId\":\"damage\",\"value\":30},{\"effectId\":\"range\",\"value\":6},{\"effectId\":\"width\",\"value\":0.6},{\"effectId\":\"count\",\"value\":1}]}";
            JsonUtility.FromJsonOverwrite("{\"id\":\"base-wave\",\"levels\":[" + string.Join(",", System.Linq.Enumerable.Repeat(data, SkillDefinition.MaxLevel)) + "]}", definition);
            var wave = enemy.AddComponent<KnightWaveSkill>();
            wave.Configure(null, source, definition);
            Physics2D.SyncTransforms();
            wave.Step(1);
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(1));
            if (paused) Flow("Pause");
            health.Alive = false;
            Assert.That(source.IsTerminal, Is.True);
            wave.Step(0);
            Assert.That(wave.ActiveProjectileCount, Is.Zero, "Confirmed death clears, even without a B Died event.");
        }

        [Test] public void DisabledAliveEnemyIsTemporaryRatherThanTerminal()
        {
            Flow("StartGame");
            health.enabled = false;
            Assert.That(source.CanSimulate, Is.False);
            Assert.That(source.IsTerminal, Is.False);
            health.enabled = true;
            Assert.That(source.CanSimulate, Is.True);
        }

        [Test] public void EnemyDisabledSourceStillResetsAndUnsubscribesOldFlow()
        {
            var resets = 0;
            source.ResetRequested += () => resets++;
            source.enabled = false;
            Flow("StartGame"); Assert.AreEqual(1, resets);
            Configure(null); Assert.AreEqual(2, resets);
            Flow("GameOver"); Flow("StartGame"); Assert.AreEqual(2, resets);
        }
        [Test] public void EnemyPlayableAreaUsesConfiguredMap()
        {
            Assert.IsFalse(source.TryGetPlayableArea(out _));
            var map = NewObject("EnemySkillMap").AddComponent(GameType("SoulShift.Core.MapBounds"));
            map.GetType().GetMethod("Configure").Invoke(map,
                new object[] { new Rect(-10, -10, 20, 20), new Rect(-5, -5, 10, 10) });
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow, map });
            Assert.IsTrue(source.TryGetPlayableArea(out var area));
            Assert.AreEqual(new Rect(-5, -5, 10, 10), area);
        }
        [Test] public void PlayerAdapterIsFoundByQueryAndForwardsDamageToBody()
        {
            var receiver = CreatePlayer(out var player);
            Assert.IsFalse(receiver.IsAlive);
            Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(10)));
            EnterBody(player);
            var origin = new Vector2(15000, 15000);
            player.transform.position = origin;
            var child = NewObject("PlayerChildCollider");
            child.transform.SetParent(player.transform, false);
            child.AddComponent<CircleCollider2D>();
            player.gameObject.AddComponent<CircleCollider2D>();
            Physics2D.SyncTransforms();
            var hits = new List<SkillTarget>();
            SkillTargetQuery.Collect(origin, 1, 1, enemy.transform, hits);
            Assert.AreEqual(1, hits.Count);
            Assert.AreSame(receiver, hits[0].Damageable);
            Assert.IsTrue(hits[0].Damageable.TryTakeDamage(new DamageInfo(20)));
            Assert.AreEqual(80, receiver.CurrentHealth);
            Assert.AreEqual(100, receiver.MaxHealth);
            var swept = new List<SkillTarget>();
            SkillTargetQuery.CollectAlong(origin - Vector2.right * 2, Vector2.right, 4, 0.1f, 1,
                enemy.transform, swept);
            Assert.AreEqual(1, swept.Count);
        }
        [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)] [TestCase(-1f)]
        public void PlayerAdapterRejectsInvalidDamage(float amount)
        {
            var receiver = CreatePlayer(out var player);
            EnterBody(player);
            Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(amount)));
            Assert.AreEqual(100, receiver.CurrentHealth);
        }
        [Test] public void PlayerAdapterKeepsAInvincibilityPauseAndDeathRules()
        {
            var receiver = CreatePlayer(out var player);
            EnterBody(player);
            player.GetType().GetMethod("GrantInvincibility").Invoke(player, new object[] { 10f });
            Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(20)));
            player.GetType().GetMethod("ClearInvincibility").Invoke(player, null);
            Flow("Pause"); Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(20)));
            Flow("Resume");
            Assert.IsTrue(receiver.TryTakeDamage(new DamageInfo(100)));
            Assert.IsFalse(receiver.IsAlive);
            Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(20)));
            Assert.AreEqual("Soul", player.GetType().GetProperty("Form").GetValue(player).ToString());
        }
        [Test] public void PlayerDisabledAdapterAndPlayerCannotReceive()
        {
            var receiver = CreatePlayer(out var player);
            EnterBody(player);
            ((Behaviour)receiver).enabled = false;
            Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(10)));
            ((Behaviour)receiver).enabled = true;
            ((Behaviour)player).enabled = false;
            Assert.IsFalse(receiver.TryTakeDamage(new DamageInfo(10)));
        }
        private IDamageable CreatePlayer(out Component player)
        {
            var go = NewObject("EnemySkillTestPlayer");
            LogAssert.Expect(LogType.Error, "EnemySkillTestPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            var receiver = (IDamageable)go.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillDamageReceiver"));
            player = go.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            Flow("StartGame");
            return receiver;
        }
        private void EnterBody(Component player)
        {
            var body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            objects.Add(body);
            Assert.IsTrue((bool)player.GetType().GetMethod("EnterBody").Invoke(player, new object[] { body }));
        }
        private void Configure(Component targetFlow) => source.GetType().GetMethod("Configure")
            .Invoke(source, new object[] { targetFlow, null });
        private void Flow(string method) => flow.GetType().GetMethod(method, Type.EmptyTypes).Invoke(flow, null);
        private GameObject NewObject(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    }
}
