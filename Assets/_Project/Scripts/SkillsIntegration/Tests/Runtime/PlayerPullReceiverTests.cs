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

namespace SoulShift.SkillsIntegration.Tests
{
    /// <summary>#362: 플레이어 끌어당김 수신(가짜 호출자). 실제 Player 프리팹으로 육체·영혼 규칙, 벽 통과 금지, 원복을 확인한다.</summary>
    public sealed class PlayerPullReceiverTests
    {
        private GameObject player, wall;
        private Component movement, status, state;
        private Rigidbody2D body;

        private static Type TypeOf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods()
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string property) => (T)target.GetType().GetProperty(property).GetValue(target);

        private static readonly object Boss = new object(), Other = new object();
        private bool IsPulled => Get<bool>(movement, "IsPulled");
        private bool Pull(object src, Vector2 target, float speed, float seconds, PullKind kind) =>
            (bool)Call(status, "BeginPull", src, target, speed, seconds, kind);

        [SetUp] public void Setup()
        {
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            movement = player.GetComponent(TypeOf("SoulShift.Player.PlayerMovement"));
            status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            body = player.GetComponent<Rigidbody2D>();
            player.transform.position = Vector3.zero;
        }

        [TearDown] public void Cleanup()
        {
            Time.timeScale = 1f;
            if (wall != null) Object.DestroyImmediate(wall);
            if (player != null) Object.DestroyImmediate(player);
        }

