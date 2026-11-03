using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 코인 보상 계산. HP는 계산하지 않는다: 보상량을 PlayerStateController.Heal에 그대로 넘기고 최대 HP 자르기는 Heal 한 곳에서 한다.
    /// </summary>
    public sealed class BossRewardMathTests
    {
        [TestCase(50, 50)]
        [TestCase(100, 100)]
        [TestCase(0, 0)]
        [TestCase(-5, 0)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void CoinAmount_PositiveOnly(int reward, int expected) => Assert.AreEqual(expected, BossRewardMath.CoinAmount(reward));
    }
}
