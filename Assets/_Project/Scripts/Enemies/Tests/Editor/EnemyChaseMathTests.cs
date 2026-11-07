using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    public sealed class EnemyChaseMathTests
    {
        [Test]
        public void AngleFromSeed_SameSeed_SameAngle()
        {
            Assert.That(EnemyChaseMath.AngleFromSeed(1234, 20f, 55f), Is.EqualTo(EnemyChaseMath.AngleFromSeed(1234, 20f, 55f)));
        }

        [Test]
        public void AngleFromSeed_StaysInRange_AndUsesBothSigns()
        {
            var positive = false;
            var negative = false;
            for (var seed = -500; seed < 500; seed++)
            {
                var angle = EnemyChaseMath.AngleFromSeed(seed, 20f, 55f);
                Assert.That(Mathf.Abs(angle), Is.InRange(20f, 55f));
                positive |= angle > 0f;
                negative |= angle < 0f;
            }

            Assert.That(positive && negative, Is.True);
        }

        [Test]
        public void AngleFromSeed_ClampsBelowMaxDetourAngle()
        {
            Assert.That(Mathf.Abs(EnemyChaseMath.AngleFromSeed(7, 0f, 500f)), Is.LessThanOrEqualTo(EnemyChaseMath.MaxDetourAngle));
        }

        [Test]
        public void Straight_MatchesNormalizedOffset()
        {
            var offset = new Vector2(-3f, 4f);
            var direction = EnemyChaseMath.Direction(offset, EnemyChaseStyle.Straight, 50f, 3f, 1f);
            Assert.That((direction - offset.normalized).magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void Detour_FarAway_TurnsByFixedAngle()
        {
            var direction = EnemyChaseMath.Direction(new Vector2(20f, 0f), EnemyChaseStyle.Detour, 40f, 3f, 1f);
            Assert.That(Vector2.Angle(direction, Vector2.right), Is.EqualTo(40f).Within(0.01f));
            Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(direction.y, Is.GreaterThan(0f));
        }

        [Test]
        public void Detour_WithinConvergeDistance_IsStraight()
        {
            var offset = new Vector2(2.5f, 1f);
            var direction = EnemyChaseMath.Direction(offset, EnemyChaseStyle.Detour, 60f, 3f, 1f);
            Assert.That((direction - offset.normalized).magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void Detour_TurnShrinksMonotonicallyAsItApproaches()
        {
            var previous = float.MaxValue;
            for (var d = 12f; d >= 2f; d -= 0.5f)
            {
                var turn = Vector2.Angle(EnemyChaseMath.Direction(new Vector2(d, 0f), EnemyChaseStyle.Detour, 45f, 3f, 1f), Vector2.right);
                Assert.That(turn, Is.LessThanOrEqualTo(previous + 1e-3f));
                previous = turn;
            }

            Assert.That(previous, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Detour_ConvergeSmallerThanAttackRange_UsesAttackRange()
        {
            var direction = EnemyChaseMath.Direction(new Vector2(2f, 0f), EnemyChaseStyle.Detour, 60f, 0.5f, 2f);
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void ZeroOffset_ReturnsZero()
        {
            Assert.That(EnemyChaseMath.Direction(Vector2.zero, EnemyChaseStyle.Detour, 40f, 3f, 1f), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Definition_DefaultsToStraight_BossMobAssetsStraight_FourEnemiesDetour()
        {
            var fresh = ScriptableObject.CreateInstance<EnemyDefinition>();
            Assert.That(fresh.ChaseStyle, Is.EqualTo(EnemyChaseStyle.Straight));
            Object.DestroyImmediate(fresh);

            foreach (var name in new[] { "BossMid1", "BossMid2", "BossFinal", "MobShadowA" })
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_" + name + ".asset");
                Assert.That(asset.ChaseStyle, Is.EqualTo(EnemyChaseStyle.Straight), name);
            }

            foreach (var name in new[] { "Warrior", "Mage", "Assassin", "Golem" })
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_" + name + ".asset");
                Assert.That(asset.ChaseStyle, Is.EqualTo(EnemyChaseStyle.Detour), name);
            }
        }
    }
}
