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
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "EliteVanishFx") Object.DestroyImmediate(t.gameObject);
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
            var baseMaterial = renderer.sharedMaterial;

            Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Assert.AreEqual(2.5f, (float)Prop(source, "EnemyCooldownSecondsOverride"), 0.001f);
            Assert.AreEqual(baseColor, renderer.color, "원래 몸 색은 유지");
            Assert.AreEqual("SoulShift/2D/EliteOutline", renderer.sharedMaterial.shader.name);

            var elite = mob.GetComponent(EliteType);
            EliteType.GetMethod("SetOutline").Invoke(elite, new object[] { false });
            Assert.AreEqual(baseColor, renderer.color, "외곽선을 끄면 원래 색");
            Assert.AreEqual(baseMaterial, renderer.sharedMaterial, "원래 머티리얼 복원");
        }

        [UnityTest]
        public IEnumerator FourBodies_OutlinePreservesSpritesSortingAndRestoresMaterial()
        {
            foreach (var kind in new[] { "Warrior", "Mage", "Assassin", "Golem" })
            {
                mob = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Prefabs/Enemies/Enemy_" + kind + ".prefab"));
                yield return null;
                var renderer = mob.GetComponentInChildren<SpriteRenderer>();
                var material = renderer.sharedMaterial;
                var layer = renderer.sortingLayerID;
                var order = renderer.sortingOrder;
                Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }), kind);
                var elite = mob.GetComponent(EliteType);
                var animator = renderer.GetComponent<Animator>();
                foreach (var direction in new[] { "S", "SW", "W", "NW", "N", "NE", "E", "SE" })
                {
                    animator.Play("Walk_" + direction, 0, 0.5f);
                    animator.Update(0f);
                    var sprite = renderer.sprite;
                    elite.SendMessage("LateUpdate");
                    Assert.IsNotNull(sprite, kind + direction);
                    Assert.AreEqual(sprite, renderer.sprite);
                    Assert.AreEqual(layer, renderer.sortingLayerID);
                    Assert.AreEqual(order, renderer.sortingOrder);
                    Assert.AreEqual("SoulShift/2D/EliteOutline", renderer.sharedMaterial.shader.name);
                    var props = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(props);
                    var uv = props.GetVector("_EliteUVRect");
                    Assert.Greater(uv.z, uv.x);
                    Assert.Greater(uv.w, uv.y);
                }
                EliteType.GetMethod("SetOutline").Invoke(elite, new object[] { false });
                Assert.AreEqual(material, renderer.sharedMaterial, kind);
                Object.DestroyImmediate(mob);
                mob = null;
            }
        }

        [UnityTest]
        public IEnumerator EliteVanish_PlaysOncePausesAndExpires()
        {
            mob = SpawnWarrior();
            yield return null;
            Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
            Kill(mob);
            yield return null;
            var fx = GameObject.Find("EliteVanishFx");
            Assert.IsNotNull(fx);
            Assert.AreEqual(1, Array.FindAll(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None), t => t.name == "EliteVanishFx").Length);
            var renderer = fx.GetComponent<SpriteRenderer>();
            var frame = renderer.sprite;
            var oldTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return new WaitForSecondsRealtime(0.15f);
                Assert.IsTrue(fx != null);
                Assert.AreEqual(frame, renderer.sprite, "일시정지 중 프레임 유지");
                Time.timeScale = 1f;
                yield return new WaitForSeconds(0.5f);
                Assert.IsTrue(fx == null, "0.4초 뒤 자동 삭제");
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                if (fx != null) Object.DestroyImmediate(fx);
            }
        }

        [UnityTest]
        public IEnumerator EliteVanish_RestartRemovesEffectWhilePaused()
        {
            var flowType = Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var flowGo = new GameObject("EliteFxTestFlow");
            var oldTimeScale = Time.timeScale;
            try
            {
                var flow = flowGo.AddComponent(flowType);
                mob = SpawnWarrior();
                yield return null;
                Assert.IsTrue((bool)EliteType.GetMethod("MakeElite").Invoke(null, new object[] { mob }));
                Kill(mob);
                var fx = GameObject.Find("EliteVanishFx");
                Assert.IsNotNull(fx);
                Time.timeScale = 0f;
                Assert.IsTrue((bool)flowType.GetMethod("StartGame").Invoke(flow, null));
                yield return null;
                Assert.IsTrue(fx == null, "새 런 초기화 시 정지 중이던 소멸 FX도 삭제");
            }
            finally
            {
                Object.DestroyImmediate(flowGo);
                Time.timeScale = oldTimeScale;
            }
        }
    }
}
#endif
