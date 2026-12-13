#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class SkillLeapAdapterTests
    {
        private GameObject player, flowObject, wall;
        private Component state, flow;
        private AutoSkillSource source;
        private Behaviour movement;
        private Rigidbody2D body;
        private ISkillLeapReceiver receiver;
        private int basicAttacks;
        private void CountBasicAttack<T>(T request) => basicAttacks++;
        private static Type TypeOf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods()
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        [SetUp] public void Setup()
        {
            Time.timeScale = 1;
            flowObject = new GameObject("Leap flow"); flow = flowObject.AddComponent(TypeOf("SoulShift.Core.GameFlow")); Call(flow, "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
            source = (AutoSkillSource)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            if (source == null) source = (AutoSkillSource)player.AddComponent(TypeOf("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            Call(source, "Configure", flow);
            body = player.GetComponent<Rigidbody2D>(); movement = (Behaviour)player.GetComponent(TypeOf("SoulShift.Player.PlayerMovement"));
            receiver = (ISkillLeapReceiver)source.ResolveLeapReceiver();
        }
        [TearDown] public void Cleanup()
        {
            Time.timeScale = 1;
            if (wall != null) Object.DestroyImmediate(wall);
            if (player != null) Object.DestroyImmediate(player);
            if (flowObject != null) Object.DestroyImmediate(flowObject);
        }
        [UnityTest] public IEnumerator RealBodyMovesAndRestoresMovementOnLanding()
        {
            var start = body.position; var destination = start + Vector2.right * 2;
            Assert.That(receiver.TryBeginLeap(destination, out var operation), Is.True);
            Assert.That(movement.enabled, Is.False);
            Assert.That(receiver.TryBeginLeap(destination, out _), Is.False, "No overlapping movement owner");
            yield return new WaitForSeconds(.5f);
            Assert.That(operation.Advance(.5f, out var landing), Is.EqualTo(SkillLeapProgress.Landed));
            Assert.That(Vector2.Distance(landing, destination), Is.LessThan(.02f)); Assert.That(movement.enabled, Is.True);
        }
        [UnityTest] public IEnumerator SolidWallUsesActualLandingPosition()
        {
            var start = body.position;
            wall = new GameObject("Leap obstacle"); wall.transform.position = start + Vector2.right;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(.2f, 10f); Physics2D.SyncTransforms();
            Assert.That(receiver.TryBeginLeap(start + Vector2.right * 3, out var operation), Is.True);
            yield return new WaitForSeconds(.5f);
            Assert.That(operation.Advance(.5f, out var landing), Is.EqualTo(SkillLeapProgress.Landed));
            Assert.That(landing.x, Is.LessThan(wall.transform.position.x)); Assert.That(movement.enabled, Is.True);
        }
        [UnityTest] public IEnumerator PauseFreezesAndCancelRestoresDriver()
        {
            Assert.That(receiver.TryBeginLeap(body.position + Vector2.right * 3, out var operation), Is.True);
            Call(flow, "Pause"); var start = body.position;
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(body.position, Is.EqualTo(start)); Assert.That(operation.Advance(.1f, out _), Is.EqualTo(SkillLeapProgress.Pending));
            Call(flow, "Resume"); operation.Cancel(); Assert.That(movement.enabled, Is.True);
            Assert.That(operation.Advance(.1f, out _), Is.EqualTo(SkillLeapProgress.Cancelled));
        }
        [UnityTest] public IEnumerator StunCancelsLeapWithoutLanding()
        {
            Assert.That(receiver.TryBeginLeap(body.position + Vector2.right * 3, out var operation), Is.True);
            var status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects")); Call(status, "ApplyStun", 2f);
            yield return new WaitForFixedUpdate();
            Assert.That(operation.Advance(.1f, out _), Is.EqualTo(SkillLeapProgress.Cancelled)); Assert.That(movement.enabled, Is.True);
        }
        [Test] public void RepossessingSameBodyCancelsAndRestoresMovement()
        {
            Assert.That(receiver.TryBeginLeap(body.position + Vector2.right, out var operation), Is.True);
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
            Assert.That(operation.Advance(.1f, out _), Is.EqualTo(SkillLeapProgress.Cancelled)); Assert.That(movement.enabled, Is.True);
        }
        [Test] public void ResetCancelsMovementAndSoulRetainsOwnedLeap()
        {
            Assert.That(receiver.TryBeginLeap(body.position + Vector2.right, out var operation), Is.True);
            Call(state, "ResetForNewRun");
            Assert.That(operation.Advance(.1f, out _), Is.EqualTo(SkillLeapProgress.Cancelled)); Assert.That(movement.enabled, Is.True);
            Assert.That(receiver.TryBeginLeap(body.position + Vector2.right, out var soulLeap), Is.True, "Owned skills remain usable in soul form");
            soulLeap.Cancel();
        }
        [UnityTest] public IEnumerator SoulFormAlsoMovesTheActualPlayerRoot()
        {
            Call(state, "ResetForNewRun");
            var destination = body.position + Vector2.right * 2;
            Assert.That(receiver.TryBeginLeap(destination, out var operation), Is.True);
            yield return new WaitForSeconds(.5f);
            Assert.That(operation.Advance(.5f, out var landing), Is.EqualTo(SkillLeapProgress.Landed));
            Assert.That(Vector2.Distance(destination, landing), Is.LessThan(.02f)); Assert.That(movement.enabled, Is.True);
        }
        [UnityTest] public IEnumerator ProductionEnemyAdapterMovesAndRestoresBrain()
        {
            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"));
            try
            {
                enemy.transform.position = Vector2.left * 8; Physics2D.SyncTransforms();
                var enemySource = (AutoSkillSource)enemy.GetComponent(TypeOf("SoulShift.SkillsIntegration.EnemyAutoSkillSource"));
                if (enemySource == null) enemySource = (AutoSkillSource)enemy.AddComponent(TypeOf("SoulShift.SkillsIntegration.EnemyAutoSkillSource"));
                // #305 default (AD-Q09): an empty allow-list disables the installed source. This fixture tests the leap adapter, not install policy.
                enemySource.enabled = true;
                var distanceProperty = enemySource.GetType().GetProperty("ActivationDistance");
                distanceProperty?.SetValue(enemySource, 0f);
                Call(enemySource, "Configure", flow, null);
                var enemyReceiver = (ISkillLeapReceiver)enemySource.ResolveLeapReceiver();
                var brain = (Behaviour)enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyBrain2D"));
                var destination = (Vector2)enemy.transform.position + Vector2.right * 2;
                Assert.That(enemyReceiver.TryBeginLeap(destination, out var operation), Is.True); Assert.That(brain.enabled, Is.False);
                yield return new WaitForSeconds(.5f);
                Assert.That(operation.Advance(.5f, out var landing), Is.EqualTo(SkillLeapProgress.Landed));
                Assert.That(Vector2.Distance(destination, landing), Is.LessThan(.02f)); Assert.That(brain.enabled, Is.True);
                var status = enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyStatusEffects"));
                if (status == null) status = enemy.AddComponent(TypeOf("SoulShift.Enemies.EnemyStatusEffects"));
                Call(status, "ApplyStun", 2f);
                Assert.That(enemySource.CanStartNewCast, Is.False); Assert.That(enemySource.CanSimulate, Is.True);
            }
            finally { Object.DestroyImmediate(enemy); }
        }
        [UnityTest] public IEnumerator DisabledLiveEnemyRestoresChasingAndBasicAttack()
        {
            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"));
            var target = new GameObject("PoolReuseTarget");
            try
            {
                enemy.transform.position = Vector2.left * 8; Physics2D.SyncTransforms();
                var enemySource = (AutoSkillSource)enemy.GetComponent(TypeOf("SoulShift.SkillsIntegration.EnemyAutoSkillSource"));
                if (enemySource == null) enemySource = (AutoSkillSource)enemy.AddComponent(TypeOf("SoulShift.SkillsIntegration.EnemyAutoSkillSource"));
                // #305 default (AD-Q09): an empty allow-list disables the installed source. This fixture tests the leap adapter, not install policy.
                enemySource.enabled = true;
                enemySource.GetType().GetProperty("ActivationDistance")?.SetValue(enemySource, 0f);
                Call(enemySource, "Configure", flow, null);
                var brain = (Behaviour)enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyBrain2D"));
                target.transform.position = enemy.transform.position + Vector3.right * 8;
                Call(brain, "SetTarget", target.transform);
                basicAttacks = 0;
                var attackEvent = brain.GetType().GetEvent("AttackRequested");
                var countMethod = GetType().GetMethod("CountBasicAttack", BindingFlags.Instance | BindingFlags.NonPublic)
                    .MakeGenericMethod(attackEvent.EventHandlerType.GetGenericArguments()[0]);
                attackEvent.AddEventHandler(brain, Delegate.CreateDelegate(attackEvent.EventHandlerType, this, countMethod));
                var leap = (ISkillLeapReceiver)enemySource.ResolveLeapReceiver();
                Assert.That(leap.TryBeginLeap((Vector2)enemy.transform.position + Vector2.right, out var operation), Is.True);
                Assert.That(brain.enabled, Is.False);
                enemy.SetActive(false);
                Assert.That(operation.Advance(.1f, out _), Is.EqualTo(SkillLeapProgress.Cancelled));
                Assert.That(brain.enabled, Is.True, "Restore driver enabled flag while inactive, so pool reuse can resume it");
                enemy.SetActive(true);
                yield return new WaitForFixedUpdate();
                Assert.That(brain.GetType().GetProperty("State").GetValue(brain).ToString(), Is.EqualTo("Chasing"));
                Assert.That(enemy.GetComponent<Rigidbody2D>().linearVelocity.sqrMagnitude, Is.GreaterThan(0));
                // Move a collider-free target into range; do not teleport overlapping rigidbodies.
                target.transform.position = enemy.transform.position + Vector3.right * .1f;
                brain.SendMessage("FixedUpdate", SendMessageOptions.RequireReceiver);
                Assert.That(brain.GetType().GetProperty("State").GetValue(brain).ToString(), Is.EqualTo("Attacking"));
                Assert.That(basicAttacks, Is.GreaterThan(0), "Basic attack requests resume after pool reactivation");
            }
            finally { Object.DestroyImmediate(target); Object.DestroyImmediate(enemy); }
        }
        [Test] public void PlayerStunAndKnockbackDoNotBlockAutomaticCastGate()
        {
            var status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            Call(status, "ApplyStun", 2f);
            Assert.That(source.CanSimulate, Is.True);
            Assert.That(source.CanStartNewCast, Is.True, "Player stun restricts movement only");
            Call(status, "ApplyKnockback", Vector2.right, 1f, .2f);
            Assert.That(source.CanStartNewCast, Is.True);
        }
        [Test] public void Production202ReceiversRespectBodySoulAndInvincibility()
        {
            var damage = (IDamageable)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerSkillDamageReceiver"));
            var stun = (ISkillStunReceiver)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerStunSkillReceiver"));
            var slow = (ISkillSlowReceiver)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerSlowSkillReceiver"));
            var knock = (ISkillKnockbackReceiver)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerKnockbackSkillReceiver"));
            Assert.That(damage, Is.Not.Null); Assert.That(stun, Is.Not.Null); Assert.That(slow, Is.Not.Null); Assert.That(knock, Is.Not.Null);
            Assert.That(damage.TryTakeDamage(new DamageInfo(5)), Is.True);
            Assert.That(stun.TryStun(1, player), Is.True); Assert.That(slow.TryApplySkillSlow(.7f, 1, player), Is.True); Assert.That(knock.TryKnockback(Vector2.right, 1), Is.True);
            Call(state, "GrantInvincibility", 1f); Assert.That(stun.TryStun(1, player), Is.False); Assert.That(damage.TryTakeDamage(new DamageInfo(5)), Is.False);
            Call(state, "ResetForNewRun"); Assert.That(stun.TryStun(1, player), Is.False); Assert.That(knock.TryKnockback(Vector2.right, 1), Is.False);
        }
    }
}
#endif
