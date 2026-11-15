#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 정신 지배된 잡몹의 아군 행동(#365, 제안·팀 합의 대기)을 실제 프리팹에서 확인한다.
    /// 비아군 적(보스 제외)이 플레이어보다 가까운 아군을 공격하고, 보스는 플레이어를 계속 노리며,
    /// 아군이 죽거나 만료되면 정리되는지 본다. 전환 호출자(C 스킬)는 없으므로 이 테스트가 ConvertToAlly를 직접 부른다.
    /// </summary>
    public sealed class EnemyAllyBehaviorPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const int SourceId = 365;

        private GameObject playerObject;
        private Component playerState;
        private ScriptableObject bodyDefinition;

        private static Type CoreType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name)).First(t => t != null);

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            if (playerObject != null) Object.Destroy(playerObject);
            if (bodyDefinition != null) Object.Destroy(bodyDefinition);
            EnemyProjectile2D.DestroyAll();
        }

        private EnemyLifecycle2D Spawn(string root, string name, Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + name + ".prefab");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(playerObject.transform);
            return lifecycle;
        }

        /// <summary>제자리에서 피해만 받는 아군(전환됨). 움직이지 않아 적 옆에 그대로 있다.</summary>
        private EnemyLifecycle2D SpawnStationaryAlly(Vector2 position, float seconds = 10f)
        {
            var ally = Spawn(EnemyRoot, "Mob_ShadowA", position);
            ally.Brain.ActionLocked = true;
            var body = ally.GetComponent<Rigidbody2D>();
            if (body != null) body.bodyType = RigidbodyType2D.Kinematic;
            Assert.That(ally.GetComponentInParent<IEnemyAllyConversion>().ConvertToAlly(SourceId, seconds), Is.True);
            return ally;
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

        [UnityTest]
        public IEnumerator Hostile_AttacksCloserAlly_NotPlayer()
        {
            SpawnPlayer(new Vector2(6f, 0f));
            var ally = SpawnStationaryAlly(Vector2.zero);
            var hostile = Spawn(EnemyRoot, "Enemy_Warrior", new Vector2(0.8f, 0f));
            var startHp = PlayerHp();

            yield return new WaitForSeconds(1.5f);

            Assert.That(hostile.Brain.Target, Is.EqualTo(ally.transform), "플레이어보다 가까운 아군을 노린다");
            Assert.That(ally.Health.CurrentHealth, Is.LessThan(ally.Health.MaxHealth), "비아군 적이 아군을 공격한다");
            Assert.That(PlayerHp(), Is.EqualTo(startHp), "아군을 공격하는 동안 플레이어는 맞지 않는다");
        }

        [UnityTest]
        public IEnumerator Hostile_KeepsPlayer_WhenPlayerIsCloser()
        {
            SpawnPlayer(new Vector2(1.2f, 0f)); // 적과 0.4, 아군과는 0.8
            var ally = SpawnStationaryAlly(Vector2.zero);
            var hostile = Spawn(EnemyRoot, "Enemy_Warrior", new Vector2(0.8f, 0f));
            var startHp = PlayerHp();

            yield return new WaitForSeconds(1.5f);

            Assert.That(hostile.Brain.Target, Is.EqualTo(playerObject.transform));
            Assert.That(PlayerHp(), Is.LessThan(startHp), "더 가까운 플레이어를 계속 공격한다");
            Assert.That(ally.Health.CurrentHealth, Is.EqualTo(ally.Health.MaxHealth));
        }

        [UnityTest]
        public IEnumerator Boss_KeepsTargetingPlayer_EvenWhenAllyIsCloser()
        {
            SpawnPlayer(new Vector2(8f, 0f));
            var ally = SpawnStationaryAlly(Vector2.zero);
            var boss = Spawn(BossRoot, "Boss_Mid1", new Vector2(2f, 0f));

            yield return new WaitForSeconds(0.3f);

            Assert.That(boss.Brain.TargetsAllies, Is.False, "보스는 아군을 대신 노리지 않는다");
            Assert.That(boss.Brain.Target, Is.EqualTo(playerObject.transform));
            Assert.That(ally.Brain.IsAlly, Is.True);
        }

        [UnityTest]
        public IEnumerator RangedHostile_ProjectileHitsAlly_AndSkipsOtherHostiles()
        {
            SpawnPlayer(new Vector2(-30f, 0f));
            var ally = SpawnStationaryAlly(new Vector2(5f, 0f));
            var shooter = Spawn(EnemyRoot, "Enemy_Mage", Vector2.zero);
            var bystander = Spawn(EnemyRoot, "Enemy_Golem", new Vector2(2.5f, 0f));
            bystander.Brain.ActionLocked = true;
            var startHp = PlayerHp();

            yield return new WaitForSeconds(2.5f);

            Assert.That(shooter.Brain.Target, Is.EqualTo(ally.transform));
            Assert.That(ally.Health.CurrentHealth, Is.LessThan(ally.Health.MaxHealth), "원거리 적 투사체가 아군을 맞힌다");
            Assert.That(bystander.Health.CurrentHealth, Is.EqualTo(bystander.Health.MaxHealth), "같은 편 적은 맞지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(startHp));
        }

        [UnityTest]
        public IEnumerator Expiry_HostileReturnsToPlayer()
        {
            SpawnPlayer(new Vector2(6f, 0f));
            var ally = SpawnStationaryAlly(Vector2.zero, 0.4f);
            var hostile = Spawn(EnemyRoot, "Enemy_Warrior", new Vector2(0.8f, 0f));

            yield return new WaitForSeconds(0.2f);
            Assert.That(hostile.Brain.Target, Is.EqualTo(ally.transform));

            yield return new WaitForSeconds(0.8f);
            Assert.That(ally.Brain.IsAlly, Is.False);
            Assert.That(hostile.Brain.Target, Is.EqualTo(playerObject.transform), "아군이 사라지면 플레이어를 다시 노린다");
        }

        [UnityTest]
        public IEnumerator AllyKilledByHostile_FiresDeathOnce_AndClearsAllyState()
        {
            SpawnPlayer(new Vector2(30f, 0f));
            var ally = SpawnStationaryAlly(Vector2.zero);
            var deaths = 0;
            ally.Health.Died += _ => deaths++;
            var hostile = Spawn(EnemyRoot, "Enemy_Warrior", new Vector2(0.8f, 0f));

            ally.ApplyDamage(100000f, hostile.gameObject);
            yield return null;

            Assert.That(deaths, Is.EqualTo(1), "아군도 기존 사망 이벤트(드롭 연결)를 그대로 한 번 낸다");
            Assert.That(EnemyStatusEffects.AllyCount, Is.EqualTo(0));
            yield return new WaitForSeconds(0.3f);
            Assert.That(hostile.Brain.Target, Is.EqualTo(playerObject.transform));
        }

        [UnityTest]
        public IEnumerator Pause_FreezesHostileAttackOnAlly()
        {
            SpawnPlayer(new Vector2(30f, 0f));
            var ally = SpawnStationaryAlly(Vector2.zero);
            Spawn(EnemyRoot, "Enemy_Warrior", new Vector2(0.8f, 0f));
            Time.timeScale = 0f;
            var before = ally.Health.CurrentHealth;

            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(ally.Health.CurrentHealth, Is.EqualTo(before), "일시정지 중에는 공격하지 않는다");
        }
    }
}
#endif
