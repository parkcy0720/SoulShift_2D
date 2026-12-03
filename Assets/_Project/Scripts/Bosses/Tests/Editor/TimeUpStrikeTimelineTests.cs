using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class TimeUpStrikeTimelineTests
    {
        private static (TimeUpStrikeTimeline timeline, List<string> log) Create(float telegraph = 1f, float windup = 0.5f, float recover = 0.25f)
        {
            var timeline = new TimeUpStrikeTimeline(telegraph, windup, recover);
            var log = new List<string>();
            timeline.StepStarted += step => log.Add("S:" + step);
            timeline.Warped += () => log.Add("Warped");
            timeline.Struck += () => log.Add("Struck");
            timeline.Completed += () => log.Add("Completed");
            return (timeline, log);
        }

        [Test]
        public void Idle_UntilBegin_AndTickDoesNothing()
        {
            var (timeline, log) = Create();
            timeline.Tick(10f);

            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Idle));
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void Begin_StartsTelegraph()
        {
            var (timeline, log) = Create();
            timeline.Begin();

            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Telegraph));
            Assert.That(log, Is.EqualTo(new[] { "S:Telegraph" }));
        }

        [Test]
        public void FullRun_FiresWarpedStruckCompletedInOrder_ExactlyOnce()
        {
            var (timeline, log) = Create();
            timeline.Begin();
            timeline.Tick(1f);
            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Windup));
            timeline.Tick(0.5f);
            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Recover));
            timeline.Tick(0.25f);
            timeline.Tick(5f);

            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Done));
            Assert.That(log, Is.EqualTo(new[]
            {
                "S:Telegraph", "Warped", "S:Windup", "Struck", "S:Recover", "S:Done", "Completed",
            }));
        }

        [Test]
        public void SingleLargeTick_RunsEveryStageInOrder()
        {
            var (timeline, log) = Create();
            timeline.Begin();
            timeline.Tick(100f);

            Assert.That(log.FindAll(entry => entry == "Warped"), Has.Count.EqualTo(1));
            Assert.That(log.FindAll(entry => entry == "Struck"), Has.Count.EqualTo(1));
            Assert.That(log.IndexOf("Warped"), Is.LessThan(log.IndexOf("Struck")));
            Assert.That(log.IndexOf("Struck"), Is.LessThan(log.IndexOf("Completed")));
        }

        [Test]
        public void SmallTicks_DoNotAdvanceBeforeTheStageTimeIsUp()
        {
            var (timeline, log) = Create();
            timeline.Begin();
            timeline.Tick(0.99f);

            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Telegraph));
            Assert.That(log, Does.Not.Contain("Warped"));
            timeline.Tick(0.01f);
            Assert.That(log, Does.Contain("Warped"));
        }

        [Test]
        public void ZeroDelta_AndNegativeDelta_DoNotAdvance()
        {
            var (timeline, log) = Create();
            timeline.Begin();
            timeline.Tick(0f);
            timeline.Tick(-3f);

            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Telegraph));
            Assert.That(log, Is.EqualTo(new[] { "S:Telegraph" }));
        }

        [Test]
        public void Cancel_ResetsWithoutEvents_AndStopsFurtherTicks()
        {
            var (timeline, log) = Create();
            timeline.Begin();
            timeline.Tick(1.2f);
            log.Clear();
            timeline.Cancel();
            timeline.Tick(10f);

            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Idle));
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void CancelInsideWarped_StopsTheRest()
        {
            var timeline = new TimeUpStrikeTimeline(1f, 0.5f, 0.25f);
            var log = new List<string>();
            timeline.Warped += () => { log.Add("Warped"); timeline.Cancel(); };
            timeline.Struck += () => log.Add("Struck");
            timeline.Completed += () => log.Add("Completed");
            timeline.Begin();
            timeline.Tick(100f);

            Assert.That(log, Is.EqualTo(new[] { "Warped" }));
            Assert.That(timeline.Step, Is.EqualTo(TimeUpStrikeStep.Idle));
        }

        [Test]
        public void CancelInsideStruck_SkipsCompleted()
        {
            var timeline = new TimeUpStrikeTimeline(0.1f, 0.1f, 0.1f);
            var log = new List<string>();
            timeline.Struck += () => { log.Add("Struck"); timeline.Cancel(); };
            timeline.Completed += () => log.Add("Completed");
            timeline.Begin();
            timeline.Tick(100f);

            Assert.That(log, Is.EqualTo(new[] { "Struck" }));
        }

        [Test]
        public void BeginAgain_AfterDone_RunsAgain()
        {
            var (timeline, log) = Create(0.1f, 0.1f, 0.1f);
            timeline.Begin();
            timeline.Tick(10f);
            log.Clear();
            timeline.Begin();
            timeline.Tick(10f);

            Assert.That(log, Does.Contain("Struck"));
            Assert.That(log[log.Count - 1], Is.EqualTo("Completed"));
        }

        [Test]
        public void ZeroLengthStages_StillFireEventsInOrder()
        {
            var (timeline, log) = Create(0f, 0f, 0f);
            timeline.Begin();
            timeline.Tick(0.001f);

            Assert.That(log, Is.EqualTo(new[]
            {
                "S:Telegraph", "Warped", "S:Windup", "Struck", "S:Recover", "S:Done", "Completed",
            }));
        }

        [Test]
        public void NegativeNaNAndInfiniteDurations_AreClampedToZero()
        {
            var timeline = new TimeUpStrikeTimeline(-1f, float.NaN, float.PositiveInfinity);

            Assert.That(timeline.TotalSeconds, Is.EqualTo(0f));
        }

        [Test]
        public void TotalSeconds_IsTheSumOfTheStages()
        {
            Assert.That(new TimeUpStrikeTimeline(0.8f, 0.4f, 0.6f).TotalSeconds, Is.EqualTo(1.8f).Within(1e-5f));
        }
    }
}
