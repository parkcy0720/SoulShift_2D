#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 패턴 실행음(#284 리뷰): 실행 시간이 0초인 방사형·충격파도 실행 시작 이벤트(PatternActivated)로 소리가 한 번 난다.
    /// SoulSfx·SoulEnemySfx·GameFlow는 Assembly-CSharp에 있어 리플렉션을 쓴다.
    /// </summary>
    public sealed class BossPatternSfxPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<GameObject> spawned = new List<GameObject>();

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        [Test]
        public void PatternSoundId_OnlyBasePatternsHaveSound_ModulePatternsAreSilent()
        {
            var map = FindType("SoulShift.Player.SoulEnemySfx").GetMethod("PatternSoundId", BindingFlags.Public | BindingFlags.Static);
            string Id(BossPatternKind k) => (string)map.Invoke(null, new object[] { k });
            Assert.That(Id(BossPatternKind.Charge), Is.EqualTo("boss.charge"));
            Assert.That(Id(BossPatternKind.Radial), Is.EqualTo("boss.radial"));
            Assert.That(Id(BossPatternKind.Shockwave), Is.EqualTo("boss.shockwave"));
            var modules = Enum.GetValues(typeof(BossPatternKind)).Cast<BossPatternKind>().Where(k => (int)k >= 100).ToArray();
            Assert.That(modules.Length, Is.EqualTo(12));
            foreach (var kind in modules) Assert.That(Id(kind), Is.Null, kind + "은 소리가 없어야 한다(#372에서 채움).");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ZeroLengthRadialAndShockwave_EachPlayExecutionSoundOnce()
        {
            var flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(((Component)stale).gameObject);
            var flowObject = new GameObject("GameFlow");
            spawned.Add(flowObject);
            var flow = flowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));

            var bankObject = new GameObject("SfxBank");
            spawned.Add(bankObject);
            bankObject.AddComponent(FindType("SoulShift.Player.SoulSfx"));
            yield return null;

            var target = new GameObject("DummyTarget") { transform = { position = new Vector2(0f, -50f) } };
            spawned.Add(target);
            var boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), new Vector2(0f, 50f), Quaternion.identity);
            spawned.Add(boss);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target.transform), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;

            var controller = boss.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var type = controller.GetType();
            type.GetField("patternOrder", Any).SetValue(controller, new[] { BossPatternKind.Radial, BossPatternKind.Shockwave });
            type.GetField("cooldownSeconds", Any).SetValue(controller, 0.2f);
            type.GetField("shockwaveTelegraphSeconds", Any).SetValue(controller, 0.3f);
            type.GetMethod("Awake", Any).Invoke(controller, null);

            var activated = new List<BossPatternKind>();
            type.GetEvent("PatternActivated").AddEventHandler(controller, (Action<BossPatternKind>)(k => activated.Add(k)));
            var played = new List<string>();
            var accepted = FindType("SoulShift.Player.SoulSfx").GetEvent("Accepted");
            Action<string> record = id => played.Add(id);
            accepted.AddEventHandler(null, record);
            try
            {
                boss.AddComponent(FindType("SoulShift.Player.SoulEnemySfx"));
                var end = Time.realtimeSinceStartup + 15f;
                // 실행 시간 0초 패턴은 Phase=Active가 한 프레임도 보이지 않는다. 실행 시작 이벤트로만 소리가 나야 한다.
                while (activated.Count < 2)
                {
                    if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: 방사형·충격파 실행");
                    yield return null;
                }
                ((Behaviour)controller).enabled = false;
            }
            finally { accepted.RemoveEventHandler(null, record); }

            Assert.That(activated, Is.EqualTo(new[] { BossPatternKind.Radial, BossPatternKind.Shockwave }));
            Assert.That(played.Count(id => id == "boss.warning"), Is.GreaterThanOrEqualTo(1), string.Join(",", played));
            Assert.That(played.Count(id => id == "boss.radial"), Is.EqualTo(1), string.Join(",", played));
            Assert.That(played.Count(id => id == "boss.shockwave"), Is.EqualTo(1), string.Join(",", played));
        }
    }
}
#endif
