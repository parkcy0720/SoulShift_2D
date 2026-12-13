#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SoulShift.HunterMapChange.Tests
{
    internal static class HunterRuntimeArtCapture
    {
        public static void Save(string kind, Rect area)
        {
            // 검토용 그림 갱신은 요청할 때만 한다(묘지·유적 캡처 시험과 같은 규칙). 그래픽 장치 없이 렌더하면 에디터가 죽고,
            // 항상 저장하면 시험을 돌릴 때마다 저장소의 그림이 바뀐다.
            if (System.Environment.GetEnvironmentVariable("SOULSHIFT_CAPTURE") != "1" ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            if (camera == null) return;
            var position = camera.transform.position; var size = camera.orthographicSize; var aspect = camera.aspect;
            var pixelPerfect = camera.GetComponents<Behaviour>().FirstOrDefault(b => b.GetType().Name == "PixelPerfectCamera");
            var pixelPerfectEnabled = pixelPerfect != null && pixelPerfect.enabled;
            if (pixelPerfect != null) pixelPerfect.enabled = false;
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Final.prefab"));
            foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            actor.transform.position = area.center + new Vector2(0, 2);
            var folder = "Docs/HunterMapAssets/Revisions/2026-11-26/Runtime";
            Directory.CreateDirectory(folder);
            try
            {
                camera.transform.position = new Vector3(area.center.x, area.center.y, position.z);
                Capture(camera, folder + "/Hunter_" + kind + "_RuntimeOverview.png", 1792, 1008, Mathf.Max(area.height / 2 + 2, area.width * 9 / 32 + 2));
                camera.transform.position = new Vector3(area.center.x - area.width * .25f, area.center.y + area.height * .2f, position.z);
                Capture(camera, folder + "/Hunter_" + kind + "_Runtime640.png", 640, 360, 5.625f);
            }
            finally
            {
                camera.transform.position = position; camera.orthographicSize = size; camera.aspect = aspect;
                if (pixelPerfect != null) pixelPerfect.enabled = pixelPerfectEnabled;
                Object.Destroy(actor);
            }
        }

        private static void Capture(Camera camera, string path, int width, int height, float size)
        {
            camera.orthographicSize = size; camera.aspect = (float)width / height;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.Destroy(target); Object.Destroy(image); }
        }
    }
}
#endif
