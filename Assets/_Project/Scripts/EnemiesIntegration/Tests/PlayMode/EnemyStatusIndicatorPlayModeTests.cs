#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 적·보스 상태이상 표시(EnemyStatusIndicator)를 실제 프리팹(적 4종·보스 3종)으로 확인한다.
    /// 표시 컴포넌트와 GameFlow는 Assembly-CSharp에 있어 리플렉션으로 쓴다.
    /// </summary>
    public sealed class EnemyStatusIndicatorPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const float ReferenceBody = 0.85f;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private Component flow;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var flowObject = new GameObject("IndicatorFlow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var instance in created.Where(o => o != null)) Object.DestroyImmediate(instance);
            created.Clear();
        }

        // 프리팹 이름과 기대하는 몸 배율(충돌체 월드 크기 ÷ 0.85). 보스 표시는 충돌체에 비례해 몸통에 맞게 커진다.
        private static readonly Dictionary<string, float> BodyFactors = new Dictionary<string, float>
        {
            { EnemyRoot + "Enemy_Warrior", 1f },
            { EnemyRoot + "Enemy_Mage", 0.8f / ReferenceBody },
            { EnemyRoot + "Enemy_Assassin", 0.75f / ReferenceBody },
            { EnemyRoot + "Enemy_Golem", 1.2f / ReferenceBody },
            { BossRoot + "Boss_Mid1", 2.6f / ReferenceBody },  // 보스 충돌체를 몸통 70%로 키움(#247): 2.6 / 2.7 / 4.0
            { BossRoot + "Boss_Mid2", 2.7f / ReferenceBody },
            { BossRoot + "Boss_Final", 4.0f / ReferenceBody },
        };

        public static IEnumerable<string> BodyPaths => BodyFactors.Keys;

        public static IEnumerable<string> Enemies => new[]
        {
            EnemyRoot + "Enemy_Warrior", EnemyRoot + "Enemy_Mage", EnemyRoot + "Enemy_Assassin", EnemyRoot + "Enemy_Golem"
        };

        public static IEnumerable<string> Bosses => new[]
        {
            BossRoot + "Boss_Mid1", BossRoot + "Boss_Mid2", BossRoot + "Boss_Final"
        };

        private sealed class Rig
        {
            public GameObject Go;
            public Component Indicator;
            public EnemyStatusEffects Status;
            public EnemyHealth Health;

            public bool StunShown => Flag("IsStunShown");
            public bool SlowShown => Flag("IsSlowShown");
            public bool KnockbackShown => Flag("IsKnockbackShown");
            public bool SnowflakeShown => Flag("IsSnowflakeShown");
            public Transform Stun => Instance("StunInstance");
            public Transform Slow => Instance("SlowInstance");
            public Transform Knockback => Instance("KnockbackInstance");
            public Transform Snowflake => Instance("SnowflakeInstance");

            private bool Flag(string name) => (bool)Indicator.GetType().GetProperty(name).GetValue(Indicator);

            private Transform Instance(string name)
            {
                var go = (GameObject)Indicator.GetType().GetProperty(name).GetValue(Indicator);
                return go == null ? null : go.transform;
            }

            public int ChildCount(string childName)
            {
                int count = 0;
                foreach (Transform child in Go.transform) if (child.name == childName) count++;
                return count;
            }
        }

        private Rig Spawn(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath + ".prefab");
            Assert.That(prefab, Is.Not.Null, prefabPath);
            var instance = Object.Instantiate(prefab, new Vector2(5f, 3f), Quaternion.identity);
            created.Add(instance);

            // 위치를 고정해 표시 위치만 본다.
            var brain = instance.GetComponent<EnemyBrain2D>();
            if (brain != null) brain.enabled = false;
            var body = instance.GetComponent<Rigidbody2D>();
            if (body != null) body.constraints = RigidbodyConstraints2D.FreezeAll;

            var type = CoreType("SoulShift.Integration.EnemyStatusIndicator");
            var indicator = instance.GetComponent(type);
            Assert.That(indicator, Is.Not.Null, prefabPath + " 프리팹에 EnemyStatusIndicator가 붙어 있어야 한다");
            return new Rig
            {
                Go = instance,
                Indicator = indicator,
                Status = instance.GetComponent<EnemyStatusEffects>(),
                Health = instance.GetComponent<EnemyHealth>()
            };
        }

        [UnityTest]
        public IEnumerator EveryPrefab_HasIndicator_WithAllThreeMarkerPrefabs([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            var data = new SerializedObject(rig.Indicator);
            foreach (var field in new[] { "stunPrefab", "slowPrefab", "knockbackPrefab", "snowflakePrefab" })
            {
                Assert.That(data.FindProperty(field).objectReferenceValue, Is.Not.Null, path + " " + field);
            }

            yield return null;
            Assert.That(rig.StunShown || rig.SlowShown || rig.KnockbackShown, Is.False, "상태이상이 없으면 아무것도 보이지 않는다");
            Assert.That(rig.Stun, Is.Null, "표시 인스턴스는 처음 필요할 때 만든다");
        }

        [UnityTest]
        public IEnumerator Mob_InheritsIndicator_WithoutPrefabEdit_AndShowsStun()
        {
            // A 소유 잡몹 프리팹은 수정하지 않았다. Enemy_Warrior 변형이라 표시가 상속된다.
            var rig = Spawn(EnemyRoot + "Mob_ShadowA");
            yield return null;
            Assert.That(rig.Status.ApplyStun(0.5f), Is.True);
            yield return null;
            Assert.That(rig.StunShown, Is.True);
        }

        [UnityTest]
        public IEnumerator Bosses_HaveIndicator([ValueSource(nameof(Bosses))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Indicator, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Stun_ShowsAndHides_FollowingState([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Status.ApplyStun(0.4f), Is.True);
            yield return null;
            Assert.That(rig.StunShown, Is.True, "기절 중에는 켜진다");
            Assert.That(rig.Stun.gameObject.activeInHierarchy, Is.True);
            Assert.That(rig.SlowShown, Is.False);
            Assert.That(rig.KnockbackShown, Is.False);

            yield return new WaitForSeconds(0.6f);
            Assert.That(rig.StunShown, Is.False, "기절이 풀리면 꺼진다");
            Assert.That(rig.Stun.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Slow_ShowsAndHides_FollowingState([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Status.ApplySlow(0.5f, 0.4f), Is.True);
            yield return null;
            Assert.That(rig.SlowShown, Is.True);
            Assert.That(rig.StunShown, Is.False);

            yield return new WaitForSeconds(0.6f);
            Assert.That(rig.SlowShown, Is.False);
        }

        // #430: 눈송이는 서리 지대 둔화에만 뜬다. 다른 둔화는 냉기 고리만 보인다.
        [UnityTest]
        public IEnumerator Snowflake_OnlyForFrostSlow_NotForOtherSlows([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Status.ApplySlow(0.5f, 0.5f), Is.True);
            yield return null;
            Assert.That(rig.SlowShown, Is.True, "일반 둔화는 발밑 냉기 고리를 보인다");
            Assert.That(rig.SnowflakeShown, Is.False, "서리 지대가 아닌 둔화에는 눈송이가 없다");
            Assert.That(rig.Snowflake, Is.Null);
        }

        [UnityTest]
        public IEnumerator Snowflake_ShowsAboveHead_WithRing_AndHidesWhenFrostSlowEnds([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Status.ApplyFrostSlow(0.5f, 0.4f), Is.True);
            yield return null;
            Assert.That(rig.SnowflakeShown && rig.SlowShown, Is.True, "서리 둔화에는 눈송이와 냉기 고리를 함께 보인다");
            Assert.That(rig.Snowflake.position.y, Is.GreaterThan(rig.Go.transform.position.y), "눈송이는 머리 위");
            Assert.That(rig.Slow.position.y, Is.LessThan(rig.Go.transform.position.y), "냉기 고리는 발밑");
            Assert.That(rig.ChildCount("StatusSnowflake"), Is.EqualTo(1), "머리 위 아이콘은 1개");

            yield return new WaitForSeconds(0.6f);
            Assert.That(rig.SnowflakeShown, Is.False, "해제되면 눈송이가 사라진다");
            Assert.That(rig.SlowShown, Is.False);
        }

        [UnityTest]
        public IEnumerator Snowflake_MovesAsideFromStunStar_AndEndsIndependently()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            rig.Status.ApplyFrostSlow(0.5f, 1.2f);
            yield return null;
            var alone = rig.Snowflake.position.x;
            rig.Status.ApplyStun(0.3f);
            yield return null;
            Assert.That(rig.Snowflake.position.x, Is.GreaterThan(alone + 0.3f), "기절 별과 겹치지 않게 옆으로 비킨다");
            Assert.That(rig.Stun.position.x, Is.EqualTo(rig.Go.transform.position.x).Within(0.01f));

            yield return new WaitForSeconds(0.5f);
            Assert.That(rig.StunShown, Is.False);
            Assert.That(rig.SnowflakeShown, Is.True, "서리 둔화가 남아 있으면 눈송이는 계속 보인다");
        }

        [UnityTest]
        public IEnumerator Snowflake_ShowsOnBoss_AndHidesOnDeathAndNewRun([ValueSource(nameof(Bosses))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Status.ApplyFrostSlow(0.5f, 30f), Is.True);
            yield return null;
            Assert.That(rig.SnowflakeShown, Is.True);

            Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(rig.Status.IsFrostSlowed, Is.False);
            Assert.That(rig.SnowflakeShown, Is.False, "새 런 시작 즉시 눈송이가 꺼진다");
        }

        [UnityTest]
        public IEnumerator Snowflake_HidesOnDeath([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            rig.Status.ApplyFrostSlow(0.5f, 5f);
            yield return null;
            Assert.That(rig.SnowflakeShown, Is.True);
            rig.Health.TryTakeDamage(new SoulShift.Combat.DamageInfo(100000f, null));
            Assert.That(rig.SnowflakeShown, Is.False, "사망 즉시 꺼진다");
        }

        [UnityTest]
        public IEnumerator Knockback_ShowsAndHides_FollowingState([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            Assert.That(rig.Status.ApplyKnockback(Vector2.right, 0.5f, 0.3f), Is.True);
            yield return null;
            Assert.That(rig.KnockbackShown, Is.True);

            yield return new WaitForSeconds(0.5f);
            Assert.That(rig.KnockbackShown, Is.False);
        }

        [UnityTest]
        public IEnumerator StunAndSlow_AtOnce_BothShown_AndEndIndependently()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            rig.Status.ApplyStun(0.3f);
            rig.Status.ApplySlow(0.5f, 1.2f);
            yield return null;
            Assert.That(rig.StunShown && rig.SlowShown, Is.True, "기절과 둔화가 동시에 보인다");

            yield return new WaitForSeconds(0.5f);
            Assert.That(rig.StunShown, Is.False, "기절만 먼저 풀린다");
            Assert.That(rig.SlowShown, Is.True, "둔화는 계속 보인다");
        }

        [UnityTest]
        public IEnumerator Extending_KeepsOneInstance_NoDuplicates()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            for (int i = 0; i < 4; i++)
            {
                rig.Status.ApplyStun(0.15f);
                rig.Status.ApplySlow(0.5f, 0.15f);
                rig.Status.ApplyKnockback(Vector2.right, 0.1f, 0.1f);
                yield return new WaitForSeconds(0.25f); // 끝나고 다시 걸린다
            }

            Assert.That(rig.ChildCount("StatusStun"), Is.EqualTo(1));
            Assert.That(rig.ChildCount("StatusSlow"), Is.EqualTo(1));
            Assert.That(rig.ChildCount("StatusKnockback"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Placement_StunAbove_SlowBelow_ScaledToBody([ValueSource(nameof(BodyPaths))] string path)
        {
            var factor = BodyFactors[path];
            var rig = Spawn(path);
            yield return null;
            rig.Status.ApplySlow(0.5f, 1f);
            rig.Status.ApplyStun(1f); // 보스는 면역이라 거절된다
            yield return null;

            var center = rig.Go.transform.position;
            Assert.That(rig.Slow.position.y - center.y, Is.EqualTo(-0.95f * factor).Within(0.02f), path + " 둔화는 발 아래");
            Assert.That(rig.Slow.position.x, Is.EqualTo(center.x).Within(0.01f));
            Assert.That(rig.Slow.lossyScale.x, Is.EqualTo(factor).Within(0.02f), path + " 크기는 몸 크기에 비례");
            Assert.That(rig.Slow.lossyScale.y, Is.EqualTo(factor).Within(0.02f));

            if (rig.Status.ImmuneToStun) yield break;

            Assert.That(rig.Stun.position.y - center.y, Is.EqualTo(1.9f * factor).Within(0.02f), path + " 기절은 머리 위");
            Assert.That(rig.Stun.lossyScale.x, Is.EqualTo(factor).Within(0.02f));
        }

        [UnityTest]
        public IEnumerator Knockback_PlacedOppositeToDirection_AndRotated(
            [Values(0f, 90f, 180f, 270f)] float degrees)
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            var direction = new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
            Assert.That(rig.Status.ApplyKnockback(direction, 1f, 1f), Is.True);
            yield return null;

            var center = (Vector2)rig.Go.transform.position;
            var offset = (Vector2)rig.Knockback.position - center;
            Assert.That((offset + direction * 0.6f).magnitude, Is.LessThan(0.02f), "밀려나는 방향의 반대쪽에 둔다");
            Assert.That(Mathf.DeltaAngle(rig.Knockback.eulerAngles.z, degrees), Is.EqualTo(0f).Within(0.5f),
                "프리팹 기본 방향(+X)을 밀려나는 방향으로 돌린다");
        }

        [Test]
        public void KnockbackSerial_CountsAcceptedKnockbacksOnly()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            var before = rig.Status.KnockbackSerial;
            rig.Status.ApplyKnockback(Vector2.right, 0.5f, 0.2f);
            rig.Status.ApplyKnockback(Vector2.up, 0.5f, 0.2f);
            Assert.That(rig.Status.KnockbackSerial, Is.EqualTo(before + 2));
            rig.Status.ApplyKnockback(Vector2.zero, 0.5f, 0.2f);
            Assert.That(rig.Status.KnockbackSerial, Is.EqualTo(before + 2), "거절된 요청은 세지 않는다");
        }

        [UnityTest]
        public IEnumerator Boss_ShowsSlowOnly_StunAndKnockbackRejectedAndHidden([ValueSource(nameof(Bosses))] string path)
        {
            var rig = Spawn(path);
            yield return null;

            Assert.That(rig.Status.ApplyStun(1f), Is.False, "보스는 기절 면역");
            Assert.That(rig.Status.ApplyKnockback(Vector2.right, 1f, 0.5f), Is.False, "보스는 밀쳐내기 면역");
            yield return null;
            Assert.That(rig.StunShown || rig.KnockbackShown, Is.False, "거절된 효과는 표시하지 않는다");
            Assert.That(rig.Stun, Is.Null);
            Assert.That(rig.Knockback, Is.Null);

            Assert.That(rig.Status.ApplySlow(0.5f, 0.4f), Is.True);
            yield return null;
            Assert.That(rig.SlowShown, Is.True, "둔화만 보인다");
            yield return new WaitForSeconds(0.6f);
            Assert.That(rig.SlowShown, Is.False);
        }

        [UnityTest]
        public IEnumerator Death_HidesImmediately_AndStaysHidden([ValueSource(nameof(Enemies))] string path)
        {
            var rig = Spawn(path);
            yield return null;
            rig.Status.ApplyStun(5f);
            rig.Status.ApplySlow(0.5f, 5f);
            rig.Status.ApplyKnockback(Vector2.right, 1f, 3f);
            yield return null;
            Assert.That(rig.StunShown && rig.SlowShown && rig.KnockbackShown, Is.True);

            rig.Health.TryTakeDamage(new SoulShift.Combat.DamageInfo(100000f, null));
            Assert.That(rig.Health.IsAlive, Is.False);
            Assert.That(rig.StunShown || rig.SlowShown || rig.KnockbackShown, Is.False, "사망 즉시 꺼진다");

            yield return null;
            yield return null;
            if (rig.Go == null) yield break; // 시체가 없는 종류는 파괴됐다.

            Assert.That(rig.Status.ApplyStun(1f), Is.False, "시체는 상태이상을 받지 않는다");
            yield return null;
            Assert.That(rig.StunShown || rig.SlowShown || rig.KnockbackShown, Is.False, "시체에는 표시가 없다");
        }

        [UnityTest]
        public IEnumerator PoolReturn_Disable_Hides_AndReuseHasNoDuplicate()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            rig.Status.ApplyStun(5f);
            rig.Status.ApplySlow(0.5f, 5f);
            yield return null;
            Assert.That(rig.StunShown && rig.SlowShown, Is.True);

            rig.Go.SetActive(false); // 풀 반환
            Assert.That(rig.StunShown || rig.SlowShown, Is.False, "비활성이 되면 꺼진다");

            rig.Go.SetActive(true);  // 재사용
            yield return null;
            Assert.That(rig.Status.IsStunned || rig.Status.IsSlowed, Is.False, "재사용된 적은 상태가 비어 있다");
            Assert.That(rig.StunShown || rig.SlowShown, Is.False, "재사용 직후 이전 표시가 남지 않는다");

            rig.Status.ApplyStun(0.5f);
            yield return null;
            Assert.That(rig.StunShown, Is.True);
            Assert.That(rig.ChildCount("StatusStun"), Is.EqualTo(1), "표시 인스턴스를 재사용한다");
        }

        [UnityTest]
        public IEnumerator ComponentDisabled_Hides()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            rig.Status.ApplyStun(5f);
            yield return null;
            Assert.That(rig.StunShown, Is.True);

            ((Behaviour)rig.Indicator).enabled = false;
            Assert.That(rig.StunShown, Is.False);
            Assert.That(rig.Stun.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator NewRun_ClearsAndHides_Immediately()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            rig.Status.ApplyStun(30f);
            rig.Status.ApplySlow(0.5f, 30f);
            yield return null;
            Assert.That(rig.StunShown && rig.SlowShown, Is.True);

            Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true)); // 게임 오버 후 재시작 = 새 런: RunResetRequested
            Assert.That(rig.Status.IsStunned || rig.Status.IsSlowed, Is.False);
            Assert.That(rig.StunShown || rig.SlowShown, Is.False, "새 런 시작 즉시 꺼진다(다음 프레임을 기다리지 않는다)");

            yield return null;
            Assert.That(rig.StunShown || rig.SlowShown, Is.False);
        }

        [UnityTest]
        public IEnumerator Pause_FreezesAnimation_KeepsMarkers_ResumeRestoresSpeed()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            yield return null;
            rig.Status.ApplyStun(0.5f);
            yield return null;
            var animator = rig.Stun.GetComponentInChildren<Animator>();
            Assert.That(animator.speed, Is.EqualTo(1f));

            Assert.That(Call(flow, "Pause"), Is.EqualTo(true));
            yield return null;
            Assert.That(animator.speed, Is.EqualTo(0f), "일시정지에서 Animator가 멈춘다");
            yield return new WaitForSecondsRealtime(0.8f); // 기절 시간(0.5초)보다 길게 멈춰 있다
            Assert.That(rig.StunShown, Is.True, "일시정지 중에는 지속 시간도 멈추므로 표시가 유지된다");
            Assert.That(animator.speed, Is.EqualTo(0f));

            Assert.That(Call(flow, "Resume"), Is.EqualTo(true));
            yield return null;
            Assert.That(animator.speed, Is.EqualTo(1f), "재개하면 다시 재생한다");
            Assert.That(rig.StunShown, Is.True);
        }

        [UnityTest]
        public IEnumerator Markers_DrawBehindBody_SameSortingLayer()
        {
            var rig = Spawn(EnemyRoot + "Enemy_Warrior");
            var main = rig.Go.GetComponentInChildren<SpriteRenderer>();
            yield return null;
            rig.Status.ApplyStun(1f);
            yield return null;

            foreach (var renderer in rig.Stun.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Assert.That(renderer.sortingLayerID, Is.EqualTo(main.sortingLayerID));
                Assert.That(renderer.sortingOrder, Is.LessThan(main.sortingOrder), "몸 뒤에 그린다");
            }
        }

        private static object Call(Component target, string method)
        {
            return target.GetType().GetMethod(method, Any, null, Type.EmptyTypes, null).Invoke(target, null);
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }
    }
}
#endif
