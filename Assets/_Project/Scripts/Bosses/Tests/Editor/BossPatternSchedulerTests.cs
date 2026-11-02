using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossPatternSchedulerTests
    {
        private static BossPatternTiming[] Default => new[]
        {
            new BossPatternTiming(BossPatternKind.Charge, 1f, 1f),
            new BossPatternTiming(BossPatternKind.Radial, 0f, 0f),
            new BossPatternTiming(BossPatternKind.Shockwave, 1f, 0f),
        };

        private static (BossPatternScheduler scheduler, List<string> log) Create(float cooldown = 4f)
        {
            var scheduler = new BossPatternScheduler(cooldown, Default);
            var log = new List<string>();
            scheduler.TelegraphStarted += k => log.Add("T:" + k);
            scheduler.ActiveStarted += k => log.Add("A:" + k);
            scheduler.Finished += k => log.Add("F:" + k);
            return (scheduler, log);
        }

        [Test]
        public void StartsInCooldown_AndFirstPatternWaitsForTheCooldown()
        {
            var (scheduler, log) = Create();

            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Cooldown));
            scheduler.Tick(3.99f);
            Assert.That(log, Is.Empty, "쿨다운 4초 전에는 시작하지 않는다");

            scheduler.Tick(0.02f);
            Assert.That(log, Is.EqualTo(new[] { "T:Charge" }));
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Telegraph));
        }

        [Test]
        public void Charge_TelegraphThenActiveThenCooldown()
        {
            var (scheduler, log) = Create();

            scheduler.Tick(4f);
            scheduler.Tick(0.99f);
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Telegraph), "예고는 1초");
            scheduler.Tick(0.02f);
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Active));
            scheduler.Tick(1f);

            Assert.That(log, Is.EqualTo(new[] { "T:Charge", "A:Charge", "F:Charge" }));
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Cooldown));
        }

        [Test]
        public void PatternsRunInOrderAndRepeat_WithCooldownBetween()
        {
            var (scheduler, log) = Create();

            for (int i = 0; i < 400 && log.Count < 11; i++)
            {
                scheduler.Tick(0.1f);
            }

            Assert.That(log.GetRange(0, 11), Is.EqualTo(new[]
            {
                "T:Charge", "A:Charge", "F:Charge",
                "A:Radial", "F:Radial",
                "T:Shockwave", "A:Shockwave", "F:Shockwave",
                "T:Charge", "A:Charge", "F:Charge",
            }));
        }

        [Test]
        public void CooldownIsMeasuredFromPatternEnd()
        {
            var (scheduler, log) = Create();
            scheduler.Tick(4f + 1f + 1f); // 돌진 끝
            log.Clear();

            scheduler.Tick(3.99f);
            Assert.That(log, Is.Empty);
            scheduler.Tick(0.02f);
            Assert.That(log, Is.EqualTo(new[] { "A:Radial", "F:Radial" }), "예고 없는 패턴은 쿨다운 직후 한 번에 실행");
        }

        [Test]
        public void LargeDelta_CarriesLeftoverTimeThroughPhases()
        {
            var (scheduler, log) = Create();

            scheduler.Tick(4f + 1f + 0.5f);

            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Active));
            Assert.That(scheduler.Remaining, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(log, Is.EqualTo(new[] { "T:Charge", "A:Charge" }));
        }

        [Test]
        public void ZeroOrNegativeDelta_DoesNothing()
        {
            var (scheduler, log) = Create();

            scheduler.Tick(0f);
            scheduler.Tick(-1f);

            Assert.That(scheduler.Remaining, Is.EqualTo(4f));
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void EndActive_FinishesEarly_AndIgnoresOtherPhases()
        {
            var (scheduler, log) = Create();
            scheduler.EndActive();
            Assert.That(log, Is.Empty, "쿨다운 중에는 무시");

            scheduler.Tick(4f + 1f + 0.1f);
            scheduler.EndActive();

            Assert.That(log, Is.EqualTo(new[] { "T:Charge", "A:Charge", "F:Charge" }));
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Cooldown));
            Assert.That(scheduler.Remaining, Is.EqualTo(4f), "일찍 끝나도 쿨다운은 처음부터");
        }

        [Test]
        public void Reset_ReturnsToFullCooldownAndFirstPattern_WithoutEvents()
        {
            var (scheduler, log) = Create();
            scheduler.Tick(4f + 0.5f);
            log.Clear();

            scheduler.Reset();

            Assert.That(log, Is.Empty);
            Assert.That(scheduler.Phase, Is.EqualTo(BossPatternPhase.Cooldown));
            Assert.That(scheduler.Remaining, Is.EqualTo(4f));
            scheduler.Tick(4f);
            Assert.That(log, Is.EqualTo(new[] { "T:Charge" }));
        }

        [Test]
        public void EmptyPatterns_Throw()
        {
            Assert.Throws<System.ArgumentException>(() => new BossPatternScheduler(4f, new BossPatternTiming[0]));
        }
    }
}
