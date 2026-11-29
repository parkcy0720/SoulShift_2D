#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>#632: 맵 전체를 같은 밝기로 두고 플레이어 주변 빛은 없앤다. URP 어셈블리 참조 없이 직렬화 값으로 확인한다.</summary>
    public sealed class MapBrightnessPlayModeTests
    {
        private const int GlobalLight = 4; // Light2D.LightType.Global

        private static Component[] Lights(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
            .Where(b => b != null && b.GetType().Name == "Light2D").Cast<Component>().ToArray();

        [TearDown]
        public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Main_HasNoPlayerLight_AndOneBrightGlobalLight()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var scene = SceneManager.GetActiveScene();
            var player = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(b => b != null && b.GetType().Name == "PlayerStateController");
            Assert.That(player.GetComponentsInChildren<MonoBehaviour>(true).Count(b => b != null && b.GetType().Name == "Light2D"), Is.Zero,
                "플레이어 주변 빛 효과는 삭제한다");

            var globals = Lights(scene).Where(l => new SerializedObject(l).FindProperty("m_LightType").intValue == GlobalLight).ToArray();
            Assert.That(globals.Length, Is.EqualTo(1));
            var light = new SerializedObject(globals[0]);
            var color = light.FindProperty("m_Color").colorValue;
            Assert.That(light.FindProperty("m_Intensity").floatValue, Is.EqualTo(0.85f).Within(0.001f), "플레이어 빛이 비추던 밝기로 맵 전체를 올린다(2026-11-28 결정: 조금 더 밝게)");
            Assert.That(Mathf.Min(color.r, color.g, color.b), Is.GreaterThanOrEqualTo(0.9f), "푸른 어둠 색이 아니라 빛 색에 가깝다");
        }
    }
}
#endif
