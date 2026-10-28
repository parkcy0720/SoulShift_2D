using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossDefinitionTests
    {
        private const string BossFolder = "Assets/_Project/Data/Bosses/";
        private const string EnemyFolder = "Assets/_Project/Data/Enemies/";

        private static BossDefinition LoadBoss(string name) => AssetDatabase.LoadAssetAtPath<BossDefinition>($"{BossFolder}{name}.asset");

        [TestCase("Boss_Mid1", 0, false, 300f, 15f, 1.5f, 1.5f, 1.5f, 50, 30, 2f)]
        [TestCase("Boss_Mid2", 1, false, 500f, 30f, 1.8f, 2f, 1.2f, 100, 50, 2f)]
        [TestCase("Boss_Final", 2, true, 1000f, 50f, 2f, 2.5f, 1f, 0, 0, 3f)]
        public void Assets_HaveTemporaryValues(string name, int index, bool isFinal, float hp, float damage,
            float speed, float range, float interval, int coin, int rewardHp, float scale)
        {
            var boss = LoadBoss(name);
            Assert.IsNotNull(boss, name);
            Assert.IsTrue(boss.IsValid);
            Assert.AreEqual(index, boss.SpawnIndex);
            Assert.AreEqual(isFinal, boss.IsFinal);
            Assert.AreEqual(coin, boss.RewardCoin);
            Assert.AreEqual(rewardHp, boss.RewardHp);
            Assert.AreEqual(scale, boss.SizeScale);

            var enemy = boss.Enemy;
            Assert.AreEqual(hp, enemy.MaxHealth);
            Assert.AreEqual(damage, enemy.AttackDamage);
            Assert.AreEqual(speed, enemy.MoveSpeed);
            Assert.AreEqual(range, enemy.AttackRange);
            Assert.AreEqual(interval, enemy.AttackInterval);
            Assert.IsTrue(enemy.AlwaysChase);
            Assert.IsFalse(enemy.LeavesPossessableCorpse);
        }

        [Test]
        public void Assets_HaveUniqueIndexesAndOneFinal()
        {
            var bosses = new[] { LoadBoss("Boss_Mid1"), LoadBoss("Boss_Mid2"), LoadBoss("Boss_Final") };
            var indexes = new HashSet<int>();
            var finals = 0;
            foreach (var boss in bosses)
            {
                Assert.IsTrue(indexes.Add(boss.SpawnIndex), "등장 인덱스가 겹친다.");
                if (boss.IsFinal) finals++;
            }

            Assert.AreEqual(1, finals);
            Assert.IsTrue(LoadBoss("Boss_Final").IsFinal);
        }

        [Test]
        public void Assets_DoNotChangeWarriorDefinition()
        {
            var warrior = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{EnemyFolder}Enemy_Warrior.asset");
            Assert.IsTrue(warrior.LeavesPossessableCorpse);
            Assert.AreEqual(100f, warrior.MaxHealth);
        }

        [Test]
        public void IsValid_RejectsMissingEnemyAndPossessableCorpse()
        {
            var boss = ScriptableObject.CreateInstance<BossDefinition>();
            var enemy = ScriptableObject.CreateInstance<EnemyDefinition>(); // 기본값은 시체를 남긴다.
            try
            {
                Assert.IsFalse(boss.IsValid, "EnemyDefinition이 없으면 무효여야 한다.");

                var so = new SerializedObject(boss);
                so.FindProperty("enemy").objectReferenceValue = enemy;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsFalse(boss.IsValid, "시체를 남기는 정의는 보스로 쓸 수 없다.");

                var enemySo = new SerializedObject(enemy);
                enemySo.FindProperty("leavesPossessableCorpse").boolValue = false;
                enemySo.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsTrue(boss.IsValid);
            }
            finally
            {
                Object.DestroyImmediate(boss);
                Object.DestroyImmediate(enemy);
            }
        }
    }
}
