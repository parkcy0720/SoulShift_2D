#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.ShopShield.Tests
{
    /// <summary>입력 반전(#555)과 상점 쉴드의 연결: 사용 즉시 기존 반전 해제, 지속 중 새 반전 차단, 만료·비활성 뒤에는 다시 가능.</summary>
    public sealed class PlayerInputReversalShieldPlayModeTests
    {
        private sealed class StubHost : MonoBehaviour, SoulShift.Combat.IPlayerShieldHost
        {
            public bool IsShielded { get; private set; }
            public void SetShielded(bool on) => IsShielded = on;
        }

        private GameObject go;
        private ShopShieldEffect effect;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            SoulShift.Combat.PlayerInputReversal.ResetAllForTests();
            go = new GameObject("ShieldReversalTest");
            var host = go.AddComponent<StubHost>();
            effect = go.AddComponent<ShopShieldEffect>();
            effect.Bind(host);
        }

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.DestroyImmediate(go);
            SoulShift.Combat.PlayerInputReversal.ResetAllForTests();
        }

        [Test]
        public void ShieldUse_ClearsExistingReversalImmediately()
        {
            SoulShift.Combat.PlayerInputReversal.TryApply(3f);
            Assert.That(SoulShift.Combat.PlayerInputReversal.IsActive, Is.True);

            Assert.That(effect.Use(), Is.True);

            Assert.That(SoulShift.Combat.PlayerInputReversal.IsActive, Is.False, "쉴드 사용 즉시 해제");
        }

        [Test]
        public void WhileShieldActive_NewReversalIsBlocked_AfterEndItIsAllowed()
        {
            Assert.That(effect.Use(), Is.True);

            Assert.That(SoulShift.Combat.PlayerInputReversal.IsBlocked, Is.True);
            Assert.That(SoulShift.Combat.PlayerInputReversal.TryApply(3f), Is.False, "지속 중 새 반전 차단");
            Assert.That(SoulShift.Combat.PlayerInputReversal.IsActive, Is.False);

            effect.End();
            Assert.That(SoulShift.Combat.PlayerInputReversal.IsBlocked, Is.False);
            Assert.That(SoulShift.Combat.PlayerInputReversal.TryApply(3f), Is.True, "쉴드가 끝나면 다시 걸린다");
        }

        [Test]
        public void DisablingTheShieldEffect_RemovesItsBlockQuery()
        {
            effect.Use();
            effect.enabled = false;

            Assert.That(SoulShift.Combat.PlayerInputReversal.IsBlocked, Is.False);
            Assert.That(SoulShift.Combat.PlayerInputReversal.TryApply(3f), Is.True);
        }
    }
}
#endif
