using System;
using NUnit.Framework;

namespace SoulShift.Player.Tests
{
    /// <summary>#685 시간 종료 사망 정책. 부활권 소비는 미정이라 임시로 소비하지 않는다(PR 질문).</summary>
    public sealed class PlayerTimeOverPolicyTests
    {
        private static readonly Type Policy = Type.GetType("SoulShift.Player.PlayerTimeOverPolicy, Assembly-CSharp", true);

        [Test]
        public void TimeOverDoesNotSpendRevivalTicketByDefault()
        {
            Assert.That((bool)Policy.GetMethod("ShouldConsumeRevivalTicket").Invoke(null, new object[] { 3 }), Is.False);
            Assert.That((bool)Policy.GetMethod("ShouldConsumeRevivalTicket").Invoke(null, new object[] { 0 }), Is.False);
        }

        [Test]
        public void SfxIdsAreFixedForBossToCall()
        {
            var death = Type.GetType("SoulShift.Player.PlayerTimeOverDeath, Assembly-CSharp", true);
            Assert.That(death.GetField("JumpSfxId").GetRawConstantValue(), Is.EqualTo("boss.timeover_jump"));
            Assert.That(death.GetField("SlamSfxId").GetRawConstantValue(), Is.EqualTo("boss.timeover_slam"));
        }
    }
}
