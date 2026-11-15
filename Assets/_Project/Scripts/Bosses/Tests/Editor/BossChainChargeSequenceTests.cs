using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossChainChargeSequenceTests
    {
        private static (BossChainChargeSequence sequence, List<string> log) Create(int count = 3, float retelegraph = 0.5f, float dash = 0.6f)
        {
            var sequence = new BossChainChargeSequence(count, retelegraph, dash);
            var log = new List<string>();
            sequence.TelegraphStarted += i => log.Add("T" + i);
            sequence.DashStarted += i => log.Add("D" + i);
            sequence.DashEnded += i => log.Add("E" + i);
            sequence.Completed += () => log.Add("C");
            return (sequence, log);
        }

        [Test]
        public void Begin_StartsFirstDashImmediately_WithoutTelegraph()
        {
            var (sequence, log) = Create();

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Idle));
            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Dash));
            Assert.That(sequence.DashIndex, Is.EqualTo(0));
            Assert.That(log, Is.EqualTo(new[] { "D0" }), "첫 예고는 스케줄러가 맡으므로 시퀀스는 바로 첫 돌진이다");
        }

        [Test]
        public void RunsDashTelegraphDash_ForTheGivenCount_ThenCompletesOnce()
        {
            var (sequence, log) = Create(3);
            sequence.Begin();

            for (int i = 0; i < 100 && sequence.Step != BossChainStep.Done; i++)
            {
                sequence.Tick(0.1f);
            }

            Assert.That(log, Is.EqualTo(new[] { "D0", "E0", "T1", "D1", "E1", "T2", "D2", "E2", "C" }));
            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Done));

            sequence.Tick(5f);
            Assert.That(log.Count, Is.EqualTo(9), "끝난 뒤에는 아무 일도 일어나지 않는다");
        }

        [Test]
        public void Timing_DashLastsDashSeconds_AndTelegraphLastsRetelegraphSeconds()
        {
            var (sequence, log) = Create(2, 0.5f, 0.6f);
            sequence.Begin();

            sequence.Tick(0.59f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Dash));
            sequence.Tick(0.02f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Telegraph));
            Assert.That(sequence.DashIndex, Is.EqualTo(1), "예고는 다음 돌진의 번호로 표시한다");

            sequence.Tick(0.48f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Telegraph));
            sequence.Tick(0.03f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Dash));
            Assert.That(log, Is.EqualTo(new[] { "D0", "E0", "T1", "D1" }));
        }

        [Test]
        public void TotalSeconds_IsDashesPlusRetelegraphs()
        {
            Assert.That(new BossChainChargeSequence(3, 0.5f, 0.6f).TotalSeconds, Is.EqualTo(3 * 0.6f + 2 * 0.5f).Within(0.0001f));
            Assert.That(new BossChainChargeSequence(2, 1f, 1f).TotalSeconds, Is.EqualTo(3f).Within(0.0001f));
        }

        [Test]
        public void LargeDelta_CarriesLeftoverTimeThroughSteps()
        {
            var (sequence, log) = Create(3, 0.5f, 0.6f);
            sequence.Begin();

            sequence.Tick(0.6f + 0.5f + 0.3f);

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Dash));
            Assert.That(sequence.DashIndex, Is.EqualTo(1));
            Assert.That(log, Is.EqualTo(new[] { "D0", "E0", "T1", "D1" }));
        }

        [Test]
        public void EndDash_FinishesCurrentDashEarly_AndMovesToNextTelegraph()
        {
            var (sequence, log) = Create(3);
            sequence.Begin();

            sequence.Tick(0.1f);
            sequence.EndDash();

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Telegraph));
            Assert.That(log, Is.EqualTo(new[] { "D0", "E0", "T1" }));
        }

        [Test]
        public void EndDash_OnLastDash_Completes_AndIsIgnoredOutsideDash()
        {
            var (sequence, log) = Create(2);
            sequence.EndDash();
            Assert.That(log, Is.Empty, "시작 전에는 무시");

            sequence.Begin();
            sequence.EndDash(); // 돌진 0 끝 → 예고
            sequence.EndDash(); // 예고 중에는 무시
            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Telegraph));

            sequence.Tick(0.5f); // 돌진 1 시작
            sequence.EndDash();

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Done));
            Assert.That(log, Is.EqualTo(new[] { "D0", "E0", "T1", "D1", "E1", "C" }));
        }

        [Test]
        public void Cancel_ReturnsToIdleWithoutEvents_AndTickDoesNothing()
        {
            var (sequence, log) = Create(3);
            sequence.Begin();
            sequence.Tick(0.7f);
            log.Clear();

            sequence.Cancel();
            sequence.Tick(10f);

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Idle));
            Assert.That(sequence.DashIndex, Is.EqualTo(0));
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void Begin_AfterCancel_RestartsFromFirstDash()
        {
            var (sequence, log) = Create(3);
            sequence.Begin();
            sequence.Tick(0.7f);
            sequence.Cancel();
            log.Clear();

            sequence.Begin();

            Assert.That(sequence.DashIndex, Is.EqualTo(0));
            Assert.That(log, Is.EqualTo(new[] { "D0" }));
        }

        [Test]
        public void CancelInsideDashEnded_StopsTheSequence_WithoutStartingTelegraph()
        {
            var sequence = new BossChainChargeSequence(3, 0.5f, 0.6f);
            var telegraphs = 0;
            sequence.DashEnded += _ => sequence.Cancel();
            sequence.TelegraphStarted += _ => telegraphs++;
            sequence.Begin();

            sequence.EndDash();

            Assert.That(sequence.Step, Is.EqualTo(BossChainStep.Idle));
            Assert.That(telegraphs, Is.Zero);
        }

        [Test]
        public void Count_IsClampedToSupportedRange()
        {
            Assert.That(new BossChainChargeSequence(0, 0.5f, 0.6f).Count, Is.EqualTo(BossChainChargeSequence.MinCount));
            Assert.That(new BossChainChargeSequence(99, 0.5f, 0.6f).Count, Is.EqualTo(BossChainChargeSequence.MaxCount));
        }

        [Test]
        public void SingleCount_HasNoTelegraphBetweenDashes()
        {
            var (sequence, log) = Create(1);
            sequence.Begin();
            sequence.Tick(1f);

            Assert.That(log, Is.EqualTo(new[] { "D0", "E0", "C" }));
        }
    }
}
