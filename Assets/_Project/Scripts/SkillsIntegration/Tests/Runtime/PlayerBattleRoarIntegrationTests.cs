#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// <summary>
    /// #293 전장의 포효를 실제 Player 프리팹·PlayerAutoSkillSource·B의 PlayerAutoAttackController·실제 적에 연결한다.
    /// 배율 곱셈은 B 코드가 하며, C는 Source를 통해 배율만 요청·해제한다. 게임 타입은 Assembly-CSharp라 리플렉션으로 쓴다.
    /// </summary>
    public sealed class PlayerBattleRoarIntegrationTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_BattleRoar.asset";
        private static readonly Vector2 Origin = new Vector2(1300f, 1300f);

        private readonly List<Object> created = new List<Object>();
        private GameObject player;
        private Component flow, state, controller;
        private AutoSkillSource source;
        private SkillInventory inventory;
        private KnightBattleRoarSkill roar;
        private SkillDefinition definition;
        private ScriptableObject body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            var flowObject = new GameObject("BattleRoarFlow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");

            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"),
                Origin, Quaternion.identity);
            created.Add(player);
            foreach (var b in player.GetComponents<Behaviour>())
                if (b.GetType().Name == "PlayerMovement" || b.GetType().Name == "SoulAutoAttack") b.enabled = false;
            state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That((bool)Call(state, "EnterBody", body), Is.True);
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);

            source = (AutoSkillSource)(player.GetComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"))
                ?? player.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource")));
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow });

            controller = player.GetComponent(GameType("SoulShift.Integration.PlayerAutoAttackController"))
                ?? player.AddComponent(GameType("SoulShift.Integration.PlayerAutoAttackController"));
            // 수동 TryAttack만 쓴다. 켰다 끄면 OnEnable의 참조 탐색이 한 번 일어난다.
            ((Behaviour)controller).enabled = true;
            ((Behaviour)controller).enabled = false;
            controller.GetType().GetMethod("RefreshAttackModifier").Invoke(controller, null);
            yield return null;

            // 이후 테스트 본문은 프레임을 넘기지 않으므로 Update가 시간을 더하지 않는다. 시간은 Step으로만 흐른다.
            var skillObject = new GameObject("BattleRoarSkill");
            created.Add(skillObject);
            inventory = skillObject.AddComponent<SkillInventory>();
            roar = skillObject.AddComponent<KnightBattleRoarSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            roar.Configure(inventory, source, definition);
            Assert.That(inventory.TryStore(definition, 1, out _), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            for (var i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [UnityTest]
        public IEnumerator RealBasicAttackIsRaisedOnlyWhileTheRoarLasts()
        {
            var baseDamage = (float)body.GetType().GetProperty("AttackDamage").GetValue(body);
            Assert.That(DealtByOneAttack(), Is.EqualTo(baseDamage).Within(.001), "before the first cast");
            StepRoar(15f);
            Assert.That(roar.HasActiveBuff, Is.True);
            Assert.That(DealtByOneAttack(), Is.EqualTo(baseDamage * 1.2f).Within(.001), "Lv1 +20%");
            StepRoar(4f);
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(DealtByOneAttack(), Is.EqualTo(baseDamage).Within(.001), "expiry restores the base attack");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SoulKeepsTheBuffButReadsOneAndTheNextBodyGetsTheRemainder()
        {
            var modifier = (IPlayerAttackModifier)source;
            StepRoar(15f);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1.2f).Within(.0001));
            var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
            Assert.That((bool)Call(state, "LeaveBody", reason), Is.True);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1f), "soul attacks are A's and never multiplied");
            StepRoar(1f);
            Assert.That(roar.HasActiveBuff, Is.True, "the roar keeps running in soul form");
            Assert.That(roar.BuffRemaining, Is.EqualTo(3f).Within(.0001));
            Assert.That((bool)Call(state, "EnterBody", body), Is.True);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1.2f).Within(.0001));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseLossNewRunDisableAndDestroyNeverLeaveAPermanentBonus()
        {
            var modifier = (IPlayerAttackModifier)source;
            StepRoar(15f);
            Call(flow, "Pause");
            StepRoar(10f);
            Assert.That(roar.BuffRemaining, Is.EqualTo(4f).Within(.0001), "common pause freezes the buff");
            Call(flow, "Resume");

            inventory.ResetInventory();
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1f), "skill loss");

            Assert.That(inventory.TryStore(definition, 1, out _), Is.True);
            StepRoar(15f);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1.2f).Within(.0001));
            Call(flow, "GameOver");
            Call(flow, "StartGame");
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1f), "new run");

            Call(state, "EnterBody", body); // 새 런이 영혼으로 되돌렸으면 다시 빙의한다.
            Assert.That(inventory.TryStore(definition, 1, out _) || inventory.FindSlotIndex(definition.Id) >= 0, Is.True);
            StepRoar(15f);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1.2f).Within(.0001));
            roar.enabled = false;
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1f), "disabling the skill");

            roar.enabled = true;
            StepRoar(15f);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1.2f).Within(.0001));
            Object.DestroyImmediate(roar.gameObject);
            Assert.That(modifier.AttackMultiplier, Is.EqualTo(1f), "destroying the skill");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerOnlySetCarriesTheRoarAndSharedEnemyPrefabDoesNot()
        {
            const string root = "Assets/_Project/Scripts/Skills/Automatic/Characters/";
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(root + "Knight/KnightAutomaticSkills.prefab")
                .GetComponentInChildren<KnightBattleRoarSkill>(true), Is.Null, "enemies reuse the body prefab");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "PlayerAutomaticSkills.prefab");
            Assert.That(prefab.GetComponentsInChildren<KnightBattleRoarSkill>(true).Length, Is.EqualTo(1));
            var skill = prefab.transform.Find("PlayerOnlySkills").GetComponent<KnightBattleRoarSkill>();
            Assert.That(skill, Is.Not.Null);
            Assert.That(skill.ConfiguredDefinition, Is.SameAs(AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath)));
            Assert.That(new SerializedObject(skill).FindProperty("auraSprite").objectReferenceValue, Is.Not.Null);
            yield return null;
        }

        private void StepRoar(float seconds) => roar.Step(seconds);

        /// <summary>쿨다운을 건너뛰고 새 적 1명에게 기본 공격을 한 번 해서 준 피해를 돌려준다.</summary>
        private float DealtByOneAttack()
        {
            controller.GetType().GetField("nextAttackAt", Any).SetValue(controller, 0f);
            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"),
                Origin + Vector2.right, Quaternion.identity);
            var lifecycle = enemy.GetComponent(GameType("SoulShift.Enemies.EnemyLifecycle2D"));
            ((Behaviour)lifecycle.GetType().GetProperty("Brain").GetValue(lifecycle)).enabled = false;
            enemy.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
            Physics2D.SyncTransforms();
            var health = enemy.GetComponent(GameType("SoulShift.Enemies.EnemyHealth"));
            var before = Health(health);
            Assert.That((bool)controller.GetType().GetMethod("TryAttack").Invoke(controller, null), Is.True, "basic attack fires");
            var dealt = before - Health(health);
            Object.DestroyImmediate(enemy);
            return dealt;
        }

        private static float Health(Component health) => (float)health.GetType().GetProperty("CurrentHealth").GetValue(health);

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
