#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// 도입·엔딩 스토리 BGM(#334): 실제 Main에서 스토리가 나오는 동안 스토리 곡(BgmStage.Story)이 나오고,
    /// 건너뛰면 그 장면 곡(숲)으로, 스토리 중 타이틀로 나가면 타이틀 곡으로 돌아가 이전 곡이 남지 않는다.
    /// </summary>
    public sealed class StoryBgmPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift." + name)).First(t => t != null);
        private static Component Find(string name) => Object.FindAnyObjectByType(T(name)) as Component;
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Flags)
            .First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static object Get(object target, string name) => target.GetType().GetProperty(name, Flags).GetValue(target);

        // 테스트 실행 중에는 스토리 자동 재생이 막혀 있다(StoryTestRunGuard). 이 시험은 스토리를 확인하므로 켠다.
        private static PropertyInfo SuppressStory => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("SuppressStoryForTests");
        private static PropertyInfo StoryEnabled => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("StoryEnabled");
        private bool previousSuppress, previousEnabled, previousIgnore;

        [SetUp]
        public void SetUp()
        {
            previousSuppress = (bool)SuppressStory.GetValue(null);
            previousEnabled = (bool)StoryEnabled.GetValue(null);
            SuppressStory.SetValue(null, false);
            StoryEnabled.SetValue(null, true);
            previousIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            SuppressStory.SetValue(null, previousSuppress);
            StoryEnabled.SetValue(null, previousEnabled);
            LogAssert.ignoreFailingMessages = previousIgnore;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator StoryTrackPlaysDuringIntro_AndReturnsAfterSkipOrLeavingToTitle()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Find("Core.GameFlow");
            var bgm = Find("Core.BgmDirector");
            var story = flow.GetComponent(T("UI.Story.StoryGameplayController"));
            Assert.That(story, Is.Not.Null);
            string Stage() => Get(bgm, "CurrentStage")?.ToString();
            yield return null;
            Assert.That(Stage(), Is.EqualTo("Title"), "타이틀에서는 타이틀 곡");

            Call(flow, "StartGame");
            yield return null;
            yield return null;
            Assert.That((bool)Get(story, "IsShowing"), Is.True, "도입 스토리가 나온다");
            Assert.That(Stage(), Is.EqualTo("Story"), "도입 스토리 동안 스토리 곡");

            Call(story, "SkipCurrentStory");
            yield return null;
            yield return null;
            Assert.That((bool)Get(flow, "IsPlaying"), Is.True);
            Assert.That(Stage(), Is.EqualTo("Forest"), "건너뛰면 숲 곡으로 돌아온다");

            // 새 런의 도입 스토리 도중 타이틀로 나가면 스토리 곡이 남지 않는다.
            Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
            Call(flow, "StartGame");
            yield return null;
            yield return null;
            Assert.That((bool)Get(story, "IsShowing"), Is.True, "재시작에도 도입 스토리가 나온다");
            Assert.That(Stage(), Is.EqualTo("Story"));
            Assert.That(Call(flow, "BackToStart"), Is.EqualTo(true));
            yield return null;
            yield return null;
            Assert.That((bool)Get(story, "IsShowing"), Is.False, "타이틀로 나가면 스토리를 닫는다");
            Assert.That(Stage(), Is.EqualTo("Title"), "이전 스토리 곡이 남지 않고 타이틀 곡으로 돌아간다");
        }
    }
}
#endif
