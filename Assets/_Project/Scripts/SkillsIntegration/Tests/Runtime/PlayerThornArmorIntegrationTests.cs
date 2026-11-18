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
    // #298 가시 갑주를 실제 PlayerStateController.TakeDamage·PlayerAutoSkillSource에 연결한다.
    public sealed class PlayerThornArmorIntegrationTests
    {
        private const string ThornPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/Skill_Golem_ThornArmor.asset";
        private const string IndomitablePath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_IndomitableWill.asset";

        private sealed class Target : MonoBehaviour, IDamageable
        {
            public readonly System.Collections.Generic.List<DamageInfo> Hits = new System.Collections.Generic.List<DamageInfo>();
            public bool IsAlive => true;
            public float CurrentHealth => 100f;
            public float MaxHealth => 100f;
            public bool TryTakeDamage(DamageInfo damage) { Hits.Add(damage); return true; }
        }

        private GameObject owner, flowObject, skillObject, indomitableObject, attackerObject;
        private Component flow, player;
        private ScriptableObject body, otherBody;
        private SkillInventory inventory;
        private GolemThornArmorSkill skill;
        private KnightIndomitableWillSkill indomitable;
        private SkillDefinition definition, indomitableDefinition;
        private Target attacker;

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("ThornFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("ThornPlayer");
            LogAssert.Expect(LogType.Error, "ThornPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            var source = (AutoSkillSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow });
            player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            inventory = owner.AddComponent<SkillInventory>();
            // 플레이어의 자식이 아닌 별도 오브젝트에 둬도 Source의 호스트 등록·알림 구독으로 동작해야 한다.
            skillObject = new GameObject("ThornSkill");
            skill = skillObject.AddComponent<GolemThornArmorSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(ThornPath);
            skill.Configure(inventory, source, definition);
            skill.SyncHost();
            skill.SyncNotifier();
            indomitableObject = new GameObject("ThornIndomitable");
            indomitable = indomitableObject.AddComponent<KnightIndomitableWillSkill>();
            indomitableDefinition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(IndomitablePath);
            indomitable.Configure(inventory, source, indomitableDefinition);
            indomitable.SyncHost();
            body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            otherBody = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            attackerObject = new GameObject("ThornAttacker");
            attacker = attackerObject.AddComponent<Target>();
            Call(flow, "StartGame");
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(skillObject);
            Object.DestroyImmediate(indomitableObject);
            Object.DestroyImmediate(flowObject);
            Object.DestroyImmediate(attackerObject);
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(otherBody);
            Time.timeScale = 1f;
        }

        private float Hp => (float)player.GetType().GetProperty("CurrentHp").GetValue(player);

        private void StartArmor(int level)
        {
            Assert.That(inventory.TryStore(definition, level, out _), Is.True);
            Assert.That((bool)Call(player, "EnterBody", body), Is.True);
            skill.Step(15f);
            Assert.That(skill.IsArmorActive, Is.True);
        }

        [Test] public void ActiveArmorReducesRealHpAndReflectsOriginalDamage()
        {
            StartArmor(10);
            var max = Hp;
            Assert.That((bool)Call(player, "TakeDamage", 9f, attackerObject), Is.True);
            Assert.That(Hp, Is.EqualTo(max - 5.4f).Within(0.01f), "Lv10 40% reduction");
            Assert.That(attacker.Hits, Has.Count.EqualTo(1));
            Assert.That(attacker.Hits[0].Amount, Is.EqualTo(9f).Within(0.01f), "Lv10 100% of original");
            Assert.That(attacker.Hits[0].IsReflected, Is.True);
        }

        // PR #534 리뷰: 피격 히트스톱이 피해 처리 중에 timeScale을 0으로 만들면 뒤이은 Damaged 후속 처리(반사)가 막혔다.
        [Test] public void ThornReflectStillWorks_WithTheRealCombatImpactFeedbackAttached()
        {
            var feedback = owner.AddComponent(GameType("SoulShift.Player.CombatImpactFeedback"));
            feedback.GetType().GetField("soundVolume", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(feedback, 0f);
            StartArmor(10);
            var max = Hp;
            Assert.That((bool)Call(player, "TakeDamage", 9f, attackerObject), Is.True);
            Assert.That(Hp, Is.EqualTo(max - 5.4f).Within(0.01f), "Lv10 40% reduction");
            Assert.That(attacker.Hits, Has.Count.EqualTo(1), "히트스톱이 있어도 반사는 한 번 일어난다");
            Assert.That(attacker.Hits[0].Amount, Is.EqualTo(9f).Within(0.01f));
            Assert.That(attacker.Hits[0].IsReflected, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "피해 처리가 끝날 때까지 멈추지 않는다");
        }

        [Test] public void NoDamageChangeBeforeTheArmorTurnsOn()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            Call(player, "EnterBody", body);
            var max = Hp;
            Call(player, "TakeDamage", 9f, attackerObject);
            Assert.That(Hp, Is.EqualTo(max - 9f).Within(0.01f));
            Assert.That(attacker.Hits, Is.Empty);
        }

        [Test] public void EnvironmentDamageIsReducedButNeverReflected()
        {
            StartArmor(10);
            var max = Hp;
            Call(player, "TakeDamage", 9f);
            Assert.That(Hp, Is.EqualTo(max - 5.4f).Within(0.01f));
            Assert.That(skill.ReflectCount, Is.EqualTo(0));
        }

        [Test] public void IndomitableBlockedHitIsNeitherReducedNorReflected()
        {
            Assert.That(inventory.TryStore(indomitableDefinition, 10, out _), Is.True);
            indomitable.SetRandomSource(() => 0f);
            StartArmor(10);
            var max = Hp;
            Assert.That((bool)Call(player, "TakeDamage", 9f, attackerObject), Is.False);
            Assert.That(Hp, Is.EqualTo(max));
            Assert.That(attacker.Hits, Is.Empty, "불굴로 전부 막힌 피해는 반사하지 않는다");
            Assert.That(skill.ReflectCount, Is.EqualTo(0));
        }

        [Test] public void FailedIndomitableRollStillReducesAndReflects()
        {
            Assert.That(inventory.TryStore(indomitableDefinition, 10, out _), Is.True);
            indomitable.SetRandomSource(() => 0.99f);
            StartArmor(10);
            var max = Hp;
            Call(player, "TakeDamage", 9f, attackerObject);
            Assert.That(Hp, Is.EqualTo(max - 5.4f).Within(0.01f));
            Assert.That(attacker.Hits, Has.Count.EqualTo(1));
        }

        [Test] public void ReflectedDamageDoesNotComeBackToThePlayer()
        {
            StartArmor(10);
            var max = Hp;
            Call(player, "TakeDamage", 9f, attackerObject);
            var after = Hp;
            Assert.That(after, Is.EqualTo(max - 5.4f).Within(0.01f));
            Assert.That(attacker.Hits, Has.Count.EqualTo(1), "one hit reflects exactly once");
            Assert.That(skill.ReflectCount, Is.EqualTo(1));
        }

        [Test] public void PausedGameTakesNoDamageAndDoesNotReflect()
        {
            StartArmor(10);
            Call(flow, "Pause");
            Assert.That((bool)Call(player, "TakeDamage", 9f, attackerObject), Is.False);
            Assert.That(attacker.Hits, Is.Empty);
            Call(flow, "Resume");
        }

        [Test] public void SoulFormIsStillInvulnerableAndArmorKeepsRunning()
        {
            StartArmor(10);
            Call(player, "LeaveBody", Enum.ToObject(GameType("SoulShift.Player.BodyLeaveReason"), 0));
            Assert.That((bool)Call(player, "TakeDamage", 9f, attackerObject), Is.False, "soul form rejected before filters");
            Assert.That(attacker.Hits, Is.Empty);
            Assert.That(skill.IsArmorActive, Is.True, "armor timer is independent of the form");
        }

        [Test] public void DirectPossessionEndsTheArmor()
        {
            StartArmor(10);
            Assert.That((bool)Call(player, "EnterBody", otherBody), Is.True);
            skill.Step(0.1f);
            Assert.That(skill.IsArmorActive, Is.False);
            var max = Hp;
            Call(player, "TakeDamage", 9f, attackerObject);
            Assert.That(Hp, Is.EqualTo(max - 9f).Within(0.01f));
            Assert.That(attacker.Hits, Is.Empty);
        }

        [Test] public void LostSkillOrDestroyedComponentStopsReducingAndReflecting()
        {
            StartArmor(10);
            inventory.ResetInventory();
            skill.Step(0.1f);
            var max = Hp;
            Call(player, "TakeDamage", 9f, attackerObject);
            Assert.That(Hp, Is.EqualTo(max - 9f).Within(0.01f));
            Assert.That(attacker.Hits, Is.Empty);

            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            skill.Step(15f);
            Object.DestroyImmediate(skillObject);
            var hp = Hp;
            Call(player, "TakeDamage", 9f, attackerObject);
            Assert.That(Hp, Is.EqualTo(hp - 9f).Within(0.01f), "unregistered from the player");
            Assert.That(attacker.Hits, Is.Empty);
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
