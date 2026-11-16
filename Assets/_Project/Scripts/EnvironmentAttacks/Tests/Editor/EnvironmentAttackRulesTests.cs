using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Bosses;
using UnityEngine;

namespace SoulShift.EnvironmentAttacks.Tests
{
    /// <summary>일회용 환경 공격(#423) 순수 규칙 시험: 종류·최대 5·가득 참·소비·대상 필터·부채꼴 방향·범위 배치. 수치는 시험값(TBD)이다.</summary>
    public sealed class EnvironmentAttackRulesTests
    {
        private static readonly Rect Screen = new Rect(-10f, -5f, 20f, 10f);

        private static EnvironmentAttackSpec Spec(EnvironmentAttackKind kind) => EnvironmentAttackSpec.Proposal(kind);

        [Test]
        public void ThreeKinds_AreValid_OthersAreNot()
        {
            Assert.That(EnvironmentAttackRules.KindCount, Is.EqualTo(3));
            foreach (EnvironmentAttackKind kind in System.Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                Assert.That(EnvironmentAttackRules.IsValidKind(kind), Is.True, kind.ToString());
            }

            Assert.That(EnvironmentAttackRules.IsValidKind((EnvironmentAttackKind)3), Is.False);
            Assert.That(EnvironmentAttackRules.IsValidKind((EnvironmentAttackKind)(-1)), Is.False);
        }

        [Test]
        public void Holdings_AddUpToFivePerKind_SixthIsRefused()
        {
            var holdings = new EnvironmentAttackHoldings();
            for (var i = 0; i < EnvironmentAttackRules.MaxHoldPerKind; i++)
            {
                Assert.That(holdings.TryAdd(EnvironmentAttackKind.BrazierFlame), Is.True, $"{i + 1}번째");
            }

            Assert.That(holdings.Count(EnvironmentAttackKind.BrazierFlame), Is.EqualTo(5));
            Assert.That(holdings.IsFull(EnvironmentAttackKind.BrazierFlame), Is.True);
            Assert.That(holdings.TryAdd(EnvironmentAttackKind.BrazierFlame), Is.False, "가득 차면 추가 거절(상자 선택 보류)");
            Assert.That(holdings.Count(EnvironmentAttackKind.BrazierFlame), Is.EqualTo(5));
        }

        [Test]
        public void Holdings_KindsAreCountedSeparately()
        {
            var holdings = new EnvironmentAttackHoldings();
            for (var i = 0; i < 5; i++) holdings.TryAdd(EnvironmentAttackKind.BrazierFlame);

            Assert.That(holdings.TryAdd(EnvironmentAttackKind.WatcherBeam), Is.True, "다른 종류는 따로 센다");
            Assert.That(holdings.TryAdd(EnvironmentAttackKind.SoulRift), Is.True);
            Assert.That(holdings.Count(EnvironmentAttackKind.WatcherBeam), Is.EqualTo(1));
            Assert.That(holdings.Count(EnvironmentAttackKind.SoulRift), Is.EqualTo(1));
        }

        [Test]
        public void Holdings_UseConsumesOne_AndFreesRoomWhenFull()
        {
            var holdings = new EnvironmentAttackHoldings();
            Assert.That(holdings.TryUse(EnvironmentAttackKind.SoulRift), Is.False, "없으면 소비 불가");
            for (var i = 0; i < 5; i++) holdings.TryAdd(EnvironmentAttackKind.SoulRift);

            Assert.That(holdings.TryUse(EnvironmentAttackKind.SoulRift), Is.True);
            Assert.That(holdings.Count(EnvironmentAttackKind.SoulRift), Is.EqualTo(4));
            Assert.That(holdings.IsFull(EnvironmentAttackKind.SoulRift), Is.False);
            Assert.That(holdings.TryAdd(EnvironmentAttackKind.SoulRift), Is.True, "비운 뒤에는 다시 추가 가능");
        }

