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
    /// <summary>#632: 카메라를 1.5배 멀리 둔다. Pixel Perfect 기준 해상도로 정하며 1080p 화면에서 보이는 범위가 1.5배다.</summary>
    public sealed class CameraViewPlayModeTests
    {
        private const float PreviousViewHeight = 11.25f; // 640×360, 32PPU

        [TearDown]
        public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Main_ShowsOneAndAHalfTimesMoreAt1080p_WithWholePixelScale()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var camera = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Camera>(true)).Single();
            var pixelPerfect = camera.GetComponents<MonoBehaviour>().Single(b => b != null && b.GetType().Name == "PixelPerfectCamera");
            var settings = new SerializedObject(pixelPerfect);
            var width = settings.FindProperty("m_RefResolutionX").intValue;
            var height = settings.FindProperty("m_RefResolutionY").intValue;
            var ppu = settings.FindProperty("m_AssetsPPU").intValue;
            Assert.That(new Vector3Int(width, height, ppu), Is.EqualTo(new Vector3Int(768, 432, 32)));

            // Pixel Perfect는 기준 해상도가 화면에 들어가는 가장 큰 정수 배율로 그린다.
            var zoom = Mathf.Min(1920 / width, 1080 / height);
            Assert.That(1080f / zoom / ppu, Is.EqualTo(PreviousViewHeight * 1.5f).Within(0.001f));
        }
    }
}
#endif
