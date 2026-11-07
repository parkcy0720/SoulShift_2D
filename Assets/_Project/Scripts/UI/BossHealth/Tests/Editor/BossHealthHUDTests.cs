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
        public void Prefab_UsesExistingPanelAndSeparateFilledLayers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/BossHealthHUD.prefab");
            Assert.That(prefab, Is.Not.Null);
            var panelType = Type.GetType("SoulShift.UI.UIPanel, Assembly-CSharp");
            Assert.That(prefab.GetComponent(panelType), Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<Canvas>(true), Is.Empty, "기존 Canvas 아래에 조립한다.");
            var bar = prefab.transform.Find("BossBar");
            Assert.That(((RectTransform)bar).rect.width, Is.EqualTo(300));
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