        [Test]
        public void Holdings_InvalidKind_IsRefusedAndCountsZero()
        {
            var holdings = new EnvironmentAttackHoldings();
            var bad = (EnvironmentAttackKind)7;
            Assert.That(holdings.TryAdd(bad), Is.False);
            Assert.That(holdings.TryUse(bad), Is.False);
            Assert.That(holdings.Count(bad), Is.EqualTo(0));
        }

        [Test]
        public void Holdings_ChangedEvent_ReportsKindAndCount_ClearResetsAll()
        {
            var holdings = new EnvironmentAttackHoldings();
            var log = new List<string>();
            holdings.Changed += (kind, count) => log.Add($"{kind}:{count}");

            holdings.TryAdd(EnvironmentAttackKind.BrazierFlame);
            holdings.TryAdd(EnvironmentAttackKind.WatcherBeam);
            holdings.TryUse(EnvironmentAttackKind.BrazierFlame);
            holdings.TryAdd(EnvironmentAttackKind.WatcherBeam);
            holdings.Clear();

            Assert.That(log, Is.EqualTo(new[] { "BrazierFlame:1", "WatcherBeam:1", "BrazierFlame:0", "WatcherBeam:2", "WatcherBeam:0" }));
            Assert.That(holdings.Count(EnvironmentAttackKind.WatcherBeam), Is.EqualTo(0));
        }

        [Test]
        public void TargetFilter_ExcludesDeadAndAllies_KeepsOthers()
        {
            Assert.That(EnvironmentAttackRules.IsEligibleTarget(true, false), Is.True);
            Assert.That(EnvironmentAttackRules.IsEligibleTarget(true, true), Is.False, "정신 지배 아군 잡몹 제외");
            Assert.That(EnvironmentAttackRules.IsEligibleTarget(false, false), Is.False);
            Assert.That(EnvironmentAttackRules.IsEligibleTarget(false, true), Is.False);
        }

        [Test]
        public void Proposal_UsesBossRangesAndDocumentCounts()
        {
            var brazier = Spec(EnvironmentAttackKind.BrazierFlame);
            Assert.That(brazier.Count, Is.EqualTo(4));
            Assert.That(brazier.TelegraphSeconds, Is.EqualTo(EnvironmentAttackRules.DefaultTelegraphSeconds));
            Assert.That(brazier.Radius, Is.EqualTo(1.5f));
            Assert.That(brazier.Damage, Is.EqualTo(10f).Within(1e-4f), "집행관 20 × 0.5");

            var beam = Spec(EnvironmentAttackKind.WatcherBeam);
            Assert.That(beam.Count, Is.EqualTo(5));
            Assert.That(beam.TelegraphSeconds, Is.EqualTo(1.2f).Within(1e-6f));
            Assert.That(beam.Width, Is.EqualTo(1.5f));
            Assert.That(beam.Length, Is.EqualTo(24f));
            Assert.That(beam.Damage, Is.EqualTo(17.5f).Within(1e-4f), "감찰관 35 × 0.5");

            var rift = Spec(EnvironmentAttackKind.SoulRift);
            Assert.That(rift.Count, Is.EqualTo(3));
            Assert.That(rift.Length, Is.EqualTo(10f));
            Assert.That(rift.Damage, Is.EqualTo(30f).Within(1e-4f), "사냥꾼 60 × 0.5");
        }

        [Test]
        public void NearestDirection_PicksClosest_ZeroDistanceFallsBackToRight()
        {
            var targets = new List<Vector2> { new Vector2(8f, 0f), new Vector2(0f, 3f), new Vector2(-6f, -6f) };

            Assert.That(EnvironmentAttackRules.TryNearestDirection(Vector2.zero, targets, out var direction), Is.True);
            Assert.That((direction - Vector2.up).magnitude, Is.LessThan(1e-4f), "가장 가까운 (0,3) 방향");

            Assert.That(EnvironmentAttackRules.TryNearestDirection(new Vector2(0f, 3f), new List<Vector2> { new Vector2(0f, 3f) }, out direction), Is.True);
            Assert.That(direction, Is.EqualTo(Vector2.right));

            Assert.That(EnvironmentAttackRules.TryNearestDirection(Vector2.zero, new List<Vector2>(), out _), Is.False);
            Assert.That(EnvironmentAttackRules.TryNearestDirection(Vector2.zero, null, out _), Is.False);
        }

