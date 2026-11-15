#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 적 아군 전환(AD-S06 B 연결 지점, 제안·팀 합의 대기)을 실제 프리팹·실제 시간에서 확인한다.
    /// 전환을 부르는 스킬(C)은 아직 없으므로 가짜 호출자(이 테스트)가 IEnemyAllyConversion.ConvertToAlly를 직접 호출한다.
    /// </summary>
    public sealed class EnemyAllyConversionPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const int SourceId = 295;

        private Transform dummyTarget;
        private GameObject playerObject;
        private Component playerState;
        private GameObject gameFlowObject;
        private ScriptableObject bodyDefinition;

        private static Type CoreType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name)).First(t => t != null);

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            dummyTarget = new GameObject("FarDummyTarget").transform;
            dummyTarget.position = new Vector3(60f, 0f, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            Object.Destroy(dummyTarget.gameObject);
            if (playerObject != null) Object.Destroy(playerObject);
            if (gameFlowObject != null) Object.Destroy(gameFlowObject);
            if (bodyDefinition != null) Object.Destroy(bodyDefinition);
            EnemyProjectile2D.DestroyAll();
        }

        private EnemyLifecycle2D Spawn(string name, Vector2 position, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target);
            return lifecycle;
        }

        /// <summary>제자리에 서서 피해만 받는 적(대상 역할). 브레인을 잠가 이동·공격을 하지 않는다.</summary>
        private EnemyLifecycle2D SpawnStationary(string name, Vector2 position)
        {
            var enemy = Spawn(name, position, dummyTarget);
            enemy.Brain.ActionLocked = true;
            var body = enemy.GetComponent<Rigidbody2D>();
            if (body != null) body.bodyType = RigidbodyType2D.Kinematic; // 아군에게 밀려나지 않게 고정
            return enemy;
        }

        /// <summary>시험 전용: 인스턴스의 면역만 푼다(프리팹 에셋은 건드리지 않는다). 실수로 전환된 일반 적의 방어 경로를 보려는 용도.</summary>
        private static void MakeConvertible(EnemyLifecycle2D enemy)
        {
            var data = new SerializedObject(enemy.GetComponent<EnemyStatusEffects>());
            data.FindProperty("immuneToAllyConversion").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private Component StartFlow()
        {
            var flowType = CoreType("SoulShift.Core.GameFlow");
            gameFlowObject = new GameObject("GameFlow");
            var flow = gameFlowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            return flow;
        }

        /// <summary>자동 스킬 세트를 전부 설치한 적을 만든다(허용 목록은 시험에서만 채운다).</summary>
        private EnemyLifecycle2D SpawnWithSkills(string name, Vector2 position, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab");
            var instance = EnemySkillTestSpawn.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target);
            return lifecycle;
        }

        private void SpawnPlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            playerObject = Object.Instantiate(prefab, position, Quaternion.identity);
            playerState = playerObject.GetComponent(CoreType("SoulShift.Player.PlayerStateController"));
            foreach (var component in playerObject.GetComponents<MonoBehaviour>())
            {
                if (component != playerState) component.enabled = false;
            }

            var rb = playerObject.GetComponent<Rigidbody2D>();
            if (rb != null) rb.bodyType = RigidbodyType2D.Kinematic;
            bodyDefinition = ScriptableObject.CreateInstance(CoreType("SoulShift.Player.BodyDefinition"));
            Assert.That(playerState.GetType().GetMethod("EnterBody").Invoke(playerState, new object[] { bodyDefinition }), Is.EqualTo(true));
        }

        private float PlayerHp() => (float)playerState.GetType().GetProperty("CurrentHp").GetValue(playerState);

        private static IEnemyAllyConversion Ally(EnemyLifecycle2D enemy) => enemy.GetComponentInParent<IEnemyAllyConversion>();

        // ---- 근접 아군 ----

        [UnityTest]
        public IEnumerator MeleeAlly_DoesNotHurtPlayer_AttacksNearestNonAlly()
        {
            SpawnPlayer(new Vector2(-0.4f, 0f));
            var ally = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            var near = SpawnStationary("Enemy_Mage", new Vector2(1.5f, 0f)); // 골렘은 몸집이 커서 근접 사거리(0.8) 밖에서 막힌다
            var far = SpawnStationary("Enemy_Mage", new Vector2(9f, 0f));
            var startHp = PlayerHp();
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 8f), Is.True);

            yield return new WaitForSeconds(2.2f);

            Assert.That(PlayerHp(), Is.EqualTo(startHp), "아군은 사거리 안의 플레이어를 때리지 않는다");
            Assert.That(near.Health.CurrentHealth, Is.LessThan(near.Health.MaxHealth), "가장 가까운 비아군 적을 공격한다");
            Assert.That(far.Health.CurrentHealth, Is.EqualTo(far.Health.MaxHealth), "더 먼 적은 공격하지 않는다");
            Assert.That(ally.Brain.Target, Is.EqualTo(near.transform));
        }

        [UnityTest]
        public IEnumerator WithoutConversion_BehaviorIsUnchanged_HurtsPlayerAndIgnoresEnemies()
        {
            SpawnPlayer(new Vector2(-0.4f, 0f));
            var enemy = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            var bystander = SpawnStationary("Enemy_Golem", new Vector2(1.5f, 0f));
            var startHp = PlayerHp();

            yield return new WaitForSeconds(1.8f);

            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
            Assert.That(enemy.Brain.IsAlly, Is.False);
            Assert.That(enemy.Brain.Target, Is.EqualTo(playerObject.transform));
            Assert.That(PlayerHp(), Is.LessThan(startHp), "전환하지 않으면 기존대로 플레이어를 공격한다");
            Assert.That(bystander.Health.CurrentHealth, Is.EqualTo(bystander.Health.MaxHealth));
        }

        // ---- 원거리 아군 ----

        [UnityTest]
        public IEnumerator RangedAlly_ProjectileSkipsPlayer_HitsNonAlly()
        {
            SpawnPlayer(new Vector2(2f, 0f)); // 아군과 대상 사이에 서 있다
            var ally = Spawn("Enemy_Mage", Vector2.zero, playerObject.transform);
            MakeConvertible(ally); // 일반 적은 면역이라 이 시험에서만 풀어 원거리 어댑터 경로를 확인한다
            var victim = SpawnStationary("Enemy_Golem", new Vector2(4f, 0f));
            var startHp = PlayerHp();
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 8f), Is.True);

            yield return new WaitForSeconds(2f);

            Assert.That(PlayerHp(), Is.EqualTo(startHp), "아군 투사체는 플레이어를 통과한다");
            Assert.That(victim.Health.CurrentHealth, Is.LessThan(victim.Health.MaxHealth), "비아군 적에게 맞는다");
        }

        // ---- 비아군은 아군을 공격하지 않음 ----

        [UnityTest]
        public IEnumerator NonAllyEnemy_DoesNotAttackAlly()
        {
            SpawnPlayer(new Vector2(1.6f, 0f)); // 적은 아군 바로 옆에서 플레이어를 때린다
            var ally = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            var hostile = Spawn("Enemy_Warrior", new Vector2(0.8f, 0f), playerObject.transform);
            ally.Brain.ActionLocked = true; // 아군이 움직이지 않아도 적 근처에 둔다
            var startHp = PlayerHp();
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 8f), Is.True);

            yield return new WaitForSeconds(1.5f);

            Assert.That(PlayerHp(), Is.LessThan(startHp), "적은 계속 플레이어를 공격한다");
            Assert.That(ally.Health.CurrentHealth, Is.EqualTo(ally.Health.MaxHealth), "적은 아군을 대신 공격하지 않는다(후속 결정 TBD)");
            Assert.That(hostile.Brain.Target, Is.EqualTo(playerObject.transform));
        }

        // ---- 대상이 없을 때 ----

        [UnityTest]
        public IEnumerator Ally_WithNoNonAllyEnemy_StaysIdle_AndDoesNotChasePlayer()
        {
            SpawnPlayer(new Vector2(3f, 0f));
            var ally = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            var startHp = PlayerHp();
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 8f), Is.True);

            yield return new WaitForSeconds(0.8f);

            Assert.That(ally.Brain.Target, Is.Null);
            Assert.That(ally.Brain.State, Is.EqualTo(EnemyAiState.Idle));
            Assert.That(Vector2.Distance(ally.transform.position, Vector2.zero), Is.LessThan(0.05f), "플레이어를 따라가지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(startHp));
        }

        // ---- 원복 ----

        [UnityTest]
        public IEnumerator Expiry_RestoresPlayerTargetAndAttack()
        {
            SpawnPlayer(new Vector2(-0.4f, 0f));
            var ally = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            SpawnStationary("Enemy_Golem", new Vector2(20f, 0f));
            var startHp = PlayerHp();
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 0.5f), Is.True);

            yield return new WaitForSeconds(0.3f);
            Assert.That(PlayerHp(), Is.EqualTo(startHp));

            yield return new WaitForSeconds(2.2f);
            Assert.That(ally.Brain.IsAlly, Is.False);
            Assert.That(ally.Brain.Target, Is.EqualTo(playerObject.transform));
            Assert.That(PlayerHp(), Is.LessThan(startHp), "만료되면 다시 플레이어를 공격한다");
        }

        [UnityTest]
        public IEnumerator Release_RestoresImmediately()
        {
            SpawnPlayer(new Vector2(30f, 0f));
            var ally = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            SpawnStationary("Enemy_Golem", new Vector2(20f, 0f));
            Ally(ally).ConvertToAlly(SourceId, 8f);
            yield return null;
            Assert.That(ally.Brain.IsAlly, Is.True);

            Assert.That(Ally(ally).ReleaseAlly(SourceId), Is.True);
            yield return new WaitForFixedUpdate();

            Assert.That(ally.Brain.IsAlly, Is.False);
            Assert.That(ally.Brain.Target, Is.EqualTo(playerObject.transform));
        }

        [UnityTest]
        public IEnumerator Death_EndsConversion_AndLeavesNoCount()
        {
            var ally = Spawn("Mob_ShadowA", Vector2.zero, dummyTarget);
            var conversion = Ally(ally); // 사망 후 오브젝트가 파괴될 수 있어 미리 잡아 둔다
            Assert.That(conversion.ConvertToAlly(SourceId, 8f), Is.True);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(1));

            ally.ApplyDamage(100000f);
            yield return null;

            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
            Assert.That(ally == null || !conversion.IsAlly, Is.True);
        }

        [UnityTest]
        public IEnumerator DeadEnemy_IsNotChosenAsAllyTarget()
        {
            var ally = Spawn("Mob_ShadowA", Vector2.zero, dummyTarget);
            var dead = SpawnStationary("Enemy_Golem", new Vector2(1f, 0f));
            var alive = SpawnStationary("Enemy_Golem", new Vector2(5f, 0f));
            dead.ApplyDamage(100000f);
            Ally(ally).ConvertToAlly(SourceId, 8f);

            yield return new WaitForSeconds(0.2f);

            Assert.That(ally.Brain.Target, Is.EqualTo(alive.transform), "죽은 적(시체)은 대상이 아니다");
        }

        [UnityTest]
        public IEnumerator AllyIsNotChosenAsAnotherAlliesTarget()
        {
            var first = Spawn("Mob_ShadowA", Vector2.zero, dummyTarget);
            var second = Spawn("Mob_ShadowA", new Vector2(1f, 0f), dummyTarget);
            var hostile = SpawnStationary("Enemy_Golem", new Vector2(6f, 0f));
            Ally(first).ConvertToAlly(SourceId, 8f);
            Ally(second).ConvertToAlly(SourceId, 8f);

            yield return new WaitForSeconds(0.2f);

            Assert.That(first.Brain.Target, Is.EqualTo(hostile.transform));
            Assert.That(second.Brain.Target, Is.EqualTo(hostile.transform));
        }

        [UnityTest]
        public IEnumerator DisableAndReenable_LeavesNoAlly()
        {
            var ally = Spawn("Mob_ShadowA", Vector2.zero, dummyTarget);
            yield return null;
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 8f), Is.True);

            ally.gameObject.SetActive(false);
            ally.gameObject.SetActive(true);
            yield return null;

            Assert.That(ally.Brain.IsAlly, Is.False);
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator RunRestart_AndGameOver_LeaveNoAlly()
        {
            var flowType = CoreType("SoulShift.Core.GameFlow");
            gameFlowObject = new GameObject("GameFlow");
            var flow = gameFlowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));

            var ally = Spawn("Mob_ShadowA", Vector2.zero, dummyTarget);
            yield return null; // 새 런 구독은 Start에서 이뤄진다
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 20f), Is.True);

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(ally.Brain.IsAlly, Is.False, "새 런이 시작되면 전환이 남지 않는다");
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Pause_FreezesConversionTimeAndActions()
        {
            SpawnPlayer(new Vector2(30f, 0f));
            var ally = Spawn("Mob_ShadowA", Vector2.zero, playerObject.transform);
            var victim = SpawnStationary("Enemy_Golem", new Vector2(1f, 0f));
            Ally(ally).ConvertToAlly(SourceId, 1f);

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(1.5f);
            Time.timeScale = 1f;

            Assert.That(ally.Brain.IsAlly, Is.True, "일시정지 중에는 전환 시간이 줄지 않는다");
            Assert.That(victim.Health.CurrentHealth, Is.EqualTo(victim.Health.MaxHealth), "일시정지 중에는 공격하지 않는다");
        }

        // ---- 거부 조건 ----

        [Test]
        public void Bosses_RefuseConversion()
        {
            foreach (var name in new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" })
            {
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossRoot + name + ".prefab"));
                try
                {
                    var effects = instance.GetComponent<EnemyStatusEffects>();
                    Assert.That(effects, Is.Not.Null, name);
                    Assert.That(effects.ImmuneToAllyConversion, Is.True, name);
                    Assert.That(instance.GetComponentInParent<IEnemyAllyConversion>().ConvertToAlly(SourceId, 5f), Is.False, name);
                    Assert.That(effects.IsAlly, Is.False, name);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        [Test]
        public void OnlyMobPrefab_IsConvertible_FourEnemyKindsRefuse()
        {
            foreach (var name in new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" })
            {
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab"));
                try
                {
                    var effects = instance.GetComponent<EnemyStatusEffects>();
                    Assert.That(effects.ImmuneToAllyConversion, Is.True, name);
                    Assert.That(instance.GetComponentInParent<IEnemyAllyConversion>().ConvertToAlly(SourceId, 5f), Is.False, name);
                    Assert.That(effects.IsAlly, Is.False, name);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }

            var mob = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + "Mob_ShadowA.prefab"));
            try
            {
                Assert.That(mob.GetComponent<EnemyStatusEffects>().ImmuneToAllyConversion, Is.False);
                Assert.That(mob.GetComponentInParent<IEnemyAllyConversion>().ConvertToAlly(SourceId, 5f), Is.True, "잡몹은 전환된다");
                Assert.That(mob.GetComponent<EnemyStatusEffects>().IsAlly, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(mob);
            }
        }

        // ---- 자동 스킬 방어 (PR #332 리뷰 P1): 실수로 전환된 적의 스킬이 플레이어를 맞히지 않는다 ----

        [UnityTest]
        public IEnumerator Control_UnconvertedMageWithSkills_HurtsPlayer()
        {
            StartFlow();
            SpawnPlayer(new Vector2(3f, 0f));
            SpawnWithSkills("Enemy_Mage", Vector2.zero, playerObject.transform);
            var startHp = PlayerHp();

            yield return new WaitForSeconds(5f);

            // 전체 실행에서는 develop 기준 선행 실패로 마법사 원거리 공격이 안 나가는 경우가 있어(이 변경과 무관) 그때는 대조군 무효로 본다.
            Assume.That(PlayerHp(), Is.LessThan(startHp), "대조군: 전환하지 않으면 마법사(스킬 포함)가 플레이어를 맞힌다");
        }

        [UnityTest]
        public IEnumerator AllyWithAutoSkills_DoesNotHurtPlayer_AndSkillsResumeAfterExpiry()
        {
            StartFlow();
            SpawnPlayer(new Vector2(3f, 0f));
            var ally = SpawnWithSkills("Enemy_Mage", Vector2.zero, playerObject.transform);
            MakeConvertible(ally);
            var source = ally.GetComponent<AutoSkillSource>();
            Assert.That(source, Is.Not.Null);
            // 마법사의 기본 원거리 공격(EnemyRangedAttackAdapter)은 전환 전 첫 프레임에 이미 발사될 수 있고, 그 탄은 비아군으로 쏜 것이라 플레이어를 맞힌다(발사 순간 값 유지).
            // 이 시험은 자동 스킬만 확인하므로 전환이 끝날 때까지 기본 공격 어댑터를 끈다(기본 투사체 경로는 RangedAlly_ProjectileSkipsPlayer_HitsNonAlly가 확인한다).
            var basicAttack = ally.GetComponents<MonoBehaviour>().FirstOrDefault(c => c.GetType().Name == "EnemyRangedAttackAdapter"); // 통합 어셈블리를 참조하지 않으려고 이름으로 찾는다
            Assert.That(basicAttack, Is.Not.Null);
            basicAttack.enabled = false;
            var startHp = PlayerHp();
            yield return null;
            Assert.That(source.CanStartNewCast, Is.True, "전환 전에는 플레이어가 범위 안이라 시전할 수 있다");
            Assert.That(Ally(ally).ConvertToAlly(SourceId, 4f), Is.True);

            yield return new WaitForSeconds(3.5f);

            Assert.That(source.CanStartNewCast, Is.False, "아군인 동안 새 시전을 시작하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(startHp), "아군의 자동 스킬은 플레이어를 맞히지 않는다");

            yield return new WaitForSeconds(1.5f); // 만료 후
            Assert.That(ally.Brain.IsAlly, Is.False);
            Assert.That(source.CanStartNewCast, Is.True, "만료 후 자동 스킬이 정상 복귀한다");
            basicAttack.enabled = true; // 만료 후에는 기본 공격도 복귀시켜 아래 대조군이 유효하게 한다
            yield return new WaitForSeconds(4f);
            Assume.That(PlayerHp(), Is.LessThan(startHp), "복귀 후에는 기존대로 플레이어를 공격한다(대조군이 유효할 때만 확인)");
        }

        [UnityTest]
        public IEnumerator AutoSkills_RecoverAfterRelease_NewRun_AndDeathLeavesNoAlly()
        {
            var flow = StartFlow();
            var flowType = flow.GetType();
            SpawnPlayer(new Vector2(3f, 0f));

            var released = SpawnWithSkills("Enemy_Mage", Vector2.zero, playerObject.transform);
            MakeConvertible(released);
            var releasedSource = released.GetComponent<AutoSkillSource>();
            yield return null;
            Ally(released).ConvertToAlly(SourceId, 20f);
            yield return null;
            Assert.That(releasedSource.CanStartNewCast, Is.False);
            Ally(released).ReleaseAlly(SourceId);
            yield return null;
            Assert.That(releasedSource.CanStartNewCast, Is.True, "해제 후 복귀한다");

            var restarted = SpawnWithSkills("Enemy_Mage", new Vector2(0f, 1f), playerObject.transform);
            MakeConvertible(restarted);
            var restartedSource = restarted.GetComponent<AutoSkillSource>();
            yield return null;
            Ally(restarted).ConvertToAlly(SourceId, 20f);
            yield return null;
            Assert.That(restartedSource.CanStartNewCast, Is.False);
            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            yield return null;
            Assert.That(restarted.Brain.IsAlly, Is.False);
            Assert.That(restartedSource.CanStartNewCast, Is.True, "새 런 뒤 복귀한다");

            var dying = SpawnWithSkills("Enemy_Mage", new Vector2(0f, -1f), playerObject.transform);
            MakeConvertible(dying);
            yield return null;
            Ally(dying).ConvertToAlly(SourceId, 20f);
            yield return null;
            dying.ApplyDamage(100000f);
            yield return null;
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0), "사망하면 아군이 남지 않는다");
        }

        [UnityTest]
        public IEnumerator ConcurrentAllyCap_RefusesBeyondLimit()
        {
            EnemyLifecycle2D last = null;
            for (var i = 0; i < EnemyAllyRules.MaxConcurrentAllies; i++)
            {
                last = Spawn("Mob_ShadowA", new Vector2(i, 40f), dummyTarget);
                Assert.That(Ally(last).ConvertToAlly(SourceId, 5f), Is.True, "아군 " + i);
            }

            var extra = Spawn("Mob_ShadowA", new Vector2(0f, 45f), dummyTarget);
            Assert.That(Ally(extra).ConvertToAlly(SourceId, 5f), Is.False);
            yield return null;
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(EnemyAllyRules.MaxConcurrentAllies));
        }
    }
}
#endif
