#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>#682: 실제 Main의 경고 이벤트·뱅크·정지·재시작 연결. 청취 품질은 자동 판정하지 않는다.</summary>
    public sealed class WaveSirenPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, view, bank, bindings, wave;
        private int accepted;
        private Action<string> handler;
        private static Type Core(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object o, string name, params object[] args) =>
            o.GetType().GetMethods(Flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(o, args);
        private static object Get(object o, string name) => o.GetType().GetProperty(name).GetValue(o);
        private AudioSource Siren => bank.GetComponentsInChildren<AudioSource>().FirstOrDefault(v => v.clip != null && v.clip.name == "wave.siren");

        private bool SirenPlaying => bank.GetComponentsInChildren<AudioSource>().Any(v => v.clip != null && v.clip.name == "wave.siren" && v.isPlaying);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Core("Core.GameSettings").GetProperty("SuppressStoryForTests").SetValue(null, true);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = (Component)Object.FindFirstObjectByType(Core("Core.GameFlow"));
            bank = (Component)Object.FindFirstObjectByType(Core("Player.SoulSfx"));
            bindings = (Component)Object.FindFirstObjectByType(Core("Player.SoulSfxBindings"));
            view = (Component)Object.FindFirstObjectByType(Core("UI.WaveWarningView"));
            Assert.That(bindings, Is.Not.Null); Assert.That(view, Is.Not.Null); Assert.That(bank, Is.Not.Null);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;
            yield return null;
            wave = (Component)Object.FindFirstObjectByType(Core("Core.WaveEventController"));
            if (wave == null) wave = new GameObject("682 Test Wave").AddComponent(Core("Core.WaveEventController"));
            Call(view, "Bind", wave);
            Call(bindings, "Scan");
            Call(bank, "StopAll");
            handler = id => { if (id == "wave.siren") accepted++; };
            Core("Player.SoulSfx").GetEvent("Accepted").AddEventHandler(null, handler);
            accepted = 0;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (handler != null) Core("Player.SoulSfx").GetEvent("Accepted").RemoveEventHandler(null, handler);
            Core("Core.GameSettings").GetProperty("SuppressStoryForTests").SetValue(null, false);
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator WaveStarted_ShownAndSirenAreAcceptedInTheSameFrame_OnlyOneSubscription()
        {
            for (var i = 0; i < 3; i++) Call(bindings, "Scan");
            var listeners = ((Action)view.GetType().GetField("Shown", Flags).GetValue(view)).GetInvocationList();
            Assert.That(listeners.Count(x => ReferenceEquals(x.Target, bindings)), Is.EqualTo(1));
            ((Action)wave.GetType().GetField("WaveStarted", Flags).GetValue(wave))?.Invoke();
            Assert.That(Get(view, "IsVisible"), Is.EqualTo(true));
            Assert.That(accepted, Is.EqualTo(1), "Shown 호출과 같은 프레임에 한 번 승인");
            Assert.That(Siren, Is.Not.Null);
            Assert.That(Siren.loop, Is.False); Assert.That(Siren.pitch, Is.EqualTo(1));
            yield return null;
            Assert.That(accepted, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ThreeSeconds_PlayOnceAndFinish_WithoutLooping()
        {
            Call(view, "Show");
            Assert.That(accepted, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(SirenPlaying, Is.True);
            yield return new WaitForSecondsRealtime(3.15f);
            Assert.That(SirenPlaying, Is.False);
            Assert.That(accepted, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PauseDuringSiren_StopsImmediately_RejectsNewPlayback_AndDoesNotResumeTail()
        {
            Call(view, "Show");
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(SirenPlaying, Is.True);
            Call(flow, "Pause");
            Assert.That(SirenPlaying, Is.False);
            yield return new WaitForSecondsRealtime(.2f);
            Call(view, "Show");
            Assert.That(accepted, Is.EqualTo(1), "정지 중 새 소리는 거부한다");
            Call(flow, "Resume");
            yield return null;
            Assert.That(SirenPlaying, Is.False, "재개해도 처음부터/남은 부분을 다시 재생하지 않는다");
        }

        [UnityTest]
        public IEnumerator GameOverAndRestart_ClearTheOldSiren_AndAllowTheNextWave()
        {
            Call(view, "Show");
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(SirenPlaying, Is.True);
            Call(flow, "GameOver");
            Assert.That(SirenPlaying, Is.False);
            Call(flow, "StartGame");
            yield return null;
            Assert.That(SirenPlaying, Is.False);
            Call(view, "Show");
            Assert.That(accepted, Is.EqualTo(2));
            Assert.That(SirenPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator RunResetRequested_ClearsThePlayingVoiceAndRepeatGate()
        {
            Call(view, "Show");
            Assert.That(accepted, Is.EqualTo(1));
            ((Action)flow.GetType().GetField("RunResetRequested", Flags).GetValue(flow))?.Invoke();
            Assert.That(SirenPlaying, Is.False);
            Call(view, "Show");
            Assert.That(accepted, Is.EqualTo(2));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DisabledAndDestroyedBindings_DoNotPlaySiren()
        {
            ((Behaviour)bindings).enabled = false;
            Call(view, "Show");
            Assert.That(accepted, Is.Zero);
            Object.DestroyImmediate(bindings);
            var listeners = (Action)view.GetType().GetField("Shown", Flags).GetValue(view);
            Assert.That(listeners == null || !listeners.GetInvocationList().Any(x => ReferenceEquals(x.Target, bindings)), Is.True);
            Call(view, "Show");
            Assert.That(accepted, Is.Zero);
            yield return null;
        }
    }
}
#endif