        [Test]
        public void SoulRift_ThreeProngs_CenteredOnNearestEnemyDirection()
        {
            var shapes = new List<BossHazardShape>();
            var enemies = new List<Vector2> { new Vector2(7f, 0f), new Vector2(0f, 2f) };
            var spec = Spec(EnvironmentAttackKind.SoulRift);

            Assert.That(EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.SoulRift, spec, Vector2.zero, Screen, enemies, () => 0.5f, shapes), Is.True);

            Assert.That(shapes.Count, Is.EqualTo(3));
            Assert.That((shapes[1].Direction - Vector2.up).magnitude, Is.LessThan(1e-4f), "가운데 갈래가 가장 가까운 적 방향");
            Assert.That(Vector2.SignedAngle(shapes[1].Direction, shapes[0].Direction), Is.EqualTo(-spec.SpreadDegrees).Within(0.01f));
            Assert.That(Vector2.SignedAngle(shapes[1].Direction, shapes[2].Direction), Is.EqualTo(spec.SpreadDegrees).Within(0.01f));
            foreach (var shape in shapes)
            {
                Assert.That(shape.Kind, Is.EqualTo(BossHazardKind.Rift));
                Assert.That(shape.Length, Is.EqualTo(10f));
                Assert.That(shape.Width, Is.EqualTo(1.5f));
                Assert.That((shape.Center - shape.Direction * 5f).magnitude, Is.LessThan(1e-4f), "플레이어(원점)에서 뻗는다");
            }
        }

        [Test]
        public void SoulRift_MiddleProngHitsNearestEnemy_NotFarOne()
        {
            var shapes = new List<BossHazardShape>();
            var enemies = new List<Vector2> { new Vector2(7f, 0f), new Vector2(0f, 4f) };
            EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.SoulRift, Spec(EnvironmentAttackKind.SoulRift), Vector2.zero, Screen, enemies, () => 0.5f, shapes);

