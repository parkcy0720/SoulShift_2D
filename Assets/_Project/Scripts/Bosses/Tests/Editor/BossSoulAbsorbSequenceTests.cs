using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>영혼 흡수(#359) 단계·틱 간격·취소 순수 로직.</summary>
    public sealed class BossSoulAbsorbSequenceTests
    {
        private static BossSoulAbsorbSequence Make(out List<string> log, float absorb = 3f, float interval = 0.5f, float recover = 0.4f)
        {
            var sequence = new BossSoulAbsorbSequence(absorb, interval, recover);
            var events = new List<string>();
            sequence.AbsorbStarted += () => events.Add("start");
            sequence.DamageTick += n => events.Add("tick" + n);
            sequence.AbsorbEnded += () => events.Add("end");
            sequence.Completed += () => events.Add("done");
            log = events;
            return sequence;
        }

        [Test]
        public void New_IsIdle_AndTotalIsAbsorbPlusRecover()
        {
            var sequence = Make(out _);
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Idle));
            Assert.That(sequence.TotalSeconds, Is.EqualTo(3.4f).Within(0.0001f));
            Assert.That(sequence.PlannedTicks, Is.EqualTo(6));
        }

        [Test]
        public void Begin_StartsAbsorbWithoutTick()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Absorb));
            Assert.That(log, Is.EqualTo(new[] { "start" }));
        }

        [Test]
        public void Tick_FirstDamageTickIsAfterOneInterval_NotBefore()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            sequence.Tick(0.49f);
            Assert.That(sequence.TicksFired, Is.Zero);
            sequence.Tick(0.02f);
            Assert.That(sequence.TicksFired, Is.EqualTo(1));
            Assert.That(log, Is.EqualTo(new[] { "start", "tick1" }));
        }

        [Test]
        public void Tick_FullRun_FiresPlannedTicksOnceEach_ThenEndsThenCompletesOnce()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            for (int i = 0; i < 400; i++)
            {
                sequence.Tick(0.01f);
            }

            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Done));
            Assert.That(log, Is.EqualTo(new[] { "start", "tick1", "tick2", "tick3", "tick4", "tick5", "tick6", "end", "done" }));
        }

        [Test]
        public void Tick_HugeDelta_DoesNotSkipOrDuplicateTicks()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            sequence.Tick(100f);
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Done));
            Assert.That(sequence.TicksFired, Is.EqualTo(6), "흡수 시간 ÷ 간격만큼만 틱");
            Assert.That(log[log.Count - 1], Is.EqualTo("done"));
            Assert.That(log.FindAll(e => e == "done").Count, Is.EqualTo(1));
        }

        [Test]
        public void Tick_ZeroOrNegativeDelta_DoesNothing()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            sequence.Tick(0f);
            sequence.Tick(-1f);
            Assert.That(log, Is.EqualTo(new[] { "start" }));
        }

        [Test]
        public void Tick_WithZeroRecover_CompletesRightAfterAbsorb()
        {
            var sequence = Make(out var log, 1f, 0.5f, 0f);
            sequence.Begin();
            sequence.Tick(1f);
            Assert.That(log, Is.EqualTo(new[] { "start", "tick1", "tick2", "end", "done" }));
        }

        [Test]
        public void IntervalLongerThanAbsorb_NoTicks_StillCompletes()
        {
            var sequence = Make(out var log, 1f, 5f, 0.2f);
            sequence.Begin();
            sequence.Tick(5f);
            Assert.That(log, Is.EqualTo(new[] { "start", "end", "done" }));
            Assert.That(sequence.PlannedTicks, Is.Zero);
        }

        [Test]
        public void EndAbsorb_EarlyMovesToRecover_NoMoreTicks()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            sequence.Tick(0.6f);
            sequence.EndAbsorb();
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Recover));
            sequence.Tick(5f);
            Assert.That(log, Is.EqualTo(new[] { "start", "tick1", "end", "done" }));
        }

        [Test]
        public void EndAbsorb_WhenNotAbsorbing_IsIgnored()
        {
            var sequence = Make(out var log);
            sequence.EndAbsorb();
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void Cancel_ResetsWithoutEvents_AndStopsFurtherTicks()
        {
            var sequence = Make(out var log);
            sequence.Begin();
            sequence.Tick(0.6f);
            sequence.Cancel();
            sequence.Tick(10f);
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Idle));
            Assert.That(sequence.TicksFired, Is.Zero);
            Assert.That(log, Is.EqualTo(new[] { "start", "tick1" }), "취소 뒤에는 이벤트가 없다");
        }

        [Test]
        public void Cancel_InsideTickHandler_StopsSequenceImmediately()
        {
            var sequence = new BossSoulAbsorbSequence(3f, 0.5f, 0.4f);
            int ticks = 0;
            int completed = 0;
            sequence.DamageTick += _ => { ticks++; sequence.Cancel(); };
            sequence.Completed += () => completed++;
            sequence.Begin();
            sequence.Tick(10f);
            Assert.That(ticks, Is.EqualTo(1));
            Assert.That(completed, Is.Zero);
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Idle));
        }

        [Test]
        public void Begin_Again_RestartsFromZero()
        {
            var sequence = Make(out _);
            sequence.Begin();
            sequence.Tick(0.6f);
            sequence.Begin();
            Assert.That(sequence.TicksFired, Is.Zero);
            sequence.Tick(0.49f);
            Assert.That(sequence.TicksFired, Is.Zero, "틱 누적도 처음부터");
        }

        [Test]
        public void Constructor_ClampsNonPositiveValues()
        {
            var sequence = new BossSoulAbsorbSequence(0f, 0f, -1f);
            sequence.Begin();
            sequence.Tick(1f);
            Assert.That(sequence.Step, Is.EqualTo(BossAbsorbStep.Done));
        }
    }
}
