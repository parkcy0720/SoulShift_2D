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
    /// 몸 적 비율 섞기(#631): 잡몹 60%는 그대로 두고, 몸 적 4종 몫(40%)을 30초마다 랜덤으로 다시 나눈다.
    /// 각 종류는 최소 몫(몸 적 몫의 5%, 전체의 2%) 이상을 받는다.
    /// </summary>
    public sealed class SpawnShareShufflePlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Spawn/SpawnSettings.asset";

        private static Type Settings => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("SoulShift.Core.SpawnSettings")).First(t => t != null);

        private static MethodInfo Static(string name, int args) =>
            Settings.GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args);

        private static object LoadSettings()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
            Assert.That(asset, Is.Not.Null, SettingsPath);
            return asset;
        }

        // 에셋은 섞기가 꺼져 있다(2026-12-12). #631 동작 시험은 섞기를 켠 복제본으로 한다.
        private static object LoadShuffleOnSettings()
        {
            var clone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath));
            Settings.GetField("shareShuffleEnabled", Flags).SetValue(clone, true);
            return clone;
        }

        private static object[] Phases(object settings)
        {
            var count = (int)Settings.GetProperty("PhaseCount").GetValue(settings);
            return Enumerable.Range(0, count).Select(i => Static("GetPhase", 1).Invoke(settings, new object[] { i })).ToArray();
        }

        private static Array Enemies(object phase) => (Array)phase.GetType().GetField("enemies").GetValue(phase);

        private static float[] Roll(object phase, System.Random rng, float minShare) =>
            (float[])Static("RollShares", 3).Invoke(null, new object[] { phase, (Func<float>)(() => (float)rng.NextDouble()), minShare });

        private static float Weight(object phase, int index, float[] shares) =>
            (float)Static("EffectiveWeight", 3).Invoke(null, new object[] { phase, index, shares });

        [Test]
        public void RandomFractions_SumToOneAndKeepMinimum()
        {
            var rng = new System.Random(631);
            Func<float> random = () => (float)rng.NextDouble();
            var largest = 0f;
            for (var roll = 0; roll < 500; roll++)
            {
                var fractions = (float[])Static("RandomFractions", 3).Invoke(null, new object[] { 4, random, 0.05f });
                Assert.That(fractions.Sum(), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(fractions.Min(), Is.GreaterThanOrEqualTo(0.05f - 1e-5f), "한 종류도 최소 몫 아래로 내려가지 않는다.");
                largest = Mathf.Max(largest, fractions.Max());
            }

            Assert.That(largest, Is.GreaterThan(0.5f), "몫이 고르게 1/4로만 나오지 않고 한 종류에 몰리기도 한다.");
        }

        [Test]
        public void Asset_ShufflesOnlyBodyEnemiesAndKeepsMobAtSixtyPercent()
        {
            var settings = LoadShuffleOnSettings();
            Assert.That((bool)Settings.GetProperty("ShareShuffleEnabled").GetValue(settings), Is.True);
            Assert.That((float)Settings.GetProperty("ShareShuffleSeconds").GetValue(settings), Is.EqualTo(30f));
            var rng = new System.Random(7);
            foreach (var phase in Phases(settings))
            {
                var enemies = Enemies(phase);
                var shuffled = 0;
                for (var i = 0; i < enemies.Length; i++)
                {
                    var entry = enemies.GetValue(i);
                    var prefab = (GameObject)entry.GetType().GetField("prefab").GetValue(entry);
                    var flag = (bool)entry.GetType().GetField("shuffleShare").GetValue(entry);
                    Assert.That(flag, Is.EqualTo(!prefab.name.StartsWith("Mob_")), $"{prefab.name}: 몸 적만 섞는다.");
                    if (flag) shuffled++;
                }

                Assert.That(shuffled, Is.EqualTo(4), "몸 적 4종을 섞는다.");
                for (var roll = 0; roll < 20; roll++)
                {
                    var shares = Roll(phase, rng, 0.05f);
                    Assert.That(shares, Is.Not.Null);
                    var weights = Enumerable.Range(0, enemies.Length).Select(i => Weight(phase, i, shares)).ToArray();
                    var total = weights.Sum();
                    var mob = Enumerable.Range(0, enemies.Length)
                        .Where(i => !(bool)enemies.GetValue(i).GetType().GetField("shuffleShare").GetValue(enemies.GetValue(i)))
                        .Sum(i => weights[i]);
                    Assert.That(mob / total, Is.EqualTo(0.6f).Within(1e-4f), "잡몹은 섞어도 60%다.");
                    Assert.That(weights.Where((w, i) => (bool)enemies.GetValue(i).GetType().GetField("shuffleShare").GetValue(enemies.GetValue(i)))
                        .Min() / total, Is.GreaterThanOrEqualTo(0.02f - 1e-4f), "몸 적 한 종류는 최소 2%다.");
                }
            }
        }

        [Test]
        public void ShufflePeriod_ChangesEveryThirtySeconds()
        {
            var settings = LoadShuffleOnSettings();
            var period = Static("GetShufflePeriod", 1);
            int At(float t) => (int)period.Invoke(settings, new object[] { t });
            Assert.That(At(0f), Is.EqualTo(0));
            Assert.That(At(29.9f), Is.EqualTo(0));
            Assert.That(At(30f), Is.EqualTo(1));
            Assert.That(At(95f), Is.EqualTo(3));
        }

        [Test]
        public void PickEnemy_FollowsShuffledShares()
        {
            var phase = Phases(LoadShuffleOnSettings())[0];
            var enemies = Enemies(phase);
            var bodies = Enumerable.Range(0, enemies.Length)
                .Where(i => (bool)enemies.GetValue(i).GetType().GetField("shuffleShare").GetValue(enemies.GetValue(i))).ToArray();
            // 첫 몸 적이 몸 적 몫을 거의 다 가진 몫: 나머지는 최소 5%씩.
            var shares = new float[enemies.Length];
            foreach (var i in bodies) shares[i] = 0.05f;
            shares[bodies[0]] = 1f - 0.05f * (bodies.Length - 1);
            var pick = Static("PickEnemy", 3);
            var counts = enemies.Cast<object>().Select(_ => 0).ToArray();
            const int samples = 2000;
            for (var s = 0; s < samples; s++)
            {
                var prefab = (GameObject)pick.Invoke(null, new object[] { phase, (s + 0.5f) / samples, shares });
                var index = Enumerable.Range(0, enemies.Length)
                    .First(i => (Object)enemies.GetValue(i).GetType().GetField("prefab").GetValue(enemies.GetValue(i)) == prefab);
                counts[index]++;
            }

            Assert.That(counts[bodies[0]] / (float)samples, Is.EqualTo(0.34f).Within(0.01f), "40%×0.85=34%");
            foreach (var i in bodies.Skip(1)) Assert.That(counts[i] / (float)samples, Is.EqualTo(0.02f).Within(0.01f));
        }

        [Test]
        public void Asset_ShuffleIsOffByDefault()
        {
            var settings = LoadSettings();
            Assert.That((bool)Settings.GetProperty("ShareShuffleEnabled").GetValue(settings), Is.False, "Main이 쓰는 에셋은 섞기가 꺼져 있다.");
            Assert.That((int)Static("GetShufflePeriod", 1).Invoke(settings, new object[] { 95f }), Is.EqualTo(-1));
        }

        [Test]
        public void ShuffleOff_BodyEnemiesFollowBaseWeightsOverManyPicks()
        {
            var phase = Phases(LoadSettings())[0];
            var enemies = Enemies(phase);
            object Field(int i, string n) => enemies.GetValue(i).GetType().GetField(n).GetValue(enemies.GetValue(i));
            var weights = Enumerable.Range(0, enemies.Length).Select(i => (float)Field(i, "weight")).ToArray();
            var total = weights.Sum();
            var counts = new int[enemies.Length];
            var rng = new System.Random(631);
            const int samples = 4000;
            var pick = Static("PickEnemy", 3);
            for (var s = 0; s < samples; s++)
            {
                var prefab = (GameObject)pick.Invoke(null, new object[] { phase, (float)rng.NextDouble(), null });
                counts[Enumerable.Range(0, enemies.Length).First(i => (Object)Field(i, "prefab") == prefab)]++;
            }

            for (var i = 0; i < enemies.Length; i++)
                Assert.That(counts[i] / (float)samples, Is.EqualTo(weights[i] / total).Within(0.04f), $"{((GameObject)Field(i, "prefab")).name}: weight 비율");
            var bodies = Enumerable.Range(0, enemies.Length).Where(i => (bool)Field(i, "shuffleShare")).ToArray();
            Assert.That(bodies.Length, Is.EqualTo(4));
            Assert.That(bodies.Select(i => weights[i]).Distinct().Count(), Is.EqualTo(1), "몸 적 4종 weight가 같다.");
        }
    }
}
#endif
