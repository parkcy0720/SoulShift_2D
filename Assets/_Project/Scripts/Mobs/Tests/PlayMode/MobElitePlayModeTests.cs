#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Mobs.Tests
{
    /// <summary>엘리트 잡몹(#629): 크기 1.5배·체력 5배·공격력 3배(#677)가 실제 Mob_ShadowA 프리팹에 한 번만 적용되는지 본다.</summary>
    public sealed class MobElitePlayModeTests
    {
        private const string MobPrefab = "Assets/_Project/Prefabs/Enemies/Mob_ShadowA.prefab";
        private static readonly Type EliteType = Type.GetType("SoulShift.Mobs.MobElite, Assembly-CSharp", true);
        private static readonly Type LifecycleType = Type.GetType("SoulShift.Enemies.EnemyLifecycle2D, SoulShift.Enemies", true);
        private GameObject mob;

        [TearDown]
        public void TearDown()
        {
            if (mob != null) Object.DestroyImmediate(mob);
        }

        private GameObject Spawn()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefab);
            Assert.IsNotNull(prefab, MobPrefab);
            return Object.Instantiate(prefab, new Vector3(50f, 50f, 0f), Quaternion.identity);
        }

        private static object Prop(object target, string name) => target.GetType().GetProperty(name).GetValue(target);

        [UnityTest]
        public IEnumerator MakeElite_AppliesSizeHealthAndDamageOnce()
        {
            mob = Spawn();
            yield return null;
            var lifecycle = mob.GetComponent(LifecycleType);
            var health = Prop(lifecycle, "Health");
            var baseMax = (float)Prop(health, "MaxHealth");
            var baseScale = mob.transform.localScale;

            var ok = (bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob });
            Assert.IsTrue(ok);
            Assert.AreEqual(baseMax * 5f, (float)Prop(health, "MaxHealth"), 0.001f);
            Assert.AreEqual(3f, (float)Prop(lifecycle, "DamageMultiplier"), 0.001f);
            Assert.AreEqual(baseScale.x * 1.5f, mob.transform.localScale.x, 0.001f);

            // 두 번 불러도 누적되지 않는다.
            Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Assert.AreEqual(baseMax * 5f, (float)Prop(health, "MaxHealth"), 0.001f);
            Assert.AreEqual(baseScale.x * 1.5f, mob.transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator MakeElite_KeepsSpawnDifficultyAndDoesNotStackOnRecall()
        {
            // 리뷰(#646 P2): 생성 직후 SpawnDirector가 적용한 난이도 배율이 엘리트 전환으로 사라졌다.
            mob = Spawn();
            yield return null;
            var lifecycle = mob.GetComponent(LifecycleType);
            var health = Prop(lifecycle, "Health");
            var baseMax = (float)Prop(health, "MaxHealth");
            Assert.IsTrue((bool)LifecycleType.GetMethod("ApplyDifficulty").Invoke(lifecycle, new object[] { 2f, 1.2f }));
            Assert.AreEqual(baseMax * 2f, (float)Prop(health, "MaxHealth"), 0.001f, "시험 전제: 난이도 체력 ×2");

            Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Assert.AreEqual(baseMax * 10f, (float)Prop(health, "MaxHealth"), 0.001f, "체력 2 × 5 = 10");
            Assert.AreEqual(3.6f, (float)Prop(lifecycle, "DamageMultiplier"), 0.001f, "공격력 1.2 × 3 = 3.6");

            Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Assert.AreEqual(baseMax * 10f, (float)Prop(health, "MaxHealth"), 0.001f, "다시 불러도 누적되지 않는다");
            Assert.AreEqual(3.6f, (float)Prop(lifecycle, "DamageMultiplier"), 0.001f);
        }

        [UnityTest]
        public IEnumerator MakeElite_NullOrDeadMob_ReturnsFalseWithoutScaling()
        {
            Assert.IsFalse((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { null }));
            mob = Spawn();
            yield return null;
            var health = Prop(mob.GetComponent(LifecycleType), "Health");
            var tryDamage = health.GetType().GetMethod("TryTakeDamage");
            var scale = mob.transform.localScale;
            var damageType = Type.GetType("SoulShift.Combat.DamageInfo, SoulShift.Combat", true);
            var info = Activator.CreateInstance(damageType, 99999f, (GameObject)null);
            tryDamage.Invoke(health, new[] { info });
            if (mob == null) yield break; // 시체 없이 바로 사라지면 더 볼 것이 없다.
            Assert.IsFalse((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Assert.AreEqual(scale, mob.transform.localScale);
        }

        private const string WarriorPrefab = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";
        private static readonly Type AdapterType = Type.GetType("SoulShift.Integration.EnemyPossessableCorpseAdapter, Assembly-CSharp", true);
        private static readonly Type SkillSourceType = Type.GetType("SoulShift.Integration.EnemyStatusAwareSkillSource, Assembly-CSharp", true);

        private GameObject SpawnWarrior()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WarriorPrefab);
            Assert.IsNotNull(prefab, WarriorPrefab);
            return Object.Instantiate(prefab, new Vector3(50f, 50f, 0f), Quaternion.identity);
        }

        private static void Kill(GameObject enemy)
        {
            var health = Prop(enemy.GetComponent(LifecycleType), "Health");
            var damageType = Type.GetType("SoulShift.Combat.DamageInfo, SoulShift.Combat", true);
            var info = Activator.CreateInstance(damageType, 999999f, (GameObject)null);
            health.GetType().GetMethod("TryTakeDamage").Invoke(health, new[] { info });
        }

        [UnityTest]
        public IEnumerator EliteEnemy_LeavesNoCorpse_RaisesEliteDied_NormalKeepsCorpse()
        {
            // 엘리트는 시체 없이 사라지고 위치·종류가 이벤트로 전달된다. 일반 적은 기존대로 시체가 남는다(#677).
            mob = SpawnWarrior();
            yield return null;
            var normal = SpawnWarrior();
            yield return null;
            try
            {
                Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
                var eliteGo = mob;
                var pos = mob.transform.position;
                var received = new System.Collections.Generic.List<(string, Vector3)>();
                var evt = EliteType.GetEvent("EliteDied");
                Action<string, Vector3> relay = (id, p) => received.Add((id, p));
                var handler = Delegate.CreateDelegate(evt.EventHandlerType, relay.Target, relay.Method);
                evt.AddEventHandler(null, handler);
                try
                {
                    Kill(mob);
                    Kill(normal);
                }
                finally { evt.RemoveEventHandler(null, handler); }

                Assert.AreEqual(1, received.Count, "엘리트 사망 이벤트 1회");
                Assert.AreEqual(pos, received[0].Item2);
                Assert.IsFalse(string.IsNullOrEmpty(received[0].Item1), "종류 전달");
                yield return null;
                Assert.IsTrue(eliteGo == null, "엘리트는 시체 없이 제거된다");
                mob = null;
                Assert.IsFalse(normal == null, "일반 적은 시체로 남는다");
                Assert.IsTrue((bool)Prop(normal.GetComponent(AdapterType), "IsPossessable"), "일반 적 시체는 빙의 가능");
            }
            finally
            {
                if (normal != null) Object.DestroyImmediate(normal);
            }
        }

        [UnityTest]
        public IEnumerator EliteEnemy_SkillCooldownIsFixedAndOutlineToggles()
        {
            mob = SpawnWarrior();
            yield return null;
            var source = mob.GetComponentInChildren(SkillSourceType, true);
            Assert.IsNotNull(source);
            Assert.AreEqual(0f, (float)Prop(source, "EnemyCooldownSecondsOverride"), "일반 적은 고정 쿨타임이 없다");
            var renderer = mob.GetComponentInChildren<SpriteRenderer>(true);
            var baseColor = renderer.color;

            Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Assert.AreEqual(2.5f, (float)Prop(source, "EnemyCooldownSecondsOverride"), 0.001f);
            Assert.AreNotEqual(baseColor, renderer.color, "임시 빨간 틴트가 켜진다");

            var elite = mob.GetComponent(EliteType);
            EliteType.GetMethod("SetOutline").Invoke(elite, new object[] { false });
            Assert.AreEqual(baseColor, renderer.color, "외곽선을 끄면 원래 색");
        }
    }
}
#endif
