using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>영혼 폭탄(제안, 팀 합의 대기) 순수 로직: 배치·추격·체력·시간 흐름·취소.</summary>
    public sealed class BossSoulBombTests
    {
        private const float Eps = 1e-3f;

        // ---- 배치 ----

        [Test]
        public void ThreeOrbs_AreSpreadAroundTheBoss_WithinRadiusRange()
        {
            var boss = new Vector2(10f, -4f);
            var positions = BossSoulBombMath.Positions(boss, Vector2.right, 3, 3f, 4f);

            Assert.That(positions.Length, Is.EqualTo(3));
            float[] radii = { 3f, 4f, 3f };
            for (int i = 0; i < 3; i++)
            {
                Assert.That(Vector2.Distance(positions[i], boss), Is.EqualTo(radii[i]).Within(Eps), "번갈아 최소·최대 반지름");
                Assert.That(Vector2.Distance(positions[i], boss), Is.InRange(3f - Eps, 4f + Eps));
            }

            Assert.That(Vector2.Angle(positions[0] - boss, positions[2] - boss), Is.EqualTo(120f).Within(0.1f),
                "같은 각도 간격(360/3)");
        }

        [Test]
        public void Orbs_DoNotOverlapEachOther()
        {
            for (int count = 1; count <= 6; count++)
            {
                var positions = BossSoulBombMath.Positions(Vector2.zero, Vector2.up, count, 3f, 4f);
                for (int a = 0; a < positions.Length; a++)
                    for (int b = a + 1; b < positions.Length; b++)
                        Assert.That(Vector2.Distance(positions[a], positions[b]), Is.GreaterThan(1.0f), count + "개 중 " + a + "," + b);
            }
        }

        [Test]
        public void Count_IsClampedToOneThroughSix_AndZeroForwardFallsBackToRight()
        {
            Assert.That(BossSoulBombMath.Positions(Vector2.zero, Vector2.zero, 0, 3f, 4f).Length, Is.EqualTo(1));
            Assert.That(BossSoulBombMath.Positions(Vector2.zero, Vector2.zero, 99, 3f, 4f).Length, Is.EqualTo(6));
            var one = BossSoulBombMath.Positions(Vector2.zero, Vector2.zero, 1, 3f, 4f)[0];
            Assert.That(one.magnitude, Is.EqualTo(3f).Within(Eps));
        }

        [Test]
        public void ReversedRadii_AreSorted_AndNegativeRadiusIsZero()
        {
            var positions = BossSoulBombMath.Positions(Vector2.zero, Vector2.right, 2, 4f, 3f);
            Assert.That(positions[0].magnitude, Is.EqualTo(3f).Within(Eps));
            Assert.That(positions[1].magnitude, Is.EqualTo(4f).Within(Eps));
            Assert.That(BossSoulBombMath.Positions(Vector2.zero, Vector2.right, 1, -2f, -1f)[0], Is.EqualTo(Vector2.zero));
        }

        // ---- 추격 ----

        [Test]
        public void ChaseStep_MovesTowardTargetBySpeedTimesDelta()
        {
            var next = BossSoulBombMath.ChaseStep(Vector2.zero, new Vector2(10f, 0f), 2.5f, 0.2f, 0.3f);
            Assert.That(next.x, Is.EqualTo(0.5f).Within(Eps));
            Assert.That(next.y, Is.EqualTo(0f).Within(Eps));
        }

        [Test]
        public void ChaseStep_NeverOvershootsAndStopsInsideStopDistance()
        {
            var near = BossSoulBombMath.ChaseStep(Vector2.zero, new Vector2(1f, 0f), 100f, 1f, 0.3f);
            Assert.That(near.x, Is.EqualTo(0.7f).Within(Eps), "정지 거리 0.3 앞에서 멈춘다");
            var inside = BossSoulBombMath.ChaseStep(new Vector2(0.8f, 0f), new Vector2(1f, 0f), 5f, 1f, 0.3f);
            Assert.That(inside, Is.EqualTo(new Vector2(0.8f, 0f)), "이미 정지 거리 안이면 움직이지 않는다");
        }

        [Test]
        public void ChaseStep_NoMovementForZeroSpeedZeroDeltaOrSamePosition()
        {
            var p = new Vector2(2f, 3f);
            Assert.That(BossSoulBombMath.ChaseStep(p, new Vector2(9f, 9f), 0f, 1f, 0f), Is.EqualTo(p));
            Assert.That(BossSoulBombMath.ChaseStep(p, new Vector2(9f, 9f), 1f, 0f, 0f), Is.EqualTo(p));
            Assert.That(BossSoulBombMath.ChaseStep(p, p, 1f, 1f, 0f), Is.EqualTo(p));
        }

        // ---- 체력 ----

        [Test]
        public void OrbHealth_IsPlayerDamageTimesHits_SoTwoOrThreeHitsDestroyIt()
        {
            float health = BossSoulBombMath.OrbHealth(12f, 2.5f);
            Assert.That(health, Is.EqualTo(30f).Within(Eps));
            Assert.That(2 * 12f, Is.LessThan(health), "2타로는 부서지지 않는다");
            Assert.That(3 * 12f, Is.GreaterThanOrEqualTo(health), "3타로 부서진다");
            Assert.That(BossSoulBombMath.OrbHealth(0f, 0f), Is.GreaterThan(0f));
        }

        // ---- 시간 흐름 ----

        private sealed class Log
        {
            public int Warnings;
            public int Explosions;
            public int Completions;
        }

        private static BossSoulBombSequence Make(float fuse, float warning, out Log log)
        {
            var sequence = new BossSoulBombSequence(fuse, warning);
            var l = new Log();
            sequence.WarningStarted += () => l.Warnings++;
            sequence.Exploded += () => l.Explosions++;
            sequence.Completed += () => l.Completions++;
            log = l;
            return sequence;
        }

        [Test]
        public void Sequence_ChaseThenWarningInLastSecond_ThenExplodesOnce()
        {
            var sequence = Make(5f, 1f, out var log);
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Idle));
            sequence.Begin();
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Chase));

            sequence.Tick(3.9f);
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Chase));
            Assert.That(log.Warnings, Is.Zero);

            sequence.Tick(0.2f);
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Warning), "4초 뒤 마지막 1초 예고");
            Assert.That(log.Warnings, Is.EqualTo(1));
            Assert.That(log.Explosions, Is.Zero);

            sequence.Tick(0.8f);
            Assert.That(log.Explosions, Is.Zero, "5초 전에는 폭발하지 않는다");
            sequence.Tick(0.15f);
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Done));
            Assert.That(log.Explosions, Is.EqualTo(1));
            Assert.That(log.Completions, Is.EqualTo(1));

            sequence.Tick(10f);
            Assert.That(log.Explosions, Is.EqualTo(1), "폭발은 한 번만");
            Assert.That(log.Warnings, Is.EqualTo(1));
            Assert.That(log.Completions, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_ALongFrame_StillExplodesOnceAndWarnsOnce()
        {
            var sequence = Make(5f, 1f, out var log);
            sequence.Begin();
            sequence.Tick(100f);
            Assert.That(log.Warnings, Is.EqualTo(1));
            Assert.That(log.Explosions, Is.EqualTo(1));
            Assert.That(log.Completions, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_WarningAsLongAsFuse_StartsInWarningImmediately()
        {
            var sequence = Make(1f, 5f, out var log);
            sequence.Begin();
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Warning));
            Assert.That(sequence.WarningSeconds, Is.EqualTo(1f));
            Assert.That(log.Warnings, Is.EqualTo(1));
            sequence.Tick(1f);
            Assert.That(log.Explosions, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_NoTimePassesWithoutTick_Paused()
        {
            var sequence = Make(5f, 1f, out var log);
            sequence.Begin();
            sequence.Tick(0f);
            sequence.Tick(-1f);
            Assert.That(sequence.Elapsed, Is.Zero);
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Chase));
            Assert.That(log.Explosions, Is.Zero);
        }

        [Test]
        public void Sequence_EndEarly_CompletesWithoutExplosion_OnlyWhileRunning()
        {
            var sequence = Make(5f, 1f, out var log);
            sequence.EndEarly();
            Assert.That(log.Completions, Is.Zero, "시작 전에는 무시");

            sequence.Begin();
            sequence.Tick(1f);
            sequence.EndEarly();
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Done));
            Assert.That(log.Completions, Is.EqualTo(1));
            Assert.That(log.Explosions, Is.Zero, "전부 파괴되면 폭발하지 않는다");

            sequence.EndEarly();
            sequence.Tick(10f);
            Assert.That(log.Completions, Is.EqualTo(1));
            Assert.That(log.Explosions, Is.Zero);
        }

        [Test]
        public void Sequence_Cancel_ResetsWithoutEvents_AndCanBeginAgain()
        {
            var sequence = Make(5f, 1f, out var log);
            sequence.Begin();
            sequence.Tick(4.5f);
            sequence.Cancel();
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Idle));
            Assert.That(sequence.Elapsed, Is.Zero);
            sequence.Tick(10f);
            Assert.That(log.Explosions, Is.Zero);
            Assert.That(log.Completions, Is.Zero);

            sequence.Begin();
            Assert.That(sequence.Step, Is.EqualTo(BossSoulBombStep.Chase));
            sequence.Tick(5.1f);
            Assert.That(log.Explosions, Is.EqualTo(1));
        }
    }
}
