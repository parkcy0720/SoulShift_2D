using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>보스 등장 카메라 초점(CameraFollow2D.SetFocus/ClearFocus) 시험. 어셈블리 참조 없이 리플렉션으로 쓴다.</summary>
    public sealed class CameraFollowFocusPlayModeTests
    {
        private GameObject cameraObject;
        private GameObject player;
        private GameObject boss;
        private Component follow;

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        [SetUp]
        public void SetUp()
        {
            player = new GameObject("FocusPlayer");
            player.transform.position = Vector3.zero;
            boss = new GameObject("FocusBoss");
            boss.transform.position = new Vector3(6f, 4f, 0f);

            cameraObject = new GameObject("FocusCamera", typeof(Camera));
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.SetActive(false);
            follow = cameraObject.AddComponent(FindType("SoulShift.Core.CameraFollow2D"));
            follow.GetType().GetField("target", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(follow, player.transform);
            cameraObject.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(cameraObject);
            Object.Destroy(player);
            Object.Destroy(boss);
        }

        private void SetFocus(Transform t, float seconds) =>
            follow.GetType().GetMethod("SetFocus").Invoke(follow, new object[] { t, seconds });

        private void ClearFocus(float seconds) =>
            follow.GetType().GetMethod("ClearFocus").Invoke(follow, new object[] { seconds });

        private Vector2 CameraXY => cameraObject.transform.position;

        private static IEnumerator WaitFor(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), message);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator CinematicFocusAdvancesWithExplicitTimeWhileGameplayIsPaused()
        {
            yield return null;
            var previous = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                SetFocus(boss.transform, .2f);
                var advance = follow.GetType().GetMethod("AdvanceCinematicFocus");
                Assert.IsNotNull(advance);
                for (var i = 0; i < 90; i++) advance.Invoke(follow, new object[] { 1f / 60f });
                Assert.That((CameraXY - (Vector2)boss.transform.position).magnitude, Is.LessThan(.05f));
                ClearFocus(.2f);
                var stopped = CameraXY;
                advance.Invoke(follow, new object[] { .2f });
                Assert.That(CameraXY, Is.EqualTo(stopped), "초점 해제 후에는 일반 플레이어 추적을 실제 시간으로 강제 진행하지 않는다.");
            }
            finally { Time.timeScale = previous; }
        }
        [UnityTest, Timeout(20000)]
        public IEnumerator Focus_MovesCameraToTarget_ThenClearReturnsToPlayer()
        {
            yield return null;
            Assert.That(CameraXY.magnitude, Is.LessThan(0.1f), "처음엔 플레이어 위치");

            SetFocus(boss.transform, 0.2f);
            yield return WaitFor(() => (CameraXY - (Vector2)boss.transform.position).magnitude < 0.1f, 3f, "카메라가 보스 중앙으로 이동");

            // 플레이어가 움직여도 초점이 걸려 있으면 보스에 머문다.
            player.transform.position = new Vector3(-3f, 0f, 0f);
            yield return new WaitForSeconds(0.2f);
            Assert.That((CameraXY - (Vector2)boss.transform.position).magnitude, Is.LessThan(0.1f));

            ClearFocus(0.2f);
            yield return WaitFor(() => (CameraXY - (Vector2)player.transform.position).magnitude < 0.1f, 3f, "카메라가 플레이어로 복귀");
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator Focus_TargetDestroyed_FallsBackToPlayer()
        {
            yield return null;
            SetFocus(boss.transform, 0.1f);
            yield return WaitFor(() => (CameraXY - (Vector2)boss.transform.position).magnitude < 0.1f, 3f, "보스로 이동");

            Object.Destroy(boss);
            yield return WaitFor(() => (CameraXY - (Vector2)player.transform.position).magnitude < 0.1f, 3f, "초점 대상이 사라지면 플레이어로 돌아옴");
        }

        private bool IsReturning => (bool)follow.GetType().GetProperty("IsReturning").GetValue(follow);

        [UnityTest, Timeout(20000)]
        public IEnumerator Review_ReturnEndsByTime_EvenWhileThePlayerKeepsMoving()
        {
            yield return null;
            SetFocus(boss.transform, 0.2f);
            yield return WaitFor(() => (CameraXY - (Vector2)boss.transform.position).magnitude < 0.1f, 3f, "보스로 이동");

            // 보스 연출이 끝나면 이동 잠금이 풀려 WASD를 계속 누른다. 초당 4유닛으로 계속 움직이는 플레이어.
            ClearFocus(0.5f);
            Assert.That(IsReturning, Is.True, "복귀 시작");
            float end = Time.realtimeSinceStartup + 3.4f; // 상한 = 0.5초 × 6 = 3초
            while (Time.realtimeSinceStartup < end)
            {
                player.transform.position += Vector3.left * (4f * Time.deltaTime);
                yield return null;
            }

            Assert.That(IsReturning, Is.False, "거리가 못 줄어도 정해진 시간(보간 시간의 6배)이 지나면 복귀가 끝난다");
            // 기본 추적 보간(0.12초)으로 돌아왔으므로 움직이는 플레이어를 가까이 따라간다(긴 보간이면 2유닛 가까이 뒤처진다).
            Assert.That((CameraXY - (Vector2)player.transform.position).magnitude, Is.LessThan(1.0f));
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator Review_StationaryPlayer_StillEndsTheReturnQuickly()
        {
            yield return null;
            SetFocus(boss.transform, 0.2f);
            yield return WaitFor(() => (CameraXY - (Vector2)boss.transform.position).magnitude < 0.1f, 3f, "보스로 이동");
            ClearFocus(0.3f);
            yield return WaitFor(() => !IsReturning, 3f, "정지한 플레이어에게도 복귀가 끝난다");
            Assert.That((CameraXY - (Vector2)player.transform.position).magnitude, Is.LessThan(0.3f));
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator ClearFocus_WithoutFocus_DoesNothing()
        {
            yield return null;
            ClearFocus(0.5f);
            yield return null;
            Assert.That(CameraXY.magnitude, Is.LessThan(0.1f));
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator EntranceFramingOffset_IsAppliedAndClearedBeforePlayerReturn()
        {
            yield return null;
            var offset = new Vector2(0f, 1.5f);
            follow.GetType().GetMethod("SetFocusWithOffset").Invoke(follow, new object[] { boss.transform, offset, .1f });
            yield return WaitFor(() => Vector2.Distance(CameraXY, (Vector2)boss.transform.position + offset) < .1f, 3f, "보스 이펙트 구도로 이동");
            ClearFocus(.1f);
            yield return WaitFor(() => Vector2.Distance(CameraXY, player.transform.position) < .1f, 3f, "복귀에 보스 오프셋이 남지 않는다");
        }
    }
}
