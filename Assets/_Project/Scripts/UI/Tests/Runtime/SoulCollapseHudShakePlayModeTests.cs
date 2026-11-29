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

namespace SoulShift.UI.Tests
{
    /// <summary>#632 영혼 붕괴 HUD 흔들림: 영혼 시간이 30% 이하일 때만 흔들리고 0에 가까울수록 강하다.</summary>
    public sealed class SoulCollapseHudShakePlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, hud;
        private RectTransform rect;

        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Prop(object o, string name) => o.GetType().GetProperty(name).GetValue(o);
        private static object Call(object o, string name, params object[] args) =>
            o.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(o, args);

        private static float Amplitude(float percent, float threshold, float max) =>
            (float)Find("UI.SoulCollapseHudShake").GetMethod("Amplitude").Invoke(null, new object[] { percent, threshold, max });

        [Test]
        public void Amplitude_StartsAtTheThreshold_AndGrowsTowardZero()
        {
            Assert.That(Amplitude(100f, 30f, 4f), Is.Zero);
            Assert.That(Amplitude(30.1f, 30f, 4f), Is.Zero);
            Assert.That(Amplitude(30f, 30f, 4f), Is.EqualTo(1f).Within(1e-4f), "30 이하부터 흔들린다");
            Assert.That(Amplitude(15f, 30f, 4f), Is.EqualTo(2.5f).Within(1e-4f));
            Assert.That(Amplitude(0f, 30f, 4f), Is.EqualTo(4f).Within(1e-4f), "0에 가까울수록 강하다");
            Assert.That(Amplitude(float.NaN, 30f, 4f), Is.Zero);
            Assert.That(Amplitude(10f, 0f, 4f), Is.Zero, "임계값 0은 끔");
            Assert.That(Amplitude(10f, 30f, 0f), Is.Zero, "세기 0은 끔");
        }

        private IEnumerator LoadMain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            player = (Component)Object.FindFirstObjectByType(Find("Player.PlayerStateController"));
            hud = (Component)Object.FindFirstObjectByType(Find("UI.HUDController"));
            rect = (RectTransform)hud.transform;
            Call(flow, "StartGame");
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        private void SetSoulTime(float ratio) => player.GetType().GetField("soulTimeRemaining", Any)
            .SetValue(player, (float)Prop(player, "SoulTimeLimit") * ratio);

        // seconds 동안 HUD가 기준 위치에서 벗어난 가장 큰 거리(축별).
        private IEnumerator Measure(Vector2 rest, float seconds, Action<float> result)
        {
            var most = 0f;
            var until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                var d = rect.anchoredPosition - rest;
                most = Mathf.Max(most, Mathf.Abs(d.x), Mathf.Abs(d.y));
            }

            result(most);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator SoulHud_ShakesOnlyAtLowSoulTime_AndReturnsToRest()
        {
            yield return LoadMain();
            Assert.That(Prop(player, "Form").ToString(), Is.EqualTo("Soul"));
            var rest = rect.anchoredPosition;
            var calm = -1f;
            SetSoulTime(.9f);
            yield return Measure(rest, .3f, v => calm = v);
            Assert.That(calm, Is.Zero, "30% 위에서는 흔들리지 않는다");

            var shaken = 0f;
            SetSoulTime(.08f);
            yield return Measure(rest, .5f, v => shaken = v);
            Assert.That(shaken, Is.InRange(1f, 4f), "30% 아래에서는 흔들린다(최대 4픽셀)");

            SetSoulTime(.9f);
            yield return null;
            yield return null;
            Assert.That(rect.anchoredPosition, Is.EqualTo(rest), "회복하면 제자리");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PauseAndBodyForm_DoNotShake()
        {
            yield return LoadMain();
            var rest = rect.anchoredPosition;
            SetSoulTime(.05f);
            yield return null;
            Call(flow, "Pause");
            yield return null;
            var paused = -1f;
            yield return Measure(rest, .3f, v => paused = v);
            Assert.That(paused, Is.Zero, "일시정지 중에는 흔들리지 않는다");
            Call(flow, "Resume");

            var body = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(Call(player, "EnterBody", body), Is.True);
            yield return null;
            var collapse = player.GetComponent(Find("Player.CollapseSystem"));
            collapse.GetType().GetField("value", Any).SetValue(collapse, 5f);
            var inBody = -1f;
            yield return Measure(rest, .3f, v => inBody = v);
            Assert.That(inBody, Is.Zero, "육체 붕괴는 시야 축소만 쓴다");
        }
    }
}
#endif
