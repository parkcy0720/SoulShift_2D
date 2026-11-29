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

namespace SoulShift.Core.Tests
{
    /// <summary>실제 보스 프리팹에서 선이동 중 정지·숨김, 취소 복구와 지연 후 포탈 1회를 확인한다.</summary>
    public class BossEntrancePresentationPlayModeTests
    {
        private GameObject boss;
        private Component entrance;
        private GameObject feelHost;
        private SpriteRenderer[] originallyVisible;
        private static readonly BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private object Get(string name) => entrance.GetType().GetProperty(name).GetValue(entrance);
        private void Begin(float seconds) => Assert.That((bool)entrance.GetType().GetMethod("BeginAfterFocus").Invoke(entrance, new object[] { Vector2.down, seconds }), Is.True);
        private IEnumerator WaitForPresentation()
        {
            var deadline = Time.realtimeSinceStartup + 5f;
            while (!(bool)Get("HasPresentationStarted"))
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "선이동 후 표시가 시작되어야 한다");
                yield return null;
            }
        }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab"));
            entrance = boss.GetComponents<Component>().First(c => c.GetType().Name == "BossEntrance");
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
                if (new[] { "BossPatternController", "BossAttackSequence", "BossMeleeDamageAdapter" }.Contains(behaviour.GetType().Name)) behaviour.enabled = false;
            originallyVisible = boss.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.enabled).ToArray();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (boss != null) Object.DestroyImmediate(boss);
            if (feelHost != null) Object.DestroyImmediate(feelHost);
            foreach (var obj in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (obj != null && obj.name == "BossSpriteFx") Object.DestroyImmediate(obj.gameObject);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator Lead_HidesBodyThenStartsOnePortal()
        {
            Begin(.75f);
            Assert.That((bool)Get("IsPlaying"), Is.True);
            Assert.That((bool)Get("HasPresentationStarted"), Is.False);
            Assert.That((int)Get("FxCount"), Is.Zero);
            Assert.That(originallyVisible.All(r => r.enabled && r.forceRenderingOff), Is.True);
            yield return WaitForPresentation();
            Assert.That((bool)Get("HasPresentationStarted"), Is.True);
            Assert.That((int)Get("FxCount"), Is.EqualTo(1));
            Assert.That(originallyVisible.All(r => r.enabled && !r.forceRenderingOff), Is.True);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator Pause_DoesNotConsumeCameraLead()
        {
            Begin(.2f);
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That((bool)Get("HasPresentationStarted"), Is.False);
            Assert.That((int)Get("FxCount"), Is.Zero);
            Time.timeScale = 1f;
            yield return WaitForPresentation();
            Assert.That((bool)Get("HasPresentationStarted"), Is.True);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator CancelDuringLead_RestoresVisibilityWithoutPortalOrLatePlayback()
        {
            var extra = new GameObject("OriginallyHidden").AddComponent<SpriteRenderer>();
            extra.transform.SetParent(boss.transform);
            extra.enabled = false;
            var suppressed = new GameObject("AlreadySuppressed").AddComponent<SpriteRenderer>();
            suppressed.transform.SetParent(boss.transform);
            suppressed.forceRenderingOff = true;
            Begin(.2f);
            entrance.GetType().GetMethod("Skip", Any).Invoke(entrance, null);
            Assert.That(originallyVisible.All(r => r.enabled && !r.forceRenderingOff), Is.True);
            Assert.That(extra.enabled, Is.False);
            Assert.That(extra.forceRenderingOff, Is.False);
            Assert.That(suppressed.forceRenderingOff, Is.True);
            yield return new WaitForSeconds(.3f);
            Assert.That((bool)Get("HasPresentationStarted"), Is.False);
            Assert.That((bool)Get("IsFinished"), Is.True);
            Assert.That((int)Get("FxCount"), Is.Zero);
        }

        [TestCase(false), TestCase(true)]
        public void CancelDuringLead_PreservesExternalEnabledChanges(bool disableComponent)
        {
            var visible = originallyVisible.First();
            var hidden = new GameObject("ExternalVisibility").AddComponent<SpriteRenderer>();
            hidden.transform.SetParent(boss.transform);
            hidden.enabled = false;
            Begin(1f);
            visible.enabled = false;
            hidden.enabled = true;
            Assert.That(hidden.forceRenderingOff, Is.True, "다른 표시 제어가 켜도 선이동 중에는 보이지 않는다");
            if (disableComponent) ((Behaviour)entrance).enabled = false;
            else entrance.GetType().GetMethod("Skip", Any).Invoke(entrance, null);
            Assert.That(visible.enabled, Is.False, "외부에서 끈 표시를 복구 때 켜지 않는다");
            Assert.That(hidden.enabled, Is.True, "외부에서 켠 표시를 유지한다");
            Assert.That(visible.forceRenderingOff, Is.False);
            Assert.That(hidden.forceRenderingOff, Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator PresentationStart_PreservesExternalDisabledRenderer()
        {
            Begin(.2f);
            var renderer = originallyVisible.First();
            renderer.enabled = false;
            yield return WaitForPresentation();
            Assert.That(renderer.enabled, Is.False);
            Assert.That(renderer.forceRenderingOff, Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator CommonImpact_WaitsForCameraLeadAndLanding()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Player.BossFeelFx")).First(t => t != null);
            feelHost = new GameObject("LandingFeel");
            var feel = feelHost.AddComponent(type);
            Begin(.2f);
            type.GetMethod("OnBossSpawned", Any).Invoke(feel, new object[] { 0, boss });
            yield return new WaitForSeconds(.3f);
            Assert.That((int)type.GetProperty("EntranceCount").GetValue(feel), Is.Zero, "포탈이 열린 직후에는 아직 착지 먼지가 없다");
            yield return new WaitForSeconds(.5f);
            Assert.That((int)type.GetProperty("EntranceCount").GetValue(feel), Is.EqualTo(1), "착지에서 한 번만 재생한다");
        }
    }

    public class BossArrivalMainPresentationPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift." + name)).First(t => t != null);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(T(name));

        // Main 씬을 PlayMode로 로드하면 뒤이어 도는 시험(착지 먼지 카운트 등)의 상태가 달라져 순서 의존이 생겼다.
        // 씬을 열지 않고 씬 파일에 직렬화된 RunClock.bossTimes만 읽는다(값의 의미는 같다).
        [Test]
        public void MainScene_BossTimesAre3_8_13Minutes()
        {
            const string scenePath = "Assets/Scenes/Main.unity";
            var runClockGuid = AssetDatabase.AssetPathToGUID("Assets/_Project/Scripts/Core/RunClock.cs");
            Assert.That(runClockGuid, Is.Not.Empty, "RunClock 스크립트를 찾는다");
            var text = System.IO.File.ReadAllText(scenePath);
            var blocks = System.Text.RegularExpressions.Regex.Split(text, @"(?m)^--- !u!");
            var matches = blocks.Where(b => b.Contains("guid: " + runClockGuid)).ToArray();
            Assert.That(matches.Length, Is.EqualTo(1), "Main 씬에 RunClock이 하나 있다");
            var m = System.Text.RegularExpressions.Regex.Match(matches[0], @"(?m)^  bossTimes:\r?\n((?:  - [^\r\n]*\r?\n?)+)");
            Assert.That(m.Success, Is.True, "RunClock.bossTimes가 씬에 직렬화되어 있다");
            var times = m.Groups[1].Value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(l => float.Parse(l.Substring(4).Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.That(times, Is.EqualTo(new[] { 180f, 480f, 780f }), "보스 등장 시각은 3·8·13분이다(#626)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator CancelAndRestartDuringLead_RestoresHudAndCamera()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            try
            {
                var flow = Find("Core.GameFlow");
                Assert.That((bool)flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.True);
                var clock = Find("Core.RunClock");
                var times = (float[])clock.GetType().GetField("bossTimes", Any).GetValue(clock);
                clock.GetType().GetMethod("JumpTo").Invoke(clock, new object[] { times[0] - .01f });
                var arrival = Find("Bosses.BossArrivalSequence");
                var hud = Find("UI.HUDController");
                var warningDeadline = Time.realtimeSinceStartup + 5f;
                while (!(bool)arrival.GetType().GetProperty("IsCinematic").GetValue(arrival))
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(warningDeadline));
                    yield return null;
                }
                yield return null;
                Assert.That((bool)arrival.GetType().GetProperty("IsEntrancePresentation").GetValue(arrival), Is.False);
                Assert.That((bool)hud.GetType().GetField("cinematicHudCaptured", Any).GetValue(hud), Is.False,
                    "적 경고·도주 중에는 하단 HUD를 페이드하지 않는다");
                Component entrance = null;
                var deadline = Time.realtimeSinceStartup + 10f;
                while (entrance == null)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "도주 뒤 보스가 생성된다");
                    entrance = Find("Integration.BossEntrance");
                    yield return null;
                }
                Assert.That((bool)entrance.GetType().GetProperty("HasPresentationStarted").GetValue(entrance), Is.False);
                hud.GetType().GetMethod("UpdateCinematicHud", Any).Invoke(hud, null);
                var group = (CanvasGroup)hud.GetType().GetField("cinematicCombatGroup", Any).GetValue(hud);
                Assert.That(group, Is.Not.Null);
                var fadeDeadline = Time.realtimeSinceStartup + 3f;
                while (group.alpha >= .01f)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(fadeDeadline), "선이동 동안 HUD가 페이드된다");
                    yield return null;
                }
                Assert.That(group.alpha, Is.LessThan(.01f), "등장 대기 중 하단 HUD는 숨긴다");
                var follow = Camera.main.GetComponent(T("Core.CameraFollow2D"));
                Assert.That((bool)follow.GetType().GetProperty("HasFocus").GetValue(follow), Is.True);
                flow.GetType().GetMethod("GameOver").Invoke(flow, null);
                yield return null;
                yield return null;
                Assert.That(group.alpha, Is.EqualTo(1f).Within(.01f), "중단 시 HUD 복구");
                Assert.That(group.blocksRaycasts, Is.True);
                Assert.That((bool)follow.GetType().GetProperty("HasFocus").GetValue(follow), Is.False);
                flow.GetType().GetMethod("StartGame").Invoke(flow, null);
                yield return null;
                yield return null;
                Assert.That(group.alpha, Is.EqualTo(1f).Within(.01f));
                Assert.That((bool)follow.GetType().GetProperty("HasFocus").GetValue(follow), Is.False);
            }
            finally
            {
                Time.timeScale = 1f;
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
