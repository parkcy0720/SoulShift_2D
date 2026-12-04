#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public sealed class StoryMainGameplayTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<string> errors = new List<string>();
        private readonly List<string> checks = new List<string>();
        private bool previousIgnore;
        private static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift." + name)).First(t => t != null);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Flags)
            .First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static U Get<U>(object target, string name) => (U)target.GetType().GetProperty(name, Flags).GetValue(target);
        private static Component Find(string name) => Object.FindAnyObjectByType(T(name)) as Component;
        private static void Set(object target, string name, object value) => target.GetType().GetProperty(name, Flags).SetValue(target, value);
        private static bool Showing(Component story) => Get<bool>(story, "IsShowing");
        private static int Cut(Component story) => Get<int>(story, "CurrentCut");

        // 테스트 실행 중에는 스토리 자동 재생이 막혀 있다(StoryTestRunGuard). 이 시험은 스토리를 확인하므로 켠다.
        private static PropertyInfo SuppressStory => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("SuppressStoryForTests");
        private static PropertyInfo StoryEnabledSetting => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("StoryEnabled");
        private bool previousSuppress, previousEnabled;

        [SetUp] public void Setup()
        {
            previousSuppress = (bool)SuppressStory.GetValue(null);
            SuppressStory.SetValue(null, false);
            // 사용자 설정(설정 화면의 스토리 끄기)이 시험 결과를 바꾸지 않게 켜 두고, 끝나면 원래 값으로 되돌린다.
            previousEnabled = (bool)StoryEnabledSetting.GetValue(null);
            StoryEnabledSetting.SetValue(null, true);
            previousIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += RecordError;
        }
        private void RecordError(string message, string trace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            // Existing skill serialization warnings are unrelated to the story; every other runtime error fails this test.
            if (message.StartsWith("The same field name is serialized multiple times") && message.Contains("subscribedSource")) return;
            errors.Add(message + "\n" + trace);
        }
        [TearDown] public void Cleanup()
        {
            Application.logMessageReceived -= RecordError;
            LogAssert.ignoreFailingMessages = previousIgnore;
            SuppressStory.SetValue(null, previousSuppress);
            StoryEnabledSetting.SetValue(null, previousEnabled);
            Directory.CreateDirectory("reports/StoryGameplay_Integration_512");
            File.WriteAllLines("reports/StoryGameplay_Integration_512/Main_Playthrough.txt", checks.Concat(errors.Select(e => "ERROR: " + e)));
            Time.timeScale = 1;
        }

        [UnityTest]
        public IEnumerator MainRunsIntroPossessionCollapseScheduledBossesAndSixEndingCuts()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Find("Core.GameFlow");
            var clock = Find("Core.RunClock");
            var story = flow.GetComponent(T("UI.Story.StoryGameplayController"));
            Assert.That(story, Is.Not.Null, "Main must have its story controller connected");
            Call(flow, "StartGame");
            Assert.That(Showing(story), Is.True);
            Assert.That(Cut(story), Is.EqualTo(0));
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(Get<float>(clock, "Elapsed"), Is.EqualTo(0));
            Capture(story, "Main_Intro");
            Call(story, "SkipCurrentStory");
            Assert.That(Get<bool>(flow, "IsPlaying"), Is.True);
            checks.Add("PASS: Main intro opens before run time; bottom skip starts the run");

            var player = Find("Player.PlayerStateController");
            Set(player, "IsDamageBlockedForTesting", true);
            Set(player, "IsSoulTimerSuspended", true);
            Set(player, "IsAttackSuspended", true);
            var spawner = Find("Core.SpawnDirector") as Behaviour;
            if (spawner != null) spawner.enabled = false;
            var possession = player.GetComponent(T("Player.PossessionSystem"));
            var effect = player.GetComponent(T("Player.PossessionEffect"));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PlayerTestCorpse.prefab");
            var corpse = Object.Instantiate(prefab, player.transform.position + Vector3.right * 1.3f, Quaternion.identity);
            var body = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Call(corpse.GetComponent(T("Player.PlayerTestCorpse")), "SetBody", body);
            Physics2D.SyncTransforms();
            Assert.That(Call(possession, "TryPossess"), Is.EqualTo(true));
            Assert.That(story.GetType().GetField("firstPossessedBody", Flags).GetValue(story), Is.SameAs(body),
                "실제 Possessed 이벤트로 빙의한 몸이 스토리에 전달된다");
            var deadline = Time.realtimeSinceStartup + 8;
            while (Get<bool>(effect, "IsPlaying") && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(Showing(story), Is.False, "Story must wait for the real possession animation");
                yield return null;
            }
            Assert.That(Get<bool>(effect, "IsPlaying"), Is.False);
            var selection = Find("UI.SkillSelectionController");
            Assert.That(Get<bool>(selection, "IsOpen"), Is.True);
            Assert.That(Showing(story), Is.False);
            Call(selection, "CancelSelection");
            deadline = Time.realtimeSinceStartup + 2;
            while (!Showing(story) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Cut(story), Is.EqualTo(6));
            Call(story, "SkipCurrentStory");
            checks.Add("PASS: Real possession animation -> actual skill selection -> first-possession story -> resume");

            var collapse = player.GetComponent(T("Player.CollapseSystem"));
            Assert.That(Call(collapse, "TrySetValueForTesting", 25f), Is.EqualTo(true));
            yield return null; yield return null;
            Assert.That(Showing(story), Is.True);
            Assert.That(Cut(story), Is.EqualTo(9));
            Call(story, "SkipCurrentStory");
            checks.Add("PASS: Actual collapse threshold opens warning once and skip resumes play");

            var director = Find("Bosses.BossDirector");
            var arrival = director.GetComponent(T("Bosses.BossArrivalSequence"));
            for (var index = 0; index < 3; index++)
            {
                var bossTime = (float)Call(clock, "GetBossTime", index);
                Call(clock, "JumpTo", bossTime);
                // 리뷰(#670): 중간 보스(인덱스 0·1)는 전체 화면 컷 없이 등장·전투가 진행되고, 컷은 최종 보스(인덱스 2)에만 나온다.
                var hasCut = index == 2;
                if (hasCut)
                {
                    deadline = Time.realtimeSinceStartup + 3;
                    while (!Showing(story) && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(Showing(story), Is.True, "Scheduled story missing: " + index);
                    Assert.That(Cut(story), Is.EqualTo(10 + index));
                    Assert.That(Get<float>(clock, "Elapsed"), Is.InRange(bossTime, bossTime + .5f));
                    Capture(story, "Main_Boss_" + index);
                    Call(story, "SkipCurrentStory");
                }
                deadline = Time.realtimeSinceStartup + 35;
                while ((!((bool)Call(director, "HasSpawned", index)) || Get<bool>(arrival, "IsCinematic")) && Time.realtimeSinceStartup < deadline)
                {
                    if (!hasCut) Assert.That(Showing(story), Is.False, "Mid boss must not open a full-screen cut: " + index);
                    yield return null;
                }
                Assert.That(Call(director, "HasSpawned", index), Is.EqualTo(true));
                Assert.That(Get<bool>(arrival, "IsCinematic"), Is.False, "Existing boss entrance must resume after story");
                var health = Object.FindObjectsByType(T("Enemies.EnemyHealth"), FindObjectsSortMode.None).Cast<Component>()
                    .First(h => h.GetComponent(T("Integration.BossEntrance")) != null && Get<bool>(h, "IsAlive"));
                var damage = Activator.CreateInstance(T("Combat.DamageInfo"), new object[] { 1000000f, player.gameObject });
                Assert.That(Call(health, "TryTakeDamage", damage), Is.EqualTo(true));
                checks.Add("PASS: RunClock " + bossTime + " seconds -> " + (hasCut ? "cut " + (10 + index) : "no cut") + " -> original entrance/fight -> boss defeated");
                if (index < 2) yield return new WaitForSecondsRealtime(1.5f);
            }
            deadline = Time.realtimeSinceStartup + 8;
            while (!Showing(story) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Showing(story), Is.True, "Final boss death must open ending before results");
            var seen = new List<int>();
            for (var steps = 0; Showing(story) && steps < 70; steps++)
            {
                if (!seen.Contains(Cut(story))) { seen.Add(Cut(story)); Capture(story, "Main_Ending_" + Cut(story)); }
                Call(story, "Advance");
            }
            CollectionAssert.AreEqual(new[] { 13, 14, 15, 16, 17, 18 }, seen);
            Assert.That(Get<object>(flow, "State").ToString(), Is.EqualTo("Clear"));
            var screens = Find("UI.GameScreenController");
            var clearPanel = screens.GetType().GetField("clearPanel", Flags).GetValue(screens);
            Assert.That(Get<bool>(clearPanel, "IsVisible"), Is.True, "The actual Clear result panel must be visible");
            checks.Add("PASS: Real final-boss death -> all six revised ending cuts -> Clear results");
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // 리뷰(#641): Main에서 엔딩을 건너뛰어도 클리어 결과 화면까지 이어진다.
        [UnityTest, Timeout(30000)]
        public IEnumerator MainSkippedEndingReachesClearResults()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            try
            {
                var flow = Find("Core.GameFlow");
                var story = flow.GetComponent(T("UI.Story.StoryGameplayController"));
                Call(flow, "StartGame");
                Call(story, "SkipCurrentStory");
                yield return null;
                Call(flow, "Clear");
                Assert.That(Showing(story), Is.True, "클리어 전에 엔딩이 열린다");
                Assert.That(Cut(story), Is.EqualTo(13), "엔딩 첫 컷");
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(Get<object>(flow, "State").ToString(), Is.EqualTo("Pause"), "엔딩 중에는 결과 화면으로 넘어가지 않는다");
                Call(story, "SkipCurrentStory");
                yield return null;
                yield return null;
                Assert.That(Showing(story), Is.False);
                Assert.That(Get<object>(flow, "State").ToString(), Is.EqualTo("Clear"));
                var screens = Find("UI.GameScreenController");
                var clearPanel = screens.GetType().GetField("clearPanel", Flags).GetValue(screens);
                Assert.That(Get<bool>(clearPanel, "IsVisible"), Is.True, "건너뛰어도 클리어 결과 화면이 보인다");
                checks.Add("PASS: Main ending skip -> Clear results");
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
            }
            finally
            {
                Time.timeScale = 1f;
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }

        private static void Capture(Component story, string name)
        {
            var screen = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
            Call(screen, "Draw", 5f, 0, 999f);
            var texture = (Texture2D)screen.GetType().GetField("texture", Flags).GetValue(screen);
            Directory.CreateDirectory("reports/StoryGameplay_Integration_512");
            File.WriteAllBytes("reports/StoryGameplay_Integration_512/" + name + "_320.png", texture.EncodeToPNG());
        }
    }
}
#endif
