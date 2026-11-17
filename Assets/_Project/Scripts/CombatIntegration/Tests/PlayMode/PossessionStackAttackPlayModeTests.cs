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

namespace SoulShift.Combat.Tests
{
    /// <summary>
    /// #424 후속: 빙의 스택 공격력 배율이 기본 공격 4종(근접·범위·수리검·투사체) 피해에 곱해지는지 실제 Player·적 프리팹으로 확인한다.
    /// 스택 0이면 기존 피해와 같고, IPlayerAttackModifier(#293)와 함께 곱해지며, 수리검 상한 정책 2종이 동작해야 한다.
    /// 컨트롤러·스택은 Assembly-CSharp라 리플렉션으로 쓴다.
    /// </summary>
    public sealed class PossessionStackAttackPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string BodyRoot = "Assets/_Project/Data/Enemies/";
        private static readonly Vector2 Origin = new Vector2(900f, 900f);
        private static readonly string[] Bodies = { "Body_Warrior", "Body_Golem", "Body_Assassin", "Body_Mage" };

        private readonly List<Object> created = new List<Object>();
        private GameObject player;
        private Component state;
        private Component controller;
        private Component launcher;
        private Component stacks;

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        private static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);

        private void Build(string body)
        {
            var flowObject = new GameObject("StackAttackFlow");
            created.Add(flowObject);
            var flow = flowObject.AddComponent(T("SoulShift.Core.GameFlow"));
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);

            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"), Origin, Quaternion.identity);
            created.Add(player);
            var movement = player.GetComponents<Behaviour>().FirstOrDefault(c => c.GetType().Name == "PlayerMovement");
            if (movement != null) movement.enabled = false;
            foreach (var b in player.GetComponents<Behaviour>())
            {
                if (b.GetType().Name == "SoulAutoAttack") b.enabled = false;
            }

            state = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            Assert.IsTrue((bool)state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { LoadBody(body) }));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);

            stacks = player.GetComponent(T("SoulShift.Player.PossessionStacks")) ?? player.AddComponent(T("SoulShift.Player.PossessionStacks"));
            controller = player.GetComponent(T("SoulShift.Integration.PlayerAutoAttackController")) ?? player.AddComponent(T("SoulShift.Integration.PlayerAutoAttackController"));
            launcher = player.GetComponent(T("SoulShift.Integration.PlayerProjectileLauncher")) ?? player.AddComponent(T("SoulShift.Integration.PlayerProjectileLauncher"));
            controller.GetType().GetField("projectileLauncher", Any).SetValue(controller, launcher);
            ((Behaviour)controller).enabled = false;
            ((Behaviour)launcher).enabled = true;
            ((Behaviour)controller).enabled = true;
            ((Behaviour)controller).enabled = false;
        }

        private static ScriptableObject LoadBody(string body) => AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyRoot + body + ".asset");

        private static float BaseDamage(string body) => (float)LoadBody(body).GetType().GetProperty("AttackDamage").GetValue(LoadBody(body));

        /// <summary>해당 육체 종류에 빙의 스택을 count만큼 기록한다(상한 50).</summary>
        private void SetStacks(string body, int count)
        {
            var record = stacks.GetType().GetMethod("RecordPossession");
            for (int i = 0; i < count; i++) record.Invoke(stacks, new object[] { LoadBody(body) });
        }

        private void SetField(string name, object value)
        {
            var field = controller.GetType().GetField(name, Any);
            field.SetValue(controller, field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, value) : value);
        }

        private FakePlayerAttackModifier AddModifier(float multiplier)
        {
            var modifier = player.AddComponent<FakePlayerAttackModifier>();
            modifier.multiplier = multiplier;
            return modifier;
        }

        private GameObject Enemy()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"), Origin + Vector2.right, Quaternion.identity);
            created.Add(go);
            go.GetComponent<EnemyLifecycle2D>().Brain.enabled = false;
            go.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
            Physics2D.SyncTransforms();
            return go;
        }

        private int ActiveCount => (int)launcher.GetType().GetProperty("ActiveCount").GetValue(launcher);
        private void Step(float dt) => launcher.GetType().GetMethod("Step").Invoke(launcher, new object[] { dt });

        private float DealtByOneAttack()
        {
            controller.GetType().GetField("nextAttackAt", Any).SetValue(controller, 0f);
            var enemy = Enemy();
            Physics2D.SyncTransforms();
            float before = enemy.GetComponent<EnemyHealth>().CurrentHealth;
            Assert.IsTrue((bool)controller.GetType().GetMethod("TryAttack").Invoke(controller, null), "기본 공격이 나가야 한다");
            for (int i = 0; i < 200 && ActiveCount > 0; i++) Step(0.02f);
            float dealt = before - enemy.GetComponent<EnemyHealth>().CurrentHealth;
            created.Remove(enemy);
            Object.DestroyImmediate(enemy);
            return dealt;
        }

        // 기본 정책(상한 먼저): 수리검은 Min(기본, 10)에 배율을 곱한다.
        private static float CapBeforeBase(string body) => body == "Body_Assassin" ? Mathf.Min(BaseDamage(body), 10f) : BaseDamage(body);

        [UnityTest]
        public IEnumerator ZeroStacks_AllFourAttacks_DealUnchangedDamage()
        {
            foreach (var body in Bodies)
            {
                Build(body);
                yield return null;
                Assert.AreEqual(CapBeforeBase(body), DealtByOneAttack(), 0.001f, body + " 스택 0 = 기존 피해");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator Stacks10And50_AllFourAttacks_DealMultipliedDamage()
        {
            foreach (var body in Bodies)
            {
                Build(body);
                yield return null;
                SetStacks(body, 9);
                Assert.AreEqual(CapBeforeBase(body), DealtByOneAttack(), 0.001f, body + " 9스택은 아직 1단계 전");
                SetStacks(body, 1);
                Assert.AreEqual(CapBeforeBase(body) * 1.05f, DealtByOneAttack(), 0.001f, body + " 10스택 1.05배");
                SetStacks(body, 40);
                Assert.AreEqual(CapBeforeBase(body) * 1.25f, DealtByOneAttack(), 0.001f, body + " 50스택 1.25배");
                SetStacks(body, 10);
                Assert.AreEqual(CapBeforeBase(body) * 1.25f, DealtByOneAttack(), 0.001f, body + " 50스택 이후에도 1.25배");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator StacksOfAnotherBody_DoNotApply()
        {
            Build("Body_Warrior");
            yield return null;
            SetStacks("Body_Golem", 50);
            Assert.AreEqual(BaseDamage("Body_Warrior"), DealtByOneAttack(), 0.001f, "다른 육체 스택은 현재 육체에 적용되지 않는다");
        }

        [UnityTest]
        public IEnumerator StackAndAttackModifier_AreMultipliedTogether()
        {
            foreach (var body in Bodies)
            {
                Build(body);
                AddModifier(1.5f);
                yield return null;
                SetStacks(body, 50);
                Assert.AreEqual(CapBeforeBase(body) * 1.25f * 1.5f, DealtByOneAttack(), 0.002f, body + " 스택 1.25 × 포효 1.5");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator DisabledToggle_IgnoresStacks()
        {
            foreach (var body in Bodies)
            {
                Build(body);
                yield return null;
                SetStacks(body, 50);
                SetField("applyPossessionStackMultiplier", false);
                Assert.AreEqual(CapBeforeBase(body), DealtByOneAttack(), 0.001f, body + " 적용 끄면 기존 피해");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator ShurikenPolicy_CapBeforeExceedsLimit_CapAfterKeepsLimit()
        {
            Build("Body_Assassin");
            AddModifier(1.5f);
            yield return null;
            // 이 시험은 상한과 스택 배율의 순서 정책만 본다. 표창 상한이 영혼 피해(현재 20)를 따라 바뀌어도 기댓값이 흔들리지 않게 10으로 고정한다.
            SetField("shurikenDamageLimit", 10f);
            SetStacks("Body_Assassin", 50);

            // 기본(상한 먼저): 10 × 1.25 × 1.5
            Assert.AreEqual(10f * 1.25f * 1.5f, DealtByOneAttack(), 0.002f, "CapBeforeMultiplier");

            // 배율 먼저: Min(10 × 1.25, 10) = 10, modifier는 상한 뒤라 10 × 1.5
            SetField("shurikenStackPolicy", 1);
            Assert.AreEqual(10f * 1.5f, DealtByOneAttack(), 0.002f, "CapAfterMultiplier는 스택으로 상한을 넘지 않는다");
        }
    }
}
#endif
