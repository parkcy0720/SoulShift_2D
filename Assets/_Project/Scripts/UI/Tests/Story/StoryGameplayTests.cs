#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public sealed class StoryGameplayTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameObject root;
        private Component flow, story;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods(Flags)
            .First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string name) => (T)target.GetType().GetProperty(name, Flags).GetValue(target);
        private string State => Get<object>(flow, "State").ToString();

        [SetUp] public void SetUp()
        {
            root = new GameObject("StoryTest");
            flow = root.AddComponent(Find("Core.GameFlow"));
            story = root.AddComponent(Find("UI.Story.StoryGameplayController"));
            Call(story, "Bind", flow);
        }
        [TearDown] public void TearDown() { Object.DestroyImmediate(root); Time.timeScale = 1; }

        [Test] public void StartWaitsForIntroAndSkipStartsClockState()
        {
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(State, Is.EqualTo("Start"));
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void ClearWaitsForEntireEndingAndSkipReachesResults()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(flow, "Clear");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(11));
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Clear"));
        }

        [Test] public void SkipOnlyReleasesStoryPause()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 0);
            var reason = Enum.Parse(Find("Core.PauseReason"), "Selection");
            Call(flow, "Pause", reason);
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Call(flow, "IsPausedFor", reason), Is.EqualTo(true));
            Call(flow, "Resume", reason);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [TestCase(0, 8)] [TestCase(1, 9)] [TestCase(2, 10)]
        public void ScheduledBossSelectsItsOwnCut(int boss, int cut)
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", boss);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(cut));
            Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", boss);
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void RestartResetsBossStoryHistory()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 0); Call(story, "SkipCurrentStory");
            Call(flow, "GameOver"); Call(flow, "StartGame");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 0);
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
        }

        [Test] public void TitleCancelsPendingStoryWithoutRestartingRun()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 0);
            Call(flow, "BackToStart"); Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Start"));
        }

        [Test] public void FirstPossessionWaitsForSelectionAndOnlyShowsOnce()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            var selection = Enum.Parse(Find("Core.PauseReason"), "Selection");
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(flow, "Pause", selection);
            Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Call(flow, "Resume", selection); Call(story, "LateUpdate");
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Call(story, "SkipCurrentStory"); Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void CollapseOnlyWarnsAtThresholdAndOncePerRun()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnCollapseChanged", 26f, 100f); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Call(story, "OnCollapseChanged", 25f, 100f); Call(story, "LateUpdate");
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(7));
            Call(story, "SkipCurrentStory");
            Call(story, "OnCollapseChanged", 10f, 100f); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void DisabledControllerNeverTakesStoryPause()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            ((Behaviour)story).enabled = false;
            Call(story, "OnBossTimeReached", 0);
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void EnterAdvanceCompletesAllIntroDialogueBeforeStarting()
        {
            Call(flow, "StartGame");
            for (var i = 0; i < 40 && Get<bool>(story, "IsShowing"); i++) Call(story, "Advance");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void BottomPixelSkipClickSkipsWholeIntro()
        {
            Call(flow, "StartGame");
            Canvas.ForceUpdateCanvases();
            var view = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
            var frame = (RectTransform)view.GetType().GetField("frame", Flags).GetValue(view);
            var point = frame.TransformPoint(new Vector3(frame.rect.width * (285f / 320 - .5f), frame.rect.height * (.5f - 170f / 180), 0));
            var input = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, point),
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
            };
            Call(view, "OnPointerClick", input); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void EndingCompletionSurvivesAnotherPauseOwner()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory"); Call(flow, "Clear");
            var developer = Enum.Parse(Find("Core.PauseReason"), "DeveloperTool");
            Call(flow, "Pause", developer); Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Call(flow, "IsPausedFor", developer), Is.EqualTo(true));
            Call(flow, "Resume", developer); Call(story, "LateUpdate");
            Assert.That(State, Is.EqualTo("Clear"));
        }
    }
}
#endif
