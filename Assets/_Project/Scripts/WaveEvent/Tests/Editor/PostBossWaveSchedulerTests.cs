using NUnit.Framework;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>보스 처치 웨이브 시작 예약(#738): 예약·지연·취소·정지·중복·기본값.</summary>
    public sealed class PostBossWaveSchedulerTests
    {
        [Test]
        public void DefaultDelay_IsFallbackCeiling_AboveWorstCaseDialogueTiming()
        {
            // #738: 고정 지연(7초)은 처치 대사 종료 신호로 대체됐고 기본값은 신호가 안 올 때의 안전 상한(20초)이다.
            Assert.AreEqual(20f, PostBossWaveScheduler.DefaultDelaySeconds, 1e-6f);
            Assert.Greater(PostBossWaveScheduler.DefaultDelaySeconds, 2f + 6f + 2f * 2.2f,
                "슬로우 2초 + 쓰러짐 대기 최대 6초 + 대사 2줄×2.2초보다 길어야 정상 대사가 상한에 먼저 잘리지 않는다");
        }

        [Test]
        public void NewScheduler_HasNothingPending_AndNeverFires()
        {
            var s = new PostBossWaveScheduler();
            Assert.IsFalse(s.IsPending);
            Assert.IsFalse(s.Tick(100f, true, out _));
            Assert.IsFalse(s.Release(out _));
        }

        [Test]
        public void Schedule_DoesNotFireBeforeDelay_FiresOnceAtDelay()
        {
            var s = new PostBossWaveScheduler();
            Assert.IsTrue(s.Schedule(7f, false));
            Assert.IsTrue(s.IsPending);
            Assert.AreEqual(7f, s.Remaining, 1e-6f);

            Assert.IsFalse(s.Tick(6.9f, true, out _), "지연 전에는 시작하지 않는다");
            Assert.IsTrue(s.IsPending);

            Assert.IsTrue(s.Tick(0.1f, true, out var elite), "지연이 끝나는 Tick에서 시작");
            Assert.IsFalse(elite);
            Assert.IsFalse(s.IsPending);
            Assert.IsFalse(s.Tick(10f, true, out _), "한 번만 시작한다");
        }

        [Test]
        public void Tick_WhileClockStopped_DoesNotAdvance()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(2f, false);
            Assert.IsFalse(s.Tick(1f, true, out _));
            var before = s.Remaining;

            Assert.IsFalse(s.Tick(50f, false, out _), "사용자 일시정지 중에는 흐르지 않는다");
            Assert.AreEqual(before, s.Remaining, 1e-6f);

            Assert.IsFalse(s.Tick(0.5f, true, out _));
            Assert.IsTrue(s.Tick(0.5f, true, out _), "재개하면 남은 시간부터 이어 간다");
        }

        [Test]
        public void Tick_IgnoresZeroAndNegativeDelta()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(1f, false);
            Assert.IsFalse(s.Tick(0f, true, out _));
            Assert.IsFalse(s.Tick(-5f, true, out _));
            Assert.AreEqual(1f, s.Remaining, 1e-6f);
        }

        [Test]
        public void Cancel_RemovesReservation_NothingFiresAfter()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(1f, true);
            s.Cancel();
            Assert.IsFalse(s.IsPending);
            Assert.IsFalse(s.PendingElite);
            Assert.AreEqual(0f, s.Remaining);
            Assert.IsFalse(s.Tick(10f, true, out _));
        }

        [Test]
        public void Schedule_AfterCancel_StartsFresh()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(1f, true);
            s.Tick(0.9f, true, out _);
            s.Cancel();
            Assert.IsTrue(s.Schedule(3f, false));
            Assert.AreEqual(3f, s.Remaining, 1e-6f);
            Assert.IsFalse(s.PendingElite, "취소 전 엘리트가 남지 않는다");
        }

        [Test]
        public void Schedule_Twice_KeepsOneReservation_MergesElite_KeepsTimer()
        {
            var s = new PostBossWaveScheduler();
            Assert.IsTrue(s.Schedule(5f, false));
            s.Tick(2f, true, out _);
            Assert.IsFalse(s.Schedule(5f, true), "이미 예약이 있으면 새로 만들지 않는다");
            Assert.AreEqual(3f, s.Remaining, 1e-6f, "시간을 다시 늘리지 않는다");

            Assert.IsTrue(s.Tick(3f, true, out var elite));
            Assert.IsTrue(elite, "엘리트는 합쳐진다");
            Assert.IsFalse(s.Tick(10f, true, out _), "웨이브는 한 번만");
        }

        [Test]
        public void Schedule_Twice_EliteNotRevokedByPlainSecondRequest()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(1f, true);
            s.Schedule(1f, false);
            Assert.IsTrue(s.PendingElite);
        }

        [TestCase(0f)]
        [TestCase(-3f)]
        public void ZeroOrNegativeDelay_FiresOnFirstTick(float delay)
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(delay, false);
            Assert.AreEqual(0f, s.Remaining);
            Assert.IsTrue(s.Tick(0.016f, true, out _));
        }

        [Test]
        public void Release_RunsImmediately_ForSignalBasedSwitch()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(100f, true);
            Assert.IsTrue(s.Release(out var elite));
            Assert.IsTrue(elite);
            Assert.IsFalse(s.IsPending);
            Assert.IsFalse(s.Release(out _), "이미 실행했으면 다시 실행되지 않는다");
        }

        [Test]
        public void LargeDelta_FiresOnce_NotMultipleTimes()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(1f, false);
            Assert.IsTrue(s.Tick(1000f, true, out _));
            Assert.IsFalse(s.Tick(1000f, true, out _));
        }

        [Test]
        public void Retime_ReplacesRemaining_KeepsElite_AndFiresOnceAfterNewTime()
        {
            var s = new PostBossWaveScheduler();
            s.Schedule(20f, true);
            s.Tick(5f, true, out _);
            Assert.IsTrue(s.Retime(10f));
            Assert.AreEqual(10f, s.Remaining, 1e-6f, "남은 시간이 새 값으로 바뀐다(줄거나 늘 수 있다)");
            Assert.IsTrue(s.PendingElite);
            Assert.IsFalse(s.Tick(9.5f, true, out _)); // 10 - 9.5는 float에서 정확히 0.5
            Assert.IsFalse(s.Tick(5f, false, out _), "일시정지 중에는 흐르지 않는다");
            Assert.IsTrue(s.Tick(0.5f, true, out var elite));
            Assert.IsTrue(elite);
            Assert.IsFalse(s.IsPending);
        }

        [Test]
        public void Retime_WithoutPending_DoesNothing()
        {
            var s = new PostBossWaveScheduler();
            Assert.IsFalse(s.Retime(10f));
            Assert.IsFalse(s.IsPending);
        }
    }
}
