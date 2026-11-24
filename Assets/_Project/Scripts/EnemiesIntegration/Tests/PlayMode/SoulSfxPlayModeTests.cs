#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    public sealed class SoulSfxPlayModeTests
    {
        private GameObject root, flowRoot;
        private Component bank, flow;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Core(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Call(object target, string method, params object[] args)
            => target.GetType().GetMethods(Flags).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private bool Play(string key) => (bool)Call(bank, "TryPlay", key, .5f, false);
        private int Active => (int)bank.GetType().GetProperty("ActiveVoiceCount").GetValue(bank);
        [Serializable] private sealed class CueManifest { public CueEntry[] entries; }
        [Serializable] private sealed class CueEntry { public string path; }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            flowRoot = new GameObject("SfxTestFlow");
            flow = flowRoot.AddComponent(Core("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");
            root = new GameObject("SfxTestBank");
            bank = root.AddComponent(Core("SoulShift.Player.SoulSfx"));
        }
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root); Object.DestroyImmediate(flowRoot); Time.timeScale = 1f;
        }

        [Test]
        public void EveryCue_ImportsAsFiniteNonSilentPcm_WithHeadroomAndSmoothEdges()
        {
            var paths = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Project/Audio/Resources/SoulSfx" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var json = File.ReadAllText("Assets/_Project/Audio/sfx_manifest.json");
            var manifest = JsonUtility.FromJson<CueManifest>("{\"entries\":" + json + "}");
            var expected = manifest.entries.Select(c => c.path).Concat(new[] {
                "Assets/_Project/Audio/Resources/SoulSfx/player.stack_levelup.wav",
                "Assets/_Project/Audio/Resources/SoulSfx/player.stack_unlock.wav" }); // #427 별도 제작 두 클립
            CollectionAssert.AreEquivalent(expected.Distinct(StringComparer.Ordinal), paths, "manifest와 별도 빙의 스택 클립이 빠짐없이 import되어야 한다");
            foreach (var path in paths)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                Assert.That(clip.channels, Is.EqualTo(1), path);
                Assert.That(clip.frequency, Is.EqualTo(44100), path);
                var samples = new float[clip.samples];
                Assert.That(clip.GetData(samples, 0), Is.True, path);
                Assert.That(samples.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), Is.True, path);
                Assert.That(samples.Max(v => Mathf.Abs(v)), Is.InRange(.01f, .43f), path);
                Assert.That(Mathf.Abs(samples[0]) + Mathf.Abs(samples[samples.Length - 1]), Is.LessThan(.001f), path);
                Assert.That(Resources.Load<AudioClip>("SoulSfx/" + clip.name), Is.EqualTo(clip), path);
            }
        }

        [UnityTest]
        public IEnumerator VoicePool_IsBounded_RejectsRepeats_AndDoesNotStealTails()
        {
            yield return null;
            Assert.That(Play("cinematic.rumble"), Is.True);
            Assert.That(Play("cinematic.rumble"), Is.False);
            var keys = new[] { "result.clear", "result.game_over", "boss.death", "boss.warden.arrival",
                "boss.inspector.arrival", "boss.hunter.arrival", "cinematic.portal", "cinematic.field",
                "ambient.wind", "ambient.leaves", "boss.shockwave" };
            foreach (var key in keys) Assert.That(Play(key), Is.True, key);
            Assert.That(Active, Is.EqualTo(12));
            var before = root.GetComponentsInChildren<AudioSource>().Select(s => s.clip).ToArray();
            Assert.That(Play("attack.knight"), Is.False);
            CollectionAssert.AreEqual(before, root.GetComponentsInChildren<AudioSource>().Select(s => s.clip).ToArray());
            Assert.That(root.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(12));
        }

        [UnityTest]
        public IEnumerator BossWarning_PlaysWhenPoolIsFull_WithoutCuttingPresentationOrOtherPriority()
        {
            yield return null;
            var playPriority = bank.GetType().GetMethod("PlayPriority", BindingFlags.Static | BindingFlags.Public);
            // 표시용 1개 + 우선 1개 + 일반 전투음 10개로 12개를 모두 채운다.
            Assert.That((bool)Call(bank, "TryPlay", "result.clear", .5f, true), Is.True);
            Assert.That((bool)playPriority.Invoke(null, new object[] { "boss.hunter.arrival", .5f }), Is.True);
            var combat = new[] { "cinematic.rumble", "result.game_over", "boss.death", "boss.warden.arrival",
                "boss.inspector.arrival", "cinematic.portal", "cinematic.field", "ambient.wind", "ambient.leaves", "boss.shockwave" };
            foreach (var key in combat) Assert.That(Play(key), Is.True, key);
            Assert.That(Active, Is.EqualTo(12));
            Assert.That(Play("attack.knight"), Is.False, "일반 소리는 여전히 꼬리를 끊지 않는다");

            Assert.That((bool)playPriority.Invoke(null, new object[] { "boss.warning", .4f }), Is.True, "보스 예고음 우선");
            var clips = root.GetComponentsInChildren<AudioSource>().Where(s => s.isPlaying).Select(s => s.clip.name).ToArray();
            Assert.That(clips, Has.Member("boss.warning"));
            Assert.That(clips, Has.Member("result.clear"), "표시용 소리는 끊지 않는다");
            Assert.That(clips, Has.Member("boss.hunter.arrival"), "다른 우선 소리는 끊지 않는다");
            Assert.That(Active, Is.EqualTo(12));
        }

        [UnityTest]
        public IEnumerator PauseAndRestart_StopOldVoices_RejectCombatWhilePaused_AndAllowUi()
        {
            yield return null;
            Assert.That(Play("cinematic.rumble"), Is.True);
            // Use the real shared pause API, then real run reset event.
            var reason = Enum.Parse(Core("SoulShift.Core.PauseReason"), "Selection");
            Call(flow, "Pause", reason);
            Assert.That(Active, Is.Zero);
            Assert.That(Play("attack.soul"), Is.False);
            Assert.That((bool)Call(bank, "TryPlay", "skill.acquire", .4f, true), Is.True);
            Call(bank, "StopAll");
            Call(flow, "Resume", reason);
            Assert.That(Play("cinematic.rumble"), Is.True);
            Call(flow, "GameOver");
            Assert.That(Active, Is.Zero);
            Call(flow, "StartGame");
            Assert.That(Play("cinematic.rumble"), Is.True);
            ((Behaviour)bank).enabled = false;
            Assert.That(Active, Is.Zero);
            Assert.That(Play("attack.soul"), Is.False);
        }

        // 피치를 바꿔 재생해도 그 한 번뿐이고, 다음 재생은 기본 피치(1)로 돌아온다.
        [UnityTest]
        public IEnumerator PlayWithPitch_AppliesToThatPlayOnly()
        {
            yield return null;
            var playWithPitch = bank.GetType().GetMethod("PlayWithPitch", BindingFlags.Static | BindingFlags.Public);
            Assert.That((bool)playWithPitch.Invoke(null, new object[] { "player.stack_unlock", 1f, 1.3f, true }), Is.True);
            var pitched = root.GetComponentsInChildren<AudioSource>().Single(s => s.isPlaying && s.clip != null && s.clip.name == "player.stack_unlock");
            Assert.That(pitched.pitch, Is.EqualTo(1.3f).Within(0.001f));
            Assert.That((bool)Call(bank, "TryPlay", "player.stack_levelup", 1f, true), Is.True);
            var normal = root.GetComponentsInChildren<AudioSource>().Single(s => s.isPlaying && s.clip != null && s.clip.name == "player.stack_levelup");
            Assert.That(normal.pitch, Is.EqualTo(1f).Within(0.001f), "다음 재생은 기본 피치");
        }

        // #466 리뷰: 빙의 스택 소리는 능력 선택 화면(Selection 정지)에서는 끝까지 들리고, ESC 메뉴 정지와 새 판에서는 끊긴다.
        [UnityTest]
        public IEnumerator StackSound_SurvivesSelectionPause_ButStopsOnMenuPauseAndNewRun()
        {
            yield return null;
            var pauseReason = Core("SoulShift.Core.PauseReason");
            Assert.That((bool)Call(bank, "TryPlay", "player.stack_levelup", .6f, true), Is.True);
            Call(flow, "Pause", Enum.Parse(pauseReason, "Selection"));
            Assert.That(Active, Is.EqualTo(1), "능력 선택 화면에서는 스택 소리가 이어진다");
            Call(flow, "Resume", Enum.Parse(pauseReason, "Selection"));

            Assert.That((bool)Call(bank, "TryPlay", "player.stack_unlock", .6f, true), Is.True);
            Assert.That(Active, Is.EqualTo(2));
            Call(flow, "Pause", Enum.Parse(pauseReason, "Menu"));
            // 메뉴 정지는 ui.pause 소리를 따로 내므로 개수 대신 스택 소리만 남지 않았는지 본다.
            var playing = root.GetComponentsInChildren<AudioSource>().Where(s => s.isPlaying && s.clip != null).Select(s => s.clip.name).ToArray();
            Assert.That(playing.Any(name => name.StartsWith("player.stack_")), Is.False, "ESC 메뉴 정지에서는 스택 소리가 끊긴다: " + string.Join(",", playing));
            Call(flow, "Resume", Enum.Parse(pauseReason, "Menu"));

            yield return new WaitForSecondsRealtime(.2f); // 같은 소리의 재생 간격 제한(0.14초)을 넘긴다.
            Assert.That((bool)Call(bank, "TryPlay", "player.stack_levelup", .6f, true), Is.True);
            Call(flow, "GameOver");
            Call(flow, "StartGame"); // 결과 화면에서 새 판을 시작하면 런 초기화가 일어나 남은 소리를 모두 정리한다.
            Assert.That(Active, Is.Zero, "새 판에서는 스택 소리가 남지 않는다");
        }

        [Test]
        public void InvalidGain_IsRejectedWithoutSpawningVoices()
        {
            foreach (var gain in new[] { float.NaN, float.PositiveInfinity, -1f, 0f })
                Assert.That((bool)Call(bank, "TryPlay", "ui.confirm", gain, true), Is.False);
            Assert.That(Active, Is.Zero);
        }
    }
}
#endif
