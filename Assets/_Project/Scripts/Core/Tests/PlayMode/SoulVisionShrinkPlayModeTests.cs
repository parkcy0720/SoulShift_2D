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

namespace SoulShift.Core.Tests
{
    /// <summary>
    /// #757: 실제 Main에서 영혼 시야가 남은 20초부터 줄고, 영혼 시간이 다시 채워지면 전체 화면으로 돌아오는지 확인한다.
    /// </summary>
    public class SoulVisionShrinkPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object obj, string method, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(obj, args);

        [UnityTest]
        public IEnumerator MainScene_SoulVisionFullUntilTwentySecondsLeft_ThenShrinks_AndRestoresOnRefill()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            var player = (Component)Object.FindFirstObjectByType(Find("Player.PlayerStateController"));
            var mask = (Component)Object.FindFirstObjectByType(Find("UI.CollapseVisionMask"));
            var camera = Camera.main;
            float Radius() => (float)mask.GetType().GetProperty("CurrentRadius").GetValue(mask);
            var softness = (float)mask.GetType().GetField("edgeSoftness", Flags).GetValue(mask);
            var remaining = player.GetType().GetField("soulTimeRemaining", Flags);

            IEnumerator SetRemaining(float seconds)
            {
                remaining.SetValue(player, seconds);
                // 반경은 0.35초 SmoothDamp로 따라가므로 충분히 기다린다.
                var settle = Time.realtimeSinceStartup + 2f;
                while (Time.realtimeSinceStartup < settle) yield return null;
            }

            try
            {
                Call(flow, "StartGame");
                yield return null;
                Assert.That(player.GetType().GetProperty("Form").GetValue(player).ToString(), Is.EqualTo("Soul"));
                Assert.That((float)player.GetType().GetProperty("SoulTimeLimit").GetValue(player), Is.EqualTo(30f), "영혼 제한 시간은 30초다.");
                player.GetType().GetProperty("IsSoulTimerSuspended").SetValue(player, true);
                var halfHeight = camera.orthographicSize;
                var corner = new Vector2(halfHeight * camera.aspect, halfHeight).magnitude;

                yield return SetRemaining(21f);
                Assert.That(Radius() - softness * 0.5f, Is.GreaterThanOrEqualTo(corner - 0.01f), "남은 21초(영혼 처음 10초 안)에는 화면 전체가 보인다.");

                yield return SetRemaining(10f);
                Assert.That(Radius(), Is.EqualTo(10.5f).Within(0.05f), "남은 10초에 반경 10.5다.");

                yield return SetRemaining(2f);
                Assert.That(Radius(), Is.EqualTo(5.25f).Within(0.05f), "남은 2초에 반경 5.25다.");

                yield return SetRemaining(30f);
                Assert.That(Radius() - softness * 0.5f, Is.GreaterThanOrEqualTo(corner - 0.01f), "영혼 시간이 다시 채워지면 화면 전체로 돌아온다.");
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
                Time.timeScale = 1f;
            }
        }
    }
}
#endif
