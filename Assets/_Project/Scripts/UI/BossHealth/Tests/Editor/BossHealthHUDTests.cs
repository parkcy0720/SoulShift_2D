using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI.Tests
{
    public class BossHealthHUDTests
    {
        [Test]
        public void BossHealthHUD_IsSeparateReadOnlyHUDComponent()
        {
            Assert.That(Type.GetType("SoulShift.UI.BossHealthHUD, Assembly-CSharp"), Is.Not.Null,
                "기존 UIPanel 구조를 사용하는 전용 HUD 구성요소가 필요하다.");
        }

        [Test]
        public void HealthRatio_ClampsAndRejectsInvalidMaximum()
        {
            var type = Type.GetType("SoulShift.UI.BossHealthHUD, Assembly-CSharp");
            Assert.That(type, Is.Not.Null);
            var method = type.GetMethod("HealthRatio");
            float Ratio(float hp, float max) => (float)method.Invoke(null, new object[] { hp, max });
            Assert.That(Ratio(75, 100), Is.EqualTo(0.75f));
            Assert.That(Ratio(150, 100), Is.EqualTo(1f));
            Assert.That(Ratio(-10, 100), Is.EqualTo(0f));
            Assert.That(Ratio(10, 0), Is.EqualTo(0f));
            Assert.That(Ratio(float.NaN, 100), Is.EqualTo(0f));
            Assert.That(Ratio(10, float.PositiveInfinity), Is.EqualTo(0f));
        }

        [Test]
        public void ResolveName_UsesIndexedNameThenFallbackThenDefault()
        {
            var method = Type.GetType("SoulShift.UI.BossHealthHUD, Assembly-CSharp").GetMethod("ResolveName");
            string Name(string[] names, int index, string fallback) => (string)method.Invoke(null, new object[] { names, index, fallback });
            var names = new[] { "영혼 집행관", "", "영혼 사냥꾼" };
            Assert.That(Name(names, 0, "Mid Boss 1"), Is.EqualTo("영혼 집행관"));
            Assert.That(Name(names, 2, "Final Boss"), Is.EqualTo("영혼 사냥꾼"));
            Assert.That(Name(names, 1, "Mid Boss 2"), Is.EqualTo("Mid Boss 2"), "빈 칸은 보스 정의 이름으로 돌아간다.");
            Assert.That(Name(names, 5, "Final Boss"), Is.EqualTo("Final Boss"), "범위 밖 번호도 마찬가지다.");
            Assert.That(Name(null, 0, null), Is.EqualTo("보스"));
            Assert.That(Name(names, -1, "  "), Is.EqualTo("보스"));
        }

        [Test]
        public void Prefab_HasKoreanBossNamesAndReadableNameStyle()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/BossHealthHUD.prefab");
            var controller = prefab.GetComponent(Type.GetType("SoulShift.UI.BossHealthHUD, Assembly-CSharp"));
            var names = new SerializedObject(controller).FindProperty("bossDisplayNames");
            Assert.That(names.arraySize, Is.EqualTo(3));
            for (var i = 0; i < 3; i++) Assert.That(names.GetArrayElementAtIndex(i).stringValue, Is.Not.Empty);
            // 2026-11-10 이름 결정(01 §12).
            Assert.That(names.GetArrayElementAtIndex(0).stringValue, Is.EqualTo("철쇄 집행관"));
            Assert.That(names.GetArrayElementAtIndex(1).stringValue, Is.EqualTo("영혼 감찰관"));
            Assert.That(names.GetArrayElementAtIndex(2).stringValue, Is.EqualTo("영혼 사냥꾼"));
            // HUD v2(#368) 체력판의 이름 칸은 9px라 Galmuri9 10(9px)을 쓴다.
            var text = prefab.transform.Find("BossName").GetComponent<Text>();
            Assert.That(text.fontSize, Is.EqualTo(10));
            Assert.That(text.font.name, Does.Contain("Galmuri9"));
            Assert.That(text.color.r, Is.GreaterThan(0.9f));
            Assert.That(text.color.b, Is.GreaterThan(0.8f));
        }

        [Test]
        public void Prefab_UsesExistingPanelAndSeparateFilledLayers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/BossHealthHUD.prefab");
            Assert.That(prefab, Is.Not.Null);
            var panelType = Type.GetType("SoulShift.UI.UIPanel, Assembly-CSharp");
            Assert.That(prefab.GetComponent(panelType), Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<Canvas>(true), Is.Empty, "기존 Canvas 아래에 조립한다.");
            var bar = prefab.transform.Find("BossBar");
            Assert.That(((RectTransform)bar).rect.width, Is.EqualTo(200), "HUD v2 체력판 너비(#368).");
            foreach (var layer in new[] { "Health", "DamageTrail" })
            {
                var image = bar.Find(layer).GetComponent<Image>();
                Assert.That(image.type, Is.EqualTo(Image.Type.Filled));
                Assert.That(image.fillMethod, Is.EqualTo(Image.FillMethod.Horizontal));
                Assert.That(image.fillOrigin, Is.EqualTo((int)Image.OriginHorizontal.Left));
                Assert.That(image.raycastTarget, Is.False);
                Assert.That(image.sprite, Is.Not.Null);
            }
            Assert.That(bar.Find("Frame").GetComponent<Image>().sprite, Is.Not.Null);
            Assert.That(prefab.GetComponent<CanvasGroup>().alpha, Is.EqualTo(0));
        }
    }
}
