using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossHazardMathTests
    {
        private static readonly Rect Playable = new Rect(5f, 5f, 70f, 46f);

        private static BossHazardSettings Proposal(int index)
        {
            var settings = ScriptableObject.CreateInstance<BossHazardSettings>();
            settings.ConfigureProposal(index);
            return settings;
        }

        private static bool Inside(Rect area, Vector2 p) => p.x >= area.xMin - 0.0001f && p.x <= area.xMax + 0.0001f && p.y >= area.yMin - 0.0001f && p.y <= area.yMax + 0.0001f;

        // ---- 위치 선택: MapBounds(PlayableArea) 안쪽 ----

        [TestCase(40f, 28f)]
        [TestCase(5f, 5f)]
        [TestCase(75f, 51f)]
        [TestCase(-20f, 100f)]
        public void Circle_StaysInsidePlayable_ForAnyPlayerPositionAndScatter(float x, float y)
        {
            foreach (var scatter in new[] { Vector2.zero, Vector2.one.normalized, -Vector2.one.normalized, Vector2.up, Vector2.left })
            {
                var shape = BossHazardMath.BuildCircle(Playable, new Vector2(x, y), scatter, 4f, 1.5f);
                var c = shape.Center;
                Assert.That(c.x - 1.5f, Is.GreaterThanOrEqualTo(Playable.xMin - 0.0001f));
                Assert.That(c.x + 1.5f, Is.LessThanOrEqualTo(Playable.xMax + 0.0001f));
                Assert.That(c.y - 1.5f, Is.GreaterThanOrEqualTo(Playable.yMin - 0.0001f));
                Assert.That(c.y + 1.5f, Is.LessThanOrEqualTo(Playable.yMax + 0.0001f));
            }
        }

        [Test]
        public void Circle_CenterIsPlayerPlusScatter_WhenInsideArea()
        {
            var shape = BossHazardMath.BuildCircle(Playable, new Vector2(40f, 28f), new Vector2(0.5f, -0.5f), 4f, 1.5f);
            Assert.That(shape.Center, Is.EqualTo(new Vector2(42f, 26f)));
        }

        [Test]
        public void Band_StaysInsidePlayable_AndKeepsPlayerHeight()
        {
            var shape = BossHazardMath.BuildBand(Playable, new Vector2(40f, 28f), Vector2.zero, 3f, 1.5f, 24f);
            Assert.That(shape.Center, Is.EqualTo(new Vector2(40f, 28f)));
            Assert.That(shape.Contains(new Vector2(40f, 28f)), Is.True);

            var corner = BossHazardMath.BuildBand(Playable, new Vector2(5f, 5f), -Vector2.one, 3f, 1.5f, 24f);
            Assert.That(corner.Center.x - 12f, Is.GreaterThanOrEqualTo(Playable.xMin - 0.0001f));
            Assert.That(corner.Center.y - 0.75f, Is.GreaterThanOrEqualTo(Playable.yMin - 0.0001f));
        }

        [Test]
        public void Band_LongerThanArea_IsShortenedToAreaWidth()
        {
            var shape = BossHazardMath.BuildBand(Playable, new Vector2(40f, 28f), Vector2.zero, 3f, 1.5f, 500f);
            Assert.That(shape.Length, Is.EqualTo(Playable.width));
            Assert.That(shape.Center.x, Is.EqualTo(Playable.center.x));
        }

        [Test]
        public void Rift_PointsFromBossToPlayer_AndEndStaysInsidePlayable()
        {
            var shape = BossHazardMath.BuildRift(Playable, new Vector2(20f, 28f), new Vector2(40f, 28f), 1.5f, 10f);
            Assert.That(shape.Direction.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(shape.Center, Is.EqualTo(new Vector2(25f, 28f)));
            Assert.That(shape.Length, Is.EqualTo(10f).Within(0.0001f));

            var nearEdge = BossHazardMath.BuildRift(Playable, new Vector2(70f, 28f), new Vector2(100f, 28f), 1.5f, 10f);
            Assert.That(nearEdge.Length, Is.EqualTo(5f).Within(0.001f), "경계까지만 뻗는다");
            var end = nearEdge.Center + nearEdge.Direction * nearEdge.Length * 0.5f;
            Assert.That(Inside(Playable, end), Is.True);
            Assert.That(nearEdge.Direction.y, Is.EqualTo(0f).Within(0.0001f), "방향은 유지한다");
        }

        // 보스 부착 경고(#563): 방향은 유지하고 시작점만 보스를 따라간다.
        [Test]
        public void RiftFrom_KeepsDirection_AndStartsFromCurrentBossPosition()
        {
            var original = BossHazardMath.BuildRift(Playable, new Vector2(20f, 28f), new Vector2(40f, 28f), 1.5f, 10f);
            var moved = BossHazardMath.BuildRiftFrom(Playable, new Vector2(20f, 36f), original.Direction, 1.5f, 10f);
            Assert.That(moved.Direction, Is.EqualTo(original.Direction));
            Assert.That(moved.Center, Is.EqualTo(new Vector2(25f, 36f)), "보스 위치에서 같은 방향으로 뻗는다");
            Assert.That(moved.Length, Is.EqualTo(10f).Within(0.0001f));
            Assert.That(moved.Contains(new Vector2(22f, 36f)), Is.True, "판정도 옮긴 범위를 쓴다");
            Assert.That(moved.Contains(new Vector2(22f, 28f)), Is.False);
        }

        [Test]
        public void RiftFrom_SamePositionAndDirection_MatchesBuildRift()
        {
            var a = BossHazardMath.BuildRift(Playable, new Vector2(20f, 20f), new Vector2(20f, 40f), 2f, 10f);
            var b = BossHazardMath.BuildRiftFrom(Playable, new Vector2(20f, 20f), a.Direction, 2f, 10f);
            Assert.That(b.Center, Is.EqualTo(a.Center));
            Assert.That(b.Length, Is.EqualTo(a.Length));
            Assert.That(b.Direction, Is.EqualTo(a.Direction));
        }

        [Test]
        public void RiftFrom_BossMovesTowardEdge_ShortensButKeepsDirection()
        {
            var shape = BossHazardMath.BuildRiftFrom(Playable, new Vector2(70f, 28f), Vector2.right, 1.5f, 10f);
            Assert.That(shape.Length, Is.EqualTo(5f).Within(0.001f));
            Assert.That(shape.Direction, Is.EqualTo(Vector2.right));
            Assert.That(Inside(Playable, shape.Center + shape.Direction * shape.Length * 0.5f), Is.True);
        }

        [Test]
        public void Rift_BossOnPlayer_FallsBackToRight()
        {
            var shape = BossHazardMath.BuildRift(Playable, new Vector2(40f, 28f), new Vector2(40f, 28f), 1.5f, 10f);
            Assert.That(shape.Direction, Is.EqualTo(Vector2.right));
        }

        [Test]
        public void Build_UsesKindFromSettings()
        {
            Assert.That(BossHazardMath.Build(Proposal(0), Playable, new Vector2(40f, 28f), new Vector2(20f, 28f), Vector2.zero).Kind, Is.EqualTo(BossHazardKind.Circle));
            Assert.That(BossHazardMath.Build(Proposal(1), Playable, new Vector2(40f, 28f), new Vector2(20f, 28f), Vector2.zero).Kind, Is.EqualTo(BossHazardKind.Band));
            Assert.That(BossHazardMath.Build(Proposal(2), Playable, new Vector2(40f, 28f), new Vector2(20f, 28f), Vector2.zero).Kind, Is.EqualTo(BossHazardKind.Rift));
        }

        // ---- 판정 범위 = 예고 범위 ----

        [Test]
        public void Contains_Circle_UsesRadius()
        {
            var shape = BossHazardMath.BuildCircle(Playable, new Vector2(40f, 28f), Vector2.zero, 4f, 1.5f);
            Assert.That(shape.Contains(new Vector2(41.5f, 28f)), Is.True);
            Assert.That(shape.Contains(new Vector2(41.6f, 28f)), Is.False);
        }

        [Test]
        public void Contains_RotatedRect_UsesLengthAndWidth()
        {
            var shape = BossHazardMath.BuildRift(Playable, new Vector2(20f, 20f), new Vector2(20f, 40f), 2f, 10f); // +Y 방향
            Assert.That(shape.Contains(new Vector2(20.9f, 25f)), Is.True);
            Assert.That(shape.Contains(new Vector2(21.1f, 25f)), Is.False, "폭 밖");
            Assert.That(shape.Contains(new Vector2(20f, 30.1f)), Is.False, "길이 밖");
            Assert.That(shape.Contains(new Vector2(20f, 19.9f)), Is.False, "시작점 뒤");
        }

        // ---- 피해 배율 ----

        [Test]
        public void Damage_IsAttackTimesHazardTimesDifficulty()
        {
            Assert.That(BossHazardMath.Damage(20f, 0.5f, 1f), Is.EqualTo(10f));
            Assert.That(BossHazardMath.Damage(20f, 0.5f, 1.5f), Is.EqualTo(15f));
        }

        [TestCase(0f, 0.5f, 1f)]
        [TestCase(20f, 0f, 1f)]
        [TestCase(-5f, 0.5f, 1f)]
        [TestCase(float.NaN, 0.5f, 1f)]
        public void Damage_InvalidInputs_AreZero(float attack, float hazard, float difficulty)
        {
            Assert.That(BossHazardMath.Damage(attack, hazard, difficulty), Is.EqualTo(0f));
        }

        // ---- 제안 설정값 ----

        [Test]
        public void Proposal_MatchesTemporaryList()
        {
            var mid1 = Proposal(0);
            Assert.That((mid1.Kind, mid1.IntervalSeconds, mid1.TelegraphSeconds, mid1.MaxConcurrent, mid1.DamageMultiplier), Is.EqualTo((BossHazardKind.Circle, 4f, 1f, 2, 0.5f)));
            var mid2 = Proposal(1);
            Assert.That((mid2.Kind, mid2.IntervalSeconds, mid2.TelegraphSeconds, mid2.MaxConcurrent, mid2.DamageMultiplier), Is.EqualTo((BossHazardKind.Band, 5f, 1.2f, 1, 0.5f)));
            var final = Proposal(2);
            Assert.That((final.Kind, final.IntervalSeconds, final.TelegraphSeconds, final.MaxConcurrent, final.DamageMultiplier), Is.EqualTo((BossHazardKind.Rift, 3.5f, 1f, 3, 0.5f)));
        }

        // ---- 주기·동시 수 ----

        [Test]
        public void Cadence_FiresEveryInterval()
        {
            var cadence = new BossHazardCadence(4f, 2);
            Assert.That(cadence.Tick(3.9f, 0), Is.False);
            Assert.That(cadence.Tick(0.1f, 0), Is.True);
            Assert.That(cadence.Tick(3.9f, 1), Is.False, "시작하면 주기를 처음부터 센다");
            Assert.That(cadence.Tick(0.1f, 1), Is.True);
        }

        [Test]
        public void Cadence_WaitsWhenFull_ThenFiresAsSoonAsSlotFrees()
        {
            var cadence = new BossHazardCadence(1f, 2);
            Assert.That(cadence.Tick(1f, 2), Is.False, "동시 수 가득");
            Assert.That(cadence.Tick(5f, 2), Is.False);
            Assert.That(cadence.Tick(0f, 1), Is.True, "빈자리가 생기면 바로 시작");
            Assert.That(cadence.Tick(0.5f, 0), Is.False);
        }

        [Test]
        public void Cadence_ZeroDelta_DoesNotAdvance_AndResetRestarts()
        {
            var cadence = new BossHazardCadence(1f, 1);
            Assert.That(cadence.Tick(0f, 0), Is.False);
            Assert.That(cadence.Remaining, Is.EqualTo(1f));
            cadence.Tick(0.9f, 0);
            cadence.Reset();
            Assert.That(cadence.Remaining, Is.EqualTo(1f));
        }
    }
}
