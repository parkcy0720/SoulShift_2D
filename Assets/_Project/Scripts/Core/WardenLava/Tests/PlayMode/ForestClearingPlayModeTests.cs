#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.WardenLava.Tests
{
    public sealed class ForestClearingPlayModeTests
    {
        private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift." + name)).First(t => t != null);
        private static object Read(object value, string property) => value.GetType().GetProperty(property).GetValue(value);
        private static void Call(object value, string method) => value.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(value, null);

        [UnityTest]
        public IEnumerator ActualMain_UsesOpenClearing_AndRendersLowPassableGroups()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            var player = (Component)Object.FindFirstObjectByType(Find("Player.PlayerStateController"));
            var story = (Component)Object.FindFirstObjectByType(Find("UI.Story.StoryGameplayController"));
            Call(flow, "StartGame");
            if ((bool)Read(story, "IsShowing")) Call(story, "SkipCurrentStory");
            player.GetType().GetProperty("IsDamageBlockedForTesting").SetValue(player, true);
            player.GetType().GetProperty("IsSoulTimerSuspended").SetValue(player, true);
            var bounds = (Component)Object.FindFirstObjectByType(Find("Core.MapBounds"));
            Assert.That((Rect)Read(bounds, "PlayableArea"), Is.EqualTo(new Rect(5, 5, 70, 46)));
            var interior = bounds.transform.Find("Props/Interior");
            Assert.That(interior.childCount, Is.EqualTo(30));
            Assert.That(interior.GetComponentsInChildren<Collider2D>(), Is.Empty);
            foreach (var group in interior.Cast<Transform>())
            {
                var at = (Vector2)group.position;
                Assert.That(Physics2D.OverlapBoxAll(at, new Vector2(2, 2), 0, LayerMask.GetMask("Obstacle")), Is.Empty,
                    "Every decoration group must be traversable in the actual Main scene.");
            }
            player.transform.position = interior.GetChild(0).position + new Vector3(1.5f, -1, 0);
            Physics2D.SyncTransforms();
            for (var i = 0; i < 4; i++) yield return null;
            // 증빙 이미지는 의도적으로만 갱신한다(SOULSHIFT_CAPTURE=1). 평소 시험은 추적 중인 PNG를 덮어쓰지 않는다.
            if (System.Environment.GetEnvironmentVariable("SOULSHIFT_CAPTURE") == "1" && Camera.main != null
                && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../reports/ForestOpenClearing"));
                Directory.CreateDirectory(dir);
                Capture(Path.Combine(dir, "gameplay.png"), player.transform.position + new Vector3(0, 0, -10), 5.625f, 640, 360);
                Capture(Path.Combine(dir, "overview.png"), new Vector3(40, 28, -10), 28, 1280, 896);
            }
        }

        private static void Capture(string path, Vector3 at, float size, int width, int height)
        {
            var go = new GameObject("ForestClearingCapture");
            var camera = go.AddComponent<Camera>(); camera.CopyFrom(Camera.main); camera.enabled = false;
            camera.transform.position = at; camera.orthographicSize = size; camera.aspect = (float)width / height;
            camera.rect = new Rect(0, 0, 1, 1); camera.ResetWorldToCameraMatrix(); camera.ResetProjectionMatrix(); camera.ResetCullingMatrix();
            var center = camera.WorldToViewportPoint(new Vector3(at.x, at.y, 0));
            Assert.That(center.x, Is.EqualTo(.5f).Within(.001f)); Assert.That(center.y, Is.EqualTo(.5f).Within(.001f));
            var source = Camera.main.GetUniversalAdditionalCameraData();
            var data = camera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = source.renderPostProcessing; data.volumeLayerMask = source.volumeLayerMask;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture); Object.DestroyImmediate(go); }
        }
    }
}
#endif
