using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Combat.Tests
{
    /// <summary>영혼 사냥꾼 이동 입력 반전(#555) 상태·변환 규칙. 시계를 바꿔 끼워 3초 지속을 시간 소모 없이 확인한다.</summary>
    public sealed class PlayerInputReversalTests
    {
        private float now;

        [SetUp]
        public void SetUp()
        {
            PlayerInputReversal.ResetAllForTests();
            now = 100f;
            PlayerInputReversal.Clock = () => now;
        }

        [TearDown]
        public void TearDown() => PlayerInputReversal.ResetAllForTests();

        [Test]
        public void Inactive_ByDefault_InputPassesThroughUnchanged()
        {
            Assert.That(PlayerInputReversal.IsActive, Is.False);
            Assert.That(PlayerInputReversal.Apply(new Vector2(1f, 0.5f)), Is.EqualTo(new Vector2(1f, 0.5f)));
        }

        [Test]
        public void Apply_LastsThreeSeconds_ThenReleases()
        {
            Assert.That(PlayerInputReversal.TryApply(PlayerInputReversal.DefaultDurationSeconds), Is.True);
            Assert.That(PlayerInputReversal.IsActive, Is.True);

            now += 2.99f;
            Assert.That(PlayerInputReversal.IsActive, Is.True, "3초 직전까지 유지");
            Assert.That(PlayerInputReversal.Remaining, Is.EqualTo(0.01f).Within(0.001f));

            now += 0.02f;
            Assert.That(PlayerInputReversal.IsActive, Is.False, "3초가 지나면 해제");
            Assert.That(PlayerInputReversal.Remaining, Is.Zero);
            Assert.That(PlayerInputReversal.Apply(Vector2.up), Is.EqualTo(Vector2.up));
        }

        [Test]
        public void DefaultDuration_IsThreeSeconds()
        {
            Assert.That(PlayerInputReversal.DefaultDurationSeconds, Is.EqualTo(3f));
        }

        [Test]
        public void Reverse_FlipsOnlyMovementAxes_WS_And_AD()
        {
            PlayerInputReversal.TryApply(3f);

            Assert.That(PlayerInputReversal.Apply(Vector2.up), Is.EqualTo(Vector2.down), "W → S");
            Assert.That(PlayerInputReversal.Apply(Vector2.down), Is.EqualTo(Vector2.up), "S → W");
            Assert.That(PlayerInputReversal.Apply(Vector2.left), Is.EqualTo(Vector2.right), "A → D");
            Assert.That(PlayerInputReversal.Apply(Vector2.right), Is.EqualTo(Vector2.left), "D → A");
            Assert.That(PlayerInputReversal.Apply(new Vector2(1f, 1f)), Is.EqualTo(new Vector2(-1f, -1f)), "대각선도 양축 반전");
            Assert.That(PlayerInputReversal.Apply(Vector2.zero), Is.EqualTo(Vector2.zero), "입력 없음은 그대로");
        }

        [Test]
        public void Clear_ReleasesImmediately()
        {
            PlayerInputReversal.TryApply(3f);
            PlayerInputReversal.Clear();

            Assert.That(PlayerInputReversal.IsActive, Is.False);
            Assert.That(PlayerInputReversal.Apply(Vector2.up), Is.EqualTo(Vector2.up));
        }

        [Test]
        public void ReApply_KeepsTheLongerRemaining_DoesNotStackOrShorten()
        {
            PlayerInputReversal.TryApply(3f);
            now += 2f;
            PlayerInputReversal.TryApply(3f); // 남은 1초 → 3초로 갱신

            Assert.That(PlayerInputReversal.Remaining, Is.EqualTo(3f).Within(0.001f));
            PlayerInputReversal.TryApply(1f); // 짧은 요청은 줄이지 않는다
            Assert.That(PlayerInputReversal.Remaining, Is.EqualTo(3f).Within(0.001f));
        }

        [Test]
        public void TryApply_RejectsNonPositiveAndInvalidDurations()
        {
            Assert.That(PlayerInputReversal.TryApply(0f), Is.False);
            Assert.That(PlayerInputReversal.TryApply(-1f), Is.False);
            Assert.That(PlayerInputReversal.TryApply(float.NaN), Is.False);
            Assert.That(PlayerInputReversal.TryApply(float.PositiveInfinity), Is.False);
            Assert.That(PlayerInputReversal.IsActive, Is.False);
        }

        [Test]
        public void BlockSource_WhileBlocking_RejectsNewReversal_AndAllowsAfterRelease()
        {
            var owner = new object();
            var blocking = true;
            PlayerInputReversal.RegisterBlockSource(owner, () => blocking);

            Assert.That(PlayerInputReversal.IsBlocked, Is.True);
            Assert.That(PlayerInputReversal.TryApply(3f), Is.False, "쉴드 지속 중에는 새 반전 차단");
            Assert.That(PlayerInputReversal.IsActive, Is.False);

            blocking = false;
            Assert.That(PlayerInputReversal.TryApply(3f), Is.True);
        }

        [Test]
        public void UnregisterBlockSource_OnlyRemovesTheOwnersOwnRegistration()
        {
            var first = new object();
            var second = new object();
            PlayerInputReversal.RegisterBlockSource(first, () => true);
            PlayerInputReversal.RegisterBlockSource(second, () => true); // 새 등록이 대체

            PlayerInputReversal.UnregisterBlockSource(first);
            Assert.That(PlayerInputReversal.IsBlocked, Is.True, "다른 소유자의 등록은 남는다");

            PlayerInputReversal.UnregisterBlockSource(second);
            Assert.That(PlayerInputReversal.IsBlocked, Is.False);
        }

        [Test]
        public void ShieldUseRelease_ThenBlock_ExistingReversalEndsAtOnce()
        {
            var shieldOn = false;
            PlayerInputReversal.RegisterBlockSource(this, () => shieldOn);
            PlayerInputReversal.TryApply(3f);

            // 쉴드 사용: 즉시 해제 + 이후 차단 (ShopShieldEffect.Use와 같은 순서)
            shieldOn = true;
            PlayerInputReversal.Clear();

            Assert.That(PlayerInputReversal.IsActive, Is.False);
            Assert.That(PlayerInputReversal.TryApply(3f), Is.False);
        }
    }
}
