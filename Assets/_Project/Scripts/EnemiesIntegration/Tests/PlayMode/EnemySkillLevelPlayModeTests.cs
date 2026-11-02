#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 적 스킬 레벨 제공(EnemySkillLevel)을 실제 프리팹과 RunClock·GameFlow로 확인한다. GameFlow·RunClock은 Assembly-CSharp(Core)에 있어
    /// 이 어셈블리가 직접 참조할 수 없으므로 리플렉션으로 만든다. 보스 시각은 짧게 줄여(0.6·1.2·1.8초) 실제 시간으로 돌린다.
    /// </summary>
    public sealed class EnemySkillLevelPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> created = new List<GameObject>();
        private Component gameFlow;
        private Component runClock;

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var instance in created.Where(o => o != null)) Object.Destroy(instance);
            created.Clear();
            gameFlow = null;
            runClock = null;
        }

        private IEnemySkillLevelSource Spawn(string path)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            created.Add(instance);
            return instance.GetComponent<IEnemySkillLevelSource>();
        }

        private void BuildClock()
        {
            var flowObject = new GameObject("GameFlow");
            flowObject.SetActive(false);
            created.Add(flowObject);
            gameFlow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Set(gameFlow, "logTransitions", false);
            flowObject.SetActive(true);

            var clockObject = new GameObject("RunClock");
            clockObject.SetActive(false);
            created.Add(clockObject);
            runClock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            Set(runClock, "gameFlow", gameFlow);
            Set(runClock, "bossTimes", new[] { 0.6f, 1.2f, 1.8f });
            clockObject.SetActive(true);
        }

        private void Play() => Assert.That(Call(gameFlow, "StartGame"), Is.EqualTo(true));

        private float Elapsed => (float)runClock.GetType().GetProperty("Elapsed", Any).GetValue(runClock);

        private IEnumerator WaitUntilElapsed(float seconds)
        {
            float end = Time.realtimeSinceStartup + 6f;
            while (Elapsed < seconds)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: Elapsed " + Elapsed);
                yield return null;
            }
        }

        [Test]
        public void EnemyPrefabs_HaveSkillLevel_AndBossesDoNot()
        {
            foreach (var name in new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" })
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab")
                    .GetComponent<IEnemySkillLevelSource>(), Is.Not.Null, name);
            }

            foreach (var name in new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" })
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(BossRoot + name + ".prefab")
                    .GetComponent<IEnemySkillLevelSource>(), Is.Null, name);
            }
        }

        [Test]
        public void WithoutRunClock_LevelIsOne()
        {
            Assert.That(Spawn(EnemyRoot + "Enemy_Mage.prefab").CurrentSkillLevel, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator LiveEnemy_FollowsBossTimes_UpToThree_WithoutAnyBossDefeated()
        {
            BuildClock();
            var knight = Spawn(EnemyRoot + "Enemy_Warrior.prefab");
            var mage = Spawn(EnemyRoot + "Enemy_Mage.prefab");
            Play();

            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(1));
            Assert.That(mage.CurrentSkillLevel, Is.EqualTo(1));

            yield return WaitUntilElapsed(0.7f);
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(2), "이미 살아 있던 적도 1차 보스 시각 이후 2레벨");
            Assert.That(mage.CurrentSkillLevel, Is.EqualTo(2));

            yield return WaitUntilElapsed(1.3f);
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(3));

            yield return WaitUntilElapsed(2.0f);
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(3), "최종 보스 시각 이후에도 최대 3");
        }

        [UnityTest]
        public IEnumerator Restart_ReturnsToLevelOne()
        {
            BuildClock();
            var knight = Spawn(EnemyRoot + "Enemy_Warrior.prefab");
            Play();
            yield return WaitUntilElapsed(1.3f);
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(3));

            Call(gameFlow, "GameOver");
            Play();
            yield return null;

            Assert.That(Elapsed, Is.LessThan(0.5f));
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(1), "새 런에서는 1레벨로 돌아간다");
        }

        [UnityTest]
        public IEnumerator Pause_KeepsLevel_ThenResumes()
        {
            BuildClock();
            var knight = Spawn(EnemyRoot + "Enemy_Warrior.prefab");
            Play();
            yield return WaitUntilElapsed(0.3f);

            Call(gameFlow, "Pause");
            float paused = Elapsed;
            yield return new WaitForSecondsRealtime(1.0f);

            Assert.That(Elapsed, Is.EqualTo(paused));
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(1), "일시정지 중에는 시간이 흐르지 않아 레벨이 바뀌지 않는다");

            Call(gameFlow, "Resume");
            yield return WaitUntilElapsed(0.7f);
            Assert.That(knight.CurrentSkillLevel, Is.EqualTo(2));
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        private static object Call(object target, string method, params object[] args)
        {
            return target.GetType().GetMethod(method, Any, null, args.Select(a => a.GetType()).ToArray(), null)
                       ?.Invoke(target, args)
                   ?? target.GetType().GetMethod(method, Any, null, Type.EmptyTypes, null).Invoke(target, null);
        }
    }
}
#endif
