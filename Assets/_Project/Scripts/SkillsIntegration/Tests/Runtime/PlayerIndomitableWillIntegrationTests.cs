#if UNITY_EDITOR
using System;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // #292 불굴의 의지를 실제 PlayerStateController.TakeDamage에 연결한다.
    public sealed class PlayerIndomitableWillIntegrationTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_IndomitableWill.asset";
        private GameObject owner, flowObject, skillObject, attacker;
        private Component flow, player;
        private ScriptableObject body;
        private SkillInventory inventory;
        private KnightIndomitableWillSkill skill;
        private SkillDefinition definition;
        private readonly System.Collections.Generic.List<PlayerDamageResult> damaged = new System.Collections.Generic.List<PlayerDamageResult>();
        private readonly System.Collections.Generic.List<PlayerDamageResult> blocked = new System.Collections.Generic.List<PlayerDamageResult>();

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("IndomitableFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("IndomitablePlayer");
            LogAssert.Expect(LogType.Error, "IndomitablePlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            var source = (AutoSkillSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow });
            player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            inventory = owner.AddComponent<SkillInventory>();
            // 플레이어의 자식이 아닌 별도 오브젝트에 둬도 Source의 호스트 등록으로 동작해야 한다.
            skillObject = new GameObject("IndomitableSkill");
            skill = skillObject.AddComponent<KnightIndomitableWillSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            skill.Configure(inventory, source, definition);
            skill.SyncHost();
            body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            attacker = new GameObject("IndomitableAttacker");
            damaged.Clear();
            blocked.Clear();
            Subscribe("Damaged", damaged);
            Subscribe("DamageBlocked", blocked);
            Call(flow, "StartGame");
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(skillObject);
            Object.DestroyImmediate(flowObject);
            Object.DestroyImmediate(attacker);
            Object.DestroyImmediate(body);
            Time.timeScale = 1f;
        }

        private void Subscribe(string name, System.Collections.Generic.List<PlayerDamageResult> sink)
        {
            Action<PlayerDamageResult> handler = sink.Add;
            player.GetType().GetEvent(name).AddEventHandler(player, handler);
        }

        private float Hp => (float)player.GetType().GetProperty("CurrentHp").GetValue(player);

        [Test] public void BlockedHitKeepsHpAndReportsBlockedWithAttacker()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            Assert.That((bool)Call(player, "EnterBody", body), Is.True);
            skill.SetRandomSource(() => 0f);
            var max = Hp;
            Assert.That((bool)Call(player, "TakeDamage", 9f, attacker), Is.False);
            Assert.That(Hp, Is.EqualTo(max));
            Assert.That(blocked, Has.Count.EqualTo(1));
            Assert.That(blocked[0].OriginalAmount, Is.EqualTo(9f));
            Assert.That(blocked[0].Source, Is.SameAs(attacker));
            Assert.That(damaged, Is.Empty, "no Damaged → no reflection");
            Assert.That(skill.BlockedCount, Is.EqualTo(1));
        }

        [Test] public void FailedRollTakesNormalDamage()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            Call(player, "EnterBody", body);
            skill.SetRandomSource(() => 0.99f);
            var max = Hp;
            Call(player, "TakeDamage", 9f, attacker);
            Assert.That(Hp, Is.EqualTo(max - 9f).Within(.0001));
            Assert.That(damaged, Has.Count.EqualTo(1));
            Assert.That(blocked, Is.Empty);
        }

        [Test] public void NoSkillNoBlockAndSoulFormIsStillRejectedFirst()
        {
            skill.SetRandomSource(() => 0f);
            Assert.That((bool)Call(player, "TakeDamage", 9f, attacker), Is.False, "soul form rejected before filters");
            Call(player, "EnterBody", body);
            var max = Hp;
            Call(player, "TakeDamage", 4f, attacker);
            Assert.That(Hp, Is.EqualTo(max - 4f).Within(.0001), "skill not owned");
        }

        [Test] public void PausedGameTakesNoDamageAndDoesNotRoll()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            Call(player, "EnterBody", body);
            var rolls = 0;
            skill.SetRandomSource(() => { rolls++; return 0f; });
            Call(flow, "Pause");
            Assert.That((bool)Call(player, "TakeDamage", 4f, attacker), Is.False);
            Assert.That(rolls, Is.EqualTo(0));
            Call(flow, "Resume");
        }

        [Test] public void LostSkillOrNewRunStopsBlocking()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            Call(player, "EnterBody", body);
            skill.SetRandomSource(() => 0f);
            inventory.ResetInventory();
            var max = Hp;
            Call(player, "TakeDamage", 4f, attacker);
            Assert.That(Hp, Is.EqualTo(max - 4f).Within(.0001));
        }

        [Test] public void DestroyedSkillUnregistersFromPlayer()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            Call(player, "EnterBody", body);
            skill.SetRandomSource(() => 0f);
            Object.DestroyImmediate(skillObject);
            var max = Hp;
            Call(player, "TakeDamage", 4f, attacker);
            Assert.That(Hp, Is.EqualTo(max - 4f).Within(.0001));
        }

        private static object Call(Component target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods())
                if (candidate.Name == method && candidate.GetParameters().Length == args.Length)
                    return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }

        private static Type GameType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(name);
                if (type != null) return type;
            }
            throw new InvalidOperationException("Missing gameplay type: " + name);
        }
    }
}
#endif
