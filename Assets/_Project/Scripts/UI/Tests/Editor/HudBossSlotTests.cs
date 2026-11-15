using System;
using NUnit.Framework;

namespace SoulShift.UI.Tests
{
    /// <summary>#315: 보스전 중 '다음 보스' 자리에 쓸 문구 정책.</summary>
    public class HudBossSlotTests
    {
        private static Type Hud => Type.GetType("SoulShift.UI.HUDController, Assembly-CSharp");

        private static string Slot(bool encounter, bool limited, int limitSeconds, bool hasNext, int nextSeconds) =>
            (string)Hud.GetMethod("BossSlotText").Invoke(null, new object[] { encounter, limited, limitSeconds, hasNext, nextSeconds });

        [Test]
        public void OutsideEncounter_ShowsNextBossTime()
        {
            Assert.That(Slot(false, false, 0, true, 125), Is.EqualTo("다음 보스 2:05"));
        }

        [Test]
        public void OutsideEncounter_WithoutNextBoss_IsEmpty()
        {
            Assert.That(Slot(false, false, 0, false, -2), Is.Empty);
        }

        [Test]
        public void LimitedEncounter_ShowsCountdownInsteadOfNextBoss()
        {
            var text = Slot(true, true, 120, true, 300);
            Assert.That(text, Is.EqualTo("제한 시간 2:00"));
            Assert.That(text, Does.Not.Contain("다음 보스"));
        }

        [Test]
        public void UnlimitedOrIntroEncounter_IsEmpty()
        {
            Assert.That(Slot(true, false, 0, true, 300), Is.Empty, "최종 보스와 등장 연출 중에는 비운다.");
        }

        [Test]
        public void LimitWarning_StartsAtThreshold()
        {
            var method = Hud.GetMethod("IsLimitWarning");
            bool Warn(int seconds) => (bool)method.Invoke(null, new object[] { seconds, 30f });
            Assert.That(Warn(31), Is.False);
            Assert.That(Warn(30), Is.True);
            Assert.That(Warn(0), Is.True);
        }
    }
}
