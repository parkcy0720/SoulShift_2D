#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>빙의 스택 HUD(#425, AD-PS03): 실제 Main에서 4종 '현재/30', 30에서 MAX, 새 판 초기화.</summary>
    public sealed class PossessionStackHudPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name), FindObjectsInactive.Include);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static ScriptableObject Body(string name) =>
            AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_" + name + ".asset");

        private Component flow, hud, stacks;

        [TearDown]
        public void Teardown()
        {
            if (flow != null)
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            flow = null;
            Time.timeScale = 1f;
        }

        [Test]
        public void Format_ShowsCurrentOverMaxAndMaxAtLimit()
        {
            var format = Find("UI.HUDController").GetMethod("FormatPossessionStack");
            string F(int count, int max) => (string)format.Invoke(null, new object[] { count, max });
            Assert.That(F(0, 30), Is.EqualTo("0/30"));
            Assert.That(F(12, 30), Is.EqualTo("12/30"));
            Assert.That(F(29, 30), Is.EqualTo("29/30"));
            Assert.That(F(30, 30), Is.EqualTo("MAX"), "30에서 MAX(AD-Q20).");
            Assert.That(F(-3, 30), Is.EqualTo("0/30"));
            Assert.That(F(5, 0), Is.EqualTo("-"));
        }

        private IEnumerator LoadMain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Source("Core.GameFlow");
            hud = Source("UI.HUDController");
            var player = Source("Player.PlayerStateController");
            stacks = player.GetComponent(Find("Player.PossessionStacks"));
            Assert.That(stacks, Is.Not.Null, "PossessionSystem이 플레이어에 스택 집계를 붙인다(#424).");
            Call(flow, "StartGame");
            yield return null;
            yield return null;
        }

        private Text[] Cells => (Text[])hud.GetType().GetField("possessionStackTexts", Flags).GetValue(hud);
        private string[] Labels => Cells.Select(t => t.text).ToArray();

        // 실제 빙의와 같은 순서로 기록하고 알린다(PossessionSystem이 하는 일).
        private void Possess(string body, int times = 1)
        {
            for (var i = 0; i < times; i++)
            {
                var record = Call(stacks, "RecordPossession", Body(body));
                Call(stacks, "Announce", record);
            }
        }

        [UnityTest]
        public IEnumerator Main_StackCellsShowCountsPerBodyAndMaxAtThirty()
        {
            yield return LoadMain();
            Assert.That(Cells.Length, Is.EqualTo(4));
            Assert.That(Labels, Is.EqualTo(new[] { "0/30", "0/30", "0/30", "0/30" }), "새 판은 4종 모두 0/30이다.");

            Possess("Warrior");
            Assert.That(Labels, Is.EqualTo(new[] { "1/30", "0/30", "0/30", "0/30" }), "기사 칸만 오른다.");
            Possess("Mage", 12);
            Possess("Golem", 3);
            Assert.That(Labels, Is.EqualTo(new[] { "1/30", "12/30", "0/30", "3/30" }));
            Possess("Warrior", 28);
            Possess("Golem", 26);
            Capture(Cells[0].canvas.rootCanvas, "stack_hud_two_digits"); // 29/30·12/30 두 자리 폭 확인

            var baseColor = Cells[1].color;
            Possess("Mage", 18);
            Assert.That(Labels[1], Is.EqualTo("MAX"), "30에 도달하면 MAX.");
            Assert.That(Cells[1].color, Is.Not.EqualTo(baseColor), "MAX 칸은 강조 색이다.");
            Possess("Mage");
            Assert.That(Labels[1], Is.EqualTo("MAX"), "30 이후에는 집계를 멈춘다.");
            Assert.That(Labels[0], Is.EqualTo("29/30"));
            Assert.That(Labels[3], Is.EqualTo("29/30"));
            Capture(Cells[0].canvas.rootCanvas, "stack_hud");

            // 새 판: 결과 화면에서 다시 시작하면 4종 모두 0으로 돌아가고 색도 원래대로다.
            Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;
            Assert.That(Labels, Is.EqualTo(new[] { "0/30", "0/30", "0/30", "0/30" }), "새 판에서 초기화된다.");
            Assert.That(Cells[1].color, Is.EqualTo(baseColor));
        }

        // 640x360 1배로 그려 reports/StackHud에 저장한다(육안 확인용). 그래픽 장치가 없으면 건너뛴다.
        private static void Capture(Canvas canvas, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            var oldTarget = camera.targetTexture;
            var mode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var oldScaleMode = scaler.uiScaleMode;
            var oldScale = scaler.scaleFactor;
            var rt = RenderTexture.GetTemporary(640, 360, 24);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                var image = new Texture2D(640, 360, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
                image.Apply();
                Directory.CreateDirectory("reports/StackHud");
                File.WriteAllBytes("reports/StackHud/" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = oldTarget;
                canvas.renderMode = mode;
                canvas.worldCamera = oldCamera;
                scaler.uiScaleMode = oldScaleMode;
                scaler.scaleFactor = oldScale;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
#endif