        private void EnterBody() => Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));

        private void MakeWall(string layer, float x)
        {
            wall = new GameObject("Wall") { layer = LayerMask.NameToLayer(layer) };
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 20f);
            wall.transform.position = new Vector3(x, 0f, 0f);
            Physics2D.SyncTransforms();
        }

        private void ResetPosition()
        {
            body.position = Vector2.zero;
            player.transform.position = Vector3.zero;
            Physics2D.SyncTransforms();
        }

        private static IEnumerator Fixed(int n) { for (var i = 0; i < n; i++) yield return new WaitForFixedUpdate(); }

        private void Listen(Action<object, PullEndReason> handler) =>
            movement.GetType().GetEvent("PullEnded").AddEventHandler(movement, handler);

        [Test] public void NoCallLeavesMovementUntouched()
        {
            EnterBody();
            Assert.That(IsPulled, Is.False);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero));
        }

        [Test] public void BodyAcceptsChainAndSoulAbsorb()
        {
            EnterBody();
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain), Is.True);
            Assert.That(IsPulled, Is.True);
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.SoulAbsorb), Is.True);
        }

        [Test] public void SoulAcceptsOnlySoulAbsorbAndStaysImmuneToOtherEffects()
        {
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain), Is.False, "영혼은 사슬 당기기를 받지 않는다");
            Assert.That(IsPulled, Is.False);
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.SoulAbsorb), Is.True);
            Assert.That(Call(status, "ApplyStun", 1f), Is.False);
            Assert.That(Call(status, "ApplySlow", 0.5f, 1f), Is.False);
            Assert.That(Call(status, "ApplyKnockback", Vector2.left, 2f, 0.15f), Is.False);
            Assert.That(IsPulled, Is.True, "면역으로 거부된 효과가 끌림을 끊지 않는다");
        }

        [Test] public void InvalidArgumentsAreRejected()
        {
            EnterBody();
            Assert.That(Pull(null, Vector2.right, 6f, 1f, PullKind.Chain), Is.False);
            Assert.That(Pull(Boss, Vector2.right, 0f, 1f, PullKind.Chain), Is.False);
            Assert.That(Pull(Boss, Vector2.right, 6f, 0f, PullKind.Chain), Is.False);
            Assert.That(Pull(Boss, new Vector2(float.NaN, 0), 6f, 1f, PullKind.Chain), Is.False);
            Assert.That(IsPulled, Is.False);
        }

        [Test] public void PossessionInvincibilityRejectsPull()
        {
            EnterBody();
            Call(state, "GrantInvincibility", 1f);
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain), Is.False);
            Call(state, "ClearInvincibility");
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain), Is.True);
        }

        [Test] public void SameSourceUpdatesAndOtherSourceReplaces()
        {
            EnterBody();
            PullEndReason? reason = null;
            object ended = null;
            Listen((o, r) => { ended = o; reason = r; });
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain);
            Pull(Boss, Vector2.up * 5, 6f, 1f, PullKind.Chain);
            Assert.That(reason, Is.Null, "같은 호출자의 재호출은 끝내지 않고 값만 바꾼다");
            Pull(Other, Vector2.left * 5, 6f, 1f, PullKind.Chain);
            Assert.That(ended, Is.SameAs(Boss));
            Assert.That(reason, Is.EqualTo(PullEndReason.Replaced));
            Call(status, "EndPull", Boss);
            Assert.That(IsPulled, Is.True, "소유자가 아닌 호출자의 EndPull은 무시");
            Call(status, "EndPull", Other);
            Assert.That(IsPulled, Is.False);
            Assert.That(reason, Is.EqualTo(PullEndReason.Cancelled));
        }

        [UnityTest] public IEnumerator BodyIsPulledToTargetAndArrives()
        {
            EnterBody();
            PullEndReason? reason = null;
            Listen((o, r) => reason = r);
            Pull(Boss, new Vector2(3f, 0f), 10f, 3f, PullKind.Chain);
            yield return Fixed(60);
            Assert.That(IsPulled, Is.False);
            Assert.That(reason, Is.EqualTo(PullEndReason.Arrived));
            Assert.That(body.position.x, Is.EqualTo(3f).Within(0.2f));
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.5f), "도착 후 일반 이동으로 돌아와 정지");
        }

        [UnityTest] public IEnumerator ExpiresAfterMaxSeconds()
        {
            EnterBody();
            PullEndReason? reason = null;
            Listen((o, r) => reason = r);
            Pull(Boss, new Vector2(100f, 0f), 2f, 0.2f, PullKind.Chain);
            yield return Fixed(30);
            Assert.That(IsPulled, Is.False);
            Assert.That(reason, Is.EqualTo(PullEndReason.Expired));
            Assert.That(body.position.x, Is.LessThan(1f));
        }

        [UnityTest] public IEnumerator BodyDoesNotPassMapBoundaryOrObstacle()
        {
            EnterBody();
            MakeWall("MapBoundary", 3f);
            Pull(Boss, new Vector2(10f, 0f), 8f, 1.5f, PullKind.Chain);
            yield return Fixed(60);
            Assert.That(body.position.x, Is.LessThan(2.6f), "맵 경계 통과 금지");

            Object.DestroyImmediate(wall);
            MakeWall("Obstacle", 3f);
            ResetPosition();
            Pull(Boss, new Vector2(10f, 0f), 8f, 1.5f, PullKind.Chain);
            yield return Fixed(60);
            Assert.That(body.position.x, Is.LessThan(2.6f), "육체는 장애물 통과 금지");
        }

        [UnityTest] public IEnumerator SoulPassesObstacleButNotMapBoundary()
        {
            MakeWall("Obstacle", 3f);
            Pull(Boss, new Vector2(6f, 0f), 8f, 2f, PullKind.SoulAbsorb);
            yield return Fixed(60);
            Assert.That(body.position.x, Is.GreaterThan(5.5f), "영혼은 돌(Obstacle) 통과 규칙을 따른다");

            Object.DestroyImmediate(wall);
            MakeWall("MapBoundary", 3f);
            ResetPosition();
            Pull(Boss, new Vector2(10f, 0f), 8f, 1.5f, PullKind.SoulAbsorb);
            yield return Fixed(60);
            Assert.That(body.position.x, Is.LessThan(2.6f), "영혼도 맵 경계는 통과 금지");
        }

        [Test] public void StunAndKnockbackCancelBodyPull()
        {
            EnterBody();
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain);
            Call(status, "ApplyStun", 0.5f);
            Assert.That(IsPulled, Is.False);
            Call(status, "ClearAll");
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain);
            Call(status, "ApplyKnockback", Vector2.left, 1f, 0.15f);
            Assert.That(IsPulled, Is.False);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity").x, Is.LessThan(0f), "밀쳐내기가 원래대로 적용");
        }

        [Test] public void FormChangeAndNewRunClearPull()
        {
            EnterBody();
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain);
            EnterBody(); // 육체→육체 직접 빙의
            Assert.That(IsPulled, Is.False, "빙의 전환은 끌림을 해제");
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain);
            Call(movement, "ResetForNewRun");
            Assert.That(IsPulled, Is.False);
            Call(state, "ResetForNewRun");
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.SoulAbsorb);
            Call(state, "ResetForNewRun");
            Assert.That(IsPulled, Is.False, "새 런은 영혼 끌림도 해제");
            Assert.That(Get<Vector2>(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero));
        }

        [Test] public void DisableClearsPullAndVelocity()
        {
            EnterBody();
            Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain);
            ((Behaviour)movement).enabled = false;
            Assert.That(IsPulled, Is.False);
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            ((Behaviour)movement).enabled = true;
            Assert.That(IsPulled, Is.False);
        }

        [UnityTest] public IEnumerator PauseHoldsPullAndResumeContinues()
        {
            EnterBody();
            Pull(Boss, new Vector2(100f, 0f), 5f, 1f, PullKind.Chain);
            yield return Fixed(5);
            var x = body.position.x;
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            Assert.That(body.position.x, Is.EqualTo(x).Within(0.001f));
            Assert.That(IsPulled, Is.True, "정지 중에는 시간도 세지 않는다");
            Time.timeScale = 1f;
            yield return Fixed(5);
            Assert.That(body.position.x, Is.GreaterThan(x));
        }

        [UnityTest] public IEnumerator SoulReturnAfterHpZeroRejectsPull()
        {
            EnterBody();
            Call(state, "TakeDamage", 99999f);
            yield return null;
            Assert.That(Get<bool>(state, "IsGameOverRequested"), Is.False, "HP 0은 영혼 복귀다(#620)");
            Assert.That(Get<object>(state, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That(Pull(Boss, Vector2.right * 5, 6f, 1f, PullKind.Chain), Is.False, "영혼은 사슬 당기기를 받지 않는다");
        }
    }
}
#endif
