#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>시전 횟수와 정리 횟수만 세는 시험용 스킬. 실제 스킬의 시전·효과 정리 계약(AutoSkillBehaviour)을 그대로 쓴다.</summary>
    public sealed class PolicyProbeSkill : AutoSkillBehaviour
    {
        public int Casts;
        public int Clears;
        protected override void Cast(int level) => Casts++;
        protected override void ClearEffects() => Clears++;
    }

    /// <summary>
    /// 적 스킬 소스의 정책(기절·밀쳐내기 정지와 쿨다운 보존, 둔화 무영향, 거리 gate, 사망 정리)과 골렘 밀쳐내기 수신 어댑터를
    /// 실제 적 프리팹과 실제 AutoSkillBehaviour 스케줄러로 확인한다. GameFlow와 B의 통합 클래스는 Assembly-CSharp에 있어 리플렉션으로 쓴다.
    /// </summary>
    public sealed class EnemySkillPolicyPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const float Interval = 0.5f;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Transform target;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var flowObject = new GameObject("PolicyFlow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            target = new GameObject("PolicyTarget").transform;
            created.Add(target.gameObject);
            Assert.That(flow.GetType().GetMethod("StartGame", Any, null, Type.EmptyTypes, null).Invoke(flow, null), Is.EqualTo(true));
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            // GameFlow는 싱글턴이라 다음 테스트가 시작되기 전에 즉시 지워야 한다(지연 삭제하면 다음 테스트의 GameFlow가 중복으로 사라진다).
            foreach (var instance in created.Where(o => o != null)) Object.DestroyImmediate(instance);
            created.Clear();
        }

        private sealed class Rig
        {
            public EnemyLifecycle2D Enemy;
            public PolicyProbeSkill Skill;
            public Component Source;
            public EnemyStatusEffects Status => Enemy.GetComponent<EnemyStatusEffects>();
        }

        private Rig Spawn(string prefabName, Vector2 targetPosition, float activationDistance = 12f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + prefabName + ".prefab");
            var instance = EnemySkillTestSpawn.Instantiate(prefab, Vector2.zero, Quaternion.identity);
            created.Add(instance);
            var rig = new Rig { Enemy = instance.GetComponent<EnemyLifecycle2D>() };
            target.position = targetPosition;
            rig.Enemy.SetTarget(target);
            rig.Enemy.Brain.enabled = false; // 위치를 고정해 거리 판정만 본다(Target은 그대로 읽힌다).

            // 프리팹(Enemy_Warrior)이 이미 소스를 갖고 있다. 없는 구성이면 붙인다.
            var sourceType = CoreType("SoulShift.Integration.EnemyStatusAwareSkillSource");
            rig.Source = instance.GetComponent(sourceType) ?? instance.AddComponent(sourceType);
            rig.Source.GetType().GetProperty("ActivationDistance").SetValue(rig.Source, activationDistance);

            var definition = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(definition);
            var levels = new List<string>();
            for (var i = 1; i <= SkillDefinition.MaxLevel; i++)
            {
                levels.Add("{\"effects\":[{\"effectId\":\"interval\",\"value\":" + Interval + "},{\"effectId\":\"damage\",\"value\":" + i * 10 + "}]}");
            }

            JsonUtility.FromJsonOverwrite("{\"id\":\"policy-probe\",\"levels\":[" + string.Join(",", levels) + "]}", definition);
            rig.Skill = instance.AddComponent<PolicyProbeSkill>();
            rig.Skill.Configure(null, (AutoSkillSource)rig.Source, definition);
            return rig;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + message);
                yield return null;
            }
        }

        public static IEnumerable<string> EnemyKinds => new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" };

        [UnityTest]
        public IEnumerator InRange_AllFourKinds_CastEveryInterval([ValueSource(nameof(EnemyKinds))] string kind)
        {
            var rig = Spawn(kind, new Vector2(3f, 0f));

            yield return WaitUntil(() => rig.Skill.Casts >= 1, 3f, kind + " 첫 시전");
            yield return new WaitForSeconds(Interval + 0.1f);
            Assert.That(rig.Skill.Casts, Is.GreaterThanOrEqualTo(2), "GameFlow를 직접 연결하지 않아도 지연 연결돼 계속 시전한다");
        }

        [UnityTest]
        public IEnumerator Stun_StopsCasting_AndPreservesRemainingCooldown([ValueSource(nameof(EnemyKinds))] string kind)
        {
            var rig = Spawn(kind, new Vector2(3f, 0f));
            yield return WaitUntil(() => rig.Skill.Casts == 1, 3f, "첫 시전");

            yield return new WaitForSeconds(0.3f);          // 쿨다운 0.3초 진행, 남은 0.2초
            rig.Status.ApplyStun(0.6f);
            yield return new WaitForSeconds(0.55f);          // 기절 중: 원래대로면 이미 두 번째가 나왔어야 한다
            Assert.That(rig.Skill.Casts, Is.EqualTo(1), "기절 중에는 새 스킬을 시전하지 않는다");

            yield return new WaitForSeconds(0.05f + 0.1f);   // 기절이 풀린 직후, 남은 쿨다운(0.2초) 미만
            Assert.That(rig.Skill.Casts, Is.EqualTo(1), "기절이 풀려도 남은 쿨다운을 기다린다");

            yield return new WaitForSeconds(0.35f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(2), "남은 쿨다운이 끝나면 시전을 재개한다");
        }

        [UnityTest]
        public IEnumerator Knockback_StopsCasting_AndPreservesRemainingCooldown()
        {
            var rig = Spawn("Enemy_Golem", new Vector2(3f, 0f));
            yield return WaitUntil(() => rig.Skill.Casts == 1, 3f, "첫 시전");

            yield return new WaitForSeconds(0.3f);
            rig.Status.ApplyKnockback(Vector2.up, 0.05f, 0.6f);
            yield return new WaitForSeconds(0.55f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(1), "밀려나는 동안에는 시전하지 않는다");

            yield return new WaitForSeconds(0.05f + 0.1f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(1));

            yield return new WaitForSeconds(0.35f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Slow_DoesNotAffectCasting()
        {
            var rig = Spawn("Enemy_Mage", new Vector2(3f, 0f));
            rig.Status.ApplySlow(0.5f, 10f);

            yield return WaitUntil(() => rig.Skill.Casts >= 1, 3f, "둔화 중 첫 시전");
            yield return new WaitForSeconds(Interval * 2f + 0.15f);
            Assert.That(rig.Skill.Casts, Is.GreaterThanOrEqualTo(3), "둔화는 시전 주기에 영향이 없다");
        }

        [UnityTest]
        public IEnumerator DistanceGate_BlocksFarEnemy_AndResumesWhenPlayerIsNear()
        {
            var rig = Spawn("Enemy_Warrior", new Vector2(30f, 0f), 12f);

            yield return new WaitForSeconds(Interval * 2f + 0.2f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(0), "발동 거리 밖(30 > 12)이면 시전하지 않는다");

            target.position = new Vector2(11f, 0f);
            yield return WaitUntil(() => rig.Skill.Casts >= 1, 3f, "거리 안으로 들어오면 시전");
        }

        [UnityTest]
        public IEnumerator DistanceGate_NoTarget_DoesNotCast()
        {
            var rig = Spawn("Enemy_Warrior", new Vector2(3f, 0f), 12f);
            rig.Enemy.SetTarget(null);
            rig.Enemy.Brain.SetTarget(null);
            yield return new WaitForSeconds(Interval + 0.3f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(0), "대상이 없으면 시전하지 않는다");
        }

        [UnityTest]
        public IEnumerator DistanceGate_ZeroDistance_DisablesTheGate()
        {
            var rig = Spawn("Enemy_Warrior", new Vector2(300f, 0f), 0f);

            yield return WaitUntil(() => rig.Skill.Casts >= 1, 3f, "거리 0이면 거리를 보지 않는다");
        }

        [UnityTest]
        public IEnumerator Death_ClearsEffectsImmediately_AndStopsCasting()
        {
            var rig = Spawn("Enemy_Assassin", new Vector2(3f, 0f));
            yield return WaitUntil(() => rig.Skill.Casts >= 1, 3f, "첫 시전");
            int clears = rig.Skill.Clears;
            int casts = rig.Skill.Casts;

            rig.Enemy.ApplyDamage(100000f);
            yield return null;

            Assert.That(rig.Skill.Clears, Is.GreaterThan(clears), "사망 즉시 비행 중 효과를 정리한다(시체 10초 동안 얼려 두지 않는다)");
            yield return new WaitForSeconds(Interval + 0.2f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(casts), "죽은 적은 더 시전하지 않는다");
        }

        [UnityTest]
        public IEnumerator Pause_StopsCasting_AndResumeContinues()
        {
            var rig = Spawn("Enemy_Warrior", new Vector2(3f, 0f));
            yield return WaitUntil(() => rig.Skill.Casts >= 1, 3f, "첫 시전");

            flow.GetType().GetMethod("Pause", Any, null, Type.EmptyTypes, null).Invoke(flow, null);
            int atPause = rig.Skill.Casts;
            yield return new WaitForSecondsRealtime(Interval * 2f);
            Assert.That(rig.Skill.Casts, Is.EqualTo(atPause), "일시정지 중에는 시전하지 않는다");

            flow.GetType().GetMethod("Resume", Any, null, Type.EmptyTypes, null).Invoke(flow, null);
            yield return WaitUntil(() => rig.Skill.Casts > atPause, 3f, "재개 후 시전");
        }

        [UnityTest]
        public IEnumerator Level_ComesFromCachedProvider_OnRealPrefab()
        {
            var rig = Spawn("Enemy_Golem", new Vector2(3f, 0f));
            var source = (AutoSkillSource)rig.Source;

            Assert.That(source.UsesExternalSkillLevel, Is.True);
            Assert.That(source.TryGetSkillLevel(out var level), Is.True);
            Assert.That(level, Is.EqualTo(1), "RunClock이 없으면 1레벨");
            yield return null;
        }

        // ---- 골렘 밀쳐내기 수신 어댑터 ----

        private ISkillKnockbackReceiver AddReceiver(GameObject target)
        {
            var type = CoreType("SoulShift.Integration.EnemyKnockbackSkillReceiver");
            return (ISkillKnockbackReceiver)(target.GetComponent(type) ?? target.AddComponent(type));
        }

        [Test]
        public void KnockbackReceiver_ForwardsToStatusEffects()
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + "Enemy_Warrior.prefab"));
            created.Add(instance);
            var receiver = AddReceiver(instance);

            Assert.That(receiver.TryKnockback(Vector2.right, 1f), Is.True);
            Assert.That(instance.GetComponent<EnemyStatusEffects>().IsKnockedBack, Is.True);
            Assert.That(receiver.TryKnockback(Vector2.zero, 1f), Is.False, "잘못된 방향은 거절한다");
            Assert.That(receiver.TryKnockback(Vector2.right, 0f), Is.False, "거리 0은 거절한다");
        }

        [Test]
        public void KnockbackReceiver_RejectsBossAndDeadEnemy()
        {
            var boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab"));
            created.Add(boss);
            Assert.That(AddReceiver(boss).TryKnockback(Vector2.right, 1f), Is.False, "보스는 밀쳐내기 면역");

            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + "Enemy_Golem.prefab"));
            created.Add(enemy);
            var receiver = AddReceiver(enemy);
            enemy.GetComponent<EnemyLifecycle2D>().ApplyDamage(100000f);
            Assert.That(receiver.TryKnockback(Vector2.right, 1f), Is.False, "사망한 적(시체)은 밀리지 않는다");
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }
    }
}
#endif
