using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SoulShift.Bosses.Tests
{
    public sealed class BgmPlaybackReviewTests
    {
        private Scene loadedScene;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (loadedScene.isLoaded) yield return SceneManager.UnloadSceneAsync(loadedScene);
            // 씬 로드 때 BossRewardGranter.Bootstrap(sceneLoaded)이 만드는 Granter는 씬 언로드로 지워지지 않아 직접 정리한다.
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behaviour != null && behaviour.GetType().Name == "BossRewardGranter") Object.DestroyImmediate(behaviour.gameObject);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator MainPlaybackAndPause()
        {
            const string path = "Assets/Scenes/Main.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            var scene = SceneManager.GetSceneByPath(path);
            loadedScene = scene;
            var bgm = scene.GetRootGameObjects().Single(root => root.name == "BgmDirector");
            var flow = scene.GetRootGameObjects().SelectMany(root => root.GetComponents<MonoBehaviour>())
                .Single(component => component != null && component.GetType().Name == "GameFlow");
            yield return null;
            yield return null;
            AssertTrack(bgm, "Mysterioso March");
            Call(flow, "OpenShop");
            yield return null;
            AssertTrack(bgm, "Mysterioso March");
            Call(flow, "BackToStart");
            Call(flow, "StartGame");
            yield return null;
            yield return null;
            AssertTrack(bgm, "Myst on the Moor");
            Call(flow, "Pause");
            Assert.That(bgm.GetComponents<AudioSource>().Any(source => source.isPlaying), Is.False);
            Call(flow, "Resume");
            AssertTrack(bgm, "Myst on the Moor");
            var selectionReason = flow.GetType().Assembly.GetType("SoulShift.Core.PauseReason");
            var selection = System.Enum.Parse(selectionReason, "Selection");
            var pause = flow.GetType().GetMethod("Pause", new[] { selectionReason });
            var resume = flow.GetType().GetMethod("Resume", new[] { selectionReason });
            var track = bgm.GetComponents<AudioSource>().Single(source => source.clip != null && source.clip.name == "Myst on the Moor");
            var beforeSelection = track.timeSamples;
            Assert.That(pause.Invoke(flow, new[] { selection }), Is.True);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(track.isPlaying, Is.True);
            Assert.That(track.timeSamples, Is.GreaterThan(beforeSelection));
            Call(flow, "Pause");
            Assert.That(track.isPlaying, Is.False);
            Call(flow, "Resume");
            Assert.That(track.isPlaying, Is.True);
            Assert.That(resume.Invoke(flow, new[] { selection }), Is.True);
            Assert.That(track.isPlaying, Is.True);
            Call(flow, "GameOver");
            Assert.That(track.isPlaying, Is.True, "Result screen must fade the playing track.");
            yield return WaitForSilence(bgm);
            Call(flow, "StartGame");
            yield return null;
            yield return null;
            AssertTrack(bgm, "Myst on the Moor");
            yield return new WaitForSecondsRealtime(.2f);
            Call(flow, "Clear");
            Assert.That(bgm.GetComponents<AudioSource>().Any(source => source.isPlaying), Is.True);
            yield return WaitForSilence(bgm);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator BossDialogueAndCombat()
        {
            const string path = "Assets/Scenes/Test/BossArrivalTest.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            var scene = SceneManager.GetSceneByPath(path);
            loadedScene = scene;
            var bgm = scene.GetRootGameObjects().Single(root => root.name == "BgmDirector");
            var components = scene.GetRootGameObjects().SelectMany(root => root.GetComponents<MonoBehaviour>()).Where(component => component != null).ToArray();
            var flow = components.Single(component => component.GetType().Name == "GameFlow");
            var clock = components.Single(component => component.GetType().Name == "RunClock");
            var times = (float[])clock.GetType().GetField("bossTimes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(clock);
            times[0] = .3f;
            Call(flow, "StartGame");
            yield return WaitForTrack(bgm, "Chase Pulse");
            yield return WaitForTrack(bgm, "The Descent");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [Test]
        public void BossMusicReturnsToForestAfterDefeatAndFinalDefeatStopsMusic()
        {
            var type = System.Type.GetType("SoulShift.Core.BgmDirector, Assembly-CSharp", true);
            var clockType = System.Type.GetType("SoulShift.Core.RunClock, Assembly-CSharp", true);
            var flowType = System.Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var root = new GameObject("BgmReview");
            root.SetActive(false);
            try
            {
                var flow = root.AddComponent(flowType);
                var clock = root.AddComponent(clockType);
                var bgm = root.AddComponent(type);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                type.GetField("gameFlow", flags).SetValue(bgm, flow);
                type.GetField("runClock", flags).SetValue(bgm, clock);
                var state = flowType.GetProperty("State");
                state.SetValue(flow, System.Enum.Parse(state.PropertyType, "Play"));
                var elapsed = clockType.GetProperty("Elapsed");
                var select = type.GetMethod("SelectStage", flags);
                var spawn = type.GetMethod("OnBossSpawned", flags);
                var defeat = type.GetMethod("OnBossDefeated", flags);
                var mid1 = new GameObject("Mid1");
                var mid2 = new GameObject("Mid2");
                var final = new GameObject("Final");
                mid1.transform.SetParent(root.transform);
                mid2.transform.SetParent(root.transform);
                final.transform.SetParent(root.transform);
                string Stage() => select.Invoke(bgm, null)?.ToString();

                Assert.That(Stage(), Is.EqualTo("Forest"));
                elapsed.SetValue(clock, 301f);
                Assert.That(Stage(), Is.EqualTo("Forest"), "보스 시각이 지나도 보스가 없으면 숲");
                spawn.Invoke(bgm, new object[] { 0, mid1 });
                Assert.That(Stage(), Is.EqualTo("Intensified1"));
                defeat.Invoke(bgm, new object[] { 0, 0, 0 });
                Assert.That(Stage(), Is.EqualTo("Forest"), "중간 보스 1 처치 후 숲 복귀");

                elapsed.SetValue(clock, 601f);
                spawn.Invoke(bgm, new object[] { 1, mid2 });
                Assert.That(Stage(), Is.EqualTo("Intensified2"));
                defeat.Invoke(bgm, new object[] { 1, 0, 0 });
                Assert.That(Stage(), Is.EqualTo("Forest"), "중간 보스 2 처치 후 숲 복귀");

                // 겹친 보스: 뒤 단계 곡을 쓰고, 그 보스만 잡으면 남은 보스 곡으로 내려간다.
                spawn.Invoke(bgm, new object[] { 0, mid1 });
                spawn.Invoke(bgm, new object[] { 1, mid2 });
                Assert.That(Stage(), Is.EqualTo("Intensified2"));
                defeat.Invoke(bgm, new object[] { 1, 0, 0 });
                Assert.That(Stage(), Is.EqualTo("Intensified1"));
                defeat.Invoke(bgm, new object[] { 0, 0, 0 });

                elapsed.SetValue(clock, 901f);
                spawn.Invoke(bgm, new object[] { 2, final });
                Assert.That(Stage(), Is.EqualTo("FinalBoss"));
                defeat.Invoke(bgm, new object[] { 2, 0, 0 });
                Assert.That(select.Invoke(bgm, null), Is.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void EarlyBossSwitchesMusicAfterEntranceEnds()
        {
            var type = System.Type.GetType("SoulShift.Core.BgmDirector, Assembly-CSharp", true);
            var clockType = System.Type.GetType("SoulShift.Core.RunClock, Assembly-CSharp", true);
            var flowType = System.Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var entranceType = System.Type.GetType("SoulShift.Integration.BossEntrance, Assembly-CSharp", true);
            var root = new GameObject("BgmEarlyBossReview");
            root.SetActive(false);
            try
            {
                var flow = root.AddComponent(flowType);
                var clock = root.AddComponent(clockType);
                var bgm = root.AddComponent(type);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                type.GetField("gameFlow", flags).SetValue(bgm, flow);
                type.GetField("runClock", flags).SetValue(bgm, clock);
                var state = flowType.GetProperty("State");
                state.SetValue(flow, System.Enum.Parse(state.PropertyType, "Play"));
                var elapsed = clockType.GetProperty("Elapsed");
                var select = type.GetMethod("SelectStage", flags);
                var spawn = type.GetMethod("OnBossSpawned", flags);
                var defeat = type.GetMethod("OnBossDefeated", flags);
                // 비활성 부모 아래라 Awake가 돌지 않으므로 IsPlaying만 직접 바꿔 등장 연출 중/종료를 흉내 낸다.
                var mid1 = new GameObject("EarlyMid1");
                mid1.transform.SetParent(root.transform);
                var entrance = mid1.AddComponent(entranceType);
                var isPlaying = entranceType.GetProperty("IsPlaying");
                string Stage() => select.Invoke(bgm, null)?.ToString();

                // 보스 시각(300초)보다 앞당겨 나온 보스: 등장 연출 중에는 숲 곡을 유지한다.
                elapsed.SetValue(clock, 100f);
                isPlaying.SetValue(entrance, true);
                spawn.Invoke(bgm, new object[] { 0, mid1 });
                Assert.That(Stage(), Is.EqualTo("Forest"), "앞당긴 보스는 등장 연출 중 숲 곡 유지");

                // 연출이 끝나면 보스 곡으로 바뀐다.
                isPlaying.SetValue(entrance, false);
                Assert.That(Stage(), Is.EqualTo("Intensified1"), "앞당긴 보스는 등장 연출 종료 뒤 보스 곡");

                // 연출이 아직 진행 중이어도 보스 시각이 지나면 바로 보스 곡이다.
                isPlaying.SetValue(entrance, true);
                elapsed.SetValue(clock, 301f);
                Assert.That(Stage(), Is.EqualTo("Intensified1"), "보스 시각에 나온 보스는 연출 중에도 보스 곡");

                defeat.Invoke(bgm, new object[] { 0, 0, 0 });
                Assert.That(Stage(), Is.EqualTo("Forest"), "처치 후 숲 복귀");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void AllClipsImport()
        {
            foreach (var name in new[] { "Mysterioso March", "Myst on the Moor", "Chase Pulse", "The Descent",
                         "Volatile Reaction", "Darkling", "Comfortable Mystery" })
            {
                var clip = Resources.Load<AudioClip>("SoulShiftBgm/" + name);
                Assert.That(clip, Is.Not.Null, name);
                Assert.That(clip.length, Is.GreaterThan(60f), name);
            }
        }

        private static void Call(Component component, string name) =>
            Assert.That(component.GetType().GetMethod(name, System.Type.EmptyTypes).Invoke(component, null), Is.True);

        private static void AssertTrack(GameObject bgm, string name) =>
            Assert.That(bgm.GetComponents<AudioSource>().Any(source => source.isPlaying && source.clip != null && source.clip.name == name), Is.True, name);

        private static IEnumerator WaitForTrack(GameObject bgm, string name)
        {
            var deadline = Time.realtimeSinceStartup + 20f;
            while (!bgm.GetComponents<AudioSource>().Any(source => source.isPlaying && source.clip != null && source.clip.name == name) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            AssertTrack(bgm, name);
        }

        private static IEnumerator WaitForSilence(GameObject bgm)
        {
            var sources = bgm.GetComponents<AudioSource>();
            var deadline = Time.realtimeSinceStartup + 5f;
            while (sources.Any(source => source.isPlaying) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(sources.Any(source => source.isPlaying), Is.False, "Result screen BGM did not finish fading.");
        }
    }
}
