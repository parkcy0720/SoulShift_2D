using NUnit.Framework;

namespace SoulShift.Skills.Tests
{
    public sealed class HealMushroomPlanTests
    {
        private static HealMushroomPlan NewPlan() => new HealMushroomPlan(20, 30f);

        [Test]
        public void StartRun_PlacesCapacityAndNothingWaits()
        {
            var plan = NewPlan();
            Assert.That(plan.StartRun(), Is.EqualTo(20));
            Assert.That(plan.Live, Is.EqualTo(20));
            Assert.That(plan.Waiting, Is.Zero);
        }

        [Test]
        public void Collected_StartsThirtySecondTimer_AndRespawnsExactlyOne()
        {
            var plan = NewPlan();
            plan.StartRun();
            plan.Collected();
            Assert.That(plan.Live, Is.EqualTo(19));
            Assert.That(plan.Waiting, Is.EqualTo(1));

            Assert.That(plan.Tick(29.9f), Is.Zero, "30초 전에는 다시 놓이지 않는다");
            Assert.That(plan.Tick(0.2f), Is.EqualTo(1));
            Assert.That(plan.Live, Is.EqualTo(20));
            Assert.That(plan.Waiting, Is.Zero);
            Assert.That(plan.Tick(100f), Is.Zero, "더 놓이지 않는다(동시 최대 20)");
        }

        [Test]
        public void EachCollectedMushroomHasItsOwnTimer()
        {
            var plan = NewPlan();
            plan.StartRun();
            plan.Collected();
            plan.Tick(10f);
            plan.Collected(); // 10초 늦게 먹힌 버섯은 10초 늦게 돌아온다.
            Assert.That(plan.Waiting, Is.EqualTo(2));
            Assert.That(plan.Tick(20.1f), Is.EqualTo(1));
            Assert.That(plan.Live, Is.EqualTo(19));
            Assert.That(plan.Tick(10f), Is.EqualTo(1));
            Assert.That(plan.Live, Is.EqualTo(20));
        }

        [Test]
        public void LivePlusWaiting_NeverExceedsCapacity()
        {
            var plan = NewPlan();
            plan.StartRun();
            for (var i = 0; i < 50; i++)
            {
                plan.Collected();
                plan.Tick(3f);
                Assert.That(plan.Live + plan.Waiting, Is.LessThanOrEqualTo(20));
            }
        }

        [Test]
        public void Collected_WithNothingLive_IsIgnored()
        {
            var plan = NewPlan();
            plan.Collected();
            Assert.That(plan.Live, Is.Zero);
            Assert.That(plan.Waiting, Is.Zero);
        }

        [Test]
        public void ZeroOrInvalidTime_NeverAdvancesTimers()
        {
            var plan = NewPlan();
            plan.StartRun();
            plan.Collected();
            Assert.That(plan.Tick(0f), Is.Zero);
            Assert.That(plan.Tick(-5f), Is.Zero);
            Assert.That(plan.Tick(float.NaN), Is.Zero);
            Assert.That(plan.Tick(float.PositiveInfinity), Is.Zero);
            Assert.That(plan.Waiting, Is.EqualTo(1));
            Assert.That(plan.Tick(29.9f), Is.Zero, "정지 중 시간은 세지 않았다");
        }

        [Test]
        public void Defer_ReturnsUnplacedToShortWait_KeepingTotal()
        {
            var plan = NewPlan();
            plan.StartRun();
            plan.Defer(5, 1f);
            Assert.That(plan.Live, Is.EqualTo(15));
            Assert.That(plan.Waiting, Is.EqualTo(5));
            Assert.That(plan.Tick(1.1f), Is.EqualTo(5));
            Assert.That(plan.Live, Is.EqualTo(20));
        }

        [Test]
        public void StartRun_ResetsWaitingTimers_AndClearEmptiesEverything()
        {
            var plan = NewPlan();
            plan.StartRun();
            plan.Collected();
            plan.StartRun();
            Assert.That(plan.Live, Is.EqualTo(20));
            Assert.That(plan.Waiting, Is.Zero, "새 런은 이전 타이머를 지운다");
            plan.Clear();
            Assert.That(plan.Live, Is.Zero);
            Assert.That(plan.Waiting, Is.Zero);
        }
    }
}
