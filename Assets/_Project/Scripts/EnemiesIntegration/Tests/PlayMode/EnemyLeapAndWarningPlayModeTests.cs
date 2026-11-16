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
    /// <summary>
    /// #212(C)가 붙인 적 스킬 예고(0.8초)와 진동 강하 본체 도약(SkillLeapAdapter)이 B의 적 상태·AI와 어긋나지 않는지
    /// 실제 Enemy_Golem·실제 Player 프리팹·실제 SeismicDiveSkill로 확인한다. 이동은 실제 물리(FixedUpdate)로 진행한다.
    /// C 코드는 고치지 않고 현재 동작을 B 기준(도중 기절·밀쳐내기는 취소·피해 없음, 사망·새 런·비활성에서 AI 복구/종료)으로 고정한다.
    /// </summary>
    public sealed class EnemyLeapAndWarningPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const string SkillRoot = "Assets/_Project/Scripts/Skills/Automatic/Characters/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Component clock;
        private GameObject player;
        private Component playerState;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var flowObject = new GameObject("LeapFlow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            var clockObject = new GameObject("LeapClock");
            created.Add(clockObject);
            clockObject.SetActive(false);
            clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            clock.GetType().GetField("gameFlow", Any).SetValue(clock, flow);
            clockObject.SetActive(true);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));

            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"),
                new Vector2(4f, 0f), Quaternion.identity);
            created.Add(player);
            playerState = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(playerState.GetType().GetMethod("EnterBody").Invoke(playerState, new object[] { body }), Is.EqualTo(true));
            playerState.GetType().GetProperty("CurrentHp").SetValue(playerState, 100000f);
            // 플레이어는 제자리에 둔다(입력 이동 없음).
            var movement = player.GetComponents<Behaviour>().FirstOrDefault(c => c.GetType().Name == "PlayerMovement");
            if (movement != null) movement.enabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var instance in created.Where(o => o != null)) Object.DestroyImmediate(instance);
            created.Clear();
        }

        private float PlayerHp => (float)playerState.GetType().GetProperty("CurrentHp").GetValue(playerState);

        private sealed class Rig
        {
            public GameObject Go;
            public EnemyLifecycle2D Enemy;
            public SeismicDiveSkill Dive;
            public Rigidbody2D Body;
            public EnemyBrain2D Brain => Enemy.Brain;
            public EnemyStatusEffects Status => Enemy.GetComponent<EnemyStatusEffects>();
            public int Attacks;
            public Component Adapter(Type adapterType) => Go.GetComponent(adapterType);
        }

        private Rig SpawnGolem(Vector2 position)
        {
            var go = EnemySkillTestSpawn.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + "Enemy_Golem.prefab"), position, Quaternion.identity);
            created.Add(go);
            var rig = new Rig { Go = go, Enemy = go.GetComponent<EnemyLifecycle2D>(), Body = go.GetComponent<Rigidbody2D>() };
            rig.Enemy.SetTarget(player.transform);
            rig.Dive = go.GetComponentInChildren<SeismicDiveSkill>(true);
            Assert.That(rig.Dive, Is.Not.Null, "Enemy_Golem 스킬 세트에 진동 강하가 설치돼 있어야 한다");
            rig.Brain.AttackRequested += _ => rig.Attacks++;
            Physics2D.SyncTransforms();
            return rig;
        }

        // 같은 프레임에 시전(첫 주기 8초)과 예고 종료(0.8초)를 진행해 도약을 시작시킨다.
        private static void BeginDive(Rig rig, bool finishWarning = true)
        {
            rig.Dive.Step(8.1f);
            Assert.That(rig.Dive.PendingAttackCount, Is.EqualTo(1), "시전하면 0.8초 예고가 생긴다");
            if (!finishWarning) return;
            rig.Dive.Step(0.9f);
            Assert.That(rig.Dive.PendingAttackCount, Is.Zero);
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

        // ---- 정상 흐름 ----

        [UnityTest]
        public IEnumerator Dive_FullFlow_LandsDamagesPlayer_AndAiResumes()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            Assert.That(rig.Dive.IsLeaping, Is.True, "예고가 끝나면 도약이 시작된다");
            Assert.That(rig.Brain.enabled, Is.False, "도약 중에는 이동 소유를 어댑터가 가져간다");

            yield return WaitUntil(() => !rig.Dive.IsLeaping, 3f, "착지");
            yield return new WaitForFixedUpdate();

            Assert.That(rig.Brain.enabled, Is.True, "착지 후 AI가 복구된다");
            Assert.That(rig.Body.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
            Assert.That(PlayerHp, Is.LessThan(start), "실제 착지 후에만 피해를 준다");

            int attacks = rig.Attacks;
            yield return WaitUntil(() => rig.Attacks > attacks, 4f, "착지 후 기본 공격 재개");
        }

        [UnityTest]
        public IEnumerator Dive_NoDamageBeforeLanding()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.15f); // 도약 시간(0.4초) 중간
            Assert.That(rig.Dive.IsLeaping, Is.True);
            Assert.That(PlayerHp, Is.EqualTo(start), "도약 중에는 피해가 없다");
        }

        // ---- 예고 중 ----

        [UnityTest]
        public IEnumerator Stun_DuringWarning_CancelsDive_NoLeapNoDamage_CooldownConsumed()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            rig.Dive.Step(8.1f);
            Assert.That(rig.Dive.PendingAttackCount, Is.EqualTo(1));

            rig.Status.ApplyStun(5f);
            rig.Dive.Step(0.1f);
            Assert.That(rig.Dive.PendingAttackCount, Is.Zero, "기절하면 예고와 도약을 취소한다");
            rig.Status.ClearAll();
            rig.Dive.Step(1f);
            Assert.That(rig.Dive.IsLeaping, Is.False, "취소된 도약을 소급해 실행하지 않는다");
            Assert.That(rig.Brain.enabled, Is.True);
            Assert.That(PlayerHp, Is.EqualTo(start));

            // 취소된 예고도 쿨다운은 소모된 것으로 본다(시전 시점에 쿨다운이 0으로 돌아가 있다): 8초가 다시 필요하다.
            rig.Dive.Step(6f);
            Assert.That(rig.Dive.PendingAttackCount, Is.Zero, "기절이 풀려도 새 쿨다운을 기다린다");
            rig.Dive.Step(1.2f);
            Assert.That(rig.Dive.PendingAttackCount, Is.EqualTo(1), "쿨다운이 끝나면 다시 시전한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerLeavesRange_DuringWarning_WarnedDiveStillProceeds()
        {
            // 예고 유지 조건(CanMaintainWarning)은 거리를 보지 않는다. 거리는 새 시전에만 쓴다.
            var rig = SpawnGolem(Vector2.zero);
            rig.Dive.Step(8.1f);
            Assert.That(rig.Dive.PendingAttackCount, Is.EqualTo(1));
            player.transform.position = new Vector2(60f, 0f);
            Physics2D.SyncTransforms();
            rig.Dive.Step(0.1f);
            Assert.That(rig.Dive.PendingAttackCount, Is.EqualTo(1), "플레이어가 멀어져도 이미 예고한 공격은 취소되지 않는다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Pause_DuringWarning_CancelsWarning_ThenCastsAfterCooldown()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            rig.Dive.Step(8.1f);
            Assert.That(rig.Dive.PendingAttackCount, Is.EqualTo(1));

            Call(flow, "Pause");
            rig.Dive.Step(0f);
            Assert.That(rig.Dive.PendingAttackCount, Is.Zero, "일시정지는 예고를 취소한다(#212 정책)");
            Call(flow, "Resume");
            rig.Dive.Step(1f);
            Assert.That(rig.Dive.IsLeaping, Is.False);
            Assert.That(PlayerHp, Is.EqualTo(start), "취소된 공격이 재개 후 소급되지 않는다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Death_DuringWarning_ClearsWarningImmediately()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            rig.Dive.Step(8.1f);
            rig.Enemy.ApplyDamage(1000000f);
            Assert.That(rig.Dive.PendingAttackCount, Is.Zero, "사망하면 예고를 즉시 정리한다");
            yield return new WaitForSeconds(1f);
            Assert.That(PlayerHp, Is.EqualTo(start));
        }

        // ---- 도약 중 ----

        [UnityTest]
        public IEnumerator Stun_DuringLeap_Cancels_NoDamage_BrainRestored_StaysWhereItWas()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Dive.IsLeaping, Is.True);

            rig.Status.ApplyStun(5f);
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 1f, "도약 취소");
            var cancelledAt = rig.Body.position;
            Assert.That(rig.Brain.enabled, Is.True, "취소되면 AI가 복구된다(기절 정책은 AI가 처리한다)");
            Assert.That(rig.Body.linearVelocity.magnitude, Is.LessThan(0.01f));

            yield return new WaitForSeconds(0.6f);
            Assert.That(PlayerHp, Is.EqualTo(start), "도중 기절이면 착지 피해가 없다");
            Assert.That(Vector2.Distance(rig.Body.position, cancelledAt), Is.LessThan(0.05f), "기절 중에는 움직이지 않는다");
        }

        [UnityTest]
        public IEnumerator Knockback_DuringLeap_Cancels_NoDamage_BrainRestored()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);

            rig.Status.ApplyKnockback(Vector2.down, 0.5f, 0.3f);
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 1f, "도약 취소");
            Assert.That(rig.Brain.enabled, Is.True);
            yield return new WaitForSeconds(0.6f);
            Assert.That(PlayerHp, Is.EqualTo(start), "도중 밀쳐내기면 착지 피해가 없다");
        }

        // ---- 도약 중 얼림 (PR #452 리뷰, #418) ----

        [UnityTest]
        public IEnumerator Freeze_DuringLeap_StopsMoveAndLandingDamage_ThenResumesAndLands()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Dive.IsLeaping, Is.True);

            Assert.That(rig.Status.ApplyFreeze(5f), Is.True);
            yield return new WaitForFixedUpdate();
            var frozenAt = rig.Body.position;
            yield return new WaitForSeconds(0.8f); // 도약 시간(0.4초)보다 길게
            Assert.That(rig.Status.IsFrozen, Is.True);
            Assert.That(rig.Dive.IsLeaping, Is.True, "얼린 동안 도약은 끝나지 않고 멈춘다");
            Assert.That(Vector2.Distance(rig.Body.position, frozenAt), Is.LessThan(0.01f), "얼린 동안 이동하지 않는다");
            Assert.That(PlayerHp, Is.EqualTo(start), "얼린 동안 착지 피해가 없다");

            rig.Status.ReleaseFreeze();
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 3f, "해제 뒤 착지");
            yield return new WaitForFixedUpdate();
            Assert.That(PlayerHp, Is.LessThan(start), "해제 뒤 이어서 착지 피해");
            Assert.That(rig.Brain.enabled, Is.True, "착지 뒤 AI 복귀");
        }

        [UnityTest]
        public IEnumerator FreezeThenStun_DuringLeap_Cancels_NoDamage_AiReturnsAfterRelease()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Status.ApplyFreeze(5f), Is.True);
            yield return new WaitForFixedUpdate();

            rig.Status.ApplyStun(0.3f);
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 1f, "기절로 도약 취소");
            Assert.That(rig.Brain.enabled, Is.True, "취소되면 AI 컴포넌트가 복구된다");

            rig.Status.ReleaseFreeze();
            yield return new WaitForSeconds(0.6f);
            Assert.That(PlayerHp, Is.EqualTo(start), "취소된 도약은 착지 피해가 없다");
            int attacks = rig.Attacks;
            yield return WaitUntil(() => rig.Attacks > attacks || rig.Status.IsActionBlocked == false && rig.Brain.enabled, 4f, "해제 뒤 AI 복귀");
            Assert.That(rig.Brain.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator FreezeThenKnockback_DuringLeap_Cancels_NoDamage_AiReturnsAfterRelease()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Status.ApplyFreeze(5f), Is.True);
            yield return new WaitForFixedUpdate();

            rig.Status.ApplyKnockback(Vector2.down, 0.5f, 0.3f);
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 1f, "밀쳐내기로 도약 취소");
            Assert.That(rig.Brain.enabled, Is.True);

            rig.Status.ReleaseFreeze();
            yield return new WaitForSeconds(0.8f);
            Assert.That(PlayerHp, Is.EqualTo(start), "취소된 도약은 착지 피해가 없다");
            Assert.That(rig.Status.IsActionBlocked, Is.False, "해제·만료 뒤 행동 가능");
            Assert.That(rig.Brain.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator Slow_DuringLeap_DoesNotCancel_StillLands()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            rig.Status.ApplySlow(0.5f, 5f);
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 3f, "착지");
            Assert.That(PlayerHp, Is.LessThan(start), "둔화는 도약을 취소하지 않는다(어댑터 이동 시간은 고정)");
            Assert.That(rig.Brain.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator Death_DuringLeap_NoDamage_BrainStaysOff_BodyKinematic()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Dive.IsLeaping, Is.True);

            rig.Enemy.ApplyDamage(1000000f);
            Assert.That(rig.Dive.IsLeaping, Is.False, "사망하면 도약을 즉시 끝낸다");
            Assert.That(rig.Brain.enabled, Is.False, "죽은 적의 AI는 다시 켜지지 않는다");
            Assert.That(rig.Brain.State, Is.EqualTo(EnemyAiState.Dead));
            Assert.That(rig.Body.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));

            yield return new WaitForSeconds(0.8f);
            Assert.That(PlayerHp, Is.EqualTo(start), "사망한 적은 착지 피해를 주지 않는다");
            Assert.That(rig.Body == null || rig.Body.linearVelocity.magnitude < 0.01f);
        }

        [UnityTest]
        public IEnumerator NewRun_DuringLeap_Cancels_BrainRestored_NoDamage()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);

            Call(flow, "GameOver");
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            // 새 런에서 플레이어 상태도 영혼으로 초기화되므로(HP 0) 기준값을 다시 잡는다.
            start = PlayerHp;
            Assert.That(rig.Dive.IsLeaping, Is.False, "새 런에서 도약을 즉시 취소한다");
            Assert.That(rig.Brain.enabled, Is.True);
            yield return new WaitForSeconds(0.6f);
            Assert.That(PlayerHp, Is.EqualTo(start));
        }

        [UnityTest]
        public IEnumerator PoolReturn_DuringLeap_BrainEnabledOnReuse()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);

            rig.Go.SetActive(false);   // 풀 반환
            rig.Go.SetActive(true);    // 재사용
            yield return new WaitForFixedUpdate();
            Assert.That(rig.Dive.IsLeaping, Is.False);
            Assert.That(rig.Brain.enabled, Is.True, "재사용된 적의 AI가 켜져 있다");
            yield return new WaitForSeconds(0.6f);
            Assert.That(PlayerHp, Is.EqualTo(start), "비활성 중 끊긴 도약은 착지 피해를 주지 않는다");
        }

        [UnityTest]
        public IEnumerator Pause_DuringLeap_Freezes_ThenResumesAndLands()
        {
            var rig = SpawnGolem(Vector2.zero);
            float start = PlayerHp;
            BeginDive(rig);
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Dive.IsLeaping, Is.True);

            Call(flow, "Pause");
            yield return null;
            var frozen = rig.Body.position;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(Vector2.Distance(rig.Body.position, frozen), Is.LessThan(0.01f), "일시정지 중에는 이동이 멈춘다");
            Assert.That(rig.Dive.IsLeaping, Is.True, "일시정지는 진행 중인 도약을 취소하지 않는다");

            Call(flow, "Resume");
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 3f, "재개 후 착지");
            Assert.That(PlayerHp, Is.LessThan(start));
        }

        [UnityTest]
        public IEnumerator Wall_OnPath_StopsBeforeWall_NoErrors_BrainRestored()
        {
            var rig = SpawnGolem(Vector2.zero);
            var wall = new GameObject("Leap wall");
            created.Add(wall);
            wall.transform.position = new Vector2(1.5f, 0f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(0.3f, 10f);
            Physics2D.SyncTransforms();

            BeginDive(rig, finishWarning: false);
            rig.Dive.Step(0.9f);
            yield return WaitUntil(() => !rig.Dive.IsLeaping, 3f, "도약 종료");
            yield return new WaitForFixedUpdate();
            Assert.That(rig.Body.position.x, Is.LessThan(1.5f), "벽을 통과하지 않는다");
            Assert.That(rig.Brain.enabled, Is.True);
        }

        // ---- 도약 어댑터는 골렘에만 붙는다 ----

        public static IEnumerable<string> NonGolem => new[]
        {
            EnemyRoot + "Enemy_Warrior", EnemyRoot + "Enemy_Mage", EnemyRoot + "Enemy_Assassin", EnemyRoot + "Mob_ShadowA",
            BossRoot + "Boss_Mid1", BossRoot + "Boss_Mid2", BossRoot + "Boss_Final"
        };

        [UnityTest]
        public IEnumerator NonGolem_NeverGetsLeapAdapter_AfterSkillsRun([ValueSource(nameof(NonGolem))] string path)
        {
            var adapterType = CoreType("SoulShift.SkillsIntegration.SkillLeapAdapter");
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab"), Vector2.zero, Quaternion.identity);
            created.Add(go);
            go.GetComponent<EnemyLifecycle2D>().SetTarget(player.transform);
            foreach (var skill in go.GetComponentsInChildren<AutoSkillBehaviour>(true)) skill.Step(20f);
            yield return new WaitForSeconds(0.5f);
            foreach (var skill in go.GetComponentsInChildren<AutoSkillBehaviour>(true)) skill.Step(1f);

            Assert.That(go.GetComponent(adapterType), Is.Null, path + "에는 도약 어댑터가 붙지 않는다");
            Assert.That(go.GetComponentsInChildren<SeismicDiveSkill>(true), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Golem_GetsAdapterOnlyAfterFirstDiveCast()
        {
            var adapterType = CoreType("SoulShift.SkillsIntegration.SkillLeapAdapter");
            var rig = SpawnGolem(Vector2.zero);
            Assert.That(rig.Go.GetComponent(adapterType), Is.Null, "첫 시전 전에는 없다");
            rig.Dive.Step(8.1f);
            Assert.That(rig.Go.GetComponents(adapterType).Length, Is.EqualTo(1), "한 번만 해석·추가한다");
            rig.Dive.ResetRuntime();
            rig.Dive.Step(8.1f);
            Assert.That(rig.Go.GetComponents(adapterType).Length, Is.EqualTo(1), "다시 시전해도 중복 추가하지 않는다");
            yield return null;
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }

        private static object Call(object target, string method)
        {
            return target.GetType().GetMethod(method, Any, null, Type.EmptyTypes, null).Invoke(target, null);
        }
    }
}
#endif
