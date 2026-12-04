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
    }
}
