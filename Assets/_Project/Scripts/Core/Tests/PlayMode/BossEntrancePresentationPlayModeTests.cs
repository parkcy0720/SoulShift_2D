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
            Begin(.25f);
            Assert.That((bool)Get("IsPlaying"), Is.True);
            Assert.That((bool)Get("HasPresentationStarted"), Is.False);
            Assert.That((int)Get("FxCount"), Is.Zero);
            Assert.That(originallyVisible.All(r => !r.enabled), Is.True);
            yield return new WaitForSeconds(.1f);
            Assert.That((bool)Get("HasPresentationStarted"), Is.False);
            yield return new WaitForSeconds(.2f);
            Assert.That((bool)Get("HasPresentationStarted"), Is.True);
            Assert.That((int)Get("FxCount"), Is.EqualTo(1));
            Assert.That(originallyVisible.All(r => r.enabled), Is.True);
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
            yield return new WaitForSeconds(.3f);
            Assert.That((bool)Get("HasPresentationStarted"), Is.True);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator CancelDuringLead_RestoresVisibilityWithoutPortalOrLatePlayback()
        {
            var extra = new GameObject("OriginallyHidden").AddComponent<SpriteRenderer>();
            extra.transform.SetParent(boss.transform);
            extra.enabled = false;
            Begin(.2f);
            entrance.GetType().GetMethod("Skip", Any).Invoke(entrance, null);
            Assert.That(originallyVisible.All(r => r.enabled), Is.True);
            Assert.That(extra.enabled, Is.False);
            yield return new WaitForSeconds(.3f);
            Assert.That((bool)Get("HasPresentationStarted"), Is.False);
            Assert.That((bool)Get("IsFinished"), Is.True);
            Assert.That((int)Get("FxCount"), Is.Zero);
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
                Component entrance = null;
                var deadline = Time.realtimeSinceStartup + 10f;
                while (entrance == null)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "도주 뒤 보스가 생성된다");
                    entrance = Find("Integration.BossEntrance");
                    yield return null;
                }
                Assert.That((bool)entrance.GetType().GetProperty("HasPresentationStarted").GetValue(entrance), Is.False);
                var hud = Find("UI.HUDController");
                var group = (CanvasGroup)hud.GetType().GetField("cinematicCombatGroup", Any).GetValue(hud);
                Assert.That(group, Is.Not.Null);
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
