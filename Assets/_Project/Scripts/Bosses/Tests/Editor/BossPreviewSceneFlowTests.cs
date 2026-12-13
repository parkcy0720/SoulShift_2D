using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 미리보기 씬 메뉴의 실행 순서(PR #269 리뷰): 저장 확인이 씬 교체(Build·Open)보다 먼저 일어나고,
    /// 취소하면 Build·Open·Play 진입이 모두 호출되지 않으며, 승인하면 기존대로 동작한다.
    /// 에디터 저장 대화상자는 델리게이트로 대신한다(실제 대화상자 표시는 에디터에서 확인해야 한다).
    /// </summary>
    public sealed class BossPreviewSceneFlowTests
    {
        private readonly List<string> calls = new List<string>();

        [SetUp]
        public void SetUp() => calls.Clear();

        private BossPreviewSceneFlow.Operations Ops(bool confirm, bool sceneExists)
        {
            return new BossPreviewSceneFlow.Operations(
                () => { calls.Add("confirm"); return confirm; },
                () => { calls.Add("exists"); return sceneExists; },
                () => calls.Add("build"),
                () => calls.Add("open"),
                () => calls.Add("play"));
        }

        [Test]
        public void Open_Confirmed_SceneExists_ConfirmsFirstThenOpensThenPlays()
        {
            Assert.That(BossPreviewSceneFlow.OpenAndPlay(false, Ops(true, true)), Is.True);
            Assert.That(calls, Is.EqualTo(new[] { "confirm", "exists", "open", "play" }));
        }

        [Test]
        public void Open_Confirmed_SceneMissing_ConfirmsBeforeBuildThenPlays_WithoutOpeningAgain()
        {
            Assert.That(BossPreviewSceneFlow.OpenAndPlay(false, Ops(true, false)), Is.True);
            Assert.That(calls, Is.EqualTo(new[] { "confirm", "exists", "build", "play" }), "저장 확인이 Build보다 먼저");
            Assert.That(calls.IndexOf("confirm"), Is.LessThan(calls.IndexOf("build")));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Open_Cancelled_DoesNothing_NoBuildOpenOrPlay(bool sceneExists)
        {
            Assert.That(BossPreviewSceneFlow.OpenAndPlay(false, Ops(false, sceneExists)), Is.False);
            Assert.That(calls, Is.EqualTo(new[] { "confirm" }), "취소하면 확인 말고는 아무것도 호출되지 않는다(씬 파일 존재 확인도 하지 않는다)");
        }

        [Test]
        public void Open_WhileAlreadyPlaying_DoesNothingAndDoesNotEvenAsk()
        {
            Assert.That(BossPreviewSceneFlow.OpenAndPlay(true, Ops(true, true)), Is.False);
            Assert.That(calls, Is.Empty);
        }

        [Test]
        public void Rebuild_Confirmed_ConfirmsBeforeBuild()
        {
            Assert.That(BossPreviewSceneFlow.Rebuild(false, Ops(true, true)), Is.True);
            Assert.That(calls, Is.EqualTo(new[] { "confirm", "build" }));
        }

        [Test]
        public void Rebuild_Cancelled_DoesNotBuild_SoUnsavedSceneIsKept()
        {
            Assert.That(BossPreviewSceneFlow.Rebuild(false, Ops(false, true)), Is.False);
            Assert.That(calls, Is.EqualTo(new[] { "confirm" }));
        }

        [Test]
        public void Rebuild_WhilePlaying_DoesNothing()
        {
            Assert.That(BossPreviewSceneFlow.Rebuild(true, Ops(true, true)), Is.False);
            Assert.That(calls, Is.Empty);
        }
    }
}
