using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>보스 등장 컷씬 대사(#565). 원문은 명세서 20.5.1이다.</summary>
    public sealed class BossArrivalDialogueTests
    {
        [TestCase(0, "죽음을 거부하고 육체를 옮겨 다니는 영혼이여.", "사후세계의 질서를 어긴 너를 회수하겠다.")]
        [TestCase(1, "육체는 달라도, 영혼의 흔적은 같군.", "네가 빼앗은 삶을 하나씩 조사하겠다.")]
        [TestCase(2, "죽음을 미루려고 남의 몸을 전전했구나.", "어떤 육체에 숨든, 내가 거둘 것은 네 영혼이다.")]
        public void EachBoss_HasTwoApprovedLines(int boss, string first, string second)
        {
            var lines = BossArrivalDialogue.LinesFor(boss);
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(first, lines[0]);
            Assert.AreEqual(second, lines[1]);
        }

        [Test]
        public void TotalSeconds_IsLineCountTimesLineLength()
        {
            Assert.AreEqual(2 * BossArrivalDialogue.SecondsPerLine, BossArrivalDialogue.TotalSeconds(0), 1e-5f);
        }

        [Test]
        public void LineAt_FollowsTimeAndEndsAfterLastLine()
        {
            var per = BossArrivalDialogue.SecondsPerLine;
            Assert.AreEqual(BossArrivalDialogue.LinesFor(1)[0], BossArrivalDialogue.LineAt(1, 0f));
            Assert.AreEqual(BossArrivalDialogue.LinesFor(1)[0], BossArrivalDialogue.LineAt(1, per - 0.01f));
            Assert.AreEqual(BossArrivalDialogue.LinesFor(1)[1], BossArrivalDialogue.LineAt(1, per));
            Assert.IsNull(BossArrivalDialogue.LineAt(1, per * 2f));
            Assert.IsNull(BossArrivalDialogue.LineAt(1, -0.1f));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SoulMonologueDoesNotReplaceOrRetimeBossCutscene(int boss)
        {
            Assert.AreEqual(2, BossArrivalDialogue.LinesFor(boss).Count);
            Assert.AreEqual(4.4f, BossArrivalDialogue.TotalSeconds(boss), .001f);
        }

        [TestCase(-1)]
        [TestCase(3)]
        [TestCase(99)]
        public void UnknownBoss_HasNoCutscene(int boss)
        {
            Assert.AreEqual(0, BossArrivalDialogue.LinesFor(boss).Count);
            Assert.AreEqual(0f, BossArrivalDialogue.TotalSeconds(boss));
            Assert.IsNull(BossArrivalDialogue.LineAt(boss, 0f));
        }
    }
}
