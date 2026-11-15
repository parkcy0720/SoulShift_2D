#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    /// <summary>#364: 스킬의 이동 속도 배율·적 통과·구르기 요청 지점을 실제 Player 프리팹으로 검증한다.</summary>
    public sealed class PlayerSkillMovementHooksTests
    {
        private GameObject player, enemy;
        private Component movement, collision, status, state;
        private Rigidbody2D body;
        private Collider2D playerCollider;

        private static Type TypeOf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods()
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string property) => (T)target.GetType().GetProperty(property).GetValue(target);

        [SetUp] public void Setup()
        {
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            movement = player.GetComponent(TypeOf("SoulShift.Player.PlayerMovement"));
            collision = player.GetComponent(TypeOf("SoulShift.Player.PlayerCollisionByForm"));
            status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            body = player.GetComponent<Rigidbody2D>(); playerCollider = player.GetComponent<Collider2D>();
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
        }

        [TearDown] public void Cleanup()
        {
            if (enemy != null) Object.DestroyImmediate(enemy);
            if (player != null) Object.DestroyImmediate(player);
        }

        private static readonly object A = new object(), B = new object();

        [Test] public void SpeedMultipliersStackAndRestoreImmediately()
        {
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Call(movement, "SetSkillSpeedMultiplier", A, 1.5f), Is.True);
            Assert.That(Call(movement, "SetSkillSpeedMultiplier", B, 2f), Is.True);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(3f).Within(1e-4f));
            Call(movement, "ClearSkillSpeedMultiplier", A);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(2f));
            Call(movement, "ClearSkillSpeedMultiplier", B);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
        }

        [Test] public void InvalidMultiplierAndRollRequestsAreRejected()
        {
            Assert.That(Call(movement, "SetSkillSpeedMultiplier", A, 0f), Is.False);
            Assert.That(Call(movement, "SetSkillSpeedMultiplier", A, float.NaN), Is.False);
            Assert.That(Call(movement, "SetSkillSpeedMultiplier", null, 2f), Is.False);
            Assert.That(Call(movement, "BeginRoll", A, 0f, Vector2.right), Is.False);
            Assert.That(Call(movement, "BeginRoll", A, 6f, Vector2.right), Is.True);
            Assert.That(Call(movement, "BeginRoll", B, 6f, Vector2.up), Is.False, "다른 요청자는 구르는 중 가로챌 수 없다");
        }

        [Test] public void RollMovesAtRollSpeedAndStunStopsIt()
        {
            Assert.That(Call(movement, "BeginRoll", A, 6f, Vector2.right), Is.True);
            Assert.That(Get<bool>(movement, "IsRolling"), Is.True);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity"), Is.EqualTo(new Vector2(6f, 0f)));
            Call(status, "ApplyStun", 1f);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero), "기절 중 이동은 멈춘다");
            Call(status, "ClearAll");
            Call(movement, "EndRoll", A);
            Assert.That(Get<bool>(movement, "IsRolling"), Is.False);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero));
        }

        [Test] public void ResetForNewRunClearsSkillMovement()
        {
            Call(movement, "SetSkillSpeedMultiplier", A, 2f);
            Call(movement, "BeginRoll", A, 6f, Vector2.up);
            Call(movement, "ResetForNewRun");
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Get<bool>(movement, "IsRolling"), Is.False);
        }

        [Test] public void EnemyPassExcludesOnlyEnemyLayerAndRestoresWhenClear()
        {
            var enemyMask = LayerMask.GetMask("Enemy");
            Assert.That(playerCollider.excludeLayers.value & enemyMask, Is.EqualTo(0));
            Assert.That(Call(collision, "RequestEnemyPass", A), Is.True);
            Assert.That(playerCollider.excludeLayers.value & enemyMask, Is.EqualTo(enemyMask));
            Assert.That(playerCollider.excludeLayers.value & LayerMask.GetMask("MapBoundary"), Is.EqualTo(0), "맵 경계는 통과하지 않는다");
            Call(collision, "ReleaseEnemyPass", A);
            Assert.That(playerCollider.excludeLayers.value & enemyMask, Is.EqualTo(0));
        }

        [UnityTest] public IEnumerator PassPersistsWhileOverlappingEnemyThenEnds()
        {
            enemy = new GameObject("PassEnemy") { layer = LayerMask.NameToLayer("Enemy") };
            var box = enemy.AddComponent<BoxCollider2D>(); box.size = Vector2.one * 0.5f;
            enemy.transform.position = player.transform.position;
            Physics2D.SyncTransforms();
            var enemyMask = LayerMask.GetMask("Enemy");
            Call(collision, "RequestEnemyPass", A);
            Call(collision, "ReleaseEnemyPass", A);
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.True, "겹친 채 종료하면 빠져나올 때까지 유지");
            Assert.That(playerCollider.excludeLayers.value & enemyMask, Is.EqualTo(enemyMask));
            yield return new WaitForFixedUpdate();
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.True);
            enemy.transform.position = player.transform.position + Vector3.right * 5;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.False);
            Assert.That(playerCollider.excludeLayers.value & enemyMask, Is.EqualTo(0));
        }

        [Test] public void ClearSkillPassAndFormChangeKeepRulesConsistent()
        {
            Call(collision, "RequestEnemyPass", A);
            Call(collision, "ClearSkillPass");
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.False);
            Assert.That(playerCollider.excludeLayers.value & LayerMask.GetMask("Enemy"), Is.EqualTo(0));
        }
    }
}
#endif
