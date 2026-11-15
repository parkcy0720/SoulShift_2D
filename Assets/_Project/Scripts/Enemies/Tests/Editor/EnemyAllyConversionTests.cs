using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 적 아군 전환(AD-S06 B 연결 지점, 제안·팀 합의 대기)의 규칙(클램프·거부 조건·가장 가까운 대상)과
    /// EnemyStatusEffects의 전환·겹침·만료·면역·상한·사망 정리를 확인한다. 시간은 Tick을 직접 호출해 진행한다.
    /// EditMode에서는 OnEnable이 불리지 않아 브레인 목록이 필요한 대상 선택은 PlayMode 테스트가 확인한다.
    /// </summary>
    public sealed class EnemyAllyConversionTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly List<EnemyStatusEffects> allEffects = new List<EnemyStatusEffects>();
        private EnemyDefinition definition;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("id").stringValue = "enemy.ally.test";
            serialized.FindProperty("maxHealth").floatValue = 100f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            // EditMode의 DestroyImmediate는 OnDisable을 부르지 않으므로 정적 아군 목록을 직접 비운다.
            foreach (var effects in allEffects) effects.ClearAll();
            allEffects.Clear();
            foreach (var go in objects) Object.DestroyImmediate(go);
            objects.Clear();
            Object.DestroyImmediate(definition);
        }

        private (EnemyStatusEffects effects, EnemyHealth health) Create()
        {
            var go = new GameObject("AllyTestEnemy");
            objects.Add(go);
            var health = go.AddComponent<EnemyHealth>();
            var effects = go.AddComponent<EnemyStatusEffects>();
            health.Initialize(definition);
            allEffects.Add(effects);
            return (effects, health);
        }

        private static void Tick(EnemyStatusEffects effects, float seconds)
        {
            typeof(EnemyStatusEffects).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(effects, new object[] { seconds });
        }

        // ---- 순수 규칙 ----

        [Test]
        public void Rules_ValidSeconds_RejectsZeroNegativeNaNInfinity()
        {
            Assert.That(EnemyAllyRules.IsValidSeconds(1f), Is.True);
            Assert.That(EnemyAllyRules.IsValidSeconds(0f), Is.False);
            Assert.That(EnemyAllyRules.IsValidSeconds(-1f), Is.False);
            Assert.That(EnemyAllyRules.IsValidSeconds(float.NaN), Is.False);
            Assert.That(EnemyAllyRules.IsValidSeconds(float.PositiveInfinity), Is.False);
        }

        [Test]
        public void Rules_ClampSeconds_CapsAtMax()
        {
            Assert.That(EnemyAllyRules.ClampSeconds(5f), Is.EqualTo(5f));
            Assert.That(EnemyAllyRules.ClampSeconds(9999f), Is.EqualTo(EnemyAllyRules.MaxAllySeconds));
        }

        [Test]
        public void Rules_CanConvert_RejectsDeadImmuneBadSecondsAndFullCap()
        {
            Assert.That(EnemyAllyRules.CanConvert(true, false, 1f, false, 0), Is.True);
            Assert.That(EnemyAllyRules.CanConvert(false, false, 1f, false, 0), Is.False, "사망");
            Assert.That(EnemyAllyRules.CanConvert(true, true, 1f, false, 0), Is.False, "면역");
            Assert.That(EnemyAllyRules.CanConvert(true, false, 0f, false, 0), Is.False, "0초");
            Assert.That(EnemyAllyRules.CanConvert(true, false, 1f, false, EnemyAllyRules.MaxConcurrentAllies), Is.False, "동시 수 상한");
            Assert.That(EnemyAllyRules.CanConvert(true, false, 1f, true, EnemyAllyRules.MaxConcurrentAllies), Is.True, "이미 아군인 적의 갱신은 상한과 무관");
        }

        [Test]
        public void Rules_PickNearest_PicksClosestOrMinusOne()
        {
            Assert.That(EnemyAllyRules.PickNearest(Vector2.zero, new List<Vector2>()), Is.EqualTo(-1));
            var candidates = new List<Vector2> { new Vector2(5f, 0f), new Vector2(0f, 2f), new Vector2(-3f, 0f) };
            Assert.That(EnemyAllyRules.PickNearest(Vector2.zero, candidates), Is.EqualTo(1));
            Assert.That(EnemyAllyRules.PickNearest(new Vector2(-4f, 0f), candidates), Is.EqualTo(2));
        }

        // ---- EnemyStatusEffects ----

        [Test]
        public void Default_IsNotAlly_AndNoCallerMeansNoChange()
        {
            var (effects, _) = Create();
            Assert.That(effects.IsAlly, Is.False);
            Assert.That(effects.ImmuneToAllyConversion, Is.False);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [Test]
        public void Convert_IsAllyUntilExpiry()
        {
            var (effects, _) = Create();
            Assert.That(effects.ConvertToAlly(1, 1f), Is.True);
            Assert.That(effects.IsAlly, Is.True);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(1));

            Tick(effects, 0.9f);
            Assert.That(effects.IsAlly, Is.True);
            Tick(effects, 0.2f);
            Assert.That(effects.IsAlly, Is.False);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [Test]
        public void Convert_RejectsBadSeconds()
        {
            var (effects, _) = Create();
            Assert.That(effects.ConvertToAlly(1, 0f), Is.False);
            Assert.That(effects.ConvertToAlly(1, -2f), Is.False);
            Assert.That(effects.ConvertToAlly(1, float.NaN), Is.False);
            Assert.That(effects.ConvertToAlly(1, float.PositiveInfinity), Is.False);
            Assert.That(effects.IsAlly, Is.False);
        }

        [Test]
        public void Convert_ClampsDuration()
        {
            var (effects, _) = Create();
            Assert.That(effects.ConvertToAlly(1, 100000f), Is.True);
            Tick(effects, EnemyAllyRules.MaxAllySeconds - 0.1f);
            Assert.That(effects.IsAlly, Is.True);
            Tick(effects, 0.2f);
            Assert.That(effects.IsAlly, Is.False, "무한 지속 방지");
        }

        [Test]
        public void SameSource_KeepsLonger_DifferentSourcesAllMustEnd()
        {
            var (effects, _) = Create();
            effects.ConvertToAlly(1, 2f);
            Tick(effects, 1f);
            effects.ConvertToAlly(1, 0.5f); // 더 짧은 재요청은 남은 시간을 줄이지 않는다
            Tick(effects, 0.9f);
            Assert.That(effects.IsAlly, Is.True);

            effects.ConvertToAlly(2, 3f);
            Tick(effects, 0.5f);
            Assert.That(effects.IsAlly, Is.True, "출처 1이 끝나도 출처 2가 남아 있다");
            Tick(effects, 3f);
            Assert.That(effects.IsAlly, Is.False);
        }

        [Test]
        public void Release_RemovesOnlyThatSource()
        {
            var (effects, _) = Create();
            effects.ConvertToAlly(1, 5f);
            effects.ConvertToAlly(2, 5f);

            Assert.That(effects.ReleaseAlly(1), Is.True);
            Assert.That(effects.IsAlly, Is.True);
            Assert.That(effects.ReleaseAlly(1), Is.False);
            Assert.That(effects.ReleaseAlly(99), Is.False);
            Assert.That(effects.ReleaseAlly(2), Is.True);
            Assert.That(effects.IsAlly, Is.False);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [Test]
        public void Immune_RejectsAndClears()
        {
            var (effects, _) = Create();
            effects.SetAllyConversionImmunity(true);
            Assert.That(effects.ConvertToAlly(1, 1f), Is.False);
            Assert.That(effects.IsAlly, Is.False);

            effects.SetAllyConversionImmunity(false);
            Assert.That(effects.ConvertToAlly(1, 5f), Is.True);
            effects.SetAllyConversionImmunity(true);
            Assert.That(effects.IsAlly, Is.False, "새로 면역이 되면 걸린 전환은 해제된다");
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [Test]
        public void Death_EndsConversion_AndRejectsNew()
        {
            var (effects, health) = Create();
            effects.ConvertToAlly(1, 5f);
            health.TryTakeDamage(new DamageInfo(100000f));

            Assert.That(effects.IsAlly, Is.False);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
            Assert.That(effects.ConvertToAlly(1, 1f), Is.False, "시체는 전환되지 않는다");
        }

        [Test]
        public void ClearAll_EndsConversion()
        {
            var (effects, _) = Create();
            effects.ConvertToAlly(1, 5f);
            effects.ClearAll();
            Assert.That(effects.IsAlly, Is.False);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [Test]
        public void ConcurrentAllyCap_RejectsNewButAllowsRefresh()
        {
            var first = Create().effects;
            Assert.That(first.ConvertToAlly(1, 5f), Is.True);
            for (var i = 1; i < EnemyAllyRules.MaxConcurrentAllies; i++)
            {
                Assert.That(Create().effects.ConvertToAlly(1, 5f), Is.True, "아군 " + i);
            }

            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(EnemyAllyRules.MaxConcurrentAllies));
            Assert.That(Create().effects.ConvertToAlly(1, 5f), Is.False, "상한을 넘는 새 전환");
            Assert.That(first.ConvertToAlly(1, 8f), Is.True, "이미 아군인 적의 갱신");
        }

        [Test]
        public void SourceCapPerEnemy_RejectsNewSource()
        {
            var (effects, _) = Create();
            for (var i = 0; i < EnemyAllyRules.MaxSourcesPerEnemy; i++)
            {
                Assert.That(effects.ConvertToAlly(i, 5f), Is.True);
            }

            Assert.That(effects.ConvertToAlly(1000, 5f), Is.False);
            Assert.That(effects.ConvertToAlly(0, 9f), Is.True, "있던 출처의 갱신은 받는다");
        }

        [Test]
        public void Pause_DoesNotConsumeTime()
        {
            var (effects, _) = Create();
            effects.ConvertToAlly(1, 1f);
            Time.timeScale = 0f;
            typeof(EnemyStatusEffects).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(effects, null);
            Time.timeScale = 1f;
            Tick(effects, 0.5f);
            Assert.That(effects.IsAlly, Is.True);
        }
    }
}