            Assert.That(shapes[1].Contains(new Vector2(0f, 4f)), Is.True);
            Assert.That(shapes[1].Contains(new Vector2(7f, 0f)), Is.False);
        }

        [Test]
        public void BrazierFlame_FourCircles_InsideScreen_AroundEnemies()
        {
            var shapes = new List<BossHazardShape>();
            var enemies = new List<Vector2> { new Vector2(9.9f, 4.9f), new Vector2(-9.9f, -4.9f) };
            var rng = new System.Random(3);

            Assert.That(EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.BrazierFlame, Spec(EnvironmentAttackKind.BrazierFlame), Vector2.zero, Screen, enemies,
                () => (float)rng.NextDouble(), shapes), Is.True);

            Assert.That(shapes.Count, Is.EqualTo(4));
            foreach (var shape in shapes)
            {
                Assert.That(shape.Kind, Is.EqualTo(BossHazardKind.Circle));
                Assert.That(shape.Radius, Is.EqualTo(1.5f));
                Assert.That(shape.Center.x - shape.Radius, Is.GreaterThanOrEqualTo(Screen.xMin - 1e-4f), "원 전체가 화면 안");
                Assert.That(shape.Center.x + shape.Radius, Is.LessThanOrEqualTo(Screen.xMax + 1e-4f));
                Assert.That(shape.Center.y - shape.Radius, Is.GreaterThanOrEqualTo(Screen.yMin - 1e-4f));
                Assert.That(shape.Center.y + shape.Radius, Is.LessThanOrEqualTo(Screen.yMax + 1e-4f));
            }
        }

        [Test]
        public void BrazierFlame_SingleEnemy_EachCircleCoversIt()
        {
            var shapes = new List<BossHazardShape>();
            var enemies = new List<Vector2> { new Vector2(2f, 1f) };
            var spec = Spec(EnvironmentAttackKind.BrazierFlame).Configure(4, 1f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);

            EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.BrazierFlame, spec, Vector2.zero, Screen, enemies, () => 0.5f, shapes);

            Assert.That(shapes.Count, Is.EqualTo(4));
            foreach (var shape in shapes) Assert.That(shape.Contains(enemies[0]), Is.True);
        }

        [Test]
        public void WatcherBeam_FiveHorizontalBands_AtEnemyHeights_SpanTheScreen()
        {
            var shapes = new List<BossHazardShape>();
            var enemies = new List<Vector2> { new Vector2(-3f, 2f), new Vector2(4f, -2f) };
            var spec = Spec(EnvironmentAttackKind.WatcherBeam).Configure(5, 1.2f, 35f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);

            Assert.That(EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.WatcherBeam, spec, Vector2.zero, Screen, enemies, () => 0.5f, shapes), Is.True);

            Assert.That(shapes.Count, Is.EqualTo(5));
            foreach (var shape in shapes)
            {
                Assert.That(shape.Kind, Is.EqualTo(BossHazardKind.Band));
                Assert.That(shape.Direction, Is.EqualTo(Vector2.right));
                Assert.That(shape.Width, Is.EqualTo(1.5f));
                Assert.That(shape.Length, Is.EqualTo(Screen.width).Within(1e-4f), "길이 24는 화면 너비 20으로 줄어든다(보스 BuildBand와 같은 규칙)");
            }

            // 난수 0.5 → 시작 인덱스 1이므로 첫 줄은 둘째 적(4,-2) 높이, 다음 줄은 첫째 적(-3,2) 높이.
            Assert.That(shapes[0].Contains(new Vector2(4f, -2f)), Is.True);
            Assert.That(shapes[1].Contains(new Vector2(-3f, 2f)), Is.True);
            Assert.That(shapes[0].Contains(new Vector2(-3f, 2f)), Is.False);
        }

        [Test]
        public void TryBuildShapes_NoEnemiesOrBadSpec_ReturnsFalseAndClears()
        {
            var shapes = new List<BossHazardShape> { new BossHazardShape(BossHazardKind.Circle, Vector2.zero, Vector2.right, 1f, 0f, 0f) };
            var spec = Spec(EnvironmentAttackKind.BrazierFlame);

            Assert.That(EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.BrazierFlame, spec, Vector2.zero, Screen, new List<Vector2>(), () => 0.5f, shapes), Is.False);
            Assert.That(shapes, Is.Empty);

            var enemies = new List<Vector2> { Vector2.zero };
            var bad = Spec(EnvironmentAttackKind.BrazierFlame).Configure(0, 1f, 20f, 0.5f, 1.5f, 1f, 1.5f, 24f, 25f);
            Assert.That(EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.BrazierFlame, bad, Vector2.zero, Screen, enemies, () => 0.5f, shapes), Is.False);
            Assert.That(EnvironmentAttackRules.TryBuildShapes((EnvironmentAttackKind)9, spec, Vector2.zero, Screen, enemies, () => 0.5f, shapes), Is.False);
            Assert.That(EnvironmentAttackRules.TryBuildShapes(EnvironmentAttackKind.BrazierFlame, spec, Vector2.zero, Screen, enemies, null, shapes), Is.False);
        }

        [Test]
        public void Spec_IsValid_RejectsNonFinite()
        {
            Assert.That(Spec(EnvironmentAttackKind.BrazierFlame).IsValid, Is.True);
            Assert.That(Spec(EnvironmentAttackKind.BrazierFlame).Configure(4, float.NaN, 20f, 0.5f, 1.5f, 1f, 1.5f, 24f, 25f).IsValid, Is.False);
            Assert.That(Spec(EnvironmentAttackKind.BrazierFlame).Configure(4, 1f, 20f, 0f, 1.5f, 1f, 1.5f, 24f, 25f).IsValid, Is.False, "피해 0");
        }
    }
}
