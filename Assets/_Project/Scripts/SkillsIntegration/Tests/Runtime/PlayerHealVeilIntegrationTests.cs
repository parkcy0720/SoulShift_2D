#if UNITY_EDITOR
using System;
using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // #294 회복 장막을 실제 PlayerStateController.Heal에 연결한다. A HP 규칙(상한·영혼·정지)은 A 코드가 판단한다.
    public sealed class PlayerHealVeilIntegrationTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageHealVeil.asset";
        private GameObject owner, flowObject;
        private Component flow, player;
        private ScriptableObject body;
        private AutoSkillSource source;
        private SkillInventory inventory;
        private MageHealVeilSkill veil;

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("HealVeilFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("HealVeilPlayer");
            LogAssert.Expect(LogType.Error, "HealVeilPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            source = (AutoSkillSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow });
            player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            inventory = owner.AddComponent<SkillInventory>();
            veil = owner.AddComponent<MageHealVeilSkill>();
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            veil.Configure(inventory, source, definition);
            Assert.That(inventory.TryStore(definition, 1, out _), Is.True);
            body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            Call(flow, "StartGame");
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(flowObject);
            Object.DestroyImmediate(body);
            Time.timeScale = 1f;
        }

        [Test] public void DamagedBodyHealsThroughRealHealAndStopsAtMaxHp()
        {
            Assert.That((bool)Call(player, "EnterBody", body), Is.True);
            var max = Hp("MaxHp");
            Assert.That((bool)Call(player, "TakeDamage", 5f), Is.True);
            veil.Step(15f);
            veil.Step(1f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(max - 3f).Within(.0001));
            veil.Step(1f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(max - 1f).Within(.0001));
            veil.Step(1f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(max).Within(.0001), "A Heal caps at max HP");
            Assert.That(veil.HasActiveVeil, Is.True, "full HP rejects the heal but keeps the veil");
            veil.Step(1f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(max).Within(.0001));
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void SoulKeepsVeilWithoutHealingAndNewBodyHealsForTheRemainder()
        {
            veil.Step(15f);
            Assert.That(source.CanSimulate, Is.True, "soul is a valid casting form");
            Assert.That(veil.HasActiveVeil, Is.True);
            veil.Step(1f);
            Assert.That(veil.HasActiveVeil, Is.True);
            Assert.That((bool)Call(player, "EnterBody", body), Is.True);
            var max = Hp("MaxHp");
            Assert.That((bool)Call(player, "TakeDamage", 10f), Is.True);
            veil.Step(1f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(max - 8f).Within(.0001));
        }

        [Test] public void CommonPauseFreezesVeilAndNewRunClearsIt()
        {
            Assert.That((bool)Call(player, "EnterBody", body), Is.True);
            Assert.That((bool)Call(player, "TakeDamage", 10f), Is.True);
            var hp = Hp("CurrentHp");
            veil.Step(15f);
            Call(flow, "Pause");
            veil.Step(5f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(hp).Within(.0001));
            Assert.That(veil.VeilRemaining, Is.EqualTo(4f).Within(.0001));
            Call(flow, "Resume");
            veil.Step(1f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(hp + 2f).Within(.0001));
            Call(flow, "GameOver");
            Call(flow, "StartGame");
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void DisablingTheSkillComponentClearsTheVeil()
        {
            veil.Step(15f);
            Assert.That(veil.HasActiveVeil, Is.True);
            veil.enabled = false;
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void PlayerOnlySetCarriesTheHealVeilAndSharedEnemyPrefabDoesNot()
        {
            const string root = "Assets/_Project/Scripts/Skills/Automatic/Characters/";
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(root + "Mage/MageAutomaticSkills.prefab")
                .GetComponentInChildren<MageHealVeilSkill>(true), Is.Null, "enemies reuse the body prefab");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "PlayerAutomaticSkills.prefab");
            Assert.That(prefab.GetComponentsInChildren<MageHealVeilSkill>(true).Length, Is.EqualTo(1));
            var skill = prefab.transform.Find("PlayerOnlySkills").GetComponent<MageHealVeilSkill>();
            Assert.That(skill, Is.Not.Null);
            Assert.That(skill.ConfiguredDefinition, Is.SameAs(AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath)));
            Assert.That(new SerializedObject(skill).FindProperty("veilSprite").objectReferenceValue, Is.Not.Null);
        }

        private float Hp(string property) => (float)player.GetType().GetProperty(property).GetValue(player);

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
