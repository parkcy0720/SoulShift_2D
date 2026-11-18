#if UNITY_EDITOR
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

namespace SoulShift.ShopFreeze.Tests
{
    /// <summary>
    /// 상점 얼리기(#418) 실행기를 실제 적·보스 프리팹으로 확인한다(TC-43). 화면은 (-10..10, -5..5).
    /// EnemyStatusIndicator는 Assembly-CSharp에 있어 리플렉션으로 읽는다.
    /// </summary>
    public sealed class ShopFreezePlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private ShopFreezeEffect effect;
        private Transform target;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var cameraObject = new GameObject("FreezeTestCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var effectObject = new GameObject("FreezeEffect");
            created.Add(effectObject);
            effect = effectObject.AddComponent<ShopFreezeEffect>();

            target = new GameObject("DummyTarget") { transform = { position = new Vector3(0f, -4f, 0f) } }.transform;
            created.Add(target.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var instance in created)
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }

            created.Clear();
            EnemyProjectile2D.DestroyAll();
        }

        private EnemyLifecycle2D Spawn(string path, Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            Assert.That(prefab, Is.Not.Null, path);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            created.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target);
            return lifecycle;
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static IEnumerator Fixed(int count)
        {
            for (var i = 0; i < count; i++) yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator InView_Frozen_OutOfView_Untouched_AndBothKinds()
        {
            var inside = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(2f, 2f));
            var boss = Spawn(BossRoot + "Boss_Mid1", new Vector2(-4f, 1f));
            var outside = Spawn(EnemyRoot + "Enemy_Mage", new Vector2(30f, 0f));
            yield return null;

            Assert.That(effect.Cast(out var count), Is.True);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(inside.GetComponent<EnemyStatusEffects>().IsFrozen, Is.True);
            Assert.That(boss.GetComponent<EnemyStatusEffects>().IsFrozen, Is.True, "붕괴 시야와 무관하게 화면 안 보스 포함");
            Assert.That(outside.GetComponent<EnemyStatusEffects>().IsFrozen, Is.False);
            Assert.That(inside.GetComponent<EnemyStatusEffects>().FreezeRemaining, Is.EqualTo(5f).Within(0.2f));
        }

        [UnityTest]
        public IEnumerator Ally_Mob_IsNotFrozen()
        {
            var ally = Spawn(EnemyRoot + "Mob_ShadowA", new Vector2(1f, 1f));
            var enemy = Spawn(EnemyRoot + "Mob_ShadowA", new Vector2(-1f, 1f));
            yield return null;
            Assert.That(ally.GetComponent<EnemyStatusEffects>().ConvertToAlly(1, 30f), Is.True);

            effect.Cast();

            Assert.That(ally.GetComponent<EnemyStatusEffects>().IsFrozen, Is.False);
            Assert.That(enemy.GetComponent<EnemyStatusEffects>().IsFrozen, Is.True);
        }

        [UnityTest]
        public IEnumerator FrozenEnemy_StopsMoving_ThenResumesAfterRelease()
        {
            target.position = Vector3.zero;
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 4f));
            yield return Fixed(3);
            var moving = enemy.transform.position;
            yield return Fixed(10);
            Assert.That(Vector2.Distance(moving, enemy.transform.position), Is.GreaterThan(0.01f), "대조군: 얼리기 전에는 움직인다");

            effect.Cast();
            yield return Fixed(3);
            var frozenAt = enemy.transform.position;
            yield return Fixed(20);
            Assert.That(Vector2.Distance(frozenAt, enemy.transform.position), Is.LessThan(0.01f));

            enemy.GetComponent<EnemyStatusEffects>().ReleaseFreeze();
            yield return Fixed(20);
            Assert.That(Vector2.Distance(frozenAt, enemy.transform.position), Is.GreaterThan(0.01f), "풀리면 다시 움직인다");
        }

        [UnityTest]
        public IEnumerator FrozenBoss_StopsMoving()
        {
            var boss = Spawn(BossRoot + "Boss_Mid1", new Vector2(0f, 3f));
            yield return Fixed(3);
            var before = boss.transform.position;
            yield return Fixed(20);
            var movedBefore = Vector2.Distance(before, boss.transform.position);
            Assert.That(movedBefore, Is.GreaterThan(0.01f), "대조군: 얼리기 전에는 보스가 움직인다");
            effect.Cast();
            yield return Fixed(3);
            var frozenAt = boss.transform.position;
            yield return Fixed(30);

            Assert.That(boss.GetComponent<EnemyStatusEffects>().IsFrozen, Is.True);
            Assert.That(boss.GetComponent<EnemyStatusEffects>().ImmuneToStun, Is.True, "보스는 기절 면역이어도 얼는다");
            Assert.That(Vector2.Distance(frozenAt, boss.transform.position), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator Freeze_ExpiresAfterConfiguredSeconds()
        {
            Assert.That(effect.Configure(0.3f), Is.True);
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            yield return null;
            effect.Cast();
            var status = enemy.GetComponent<EnemyStatusEffects>();
            Assert.That(status.IsFrozen, Is.True);

            var deadline = Time.realtimeSinceStartup + 5f;
            while (status.IsFrozen && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.That(status.IsFrozen, Is.False);
        }

        [UnityTest]
        public IEnumerator Pause_TimeScaleZero_StopsFreezeCountdown()
        {
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            yield return null;
            effect.Cast();
            var status = enemy.GetComponent<EnemyStatusEffects>();
            yield return Frames(3);
            var before = status.FreezeRemaining;

            Time.timeScale = 0f;
            var start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 0.5f) yield return null;
            Assert.That(status.FreezeRemaining, Is.EqualTo(before).Within(0.001f), "정지 중에는 지속 시간이 줄지 않는다");

            Time.timeScale = 1f;
            yield return Frames(5);
            Assert.That(status.FreezeRemaining, Is.LessThan(before));
        }

        [UnityTest]
        public IEnumerator SlowAndFreeze_Together_ShowBlueFilterAndSlowMarker()
        {
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            yield return null;
            var status = enemy.GetComponent<EnemyStatusEffects>();
            var indicator = enemy.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "EnemyStatusIndicator");
            Assert.That(indicator, Is.Not.Null, "Enemy_Warrior에 표시 컴포넌트가 붙어 있다");
            var renderer = enemy.GetComponentInChildren<SpriteRenderer>();
            var original = renderer.color;

            Assert.That(status.ApplySlow(0.5f, 5f), Is.True);
            effect.Cast();
            yield return Frames(3);

            Assert.That(Get(indicator, "IsFreezeShown"), Is.True);
            Assert.That(Get(indicator, "IsSlowShown"), Is.True, "서리 둔화 표시와 파란 필터가 둘 다 보인다");
            // 파란 필터: 얼리기 머티리얼(Resources/FrozenSprite, #431)로 바뀌거나, 머티리얼을 못 쓰면 파란 색조가 곱해진다.
            var blueFilter = renderer.sharedMaterial != null && renderer.sharedMaterial.name == "FrozenSprite"
                || renderer.color.b / Mathf.Max(renderer.color.r, 0.001f) > 1.2f;
            Assert.That(blueFilter, Is.True, "파란 필터(얼리기 머티리얼 또는 파란 색조)");
            Assert.That(status.IsSlowed && status.IsFrozen, Is.True);

            status.ReleaseFreeze();
            yield return Frames(3);
            Assert.That(Get(indicator, "IsFreezeShown"), Is.False);
            Assert.That(Get(indicator, "IsSlowShown"), Is.True, "얼림만 풀리고 둔화 표시는 남는다");
            Assert.That(renderer.color, Is.EqualTo(original), "색조가 원래 색으로 돌아온다");
            Assert.That(renderer.sharedMaterial.name, Is.Not.EqualTo("FrozenSprite"), "얼리기 머티리얼도 원래대로 돌아온다");
        }

        [UnityTest]
        public IEnumerator FrostSlowSnowflake_IsNotTintedBlue_WhenFrozenAfterwards()
        {
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            yield return null;
            var status = enemy.GetComponent<EnemyStatusEffects>();
            var indicator = enemy.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusIndicator");

            Assert.That(status.ApplyFrostSlow(0.5f, 5f), Is.True);
            yield return Frames(3);
            Assert.That(Get(indicator, "IsSnowflakeShown"), Is.True);
            var flake = (GameObject)indicator.GetType().GetProperty("SnowflakeInstance", Any).GetValue(indicator);
            var flakeRenderers = flake.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(flakeRenderers, Is.Not.Empty);
            var before = flakeRenderers.Select(r => r.color).ToArray();

            effect.Cast();
            yield return Frames(3);

            Assert.That(Get(indicator, "IsFreezeShown"), Is.True);
            Assert.That(Get(indicator, "IsSnowflakeShown"), Is.True, "눈송이와 파란 필터가 둘 다 보인다");
            for (var i = 0; i < flakeRenderers.Length; i++)
                Assert.That(flakeRenderers[i].color, Is.EqualTo(before[i]).Using(new UnityEngine.TestTools.Utils.ColorEqualityComparer(0.01f)), "눈송이는 파란 색조를 받지 않는다");
        }

        [UnityTest]
        public IEnumerator RunReset_ClearAll_RemovesFreezeAndTint()
        {
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            yield return null;
            effect.Cast();
            var status = enemy.GetComponent<EnemyStatusEffects>();
            var indicator = enemy.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusIndicator");
            yield return Frames(2);
            Assert.That(Get(indicator, "IsFreezeShown"), Is.True);

            status.ClearAll(); // EnemyStatusEffectsRunResetBinding이 새 런에서 부르는 정리
            yield return Frames(2);

            Assert.That(status.IsFrozen, Is.False);
            Assert.That(Get(indicator, "IsFreezeShown"), Is.False);
        }

        // #452 선제 점검: 실제 새 런 이벤트(GameOver→StartGame)로 적·보스의 얼림·색조·남은 시간이 모두 정리된다.
        [UnityTest]
        public IEnumerator RealNewRunEvent_ClearsFreezeTintAndRemaining_ForEnemyAndBoss()
        {
            var gameFlowType = System.Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var flowObject = new GameObject("FreezeReset Flow");
            created.Add(flowObject);
            var flow = flowObject.AddComponent(gameFlowType);
            Assert.That((bool)gameFlowType.GetMethod("StartGame").Invoke(flow, null), Is.True);

            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            var boss = Spawn(BossRoot + "Boss_Mid1", new Vector2(4f, 3f));
            yield return Fixed(3);
            Assert.That(effect.Cast(out var frozen), Is.True);
            Assert.That(frozen, Is.GreaterThanOrEqualTo(2));
            yield return Frames(2);
            var statuses = new[] { enemy.GetComponent<EnemyStatusEffects>(), boss.GetComponent<EnemyStatusEffects>() };
            Assert.That(statuses.All(x => x.IsFrozen), Is.True);
            var indicators = new[] { enemy, boss }.Select(x => x.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusIndicator")).ToArray();
            Assert.That(indicators.All(i => Get(i, "IsFreezeShown")), Is.True);

            gameFlowType.GetMethod("GameOver").Invoke(flow, null);
            Assert.That((bool)gameFlowType.GetMethod("StartGame").Invoke(flow, null), Is.True);
            yield return Frames(2);

            foreach (var status in statuses)
            {
                Assert.That(status.IsFrozen, Is.False);
                Assert.That(status.FreezeRemaining, Is.EqualTo(0f));
            }

            Assert.That(indicators.Any(i => Get(i, "IsFreezeShown")), Is.False, "색조가 남지 않는다");
        }

        // #467 리뷰: 얼린 적이 죽으면 파란 색조가 사망 회색을 되돌리지 않는다(구독 순서와 무관).
        [UnityTest]
        public IEnumerator FrozenEnemy_Death_KeepsDeathColor_NotRestoredOrTinted()
        {
            var enemy = Spawn(EnemyRoot + "Enemy_Warrior", new Vector2(0f, 2f));
            yield return null;
            var indicator = enemy.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusIndicator");
            var renderer = enemy.GetComponentInChildren<SpriteRenderer>();
            var original = renderer.color;
            effect.Cast();
            yield return Frames(3);
            Assert.That(Get(indicator, "IsFreezeShown"), Is.True);
            var hasDeathAnimator = enemy.GetComponentInChildren<EnemyAnimator2D>() != null;

            Assert.That(enemy.ApplyDamage(100000f), Is.True);
            yield return Frames(3);

            Assert.That(Get(indicator, "IsFreezeShown"), Is.False, "사망 시 색조 해제");
            var comparer = new UnityEngine.TestTools.Utils.ColorEqualityComparer(0.01f);
            if (hasDeathAnimator) Assert.That(renderer.color, Is.EqualTo(original).Using(comparer), "사망 연출 프리팹은 원래 색(파란 색조 아님)");
            else Assert.That(renderer.color, Is.EqualTo(new Color(0.45f, 0.45f, 0.45f, 0.8f)).Using(comparer), "사망 회색 유지");
        }

        [Test]
        public void Cast_WithoutCamera_ReturnsFalse()
        {
            var cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            var original = cameras.Select(camera => camera.orthographic).ToArray();
            try
            {
                foreach (var camera in cameras) camera.orthographic = false;
                Assert.That(effect.Cast(), Is.False);
            }
            finally
            {
                for (var i = 0; i < cameras.Length; i++)
                {
                    if (cameras[i] != null) cameras[i].orthographic = original[i];
                }
            }
        }

        private static bool Get(Component component, string property)
        {
            return (bool)component.GetType().GetProperty(property, Any).GetValue(component);
        }
    }
}
#endif
