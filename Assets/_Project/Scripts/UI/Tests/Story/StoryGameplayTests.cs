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

        // 테스트 실행 중에는 스토리 자동 재생이 막혀 있다(StoryTestRunGuard). 이 시험은 스토리를 확인하므로 켠다.
        private static PropertyInfo SuppressStory => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("SuppressStoryForTests");
        private static PropertyInfo StoryEnabledSetting => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("StoryEnabled");
        private bool previousSuppress, previousEnabled;

        [SetUp] public void SetUp()
        {
            previousSuppress = (bool)SuppressStory.GetValue(null);
            SuppressStory.SetValue(null, false);
            // 사용자 설정(설정 화면의 스토리 끄기)이 시험 결과를 바꾸지 않게 켜 두고, 끝나면 원래 값으로 되돌린다.
            previousEnabled = (bool)StoryEnabledSetting.GetValue(null);
            StoryEnabledSetting.SetValue(null, true);
            root = new GameObject("StoryTest");
            flow = root.AddComponent(Find("Core.GameFlow"));
            story = root.AddComponent(Find("UI.Story.StoryGameplayController"));
            Call(story, "Bind", flow);
        }
        [TearDown] public void TearDown() { Object.DestroyImmediate(root); Time.timeScale = 1; SuppressStory.SetValue(null, previousSuppress); StoryEnabledSetting.SetValue(null, previousEnabled); }

        [Test] public void StoryDisabledInSettings_StartsAndClearsWithoutStory()
        {
            // 리뷰(#521·#519 P2): 설정에서 스토리를 끄면 도입·보스·엔딩 스토리 없이 바로 진행한다.
            var settings = Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true);
            var enabled = settings.GetProperty("StoryEnabled");
            var before = (bool)enabled.GetValue(null);
            enabled.SetValue(null, false);
            try
            {
                Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
                Assert.That(State, Is.EqualTo("Play"), "도입 스토리 없이 바로 시작한다");
                Assert.That(Get<bool>(story, "IsShowing"), Is.False);
                Call(story, "OnBossTimeReached", 2);
                Assert.That(Get<bool>(story, "IsShowing"), Is.False, "보스 등장 스토리도 건너뛴다");
                Assert.That(Call(flow, "Clear"), Is.EqualTo(true));
                Assert.That(State, Is.EqualTo("Clear"), "엔딩 없이 결과 화면으로 간다");
            }
            finally { enabled.SetValue(null, before); }
        }

        [Serializable] private sealed class CutId { public string id; }
        [Serializable] private sealed class CutList { public CutId[] cuts; }

        // 리뷰(#641): Resources 안의 파일은 쓰지 않아도 빌드에 들어간다. 카탈로그에 있는 컷만 남아 있어야 한다.
        [Test] public void StoryResourcesContainOnlyCatalogueCuts()
        {
            var catalogue = JsonUtility.FromJson<CutList>(Resources.Load<TextAsset>("StoryCutscenes/Catalogue").text);
            var expected = catalogue.cuts.Select(c => c.id).Concat(new[] { "Catalogue" });
            var actual = Resources.LoadAll<TextAsset>("StoryCutscenes").Select(a => a.name);
            Assert.That(actual, Is.EquivalentTo(expected));
        }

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
            Call(story, "OnBossTimeReached", 2);
            var reason = Enum.Parse(Find("Core.PauseReason"), "Selection");
            Call(flow, "Pause", reason);
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Call(flow, "IsPausedFor", reason), Is.EqualTo(true));
            Call(flow, "Resume", reason);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void FinalBossShowsItsCutOnlyOnce()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 2);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(10));
            Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 2);
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [TestCase(0)] [TestCase(1)]
        public void MidBossesShowNoFullScreenCut(int boss)
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", boss);
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void RestartResetsBossStoryHistory()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 2); Call(story, "SkipCurrentStory");
            Call(flow, "GameOver"); Call(flow, "StartGame");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 2);
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
        }

        [Test] public void TitleCancelsPendingStoryWithoutRestartingRun()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnBossTimeReached", 2);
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
            Call(story, "OnBossTimeReached", 2);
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

        [Test] public void MouseClicksNeverAdvanceOrSkipStory()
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
            var cut = Get<int>(story, "CurrentCut");
            // 예전 스킵 버튼 위치와 화면 아무 곳이든 클릭해도 대사가 넘어가거나 스토리가 끝나지 않는다. 키보드(Enter·Space)만 받는다.
            Call(view, "OnPointerClick", input); Call(story, "LateUpdate");
            input.position = new Vector2(Screen.width * .5f, Screen.height * .5f);
            Call(view, "OnPointerClick", input); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(cut));
            Call(story, "Advance");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True, "키보드 입력은 그대로 대사를 진행한다");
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
