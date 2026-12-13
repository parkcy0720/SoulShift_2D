#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// #564 보스 기본값: HP 1,000·2,000·3,000, 감찰관 이동 속도 1.8(집행관 1.5·사냥꾼 2.0 유지),
    /// 스킬 사용 간격(패턴이 끝난 뒤 대기) 2초, 세 보스 환경 공격 주기 3초(AD-Q34)를 실제 에셋·프리팹으로 확인한다.
    /// </summary>
    public sealed class BossDefaultValuesTests
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/Bosses/";
        private const string DataFolder = "Assets/_Project/Data/";

        [TestCase("Enemy_BossMid1", 1000f, 1.5f)]
        [TestCase("Enemy_BossMid2", 2000f, 1.8f)]
        [TestCase("Enemy_BossFinal", 3000f, 2f)]
        public void EnemyDefinitions_HaveNewHpAndMoveSpeed(string name, float hp, float speed)
        {
            var enemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{DataFolder}Enemies/{name}.asset");
            Assert.That(enemy, Is.Not.Null, name);
            Assert.That(enemy.MaxHealth, Is.EqualTo(hp), name + " HP");
            Assert.That(enemy.MoveSpeed, Is.EqualTo(speed), name + " 이동 속도");
        }

        [TestCase("Boss_Mid1")]
        [TestCase("Boss_Mid2")]
        [TestCase("Boss_Final")]
        public void PatternController_WaitsTwoSecondsAfterPatternEnds(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}{prefabName}.prefab");
            Assert.That(prefab, Is.Not.Null, prefabName);
            var controller = prefab.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossPatternController");
            Assert.That(controller, Is.Not.Null, prefabName + " BossPatternController");
            var cooldown = new SerializedObject(controller).FindProperty("cooldownSeconds");
            Assert.That(cooldown, Is.Not.Null);
            Assert.That(cooldown.floatValue, Is.EqualTo(2f), prefabName + " 스킬 사용 간격(초)");
        }

        [Test]
        public void Scheduler_CountsCooldownFromPatternEnd()
        {
            // "이전 스킬 동작이 끝난 뒤 2초 대기": 쿨다운은 Finish 시점부터 센다.
            var scheduler = new BossPatternScheduler(2f, new[] { new BossPatternTiming(BossPatternKind.Charge, 0f, 1f) });
            scheduler.Tick(2f);
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Active));
            scheduler.Tick(1f);
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Cooldown));
            Assert.That(scheduler.Remaining, Is.EqualTo(2f).Within(0.0001f), "패턴이 끝난 직후 남은 대기 시간은 2초");
            scheduler.Tick(1.9f);
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Cooldown));
            scheduler.Tick(0.2f);
            Assert.That(scheduler.Phase, Is.Not.EqualTo(BossPatternPhase.Cooldown));
        }

        [TestCase("BossHazard_Mid1", BossHazardKind.Circle)]
        [TestCase("BossHazard_Mid2", BossHazardKind.Band)]
        [TestCase("BossHazard_Final", BossHazardKind.Rift)]
        public void HazardSettings_UseThreeSecondInterval(string name, BossHazardKind kind)
        {
            var settings = AssetDatabase.LoadAssetAtPath<BossHazardSettings>($"{DataFolder}Bosses/{name}.asset");
            Assert.That(settings, Is.Not.Null, name);
            Assert.That(settings.Kind, Is.EqualTo(kind));
            Assert.That(settings.IntervalSeconds, Is.EqualTo(3f), name + " 환경 공격 주기(초)");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void HazardProposalDefaults_UseThreeSecondInterval(int spawnIndex)
        {
            var settings = ScriptableObject.CreateInstance<BossHazardSettings>();
            try
            {
                settings.ConfigureProposal(spawnIndex);
                Assert.That(settings.IntervalSeconds, Is.EqualTo(3f));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
#endif
