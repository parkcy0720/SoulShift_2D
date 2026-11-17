#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    /// <summary>상점 순간이동 입구(PlayerMovement.TryTeleport, #415, 01 §18.1)를 실제 Player 프리팹과 물리로 확인한다.</summary>
    public sealed class PlayerTeleportPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const int East = 6; // 아래부터 시계방향 S, SW, W, NW, N, NE, E, SE
        private GameObject player, flow, view, wall, mover;
        private Component movement;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            flow = new GameObject("Teleport Test Flow");
            Call(flow.AddComponent(GameType("SoulShift.Core.GameFlow")), "StartGame");
            var setup = new GameObject("Teleport Test Setup");
            setup.SetActive(false);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), setup.transform);
            player.transform.position = new Vector3(50f, 50f);
            player.transform.SetParent(null);
            Object.DestroyImmediate(setup);
            view = new GameObject("Teleport Test Camera");
            view.tag = "MainCamera";
            view.transform.position = player.transform.position + Vector3.back * 10f;
            view.AddComponent<Camera>().orthographic = true;
            movement = player.GetComponent(GameType("SoulShift.Player.PlayerMovement"));
        }

        [TearDown]
        public void TearDown()
        {
            if (mover != null) Object.DestroyImmediate(mover);
            if (wall != null) Object.DestroyImmediate(wall);
            if (view != null) Object.DestroyImmediate(view);
            if (player != null) Object.DestroyImmediate(player);
            if (flow != null) Object.DestroyImmediate(flow);
            Time.timeScale = priorScale;
        }

        [UnityTest]
        public IEnumerator OpenSpaceMovesFullDistanceInFacingDirection()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;

            var result = Teleport(4f, out var destination);

            Assert.That(result, Is.True);
            Assert.That(destination.x - origin.x, Is.EqualTo(4f).Within(0.001f));
            Assert.That(destination.y, Is.EqualTo(origin.y).Within(0.001f));
            Assert.That(player.transform.position.x, Is.EqualTo(destination.x).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator WallStopsTeleportJustBeforeIt()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;
            yield return MakeWall(origin + Vector2.right * 2.5f); // 왼쪽 면이 origin.x + 2.0

            var result = Teleport(4f, out var destination);

            Assert.That(result, Is.True);
            Assert.That(destination.x - origin.x, Is.GreaterThan(0f).And.LessThan(2f), "벽 앞에서 멈춰야 한다");
            Assert.That(player.GetComponent<Collider2D>().bounds.max.x, Is.LessThanOrEqualTo(origin.x + 2.0001f), "벽에 파묻히면 안 된다");
        }

        [UnityTest]
        public IEnumerator NoRoomStillCountsAsUsedWithoutMoving()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;
            var halfWidth = player.GetComponent<Collider2D>().bounds.extents.x;
            yield return MakeWall(origin + Vector2.right * (halfWidth + 0.5f + 0.01f)); // 거의 맞닿은 벽

            var result = Teleport(4f, out var destination);

            Assert.That(result, Is.True, "이동할 공간이 없어도 사용은 성립(아이템 소비)");
            Assert.That(destination.x - origin.x, Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator PassesThroughMovingBodiesSuchAsEnemies()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;
            mover = new GameObject("Teleport Test Enemy");
            mover.transform.position = origin + Vector2.right * 2f;
            var rigidbody = mover.AddComponent<Rigidbody2D>();
            rigidbody.gravityScale = 0f;
            mover.AddComponent<BoxCollider2D>().size = new Vector2(1f, 2f);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            Teleport(4f, out var destination);

            Assert.That(destination.x - origin.x, Is.EqualTo(4f).Within(0.001f), "움직이는 충돌체는 통과한다");
        }

        [UnityTest]
        public IEnumerator DoesNotLandInsideEnemyRightAhead()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;
            var halfWidth = player.GetComponent<Collider2D>().bounds.extents.x;
            mover = new GameObject("Teleport Test Enemy");
            mover.transform.position = origin + Vector2.right * 4f; // 도착 지점(4)에 적이 있다
            var rigidbody = mover.AddComponent<Rigidbody2D>();
            rigidbody.gravityScale = 0f;
            mover.AddComponent<BoxCollider2D>().size = new Vector2(1f, 2f);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            var result = Teleport(4f, out var destination);

            Assert.That(result, Is.True);
            Assert.That(destination.x + halfWidth, Is.LessThanOrEqualTo(origin.x + 3.5f + 0.0001f), "적 왼쪽 면(3.5) 앞까지만 간다");
            Assert.That(destination.x - origin.x, Is.GreaterThan(0f), "물러난 만큼은 이동한다");
        }

        [UnityTest]
        public IEnumerator DisabledMovementCannotTeleport()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;
            ((Behaviour)movement).enabled = false;

            var result = Teleport(4f, out _);

            Assert.That(result, Is.False, "이동 컴포넌트가 꺼져 있으면 사용하지 않는다");
            Assert.That(player.transform.position.x, Is.EqualTo(origin.x).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator SoulFormCanTeleportAndConsumes()
        {
            yield return null; // 시작 상태는 영혼
            var origin = (Vector2)player.transform.position;

            var result = Teleport(4f, out var destination);

            Assert.That(result, Is.True, "영혼 상태에서도 순간이동은 사용할 수 있다(01 §18.1, 막는 상품은 체력 포션뿐)");
            Assert.That((destination - origin).magnitude, Is.EqualTo(4f).Within(0.001f), "열린 공간이면 최대 거리만큼 이동한다");
        }

        [UnityTest]
        public IEnumerator WallBehindManyMovingBodiesIsStillDetected()
        {
            yield return EnterBodyFacingEast();
            var origin = (Vector2)player.transform.position;
            var halfWidth = player.GetComponent<Collider2D>().bounds.extents.x;
            mover = new GameObject("Teleport Test Enemies");
            for (var i = 0; i < 12; i++)
            {
                var enemy = new GameObject("Dense Enemy " + i);
                enemy.transform.SetParent(mover.transform);
                enemy.transform.position = origin + Vector2.right * (0.6f + i * 0.12f); // 0.6~1.92
                enemy.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                enemy.AddComponent<BoxCollider2D>().size = new Vector2(0.2f, 0.2f);
            }

            yield return MakeWall(origin + Vector2.right * 3f); // 두께 1, 왼쪽 면 2.5

            var result = Teleport(4f, out var destination);

            Assert.That(result, Is.True);
            Assert.That(destination.x + halfWidth, Is.LessThanOrEqualTo(origin.x + 2.5f + 0.0001f), "적 충돌체가 많아도 뒤의 벽을 넘지 않는다");
        }

        [Test]
        public void ClearDistanceRules()
        {
            var rules = GameType("SoulShift.Player.PlayerTeleportRules");
            var method = rules.GetMethod("ClearDistance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            float Clear(float max, float wall, float skin = 0.02f) => (float)method.Invoke(null, new object[] { max, wall, skin });

            Assert.That(Clear(4f, float.PositiveInfinity), Is.EqualTo(4f));
            Assert.That(Clear(4f, 10f), Is.EqualTo(4f), "벽이 멀면 최대 거리");
            Assert.That(Clear(4f, 2f), Is.EqualTo(1.98f).Within(0.0001f), "벽 앞 여유를 둔다");
            Assert.That(Clear(4f, 0f), Is.EqualTo(0f), "맞닿아 있으면 0");
            Assert.That(Clear(4f, 0.01f), Is.EqualTo(0f), "여유보다 가까우면 0 아래로 내려가지 않는다");
            Assert.That(Clear(0f, 2f), Is.EqualTo(0f));
        }

        private IEnumerator EnterBodyFacingEast()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Mage.asset"));
            yield return null;
            movement.GetType().GetMethod("FaceDirection", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, new object[] { East });
            yield return new WaitForFixedUpdate();
        }

        private IEnumerator MakeWall(Vector2 center)
        {
            wall = new GameObject("Teleport Test Wall");
            wall.transform.position = center;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 6f); // Rigidbody 없는 정적 충돌체
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
        }

        private bool Teleport(float distance, out Vector2 destination)
        {
            var args = new object[] { distance, null };
            var result = (bool)movement.GetType().GetMethod("TryTeleport").Invoke(movement, args);
            destination = (Vector2)args[1];
            return result;
        }

        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name).Invoke(owner, args);
    }
}
#endif
