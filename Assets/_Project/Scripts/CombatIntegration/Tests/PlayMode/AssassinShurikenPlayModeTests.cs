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
    /// 플레이어 육체 암살자 기본 공격이 "가장 가까운 적에게 표창 던지기"(#260)로 바뀌었는지 실제 Player 프리팹·실제 적 프리팹으로 확인한다.
    /// 컨트롤러·발사기·GameFlow는 Assembly-CSharp라 리플렉션으로 쓴다. 발사기 없는 씬의 기존 찌르기(#48)와 다른 육체 3종의 불변도 확인한다.
    /// </summary>
    public sealed class AssassinShurikenPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string BodyRoot = "Assets/_Project/Data/Enemies/";
        private static readonly Vector2 Origin = new Vector2(700f, 700f);

        private readonly List<Object> created = new List<Object>();
        private Component flow;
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

        private void Build(string body, bool withLauncher = true, ScriptableObject customBody = null)
        {
            var flowObject = new GameObject("ShurikenFlow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(T("SoulShift.Core.GameFlow"));
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);

            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"), Origin, Quaternion.identity);
            created.Add(player);
            var movement = player.GetComponents<Behaviour>().FirstOrDefault(c => c.GetType().Name == "PlayerMovement");
            if (movement != null) movement.enabled = false;
            // 영혼 자동 공격은 끄고(육체 공격만 본다), 컨트롤러는 수동 TryAttack으로만 쓴다.
            foreach (var b in player.GetComponents<Behaviour>())
            {
                if (b.GetType().Name == "SoulAutoAttack") b.enabled = false;
            }

            state = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            var bodyAsset = customBody != null ? customBody : AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyRoot + body + ".asset");
            Assert.IsTrue((bool)state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { bodyAsset }));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);

            controller = player.GetComponent(T("SoulShift.Integration.PlayerAutoAttackController")) ?? player.AddComponent(T("SoulShift.Integration.PlayerAutoAttackController"));
            if (withLauncher)
            {
                launcher = player.GetComponent(T("SoulShift.Integration.PlayerProjectileLauncher")) ?? player.AddComponent(T("SoulShift.Integration.PlayerProjectileLauncher"));
                controller.GetType().GetField("projectileLauncher", Any).SetValue(controller, launcher);
            }

            // Update가 TryAttack을 또 부르면 쿨다운·발사 횟수를 정확히 셀 수 없으므로 수동 호출만 쓴다. 발사기도 Step으로 직접 진행한다.
            ((Behaviour)controller).enabled = false;
            if (launcher != null) ((Behaviour)launcher).enabled = true;
        }

        private ScriptableObject CustomAssassin(float damage, float range = 1.5f)
        {
            var body = ScriptableObject.CreateInstance(T("SoulShift.Player.BodyDefinition"));
            created.Add(body);
            var so = new SerializedObject(body);
            so.FindProperty("id").stringValue = "assassin-test";
            so.FindProperty("maxHp").floatValue = 120f;
            so.FindProperty("moveSpeed").floatValue = 6f;
            so.FindProperty("basicAttackKind").intValue = 3; // Stab(암살자)
            so.FindProperty("attackDamage").floatValue = damage;
            so.FindProperty("attackSpeed").floatValue = 10f;
            so.FindProperty("attackIntervalBase").floatValue = 10f;
            so.FindProperty("attackRange").floatValue = range;
            so.FindProperty("attackArcDegrees").floatValue = 30f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return body;
        }

        private GameObject Enemy(Vector2 offset)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"), Origin + offset, Quaternion.identity);
            created.Add(go);
            go.GetComponent<EnemyLifecycle2D>().Brain.enabled = false;
            go.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
            Physics2D.SyncTransforms();
            return go;
        }

        private static float Hp(GameObject enemy) => enemy.GetComponent<EnemyHealth>().CurrentHealth;

        private bool TryAttack()
        {
            var method = controller.GetType().GetMethod("TryAttack");
            return (bool)method.Invoke(controller, null);
        }

        private int ActiveCount => (int)launcher.GetType().GetProperty("ActiveCount").GetValue(launcher);
        private void Step(float dt) => launcher.GetType().GetMethod("Step").Invoke(launcher, new object[] { dt });
        private void FlyUntilGone(int maxSteps = 200) { for (int i = 0; i < maxSteps && ActiveCount > 0; i++) Step(0.02f); }

        private float ReadSoulAutoAttackDamage()
        {
            var soul = player.GetComponents<Component>().First(c => c.GetType().Name == "SoulAutoAttack");
            return (float)soul.GetType().GetField("damage", Any).GetValue(soul);
        }

        // ---- 가장 가까운 적에게 표창 ----

        [UnityTest]
        public IEnumerator ShurikenVisual_Spins_AndDoesNotLeakIntoReusedMageProjectile()
        {
            Build("Body_Assassin");
            Enemy(Vector2.right);
            var mageSprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath("c6ef44d293a8a4646aabc28ed75bae2f"));
            Assert.IsNotNull(mageSprite);
            launcher.GetType().GetField("projectileSprite", Any).SetValue(launcher, mageSprite);
            yield return null;

            Assert.IsTrue(TryAttack());
            var pool = (Transform)launcher.GetType().GetField("poolRoot", Any).GetValue(launcher);
            var renderer = pool.GetChild(0).GetComponent<SpriteRenderer>();
            Assert.AreEqual("Assassin_Shuriken", renderer.sprite.name);
            Assert.AreEqual(Color.white, renderer.color);
            Assert.AreEqual(0.8f, renderer.bounds.size.x, 0.001f);
            Step(0.01f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, renderer.transform.localRotation), 1f);
            FlyUntilGone();

            Assert.IsTrue((bool)state.GetType().GetMethod("EnterBody").Invoke(state, new object[]
            {
                AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyRoot + "Body_Mage.asset")
            }));
            Enemy(Vector2.up);
            yield return new WaitForSeconds(1.1f);
            Assert.IsTrue(TryAttack());
            Assert.AreEqual(1, pool.childCount);
            Assert.AreSame(mageSprite, renderer.sprite);
            Assert.AreEqual(Quaternion.identity, renderer.transform.localRotation);
            Assert.AreEqual(0.25f, renderer.bounds.size.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator Throws_AtNearestEnemy_HitsOnce_AndDisappears()
        {
            Build("Body_Assassin");
            var nearest = Enemy(new Vector2(1.0f, 0f));
            var middle = Enemy(new Vector2(0f, 1.3f));
            var far = Enemy(new Vector2(-1.45f, 0f));
            float n0 = Hp(nearest), m0 = Hp(middle), f0 = Hp(far);
            yield return null;

            Assert.IsTrue(TryAttack(), "가장 가까운 적을 향해 던진다");
            Assert.AreEqual(1, ActiveCount, "표창 1발");
            Assert.AreEqual(n0, Hp(nearest), "던진 순간에는 아직 피해가 없다(투사체)");
            FlyUntilGone();

            Assert.AreEqual(0, ActiveCount, "명중 후 소멸한다");
            Assert.Less(Hp(nearest), n0, "가장 가까운 적이 맞는다");
            Assert.AreEqual(m0, Hp(middle), "다른 적은 맞지 않는다");
            Assert.AreEqual(f0, Hp(far));
        }

        [UnityTest]
        public IEnumerator Damage_IsAtMostSoulBasicAttack_AndEqualsMinOfBodyAndSoul()
        {
            Build("Body_Assassin");
            var enemy = Enemy(new Vector2(1.0f, 0f));
            yield return null;
            var soul = ReadSoulAutoAttackDamage();
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>(BodyRoot + "Body_Assassin.asset");
            var bodyDamage = (float)body.GetType().GetProperty("AttackDamage").GetValue(body);
            float before = Hp(enemy);
            Assert.IsTrue(TryAttack());
            FlyUntilGone();

            var dealt = before - Hp(enemy);
            Debug.Log($"[Shuriken] 암살자 기본 공격 피해={bodyDamage} 영혼 기본 공격 피해={soul} 표창 피해={dealt}");
            Assert.LessOrEqual(dealt, soul + 0.001f, "표창 피해는 영혼 기본 공격 피해 이하");
            Assert.AreEqual(Mathf.Min(bodyDamage, soul), dealt, 0.001f);
        }

        [UnityTest]
        public IEnumerator Damage_IsCappedAtSoulValue_WhenBodyDamageIsHigher()
        {
            Build("", customBody: CustomAssassin(30f));
            var enemy = Enemy(new Vector2(1.0f, 0f));
            yield return null;
            float before = Hp(enemy);
            Assert.IsTrue(TryAttack());
            FlyUntilGone();
            Assert.AreEqual(ReadSoulAutoAttackDamage(), before - Hp(enemy), 0.001f, "기존 피해 30이어도 영혼 기본 공격 피해로 내려간다");
        }

        [UnityTest]
        public IEnumerator Damage_KeepsLowerBodyValue_WhenBodyDamageIsLower()
        {
            Build("", customBody: CustomAssassin(6f));
            var enemy = Enemy(new Vector2(1.0f, 0f));
            yield return null;
            float before = Hp(enemy);
            Assert.IsTrue(TryAttack());
            FlyUntilGone();
            Assert.AreEqual(6f, before - Hp(enemy), 0.001f, "기존이 더 낮으면 기존 값 유지");
        }

        [UnityTest]
        public IEnumerator Range_AndCooldown_AreKept()
        {
            Build("Body_Assassin");
            var outside = Enemy(new Vector2(5.8f, 0f)); // 사거리 5 밖(#622)
            yield return null;
            Assert.IsFalse(TryAttack(), "사거리 밖에서는 던지지 않는다");
            Assert.AreEqual(0, ActiveCount);
            Object.DestroyImmediate(outside);

            // 경계: 사거리 5 바로 안쪽(4.9)은 던진다. 사거리 밖 5.8과 판정 거리(사거리+적 반경)로 구분된다.
            var edge = Enemy(new Vector2(4.9f, 0f));
            yield return null;
            Assert.IsTrue(TryAttack(), "사거리 끝 안쪽(4.9)에서는 던진다");
            FlyUntilGone();
            Object.DestroyImmediate(edge);
            yield return new WaitForSeconds(1.1f);

            var inside = Enemy(new Vector2(1.2f, 0f));
            yield return null;
            Assert.IsTrue(TryAttack());
            Assert.IsFalse(TryAttack(), "쿨다운(1초) 안에는 다시 던지지 않는다");
            Assert.AreEqual(1, ActiveCount);
            FlyUntilGone();
            float hp = Hp(inside);
            yield return new WaitForSeconds(1.1f);
            Assert.IsTrue(TryAttack(), "쿨다운이 끝나면 다시 던진다");
            FlyUntilGone();
            Assert.Less(Hp(inside), hp);
        }

        [UnityTest]
        public IEnumerator HitsOnlyOneEnemy_NoPierce_EvenWhenAnotherIsBehind()
        {
            Build("Body_Assassin");
            Enemy(new Vector2(1.0f, 0f));
            var behind = Enemy(new Vector2(1.4f, 0f)); // 같은 직선 뒤쪽
            float b0 = Hp(behind);
            yield return null;
            Assert.IsTrue(TryAttack());
            FlyUntilGone();
            Assert.AreEqual(0, ActiveCount);
            Assert.AreEqual(b0, Hp(behind), "관통하지 않는다");
        }

        [UnityTest]
        public IEnumerator Missed_ExpiresAfterLifetime()
        {
            Build("Body_Assassin");
            var enemy = Enemy(new Vector2(1.0f, 0f));
            yield return null;
            Assert.IsTrue(TryAttack());
            Object.DestroyImmediate(enemy); // 맞히기 전에 사라짐
            Physics2D.SyncTransforms();
            for (int i = 0; i < 40; i++) Step(0.05f);
            Assert.AreEqual(0, ActiveCount, "수명(1초) 안에 맞히지 못하면 소멸한다");
        }

        // ---- 규칙: 영혼·일시정지·새 런 ----

        [UnityTest]
        public IEnumerator Soul_DoesNotThrow()
        {
            Build("Body_Assassin");
            Enemy(new Vector2(1.0f, 0f));
            state.GetType().GetMethod("ResetForNewRun").Invoke(state, null); // 영혼
            yield return null;
            Assert.IsFalse(TryAttack());
            Assert.AreEqual(0, ActiveCount);
        }

        [UnityTest]
        public IEnumerator Pause_DoesNotThrow_FreezesFlyingShuriken_ResumeContinues()
        {
            Build("Body_Assassin");
            var enemy = Enemy(new Vector2(1.4f, 0f));
            float before = Hp(enemy);
            yield return null;
            Assert.IsTrue(TryAttack());
            ((Behaviour)launcher).enabled = true;
            flow.GetType().GetMethod("Pause", Type.EmptyTypes).Invoke(flow, null);
            Assert.IsFalse(TryAttack(), "일시정지에서는 던지지 않는다");
            var get = launcher.GetType().GetMethod("GetActivePosition");
            var pos = (Vector2)get.Invoke(launcher, new object[] { 0 });
            yield return new WaitForSecondsRealtime(0.3f);
            var pos2 = (Vector2)get.Invoke(launcher, new object[] { 0 });
            Assert.AreEqual(pos, pos2, "일시정지 중 표창이 멈춘다");
            Assert.AreEqual(before, Hp(enemy));
            flow.GetType().GetMethod("Resume", Type.EmptyTypes).Invoke(flow, null);
            yield return null;
            FlyUntilGone();
            Assert.Less(Hp(enemy), before, "재개하면 계속 날아가 맞힌다");
        }

        [UnityTest]
        public IEnumerator NewRun_ClearsFlyingShuriken()
        {
            Build("Body_Assassin");
            Enemy(new Vector2(1.4f, 0f));
            yield return null;
            Assert.IsTrue(TryAttack());
            Assert.AreEqual(1, ActiveCount);
            flow.GetType().GetMethod("GameOver").Invoke(flow, null);
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);
            Assert.AreEqual(0, ActiveCount, "새 런에서 날아가던 표창을 정리한다");
        }

        [UnityTest]
        public IEnumerator NoLauncherScene_FallsBackToOldStab()
        {
            Build("Body_Assassin", withLauncher: false);
            var enemy = Enemy(new Vector2(1.0f, 0f));
            float before = Hp(enemy);
            yield return null;
            Assert.IsTrue(TryAttack(), "발사기가 없는 씬에서는 기존 찌르기로 즉시 맞힌다(#48 진단용 유지)");
            Assert.Less(Hp(enemy), before);
        }

        // ---- 다른 육체 불변 ----

        [UnityTest]
        public IEnumerator Knight_StillMeleeCone_NoProjectile()
        {
            Build("Body_Warrior");
            var enemy = Enemy(new Vector2(0f, -1.0f));
            float before = Hp(enemy);
            yield return null;
            Assert.IsTrue(TryAttack());
            Assert.AreEqual(0, ActiveCount, "기사는 투사체를 쓰지 않는다");
            Assert.Less(Hp(enemy), before, "기사는 즉시 부채꼴 피해");
        }

        [UnityTest]
        public IEnumerator Knight_HitsAllEnemiesWithinRadius_FacesNearest()
        {
            Build("Body_Warrior");
            var nearBehind = Enemy(new Vector2(0f, 1.5f)); // 뒤쪽이어도 가장 가까우면 기준 대상(#622)
            var farFront = Enemy(new Vector2(0f, -3.0f));
            var outside = Enemy(new Vector2(0f, -4.5f)); // 반경 3.5 밖
            float n0 = Hp(nearBehind), f0 = Hp(farFront), o0 = Hp(outside);
            yield return null;
            Assert.IsTrue(TryAttack(), "반경 3.5 안에 적이 있으면 친다");
            Assert.Less(Hp(nearBehind), n0, "가장 가까운 적은 방향과 무관하게 맞는다");
            Assert.Less(Hp(farFront), f0, "반경 안의 다른 적도 같이 맞는다");
            Assert.AreEqual(o0, Hp(outside), "반경 밖 적은 맞지 않는다");
        }

        [UnityTest]
        public IEnumerator Golem_HitsAllEnemiesWithinRadius()
        {
            Build("Body_Golem");
            var near = Enemy(new Vector2(0f, 1.0f));
            var far = Enemy(new Vector2(0f, -1.6f));
            var outside = Enemy(new Vector2(0f, -4.0f)); // 반경 3.5 밖
            float n0 = Hp(near), f0 = Hp(far), o0 = Hp(outside);
            yield return null;
            Assert.IsTrue(TryAttack());
            Assert.Less(Hp(near), n0, "가장 가까운 적은 맞는다");
            Assert.Less(Hp(far), f0, "반경 안의 다른 적도 같이 맞는다");
            Assert.AreEqual(o0, Hp(outside), "반경 밖 적은 맞지 않는다");
        }

        [UnityTest]
        public IEnumerator Golem_StillCircleArea_NoProjectile()
        {
            Build("Body_Golem");
            var a = Enemy(new Vector2(0.6f, -1.0f));
            var b = Enemy(new Vector2(-1.5f, -2.0f));
            float a0 = Hp(a), b0 = Hp(b);
            yield return null;
            Assert.IsTrue(TryAttack());
            Assert.AreEqual(0, ActiveCount, "골렘은 투사체를 쓰지 않는다");
            Assert.Less(Hp(a), a0, "가장 가까운 적은 즉시 피해");
            Assert.Less(Hp(b), b0, "#622: 반경 안의 다른 적도 같이 맞는다");
        }

        [UnityTest]
        public IEnumerator Projectile_WithMaxDistance_VanishesAtRange_ButUnlimitedFliesOn()
        {
            Build("Body_Mage");
            var launch = launcher.GetType().GetMethod("Launch", new[] { typeof(Vector2), typeof(Vector2), typeof(DamageInfo), typeof(float) });
            var damage = new DamageInfo(1f, player);
            Assert.IsTrue((bool)launch.Invoke(launcher, new object[] { Origin + new Vector2(0f, 30f), Vector2.right, damage, 2f }));
            Assert.IsTrue((bool)launch.Invoke(launcher, new object[] { Origin + new Vector2(0f, 31f), Vector2.right, damage, 0f }));
            Assert.AreEqual(2, ActiveCount);
            for (int i = 0; i < 20; i++) Step(0.02f);
            Assert.AreEqual(1, ActiveCount, "사거리 2를 다 날아간 투사체(0.25초)는 사라지고, 거리 제한 없는 투사체는 계속 난다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Mage_StillRandomProjectile_NoInstantDamage()
        {
            Build("Body_Mage");
            var enemy = Enemy(new Vector2(1.5f, 0f));
            float before = Hp(enemy);
            yield return null;
            Assert.IsTrue(TryAttack());
            Assert.AreEqual(1, ActiveCount, "마법사는 투사체 1발");
            Assert.AreEqual(before, Hp(enemy), "던진 순간에는 피해가 없다");
        }
    }
}
#endif
