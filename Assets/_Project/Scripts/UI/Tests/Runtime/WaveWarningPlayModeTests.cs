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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// #681 웨이브 경고: 정규 웨이브가 시작되면 화면 가운데 붉은 띠에 WARNING과 한글 한 줄이 깜빡이며 뜨고 잠시 뒤 사라진다.
    /// 정지 중에는 멈추고, PLAY가 아닐 때는 뜨지 않으며, 결과 화면으로 가면 지워진다.
    /// </summary>
    public sealed class WaveWarningPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, view, wave;

        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Prop(object o, string name) => o.GetType().GetProperty(name, Any).GetValue(o);
        private static object Call(object o, string name, params object[] args) =>
            o.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(o, args);

        private static float Timeline(string method, params object[] args) =>
            (float)Find("UI.WaveWarningTimeline").GetMethod(method).Invoke(null, args);

        [Test]
        public void Timeline_BandFadesInAndOut_TextBlinks()
        {
            float Band(float t) => Timeline("BandAlpha", t, 2.5f, 0.15f, 0.4f);
            float Text(float t) => Timeline("TextAlpha", t, 2.5f, 0.15f, 0.4f, 0.5f, 0.35f);

            Assert.That(Band(-0.1f), Is.Zero, "시작 전");
            Assert.That(Band(0.075f), Is.EqualTo(0.5f).Within(1e-4f), "나타나는 중");
            Assert.That(Band(1f), Is.EqualTo(1f), "가운데는 완전히 보인다");
            Assert.That(Band(2.3f), Is.EqualTo(0.5f).Within(1e-4f), "사라지는 중");
            Assert.That(Band(2.5f), Is.Zero, "끝");
            Assert.That(Band(float.NaN), Is.Zero);
            Assert.That(Timeline("BandAlpha", 1f, 0f, 0.15f, 0.4f), Is.Zero, "길이 0은 끔");

            Assert.That(Text(1.1f), Is.EqualTo(1f), "주기 앞 절반은 밝다");
            Assert.That(Text(1.3f), Is.EqualTo(0.35f).Within(1e-4f), "뒤 절반은 어둡다(깜빡임)");
            Assert.That(Timeline("TextAlpha", 1.3f, 2.5f, 0.15f, 0.4f, 0f, 0.35f), Is.EqualTo(1f), "주기 0은 깜빡이지 않는다");
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            view = (Component)Object.FindFirstObjectByType(Find("UI.WaveWarningView"));
            // Main에는 아직 웨이브 컨트롤러가 없을 수 있어(#680 연결 전) 시험용으로 하나 둔다. 설정·스포너 없이 신호만 쓴다.
            wave = Object.FindFirstObjectByType(Find("Core.WaveEventController")) as Component;
            if (wave == null) wave = new GameObject("TestWave").AddComponent(Find("Core.WaveEventController"));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1f;
            yield return null;
        }

        // 웨이브 컨트롤러의 WaveStarted를 실제로 보낸다(설정·스포너 없이 신호만).
        private void RaiseWaveStarted()
        {
            var field = wave.GetType().GetField("WaveStarted", Any);
            ((Action)field.GetValue(wave))?.Invoke();
        }

        private bool Visible => (bool)Prop(view, "IsVisible");

        [UnityTest, Timeout(30000)]
        public IEnumerator MainScene_InstallsOneHiddenWarning_AboveHudBelowPause()
        {
            Assert.That(view, Is.Not.Null, "Main에 웨이브 경고가 자동으로 생긴다");
            Assert.That(Object.FindObjectsByType(Find("UI.WaveWarningView"), FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Visible, Is.False, "처음에는 보이지 않는다");
            var canvas = view.GetComponent<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(90), "정지 메뉴(100) 아래, HUD 위");
            Assert.That(((Text)Prop(view, "TitleText")).font.name, Is.EqualTo("Galmuri11"), "프리팹의 픽셀 글꼴을 쓴다");
            yield return null;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WaveStart_ShowsCenterBandWithText_ThenHides()
        {
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            // 웨이브 컨트롤러가 나중에 생겨도 0.5초 안에 스스로 찾아 연결한다.
            var until = Time.realtimeSinceStartup + 0.7f;
            while (Time.realtimeSinceStartup < until) yield return null;

            var shown = 0;
            var shownEvent = view.GetType().GetEvent("Shown");
            Action count = () => shown++;
            shownEvent.AddEventHandler(view, count);
            RaiseWaveStarted();
            Assert.That(Visible, Is.True, "웨이브가 시작되면 뜬다");
            Assert.That(shown, Is.EqualTo(1), "사이렌 연결용 Shown이 한 번 불린다");
            yield return null;

            var band = (Image)Prop(view, "Band");
            var title = (Text)Prop(view, "TitleText");
            var line = (Text)Prop(view, "LineText");
            Assert.That(band.enabled && title.enabled && line.enabled, Is.True);
            Assert.That(band.rectTransform.anchorMin, Is.EqualTo(new Vector2(0f, 0.5f)), "화면 가운데 가로 띠");
            Assert.That(band.rectTransform.anchorMax, Is.EqualTo(new Vector2(1f, 0.5f)));
            Assert.That(band.color.r, Is.GreaterThan(band.color.g + 0.3f), "붉은 띠");
            Assert.That(band.raycastTarget || title.raycastTarget || line.raycastTarget, Is.False, "클릭을 막지 않는다");
            Assert.That(title.text, Is.EqualTo("WARNING"));
            Assert.That(line.text, Is.EqualTo("영혼들이 몰려온다!"));

            until = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < until && Visible) yield return null;
            Assert.That(Visible, Is.False, "2.5초 뒤 사라진다");
            Assert.That(band.enabled, Is.False);
            shownEvent.RemoveEventHandler(view, count);
        }

        // #738: 웨이브가 끝나면(주기 웨이브를 보스 처치 시점에 끊는 경우 포함) 떠 있던 경고도 지운다.
        [UnityTest, Timeout(30000)]
        public IEnumerator WaveEnded_HidesWarning()
        {
            Call(view, "Bind", wave);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;
            RaiseWaveStarted();
            Assert.That(Visible, Is.True);
            ((Action)wave.GetType().GetField("WaveEnded", Any).GetValue(wave))?.Invoke();
            Assert.That(Visible, Is.False, "WaveEnded에 경고가 지워진다");
        }

        // #738 실제 경로(Main의 컨트롤러·경고 화면): 주기 웨이브 경고가 떠 있을 때 보스를 처치하면 대사 구간 동안 경고가 보이지 않는다.
        [UnityTest, Timeout(30000)]
        public IEnumerator PeriodicWarningShowing_BossKilled_HidesWarning_NotShownAgainWhileReserved()
        {
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            var until = Time.realtimeSinceStartup + 0.7f;
            while (Time.realtimeSinceStartup < until) yield return null;
            var real = (Component)Object.FindFirstObjectByType(Find("Core.WaveEventController"));
            var bossType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Bosses.BossDirector")).First(t => t != null);
            var boss = Object.FindFirstObjectByType(bossType);
            Assert.That(real, Is.Not.Null, "Main의 웨이브 컨트롤러");
            Assert.That(boss, Is.Not.Null, "Main의 BossDirector");
            Assert.That(Call(real, "StartPeriodicWave"), Is.EqualTo(true), "주기 웨이브 시작");
            yield return null;
            Assert.That(Visible, Is.True, "주기 웨이브 경고가 떠 있다");

            var killed = (Delegate)boss.GetType().GetField("BossKilled", Any).GetValue(boss);
            killed.DynamicInvoke(0, Vector2.zero, false); // 처치 시점 = 처치 대사 시작 전
            Assert.That(Prop(real, "IsWaveScheduled"), Is.EqualTo(true), "처치 웨이브 예약");
            Assert.That(Visible, Is.False, "처치 시점에 주기 웨이브 경고가 지워진다");
            Assert.That(Call(real, "StartPeriodicWave"), Is.EqualTo(false), "예약 중에는 주기 웨이브가 시작되지 않는다");
            yield return null;
            Assert.That(Visible, Is.False, "예약 중에는 경고가 다시 뜨지 않는다");
        }

        // #756 실제 경로(Main의 컨트롤러·BossDirector·경고 화면): 보스가 살아 있는 동안에는 주기 웨이브 경고가 뜨지 않고, 처치 없이 사라지면 다시 시작할 수 있다.
        [UnityTest, Timeout(30000)]
        public IEnumerator BossAlive_PeriodicWaveBlocked_NoWarning_ResumesWhenBossGone()
        {
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            var until = Time.realtimeSinceStartup + 0.7f;
            while (Time.realtimeSinceStartup < until) yield return null;
            var real = (Component)Object.FindFirstObjectByType(Find("Core.WaveEventController"));
            Type AnyType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
            var director = (Component)Object.FindFirstObjectByType(AnyType("SoulShift.Bosses.BossDirector"));
            Assert.That(real, Is.Not.Null, "Main의 웨이브 컨트롤러");
            Assert.That(director, Is.Not.Null, "Main의 BossDirector");
            Assert.That(Prop(real, "IsBossAlive"), Is.EqualTo(false), "보스가 없으면 보스전이 아니다");

            var definitions = (Array)director.GetType().GetField("bosses", Any).GetValue(director);
            Call(director, "Spawn", definitions.GetValue(0)); // 첫 번째 중간 보스를 실제 프리팹으로 생성
            Assert.That(Prop(real, "IsBossAlive"), Is.EqualTo(true), "보스가 생성되면 보스전");
            Assert.That(Call(real, "StartPeriodicWave"), Is.EqualTo(false), "보스전 중에는 주기 웨이브가 시작되지 않는다");
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Visible, Is.False, "보스전 중에는 주기 웨이브 경고가 뜨지 않는다");

            // 처치 없이 본체가 사라지면(개발자 창 제거 등) 보스전이 풀리고 주기 웨이브를 다시 시작할 수 있다.
            foreach (var entrance in Object.FindObjectsByType(AnyType("SoulShift.Integration.BossEntrance"), FindObjectsSortMode.None).Cast<Component>().ToArray())
                Object.DestroyImmediate(entrance.gameObject);
            Assert.That(Prop(real, "IsBossAlive"), Is.EqualTo(false));
            Assert.That(Call(real, "StartPeriodicWave"), Is.EqualTo(true), "보스가 풀리면 주기 웨이브가 정상 시작된다");
            yield return null;
            Assert.That(Visible, Is.True, "경고가 다시 뜬다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesWarning_AndLeavingTheRunClearsIt()
        {
            Call(view, "Bind", wave);
            RaiseWaveStarted();
            Assert.That(Visible, Is.False, "PLAY가 아니면(타이틀) 뜨지 않는다");

            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;
            RaiseWaveStarted();
            yield return null;
            Assert.That(Call(flow, "Pause"), Is.EqualTo(true));
            var frozen = (float)Prop(view, "Elapsed");
            var until = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That((float)Prop(view, "Elapsed"), Is.EqualTo(frozen), "정지 중에는 멈춘다");
            Assert.That(Visible, Is.True, "정지 메뉴 뒤에 그대로 남는다");

            Assert.That(Call(flow, "Resume"), Is.EqualTo(true));
            yield return null;
            Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
            yield return null;
            Assert.That(Visible, Is.False, "게임 오버로 가면 지워진다");
        }
    }
}
#endif
