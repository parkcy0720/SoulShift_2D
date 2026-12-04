using System;
using NUnit.Framework;

namespace SoulShift.Player.Tests
{
    /// <summary>#686 개발자 창 "시간 종료 테스트" 버튼 활성 조건.</summary>
    public sealed class DeveloperTimeOverButtonRulesTests
    {
        private static readonly Type Rules = Type.GetType("SoulShift.Player.DeveloperMode.DeveloperWindowRules, Assembly-CSharp", true);

        private static string Reason(bool run, bool alive, bool entrance, bool running) =>
            (string)Rules.GetMethod("GetTimeOverTestBlockReason").Invoke(null, new object[] { run, alive, entrance, running });

        [Test] public void AllowedWhenBossAliveAndIdle() => Assert.That(Reason(true, true, false, false), Is.Null);
        [Test] public void BlockedWithoutRun() => Assert.That(Reason(false, true, false, false), Is.Not.Null);
        [Test] public void BlockedWithoutLiveBoss() => Assert.That(Reason(true, false, false, false), Is.Not.Null);
        [Test] public void BlockedDuringEntrance() => Assert.That(Reason(true, true, true, false), Is.Not.Null);
        [Test] public void BlockedWhileStrikeRunning() => Assert.That(Reason(true, true, false, true), Is.Not.Null);
    }
}
