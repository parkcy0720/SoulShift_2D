#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>
    /// 적 분당 선형 배율(기준 7분대 ×1, 분당 ±5%, 임시값 TBD-09)을 확인한다.
    /// 일반 적에만 붙고, 빙의한 육체(Body_*)와 공유 EnemyDefinition 원본은 바뀌지 않아야 한다.
    /// </summary>
    public sealed class SpawnMinuteScalingPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Spawn/SpawnSettings.asset";

        private static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetProperty(name, Flags).GetValue(obj);
        private static float Scale(float elapsed, int baseline = 7, float step = 0.05f, float floor = 0.1f) =>
            (float)T("SoulShift.Core.SpawnSettings").GetMethod("MinuteScale", Flags).Invoke(null, new object[] { elapsed, baseline, step, floor });

        // 출고 에셋 값(분당 증감·하한)과 구간 배율을 읽어 기대값을 식으로 계산한다.
        // 수치를 조정(#376 등)해도 이 시험이 같이 깨지지 않게, 에셋 값을 고정값으로 비교하지 않는다.
        private static float ExpectedMultiplier(object settings, object phase, string stepProperty, string phaseField, float elapsed)
        {
            var so = new SerializedObject((Object)settings);
            float step = so.FindProperty(stepProperty).floatValue;
            float floor = so.FindProperty("minimumMinuteScale").floatValue;
            float phaseMultiplier = (float)phase.GetType().GetField(phaseField, Flags).GetValue(phase);
            return phaseMultiplier * Scale(elapsed, Get<int>(settings, "BaselineMinute"), step, floor);
        }

        [Test]
        public void MinuteScale_IsOneAtBaselineMinuteAndLinearAroundIt()
        {
            Assert.AreEqual(0.65f, Scale(0f), 1e-4f, "0분대");
            Assert.AreEqual(0.65f, Scale(59.9f), 1e-4f, "분 안에서는 일정");
            Assert.AreEqual(0.70f, Scale(60f), 1e-4f, "1분대");
            Assert.AreEqual(0.90f, Scale(300f), 1e-4f, "5분대(1차 보스 시각)");
            Assert.AreEqual(1.00f, Scale(420f), 1e-4f, "7분대 시작");
            Assert.AreEqual(1.00f, Scale(479.9f), 1e-4f, "7분대 끝");
            Assert.AreEqual(1.05f, Scale(480f), 1e-4f, "8분대");
            Assert.AreEqual(1.15f, Scale(600f), 1e-4f, "10분대(2차 보스 시각)");
            Assert.AreEqual(1.35f, Scale(840f), 1e-4f, "14분대");
            Assert.AreEqual(1.35f, Scale(899.9f), 1e-4f, "15:00 직전");
        }

        [Test]
        public void MinuteScale_HandlesInvalidTimeAndFloor()
        {
            Assert.AreEqual(Scale(0f), Scale(-5f), 1e-4f, "음수 시간은 0초");
            Assert.AreEqual(Scale(0f), Scale(float.NaN), 1e-4f, "NaN은 0초");
            Assert.AreEqual(0.1f, Scale(0f, 7, 0.5f), 1e-4f, "하한을 넘어 내려가지 않는다");
            Assert.AreEqual(1f, Scale(0f, 7, 0f), 1e-4f, "증감 0이면 항상 1");
        }

        [Test]
        public void ShippedSettings_AppliesPhaseTimesMinuteScale()
        {
            var settings = AssetDatabase.LoadAssetAtPath(SettingsPath, T("SoulShift.Core.SpawnSettings"));
            Assert.IsNotNull(settings);
            Assert.IsTrue(Get<bool>(settings, "MinuteScalingEnabled"));

            var phase = Call(settings, "GetPhase", 0);
            foreach (var elapsed in new[] { 0f, 300f, 450f, 600f, 870f })
            {
                Assert.AreEqual(ExpectedMultiplier(settings, phase, "healthStepPerMinute", "healthMultiplier", elapsed),
                    (float)Call(settings, "GetHealthMultiplier", phase, elapsed), 1e-4f, $"{elapsed}초 체력 배율 = 구간 배율 × 분당 배율");
                Assert.AreEqual(ExpectedMultiplier(settings, phase, "damageStepPerMinute", "damageMultiplier", elapsed),
                    (float)Call(settings, "GetDamageMultiplier", phase, elapsed), 1e-4f, $"{elapsed}초 공격력 배율 = 구간 배율 × 분당 배율");
            }
        }

        [Test]
        public void DisabledByDefault_KeepsPhaseMultiplierOnly()
        {
            var settings = ScriptableObject.CreateInstance(T("SoulShift.Core.SpawnSettings"));
            try
            {
                Assert.IsFalse(Get<bool>(settings, "MinuteScalingEnabled"), "코드 기본값은 꺼짐");
                var phase = Call(settings, "GetPhase", 0);
                Assert.AreEqual(1f, (float)Call(settings, "GetHealthMultiplier", phase, 0f), 1e-4f);
                Assert.AreEqual(1f, (float)Call(settings, "GetDamageMultiplier", phase, 870f), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void KnightStats_ByMinute_AndBaseDefinitionsStayUntouched()
        {
            var warriorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var bodyType = T("SoulShift.Player.BodyDefinition");
            var body = AssetDatabase.LoadAssetAtPath("Assets/_Project/Data/Enemies/Body_Warrior.asset", bodyType);
            Assert.IsNotNull(warriorPrefab);
            Assert.IsNotNull(body);
            float bodyDamageBefore = Get<float>(body, "AttackDamage");
            float bodyRangeBefore = Get<float>(body, "AttackRange");

            var settings = AssetDatabase.LoadAssetAtPath(SettingsPath, T("SoulShift.Core.SpawnSettings"));
            var phase = Call(settings, "GetPhase", 0);
            var enemy = Object.Instantiate(warriorPrefab, new Vector3(900f, 900f, 0f), Quaternion.identity);
            try
            {
                var lifecycle = enemy.GetComponent(T("SoulShift.Enemies.EnemyLifecycle2D"));
                var health = enemy.GetComponent(T("SoulShift.Enemies.EnemyHealth"));
                var definition = Get<object>(lifecycle, "Definition");
                float baseHp = Get<float>(definition, "MaxHealth");
                float baseDamage = Get<float>(definition, "AttackDamage");
                Assert.Greater(baseHp, 0f, "기사 원본 체력");
                Assert.Greater(baseDamage, 0f, "기사 원본 공격력");

                foreach (var elapsed in new[] { 0f, 300f, 450f, 600f, 870f })
                {
                    float hm = (float)Call(settings, "GetHealthMultiplier", phase, elapsed);
                    float dm = (float)Call(settings, "GetDamageMultiplier", phase, elapsed);
                    Assert.IsTrue((bool)Call(lifecycle, "ApplyDifficulty", hm, dm), $"{elapsed}초 배율 적용");
                    Assert.AreEqual(baseHp * ExpectedMultiplier(settings, phase, "healthStepPerMinute", "healthMultiplier", elapsed),
                        Get<float>(health, "MaxHealth"), 1e-3f, $"{elapsed}초 기사 체력");
                    Assert.AreEqual(baseDamage * ExpectedMultiplier(settings, phase, "damageStepPerMinute", "damageMultiplier", elapsed),
                        baseDamage * Get<float>(lifecycle, "DamageMultiplier"), 1e-3f, $"{elapsed}초 기사 공격력");
                }

                // 공유 원본(EnemyDefinition)은 그대로다.
                Assert.AreEqual(baseHp, Get<float>(definition, "MaxHealth"));
                Assert.AreEqual(baseDamage, Get<float>(definition, "AttackDamage"));
            }
            finally
            {
                Object.DestroyImmediate(enemy);
            }

            // 빙의한 육체(Body_Warrior)는 이 배율과 무관하게 기존 값이다.
            Assert.AreEqual(bodyDamageBefore, Get<float>(body, "AttackDamage"));
            Assert.AreEqual(bodyRangeBefore, Get<float>(body, "AttackRange"));
        }
    }
}
#endif
