#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 등장·연출 미리보기 씬(BossPreviewTest, #268)을 실제 씬·실제 보스 3종 프리팹으로 확인한다.
    /// [등장 재생]이 실제 BossEntrance 경로로 3종 모두·8방향 행으로 재생되는지, 다시 재생하면 이전 보스가 정리되는지,
    /// 속도·일시정지·한 프레임 앞으로가 timeScale에 반영되고 컨트롤러가 꺼지거나 파괴되면 1로 복구되는지, 개별 연출 버튼이 동작하는지 본다.
    /// 컨트롤러·BossEntrance는 Assembly-CSharp라 리플렉션을 쓴다. 각 테스트에 시간 상한이 있고 timeScale 0에서는 실시간 대기만 쓴다.
    /// </summary>
    public sealed class BossPreviewPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Test/BossPreviewTest.unity";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };
        private static readonly string[] Characters = { "warden", "inspector", "hunter" };

        private Component controller;
        private Type controllerType;

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        // 씬을 겹쳐 열고(Additive) 끝나면 닫는다. 이 씬의 전체 조명·카메라가 뒤 테스트(다른 프리팹의 전체 조명 등)에 남으면 안 된다.
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded)
            {
                foreach (var root in scene.GetRootGameObjects()) Object.Destroy(root);
                yield return null;
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        private IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            controllerType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Integration.BossPreviewController")).First(t => t != null);
            controller = (Component)Object.FindFirstObjectByType(controllerType);
            Assert.That(controller, Is.Not.Null, "씬에 BossPreviewController");
        }

        private object Call(string method, params object[] args) => controllerType.GetMethod(method, Any).Invoke(controller, args);

        private object Get(string member)
        {
            var property = controllerType.GetProperty(member, Any);
            return property != null ? property.GetValue(controller) : controllerType.GetField(member, Any).GetValue(controller);
        }

        private GameObject Boss() => (GameObject)Get("CurrentBoss");

        private static Component EntranceOf(GameObject boss) => boss.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossEntrance");

        private static string ClipName(GameObject boss)
        {
            var info = boss.GetComponentInChildren<Animator>().GetCurrentAnimatorClipInfo(0);
            return info.Length > 0 ? info[0].clip.name : "none";
        }

        private static int FxCount() => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "BossSpriteFx" && t.gameObject.activeInHierarchy);

        private static int PreviewBossCount() => Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).Count(l => l.name.StartsWith("PreviewBoss_") && l.gameObject.activeInHierarchy);

        // ── 씬 구성 ─────────────────────────────────────────────────────

        [UnityTest, Timeout(40000)]
        public IEnumerator Scene_HasCameraLightAndControllerWithAllBossReferences()
        {
            yield return Load();
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.orthographic, Is.True);
            Assert.That(camera.orthographicSize, Is.EqualTo(360f / 2f / 32f).Within(0.001f), "게임(Main)과 같은 카메라 크기");
            var prefabs = (GameObject[])Get("bossPrefabs");
            var definitions = (BossDefinition[])Get("bossDefinitions");
            Assert.That(prefabs.Select(p => p.name), Is.EqualTo(new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" }));
            Assert.That(definitions.Select(d => d.name), Is.EqualTo(new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" }));
            // 게임 진행 요소는 씬에 없다.
            var names = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Select(m => m.GetType().Name).ToArray();
            Assert.That(names, Does.Not.Contain("BossDirector"));
            Assert.That(names, Does.Not.Contain("BossRewardGranter"));
            Assert.That(names, Does.Not.Contain("SpawnDirector"));
            Assert.That(Boss(), Is.Null, "처음에는 보스가 없다");
        }

        // ── 등장 재생: 3종 × 8방향 ──────────────────────────────────────

        [UnityTest, Timeout(60000)]
        public IEnumerator PlayEntrance_PlaysRealEntranceForEveryBossAndDirectionRow([NUnit.Framework.Range(0, 2)] int boss, [NUnit.Framework.Range(0, 7)] int direction)
        {
            yield return Load();
            Call("SelectBoss", boss);
            Call("SelectDirection", direction);
            Assert.That((bool)Call("PlayEntrance"), Is.True, Get("Message") as string);
            yield return null;
            yield return null;
            var go = Boss();
            Assert.That(go, Is.Not.Null);
            Assert.That((bool)EntranceOf(go).GetType().GetProperty("IsPlaying").GetValue(EntranceOf(go)), Is.True, "실제 BossEntrance가 재생 중");
            Assert.That(ClipName(go), Is.EqualTo("Entrance_" + Directions[direction]), "선택한 방향 행");
            var sprite = go.GetComponentInChildren<SpriteRenderer>().sprite.name;
            Assert.That(sprite, Does.StartWith($"{Characters[boss]}_entrance_8dir_{Directions[direction]}_"), "등장 시트의 선택한 방향 행");
            Assert.That(FxCount(), Is.EqualTo(1), "등장 FX가 한 번 생성된다");
            Assert.That(go.GetComponent<EnemyLifecycle2D>().Health.IsInvulnerable, Is.True, "등장 중 무적");
            var status = (string)Call("StatusLine");
            Assert.That(status, Does.Contain("재생 중").And.Contain("Entrance_" + Directions[direction]).And.Contain("무적 ON").And.Contain("AI 정지"));
            Assert.That(go.GetComponents<MonoBehaviour>().Where(b => b.GetType().Name == "BossPatternController").All(b => !b.enabled), Is.True, "패턴은 꺼져 있다");
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator PlayEntrance_RunsToTheEndThenReturnsToIdle_AndStatusShowsFrames()
        {
            yield return Load();
            Call("SelectBoss", 2);
            Call("SelectDirection", 4);
            Call("PlayEntrance");
            var frames = new System.Collections.Generic.List<string>();
            var end = Time.realtimeSinceStartup + 3f;
            var go = Boss();
            while (Time.realtimeSinceStartup < end && (bool)EntranceOf(go).GetType().GetProperty("IsPlaying").GetValue(EntranceOf(go)))
            {
                var f = (string)Call("CurrentFrameNumber");
                if (frames.Count == 0 || frames[frames.Count - 1] != f) frames.Add(f);
                yield return null;
            }

            yield return null;
            yield return null;
            Debug.Log("[Preview] 사냥꾼 N 등장 프레임 번호: " + string.Join(",", frames));
            Assert.That(frames.First(), Is.EqualTo("0"));
            Assert.That(frames, Does.Contain("11"), "마지막 칸(11)까지 재생");
            Assert.That(ClipName(go), Does.StartWith("Idle_"), "끝나면 대기로");
            Assert.That(go.GetComponent<EnemyLifecycle2D>().Health.IsInvulnerable, Is.False);
            Assert.That(((string)Call("StatusLine")), Does.Contain("끝남").And.Contain("무적 off"));
        }

        // ── 다시 재생·보스 교체 ─────────────────────────────────────────

        [UnityTest, Timeout(40000)]
        public IEnumerator Replay_And_SwitchingBoss_LeaveOnlyOneBossAndOneFx()
        {
            yield return Load();
            Call("SelectBoss", 0);
            Call("PlayEntrance");
            yield return null;
            var first = Boss();
            Call("PlayEntrance");
            yield return null;
            yield return null;
            Assert.That(first == null, Is.True, "이전 보스는 정리된다");
            Assert.That(PreviewBossCount(), Is.EqualTo(1));
            Assert.That(FxCount(), Is.EqualTo(1), "FX도 중복되지 않는다");

            Call("SelectBoss", 1);
            Call("PlayEntrance");
            yield return null;
            yield return null;
            Assert.That(PreviewBossCount(), Is.EqualTo(1), "다른 보스로 바꿔도 한 마리만");
            Assert.That(Boss().GetComponent<EnemyLifecycle2D>().Definition.Id, Is.EqualTo("boss.mid2"));
            Assert.That(FxCount(), Is.EqualTo(1));
        }

        // ── 속도·일시정지·한 프레임 ─────────────────────────────────────

        [UnityTest, Timeout(40000)]
        public IEnumerator Speed_Pause_Resume_AndStepFrame_ControlTimeScale()
        {
            yield return Load();
            for (var i = 0; i < 4; i++)
            {
                Call("SetSpeed", i);
                Assert.That(Time.timeScale, Is.EqualTo(new[] { 1f, 0.5f, 0.25f, 0.1f }[i]).Within(1e-5f), "속도 " + i);
            }

            Call("SetSpeed", 2);
            Call("SelectBoss", 2);
            Call("PlayEntrance");
            yield return new WaitForSecondsRealtime(0.4f);
            var elapsedRunning = (float)Get("Elapsed");
            Assert.That(elapsedRunning, Is.EqualTo(0.1f).Within(0.08f), "0.25배속에서 실시간 0.4초 ≈ 등장 0.1초");

            Call("TogglePause");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            var frozen = (float)Get("Elapsed");
            var frozenSprite = Boss().GetComponentInChildren<SpriteRenderer>().sprite;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That((float)Get("Elapsed"), Is.EqualTo(frozen).Within(1e-4f), "일시정지 중 등장이 진행하지 않는다");
            Assert.That(Boss().GetComponentInChildren<SpriteRenderer>().sprite, Is.SameAs(frozenSprite));

            // 한 프레임 앞으로: 등장 한 칸(1/12초)쯤 진행한 뒤 다시 멈춘다.
            Call("StepFrame");
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "한 칸 뒤 다시 멈춘다");
            var stepped = (float)Get("Elapsed") - frozen;
            Debug.Log($"[Preview] 한 프레임 앞으로 → 등장 시간 {stepped:F3}s (기대 약 {1f / 12f:F3})");
            Assert.That(stepped, Is.InRange(1f / 12f - 0.01f, 1f / 12f + 0.1f), "한 칸 근처만 진행");
            Assert.That((bool)Get("Paused"), Is.True);

            Call("TogglePause");
            Assert.That(Time.timeScale, Is.EqualTo(0.25f).Within(1e-5f), "재개하면 선택한 속도");
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator DisablingOrDestroyingController_RestoresTimeScaleAndCleansUp()
        {
            yield return Load();
            Call("SetSpeed", 3);
            Call("PlayEntrance");
            yield return null;
            Call("TogglePause");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            controller.gameObject.SetActive(false);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "컨트롤러가 꺼지면 timeScale 1");
            yield return null;
            Assert.That(PreviewBossCount(), Is.EqualTo(0), "만든 보스도 정리");
            Assert.That(FxCount(), Is.EqualTo(0));

            controller.gameObject.SetActive(true);
            Call("SetSpeed", 2);
            Assert.That(Time.timeScale, Is.EqualTo(0.25f).Within(1e-5f));
            Object.Destroy(controller.gameObject);
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f), "컨트롤러가 파괴되면 timeScale 1");
        }

        // ── 개별 연출 버튼 ──────────────────────────────────────────────

        [UnityTest, Timeout(40000)]
        public IEnumerator HitDeathAndFxButtons_UseExistingBossMotions()
        {
            yield return Load();
            Call("SelectBoss", 2);
            Call("SelectDirection", 6);
            Call("PlayEntrance");
            yield return null;
            Call("Hit");
            Assert.That(Get("Message") as string, Does.Contain("무시"), "등장 중에는 무적이라 피격이 무시된다");
            Call("Kill");
            Assert.That(Boss().GetComponent<EnemyLifecycle2D>().Health.IsAlive, Is.True, "등장 중 사망 버튼도 무시");

            EntranceOf(Boss()).GetType().GetMethod("Skip").Invoke(EntranceOf(Boss()), null);
            yield return null;
            yield return null;
            Call("Hit");
            yield return null;
            Assert.That(ClipName(Boss()), Is.EqualTo("Hit_E"), "피격 버튼 → Hit_ 클립");

            yield return new WaitForSecondsRealtime(0.5f);
            Call("DashFx", true);
            yield return null;
            var dash = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "BossSpriteFx" && t.gameObject.activeInHierarchy).ToArray();
            Assert.That(dash.Any(t => t.GetComponent<SpriteRenderer>().sprite.name.StartsWith("dash_launch_8dir_E_")), Is.True, "돌진 FX 시작은 선택한 방향 행");
            Call("DashFx", false);
            yield return null;
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == "BossSpriteFx" && t.GetComponent<SpriteRenderer>().sprite != null && t.GetComponent<SpriteRenderer>().sprite.name.StartsWith("dash_brake_8dir_E_")), Is.True);

            var go = Boss();
            Call("Kill");
            yield return null;
            Assert.That(ClipName(go), Is.EqualTo("Death_E"), "사망 버튼 → Death_ 클립");
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.That(go == null, Is.True, "사망 연출이 끝나면 정리");
            Assert.That(((string)Call("StatusLine")), Is.EqualTo("보스 없음"));
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator StepDustButton_OnlyForTheWarden()
        {
            yield return Load();
            Call("SelectBoss", 0);
            Call("PlayEntrance");
            yield return new WaitForSecondsRealtime(1.3f);
            var before = FxCount();
            Call("StepDust");
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(before + 1), "집행관 걸음 먼지 FX 생성");

            Call("SelectBoss", 1);
            Call("PlayEntrance");
            yield return new WaitForSecondsRealtime(1.3f);
            Call("StepDust");
            Assert.That(Get("Message") as string, Does.Contain("없습니다"), "감찰관에는 걸음 먼지가 없다");
        }
    }
}
#endif
