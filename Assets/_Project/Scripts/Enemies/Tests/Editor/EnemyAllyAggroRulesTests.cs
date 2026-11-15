using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>비아군 적이 플레이어 대신 아군을 노릴지 정하는 순수 규칙(#365, 제안, 팀 합의 대기).</summary>
    public sealed class EnemyAllyAggroRulesTests
    {
        [Test]
        public void PrefersAlly_WhenAllyIsStrictlyCloserThanPlayer()
        {
            Assert.That(EnemyAllyRules.PrefersAlly(Vector2.zero, new Vector2(1f, 0f), true, new Vector2(3f, 0f)), Is.True);
        }

        [Test]
        public void KeepsPlayer_WhenPlayerIsCloserOrSameDistance()
        {
            Assert.That(EnemyAllyRules.PrefersAlly(Vector2.zero, new Vector2(3f, 0f), true, new Vector2(1f, 0f)), Is.False);
            Assert.That(EnemyAllyRules.PrefersAlly(Vector2.zero, new Vector2(0f, 2f), true, new Vector2(2f, 0f)), Is.False);
        }

        [Test]
        public void PrefersAlly_WhenNoPlayerExists()
        {
            Assert.That(EnemyAllyRules.PrefersAlly(Vector2.zero, new Vector2(9f, 9f), false, Vector2.zero), Is.True);
        }
    }
}
