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
    /// #293 기본 공격 배율 연결 지점. 실제 Player 프리팹·실제 적 프리팹으로 기본 공격 4종(근접 Slash, 범위 Heavy, 표창, 투사체)이
    /// modifier가 없으면 이전과 같은 피해, 가짜 modifier가 있으면 그 배율만큼 곱한 피해를 내는지 확인한다.
    /// 컨트롤러·발사기·GameFlow는 Assembly-CSharp라 리플렉션으로 쓴다.
    /// </summary>
    public sealed class PlayerAttackModifierPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string BodyRoot = "Assets/_Project/Data/Enemies/";
        private static readonly Vector2 Origin = new Vector2(900f, 900f);

        private readonly List<Object> created = new List<Object>();
        private GameObject player;
        private Component state;
        private Component controller;
        private Component launcher;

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
            var flowObject = new GameObject("ModifierFlow");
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

            controller = player.GetComponent(T("SoulShift.Integration.PlayerAutoAttackController")) ?? player.AddComponent(T("SoulShift.Integration.PlayerAutoAttackController"));
            launcher = player.GetComponent(T("SoulShift.Integration.PlayerProjectileLauncher")) ?? player.AddComponent(T("SoulShift.Integration.PlayerProjectileLauncher"));
            controller.GetType().GetField("projectileLauncher", Any).SetValue(controller, launcher);
            // 수동 TryAttack·Step만 쓴다(Update가 또 공격하면 횟수를 셀 수 없다).
            ((Behaviour)controller).enabled = false;
            ((Behaviour)launcher).enabled = true;
            // OnEnable을 건너뛰었으므로 한 번 꺼졌다 켜진 상태와 같게 한다.
            ((Behaviour)controller).enabled = true;
            ((Behaviour)controller).enabled = false;
        }

        private static ScriptableObject LoadBody(string body) => AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyRoot + body + ".asset");

        private static float BaseDamage(string body) => (float)LoadBody(body).GetType().GetProperty("AttackDamage").GetValue(LoadBody(body));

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

        /// <summary>쿨다운을 건너뛰고 새 적 1명에게 기본 공격을 한 번 해서 준 피해를 돌려준다.</summary>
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

        // 근접 Slash(기사=Warrior), 범위 Heavy(골렘), 표창(암살자, 영혼 상한 10 적용 후 곱), 투사체(마법사)
        private static readonly string[] Bodies = { "Body_Warrior", "Body_Golem", "Body_Assassin", "Body_Mage" };

        private static float ExpectedBase(Func<string, float> baseDamage, string body) =>
            body == "Body_Assassin" ? Mathf.Min(baseDamage(body), 10f) : baseDamage(body);

        [UnityTest]
        public IEnumerator NoModifier_AllFourAttacks_DealUnchangedDamage()
        {
            foreach (var body in Bodies)
            {
                Build(body);
                yield return null;
                Assert.AreEqual(ExpectedBase(BaseDamage, body), DealtByOneAttack(), 0.001f, body + " modifier 없음 = 기존 피해");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator Modifier1_5_AllFourAttacks_Deal1_5x()
        {
            foreach (var body in Bodies)
            {
                Build(body);
                AddModifier(1.5f);
                yield return null;
                Assert.AreEqual(ExpectedBase(BaseDamage, body) * 1.5f, DealtByOneAttack(), 0.001f, body + " 1.5배");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator InvalidMultiplier_TreatedAsOne()
        {
            Build("Body_Warrior");
            var modifier = AddModifier(0f);
            yield return null;
            float expected = BaseDamage("Body_Warrior");
            Assert.AreEqual(expected, DealtByOneAttack(), 0.001f, "0");
            modifier.multiplier = -3f;
            Assert.AreEqual(expected, DealtByOneAttack(), 0.001f, "음수");
            modifier.multiplier = float.NaN;
            Assert.AreEqual(expected, DealtByOneAttack(), 0.001f, "NaN");
        }

        [UnityTest]
        public IEnumerator ChangingMultiplier_AppliesFromNextAttack()
        {
            Build("Body_Warrior");
            var modifier = AddModifier(1f);
            yield return null;
            float baseDamage = BaseDamage("Body_Warrior");
            Assert.AreEqual(baseDamage, DealtByOneAttack(), 0.001f);
            modifier.multiplier = 2f;
            Assert.AreEqual(baseDamage * 2f, DealtByOneAttack(), 0.001f, "다음 공격부터 2배");
            modifier.multiplier = 1f;
            Assert.AreEqual(baseDamage, DealtByOneAttack(), 0.001f, "다시 1배");
        }

        [UnityTest]
        public IEnumerator RemovedModifier_AndBodySwitch_LeaveNoStaleMultiplier()
        {
            Build("Body_Warrior");
            var modifier = AddModifier(1.5f);
            yield return null;
            Assert.AreEqual(BaseDamage("Body_Warrior") * 1.5f, DealtByOneAttack(), 0.001f);

            // modifier 컴포넌트가 사라지면(재시작 등) 이전 배율이 남지 않는다.
            Object.DestroyImmediate(modifier);
            Assert.AreEqual(BaseDamage("Body_Warrior"), DealtByOneAttack(), 0.001f, "modifier 제거 후 기존 피해");

            // 육체를 바꾼 뒤 modifier가 없으면 새 육체의 기존 피해다.
            Assert.IsTrue((bool)state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { LoadBody("Body_Golem") }));
            Assert.AreEqual(BaseDamage("Body_Golem"), DealtByOneAttack(), 0.001f, "육체 전환 후 기존 피해");

            // 새로 만든 Player(재시작)는 이전 Player의 배율을 이어받지 않는다.
            TearDown();
            Build("Body_Warrior");
            yield return null;
            Assert.AreEqual(BaseDamage("Body_Warrior"), DealtByOneAttack(), 0.001f, "재시작 후 기존 피해");
        }
    }
}
#endif
