using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// 일시정지 화면 배치(#369): PAUSE 로고·메뉴가 640×360에서 HUD v2의 위·아래 판과 보스 체력판에 겹치지 않는다.
    /// Prefab의 RectTransform 값으로 화면 좌표를 계산해 비교한다(화면비와 무관).
    /// </summary>
    public class PauseLayoutTests
    {
        private const string Root = "Assets/_Project/Prefabs/UI/";
        private static readonly Rect Screen = new Rect(0f, 0f, 640f, 360f);

        // 부모 사각형 안에서 앵커·오프셋으로 자기 사각형을 구한다(아래-왼쪽 원점).
        private static Rect Resolve(RectTransform rect, Transform stopAt)
        {
            var parent = rect.parent == null || rect.parent == stopAt ? Screen : Resolve((RectTransform)rect.parent, stopAt);
            var min = parent.min + Vector2.Scale(rect.anchorMin, parent.size) + rect.offsetMin;
            var max = parent.min + Vector2.Scale(rect.anchorMax, parent.size) + rect.offsetMax;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect Find(string prefab, string path)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Root + prefab);
            Assert.That(root, Is.Not.Null, prefab);
            var rect = string.IsNullOrEmpty(path) ? (RectTransform)root.transform : root.transform.Find(path) as RectTransform;
            Assert.That(rect, Is.Not.Null, prefab + "/" + path);
            return Resolve(rect, root.transform.parent);
        }

        [Test]
        public void PauseTitleAndMenu_DoNotOverlapHudBandsOrBossBar()
        {
            var title = Find("PausePanel.prefab", "Title");
            var menu = Find("PausePanel.prefab", "MenuPanel");
            var hud = new[]
            {
                ("프로필", Find("HUD.prefab", "PlayerStatus")),
                ("처치·코인", Find("HUD.prefab", "KillCounter")),
                ("카운트다운", Find("HUD.prefab", "PlayTimePanel")),
                ("하단 판", Find("HUD.prefab", "BottomPanel")),
                ("보스 체력판", Find("BossHealthHUD.prefab", string.Empty)),
            };

            foreach (var (label, rect) in hud)
            {
                Assert.That(title.Overlaps(rect), Is.False, $"PAUSE 로고가 {label}을 덮는다: {title} / {rect}");
                Assert.That(menu.Overlaps(rect), Is.False, $"Pause 메뉴가 {label}을 덮는다: {menu} / {rect}");
            }

            Assert.That(Screen.Contains(title.min) && Screen.Contains(title.max), Is.True, "로고가 화면 안에 있다.");
            foreach (var button in new[] { "ResumeButton", "SettingsButton", "TitleButton" })
            {
                var r = Find("PausePanel.prefab", button);
                Assert.That(menu.Contains(r.min) && menu.Contains(r.max), Is.True, $"{button}이 메뉴 패널 안에 있다: {r} / {menu}");
            }
        }
    }
}
