using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Combat.Tests
{
    /// <summary>#362: 끌어당김 순수 계산(인자 검사·허용 종류·방향·속도·도착·과주행 방지).</summary>
    public sealed class PlayerPullRulesTests
    {
        [Test]
        public void IsValid_RejectsNonPositiveOrNonFinite()
        {
            Assert.That(PlayerPullRules.IsValid(Vector2.one, 5f, 1f), Is.True);
            Assert.That(PlayerPullRules.IsValid(Vector2.one, 0f, 1f), Is.False);
            Assert.That(PlayerPullRules.IsValid(Vector2.one, 5f, 0f), Is.False);
            Assert.That(PlayerPullRules.IsValid(Vector2.one, -1f, 1f), Is.False);
            Assert.That(PlayerPullRules.IsValid(new Vector2(float.NaN, 0f), 5f, 1f), Is.False);
            Assert.That(PlayerPullRules.IsValid(Vector2.one, float.PositiveInfinity, 1f), Is.False);
            Assert.That(PlayerPullRules.IsValid(Vector2.one, 5f, float.NaN), Is.False);
        }

        [Test]
        public void Accepts_BodyTakesAll_SoulOnlyAbsorb()
        {
            Assert.That(PlayerPullRules.Accepts(true, PullKind.Chain), Is.True);
            Assert.That(PlayerPullRules.Accepts(true, PullKind.SoulAbsorb), Is.True);
            Assert.That(PlayerPullRules.Accepts(false, PullKind.SoulAbsorb), Is.True);
            Assert.That(PlayerPullRules.Accepts(false, PullKind.Chain), Is.False);
        }

        [Test]
        public void Velocity_PointsToTargetAtSpeed()
        {
            var v = PlayerPullRules.Velocity(Vector2.zero, new Vector2(10f, 0f), 6f, 0.02f, 0.1f, out var arrived);
            Assert.That(arrived, Is.False);
            Assert.That(v.x, Is.EqualTo(6f).Within(1e-4f));
            Assert.That(v.y, Is.EqualTo(0f).Within(1e-4f));

            v = PlayerPullRules.Velocity(Vector2.zero, new Vector2(3f, 4f), 10f, 0.02f, 0.1f, out arrived);
            Assert.That(v.magnitude, Is.EqualTo(10f).Within(1e-3f));
            Assert.That(v.normalized.x, Is.EqualTo(0.6f).Within(1e-4f));
        }

        [Test]
        public void Velocity_DoesNotOvershootInOneStep()
        {
            // 남은 거리 0.5, speed 100, dt 0.02면 한 프레임에 2유닛이 되므로 0.5유닛만 가도록 제한한다.
            var v = PlayerPullRules.Velocity(Vector2.zero, new Vector2(0.5f, 0f), 100f, 0.02f, 0.1f, out _);
            Assert.That(v.x * 0.02f, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void Velocity_ArrivesInsideRadiusWithZeroVelocity()
        {
            var v = PlayerPullRules.Velocity(new Vector2(9.95f, 0f), new Vector2(10f, 0f), 6f, 0.02f, 0.1f, out var arrived);
            Assert.That(arrived, Is.True);
            Assert.That(v, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Velocity_ZeroDeltaTimeUsesSpeedAndNegativeRadiusIsClamped()
        {
            var v = PlayerPullRules.Velocity(Vector2.zero, Vector2.up * 5f, 4f, 0f, -1f, out var arrived);
            Assert.That(arrived, Is.False);
            Assert.That(v.y, Is.EqualTo(4f).Within(1e-4f));
            PlayerPullRules.Velocity(Vector2.up * 5f, Vector2.up * 5f, 4f, 0.02f, -1f, out arrived);
            Assert.That(arrived, Is.True, "목표와 정확히 같은 위치는 반경이 음수여도 도착");
        }
    }
}
