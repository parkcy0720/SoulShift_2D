using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossSpiralBarrageSequenceTests
    {
        private static (BossSpiralBarrageSequence sequence, List<string> log) Create(int volleys = 4, float interval = 0.1f, float end = 0.3f)
        {
            var sequence = new BossSpiralBarrageSequence(volleys, interval, end);
            var log = new List<string>();
            sequence.VolleyFired += i => log.Add("V" + i);
            sequence.Completed += () => log.Add("C");
            return (sequence, log);
        }

        [Test]
        public void Begin_FiresFirstVolleyImmediately()
        {
            var (sequence, log) = Create();

            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Idle));
            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Firing));
            Assert.That(sequence.VolleysFired, Is.EqualTo(1));
            Assert.That(log, Is.EqualTo(new[] { "V0" }), "첫 예고는 스케줄러가 맡으므로 시퀀스는 바로 첫 발사다");
        }

        [Test]
        public void Tick_FiresOneVolleyPerInterval()
        {
            var (sequence, log) = Create(interval: 0.1f);
            sequence.Begin();

            sequence.Tick(0.05f);
            Assert.That(log, Is.EqualTo(new[] { "V0" }));
            sequence.Tick(0.05f);
            Assert.That(log, Is.EqualTo(new[] { "V0", "V1" }));
            sequence.Tick(0.1f);
            Assert.That(log, Is.EqualTo(new[] { "V0", "V1", "V2" }));
        }

        [Test]
        public void LastVolley_MovesToEnding_ThenCompletesOnce()
        {
            var (sequence, log) = Create(volleys: 3, interval: 0.1f, end: 0.3f);
            sequence.Begin();

            sequence.Tick(0.2f);
            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Ending), "마지막 발사 뒤 곧바로 마무리");
            Assert.That(log, Is.EqualTo(new[] { "V0", "V1", "V2" }));

            sequence.Tick(0.29f);
            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Ending));
            sequence.Tick(0.02f);
            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Done));
            Assert.That(log, Is.EqualTo(new[] { "V0", "V1", "V2", "C" }));

            sequence.Tick(5f);
            Assert.That(log.FindAll(e => e == "C").Count, Is.EqualTo(1), "완료는 한 번만");
            Assert.That(sequence.VolleysFired, Is.EqualTo(3), "더 쏘지 않는다");
        }

        [Test]
        public void TotalSeconds_IsIntervalTimesGapsPlusEnd()
        {
            var (sequence, _) = Create(volleys: 24, interval: 0.12f, end: 0.4f);
            Assert.That(sequence.TotalSeconds, Is.EqualTo(0.12f * 23 + 0.4f).Within(0.0001f));
        }

        [Test]
        public void LargeDelta_FiresEveryRemainingVolley_InOrder_AndCompletes()
        {
            var (sequence, log) = Create(volleys: 4, interval: 0.1f, end: 0.3f);
            sequence.Begin();

            sequence.Tick(10f);

            Assert.That(log, Is.EqualTo(new[] { "V0", "V1", "V2", "V3", "C" }));
        }

        [Test]
        public void Cancel_StopsEverything_WithoutEvents()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Tick(0.15f);

            sequence.Cancel();
            sequence.Tick(10f);

            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Idle));
            Assert.That(sequence.VolleysFired, Is.Zero);
            Assert.That(log, Is.EqualTo(new[] { "V0", "V1" }), "취소 뒤에는 발사도 완료도 없다");
        }

        [Test]
        public void Cancel_InsideVolleyHandler_DoesNotEnterEnding()
        {
            var sequence = new BossSpiralBarrageSequence(1, 0.1f, 0.3f);
            sequence.VolleyFired += _ => sequence.Cancel();

            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossSpiralStep.Idle));
        }

        [Test]
        public void Begin_WhileRunning_RestartsFromTheFirstVolley()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Tick(0.25f);

            sequence.Begin();

            Assert.That(sequence.VolleysFired, Is.EqualTo(1));
            Assert.That(log[log.Count - 1], Is.EqualTo("V0"));
        }

        [Test]
        public void Tick_WhileIdleOrZeroDelta_DoesNothing()
        {
            var (sequence, log) = Create();

            sequence.Tick(1f);
            Assert.That(log, Is.Empty);

            sequence.Begin();
            sequence.Tick(0f);
            Assert.That(log, Is.EqualTo(new[] { "V0" }));
        }

        [Test]
        public void Constructor_ClampsInvalidValues()
        {
            var sequence = new BossSpiralBarrageSequence(0, 0f, 0f);

            Assert.That(sequence.VolleyCount, Is.EqualTo(BossSpiralBarrageSequence.MinVolleys));
            Assert.That(sequence.TotalSeconds, Is.GreaterThan(0f));
            Assert.That(new BossSpiralBarrageSequence(9999, 0.1f, 0.1f).VolleyCount, Is.EqualTo(BossSpiralBarrageSequence.MaxVolleys));
        }
    }
}
