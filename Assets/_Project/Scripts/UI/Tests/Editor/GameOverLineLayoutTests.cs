using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// 게임 오버 멘트(#694, AD-Q69): 제목 아래에 확정 문구가 있고, 제목·멘트·결과 판(두 줄 카드 최대 높이)·버튼이 서로 겹치지 않는다.
    /// 위에서부터의 거리(px, 640×360 기준)로 비교한다.
    /// </summary>
    public class GameOverLineLayoutTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/GameOverPanel.prefab";

        private static RectTransform Child(GameObject root, string name)
        {
            var rect = root.transform.Find(name) as RectTransform;
            Assert.That(rect, Is.Not.Null, name);
            return rect;
        }

        // 위쪽 가운데 앵커(PlaceTop) 기준: 위 끝과 아래 끝(위에서부터 px).
        private static (float top, float bottom) Span(RectTransform rect)
        {
            Assert.That(rect.anchorMin.y, Is.EqualTo(1f), rect.name + "은 위쪽 앵커다.");
            var top = -rect.anchoredPosition.y - rect.sizeDelta.y * (1f - rect.pivot.y);
            return (top, top + rect.sizeDelta.y);
        }

        [Test]
        public void GameOverLine_SitsBetweenTitleAndStatPanel()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(root, Is.Not.Null);

            var line = Child(root, "Line");
            Assert.That(line.GetComponent<Text>().text, Is.EqualTo("영혼이 어둠 속으로 끌려갔다..."));

            var title = Span(Child(root, "Title"));
            var text = Span(line);
            // 이 테스트 어셈블리는 UI 런타임을 참조하지 않으므로 이름으로 찾는다.
            var view = System.Array.Find(root.GetComponents<MonoBehaviour>(), c => c != null && c.GetType().Name == "ResultScreenView");
            Assert.That(view, Is.Not.Null, "ResultScreenView");
            var so = new SerializedObject(view);
            var panelTop = so.FindProperty("panelTop").intValue;
            var padding = so.FindProperty("panelPadding").intValue;
            var card = so.FindProperty("cardSize").vector2IntValue;
            var gap = so.FindProperty("cardGap").vector2IntValue;
            var panelBottom = panelTop + padding * 2 + card.y * 2 + gap.y; // 카드 두 줄(최대)
            var restart = Span(Child(root, "RestartButton"));

            Assert.That(text.top, Is.GreaterThanOrEqualTo(title.bottom), "멘트가 제목 아래에 있다.");
            Assert.That(panelTop, Is.GreaterThanOrEqualTo(text.bottom), "결과 판이 멘트 아래에서 시작한다.");
            Assert.That(restart.top, Is.GreaterThanOrEqualTo(panelBottom), "결과 판이 RESTART 버튼 위에서 끝난다.");
        }

        // #765: 위로 쏠리지 않게 내린 배치. 제목 24 → 멘트 102 → 판 124(안쪽 여백 10, 두 줄 238) → RESTART 246 → TITLE 284(아래 여백 46).
        [Test]
        public void GameOverLayout_IsLoweredWithGapsAndBalancedMargins()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var view = System.Array.Find(root.GetComponents<MonoBehaviour>(), c => c != null && c.GetType().Name == "ResultScreenView");
            var so = new SerializedObject(view);
            var panelTop = so.FindProperty("panelTop").intValue;
            var padding = so.FindProperty("panelPadding").intValue;
            var card = so.FindProperty("cardSize").vector2IntValue;
            var gap = so.FindProperty("cardGap").vector2IntValue;
            var oneRowBottom = panelTop + padding * 2 + card.y;
            var twoRowBottom = panelTop + padding * 2 + card.y * 2 + gap.y;

            var title = Span(Child(root, "Title"));
            var line = Span(Child(root, "Line"));
            var restart = Span(Child(root, "RestartButton"));
            var titleButton = Span(Child(root, "TitleButton"));

            Assert.That(title.top, Is.EqualTo(24f), "제목 위 여백 24");
            Assert.That(line.top, Is.EqualTo(102f));
            Assert.That(panelTop, Is.EqualTo(124));
            Assert.That(padding, Is.EqualTo(10), "판 안쪽 여백을 줄여 버튼을 올린다.");
            Assert.That(restart.top, Is.EqualTo(246f));
            Assert.That(titleButton.top, Is.EqualTo(284f));

            Assert.That(line.top - title.bottom, Is.GreaterThanOrEqualTo(6f), "제목과 멘트 사이 간격");
            Assert.That(panelTop - line.bottom, Is.GreaterThanOrEqualTo(8f), "멘트와 결과 판 사이 간격");
            Assert.That(restart.top - twoRowBottom, Is.GreaterThanOrEqualTo(8f), "두 줄 결과 판과 RESTART 사이 간격");
            Assert.That(restart.top, Is.GreaterThan(oneRowBottom), "한 줄 결과 판과도 겹치지 않는다.");
            Assert.That(titleButton.top, Is.GreaterThanOrEqualTo(restart.bottom), "RESTART와 TITLE이 겹치지 않는다.");
            Assert.That(360f - titleButton.bottom, Is.InRange(40f, 50f), "버튼을 올려 아래 여백을 넉넉히 둔다.");
        }

        // 눈으로 볼 캡처(선택). 환경 변수 SOULSHIFT_UI_PREVIEW에 파일 경로를 주면 같은 폴더에 gameover_layout.png를 쓴다.
        [Test]
        public void CaptureGameOverPreview_WhenRequested()
        {
            var output = System.Environment.GetEnvironmentVariable("SOULSHIFT_UI_PREVIEW");
            if (string.IsNullOrEmpty(output)) Assert.Ignore("SOULSHIFT_UI_PREVIEW가 없어 캡처하지 않는다.");
            var cameraObject = new GameObject("PreviewCamera");
            var canvasObject = new GameObject("PreviewCanvas");
            var texture = new RenderTexture(640, 360, 24);
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true; camera.orthographicSize = 180; camera.transform.position = new Vector3(0, 0, -10);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .18f, .14f);
                camera.targetTexture = texture;
                var canvas = canvasObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                var scaler = canvasObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(640, 360);
                var panel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), canvasObject.transform);
                panel.SetActive(true);
                foreach (var group in panel.GetComponentsInChildren<CanvasGroup>(true)) group.alpha = 1f;
                // 게임처럼 결과 카드를 배치한다(카드 6장 = 두 줄, 가장 큰 경우). ResultScreenView.Layout은 비공개라 이름으로 부른다.
                var view = System.Array.Find(panel.GetComponents<MonoBehaviour>(), c => c != null && c.GetType().Name == "ResultScreenView");
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                var cards = (System.Array)view.GetType().GetField("cards", flags).GetValue(view);
                var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(cards.GetType().GetElementType());
                var list = (System.Collections.IList)System.Activator.CreateInstance(listType);
                foreach (var card in cards) list.Add(card);
                view.GetType().GetMethod("Layout", flags).Invoke(view, new object[] { list });
                Canvas.ForceUpdateCanvases();
                camera.Render();
                var image = new Texture2D(640, 360, TextureFormat.RGB24, false);
                var previous = RenderTexture.active; RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); image.Apply(); RenderTexture.active = previous;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(output), "gameover_layout.png"), image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                Object.DestroyImmediate(cameraObject);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }
    }
}
