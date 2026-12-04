using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Enemies.Tests
{
    /// <summary>#678: 엘리트 종류·스킬 ID·쿨타임 규칙과 사망 이벤트 발행 규칙.</summary>
    public sealed class EliteEnemyRulesTests
    {
        [TestCase("enemy.warrior", EliteEnemyKind.Knight, "knight.sword_wave")]
        [TestCase("enemy.mage", EliteEnemyKind.Mage, "mage.wandering_embers")]
        [TestCase("enemy.assassin", EliteEnemyKind.Assassin, "assassin.fan_daggers")]
        [TestCase("enemy.golem", EliteEnemyKind.Golem, "golem.boulder_throw")]
        [TestCase("enemy.mob.shadow-a", EliteEnemyKind.Other, null)]
        [TestCase("boss.mid1", EliteEnemyKind.Other, null)]
        [TestCase("", EliteEnemyKind.Other, null)]
        [TestCase(null, EliteEnemyKind.Other, null)]
        public void KindAndSkill_ByDefinitionId(string enemyId, EliteEnemyKind kind, string skillId)
        {
            Assert.That(EliteEnemyRules.KindOf(enemyId), Is.EqualTo(kind));
            Assert.That(EliteEnemyRules.SkillIdOf(kind), Is.EqualTo(skillId));
        }

        [Test]
        public void DefaultCooldown_IsTwoPointFiveSeconds()
        {
            Assert.That(EliteEnemyRules.DefaultSkillCooldown, Is.EqualTo(2.5f));
        }

        [TestCase(2.5f, true)]
        [TestCase(0.1f, true)]
        [TestCase(0f, false)]
        [TestCase(-1f, false)]
        [TestCase(float.NaN, false)]
        [TestCase(float.PositiveInfinity, false)]
        public void CooldownValidity(float seconds, bool valid)
        {
            Assert.That(EliteEnemyRules.IsValidCooldown(seconds), Is.EqualTo(valid));
        }

        [Test]
        public void RaiseDied_WithoutSubscribers_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => EliteEnemyEvents.RaiseDied(new EliteEnemyDeathInfo(Vector2.one, EliteEnemyKind.Golem, "enemy.golem", true)));
        }

        [Test]
        public void RaiseDied_DeliversValues_AndThrowingSubscriberDoesNotBlockOthers()
        {
            EliteEnemyDeathInfo received = default;
            int calls = 0;
            System.Action<EliteEnemyDeathInfo> bad = _ => throw new System.InvalidOperationException("시험용");
            System.Action<EliteEnemyDeathInfo> good = info => { received = info; calls++; };
            EliteEnemyEvents.Died += bad;
            EliteEnemyEvents.Died += good;
            try
            {
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: 시험용");
                EliteEnemyEvents.RaiseDied(new EliteEnemyDeathInfo(new Vector2(3f, -4f), EliteEnemyKind.Mage, "enemy.mage", true));
            }
            finally
            {
                EliteEnemyEvents.Died -= bad;
                EliteEnemyEvents.Died -= good;
            }

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(received.Position, Is.EqualTo(new Vector2(3f, -4f)));
            Assert.That(received.Kind, Is.EqualTo(EliteEnemyKind.Mage));
            Assert.That(received.EnemyId, Is.EqualTo("enemy.mage"));
            Assert.That(received.IsElite, Is.True);
        }
    }
}
