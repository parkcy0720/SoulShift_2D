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

        [UnityTest, Timeout(20000)]
        public IEnumerator ClearFocus_WithoutFocus_DoesNothing()
        {
            yield return null;
            ClearFocus(0.5f);
            yield return null;
            Assert.That(CameraXY.magnitude, Is.LessThan(0.1f));
        }
    }
}
