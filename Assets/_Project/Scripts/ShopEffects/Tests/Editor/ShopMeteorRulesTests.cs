using NUnit.Framework;
using UnityEngine;

namespace SoulShift.ShopEffects.Tests
{
    /// <summary>상점 메테오(#417) 순수 규칙 시험. 수치(8·0.12·2·40)는 TC-43 시험값이다.</summary>
    public sealed class ShopMeteorRulesTests
    {
        [Test]
        public void Defaults_MatchTrialValues()
        {
            Assert.That(ShopMeteorRules.DefaultMeteorCount, Is.EqualTo(8));
            Assert.That(ShopMeteorRules.DefaultSpawnInterval, Is.EqualTo(0.12f).Within(1e-6f));
            Assert.That(ShopMeteorRules.DefaultBlastRadius, Is.EqualTo(2f));
            Assert.That(ShopMeteorRules.DefaultDamage, Is.EqualTo(40f));
            Assert.That(ShopMeteorRules.DefaultBodyDiameter, Is.EqualTo(1f));
        }

        [Test]
        public void IsValidSettings_RejectsBadValues()
        {
            Assert.That(ShopMeteorRules.IsValidSettings(8, 0.12f, 2f, 40f, 0.35f), Is.True);
            Assert.That(ShopMeteorRules.IsValidSettings(0, 0.12f, 2f, 40f, 0.35f), Is.False);
            Assert.That(ShopMeteorRules.IsValidSettings(8, -0.1f, 2f, 40f, 0.35f), Is.False);
            Assert.That(ShopMeteorRules.IsValidSettings(8, 0.12f, 0f, 40f, 0.35f), Is.False);
            Assert.That(ShopMeteorRules.IsValidSettings(8, 0.12f, 2f, 0f, 0.35f), Is.False);
            Assert.That(ShopMeteorRules.IsValidSettings(8, 0.12f, 2f, float.NaN, 0.35f), Is.False);
            Assert.That(ShopMeteorRules.IsValidSettings(8, 0.12f, 2f, 40f, float.PositiveInfinity), Is.False);
            Assert.That(ShopMeteorRules.IsValidSettings(8, 0f, 2f, 40f, 0f), Is.True, "간격 0·낙하 0은 허용(동시 착탄)");
        }

        [Test]
        public void SpawnTime_IsIndexTimesInterval()
        {
            Assert.That(ShopMeteorRules.SpawnTime(0, 0.12f), Is.EqualTo(0f));
            Assert.That(ShopMeteorRules.SpawnTime(7, 0.12f), Is.EqualTo(0.84f).Within(1e-5f));
            Assert.That(ShopMeteorRules.SpawnTime(-3, 0.12f), Is.EqualTo(0f));
        }

        [TestCase(0f, 0f)]
        [TestCase(1f, 1f)]
        [TestCase(0.5f, 0.25f)]
        [TestCase(0f, 1f)]
        public void LandingPoint_StaysInsideVisibleAreaWithMargin(float rx, float ry)
        {
            var area = new Rect(-10f, -5f, 20f, 10f);
            var values = new[] { rx, ry };
            var index = 0;
            Assert.That(ShopMeteorRules.TryGetLandingPoint(area, 0.5f, () => values[index++ % 2], out var point), Is.True);
            Assert.That(point.x, Is.InRange(-9.5f, 9.5f));
            Assert.That(point.y, Is.InRange(-4.5f, 4.5f));
        }

        [Test]
        public void LandingPoint_ComesFromInjectedRandom()
        {
            var area = new Rect(-10f, -5f, 20f, 10f);
            ShopMeteorRules.TryGetLandingPoint(area, 0f, () => 0.5f, out var center);
            Assert.That(center, Is.EqualTo(Vector2.zero));
            ShopMeteorRules.TryGetLandingPoint(area, 0f, () => 0f, out var min);
            Assert.That(min, Is.EqualTo(new Vector2(-10f, -5f)));
        }

        [Test]
        public void LandingPoint_TinyAreaCollapsesToCenter_AndBadInputFails()
        {
            Assert.That(ShopMeteorRules.TryGetLandingPoint(new Rect(0f, 0f, 0.5f, 0.5f), 1f, () => 1f, out var point), Is.True);
            Assert.That(point, Is.EqualTo(new Vector2(0.25f, 0.25f)));
            Assert.That(ShopMeteorRules.TryGetLandingPoint(new Rect(0f, 0f, 10f, 10f), 0f, null, out _), Is.False);
            Assert.That(ShopMeteorRules.TryGetLandingPoint(new Rect(0f, 0f, 0f, 10f), 0f, () => 0.5f, out _), Is.False);
        }

        [Test]
        public void EligibleTarget_ExcludesDeadAndAllies()
        {
            Assert.That(ShopMeteorRules.IsEligibleTarget(true, false), Is.True);
            Assert.That(ShopMeteorRules.IsEligibleTarget(true, true), Is.False);
            Assert.That(ShopMeteorRules.IsEligibleTarget(false, false), Is.False);
        }

        [Test]
        public void VisibleArea_ReadsOrthographicCamera_AndRejectsPerspective()
        {
            var go = new GameObject("RulesCamera");
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.aspect = 2f;
                go.transform.position = new Vector3(3f, 1f, -10f);
                Assert.That(ShopMeteorRules.TryGetVisibleArea(camera, out var area), Is.True);
                Assert.That(area.xMin, Is.EqualTo(-7f).Within(1e-4f));
                Assert.That(area.xMax, Is.EqualTo(13f).Within(1e-4f));
                Assert.That(area.yMin, Is.EqualTo(-4f).Within(1e-4f));
                Assert.That(area.yMax, Is.EqualTo(6f).Within(1e-4f));

                camera.orthographic = false;
                Assert.That(ShopMeteorRules.TryGetVisibleArea(camera, out _), Is.False);
                Assert.That(ShopMeteorRules.TryGetVisibleArea(null, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
