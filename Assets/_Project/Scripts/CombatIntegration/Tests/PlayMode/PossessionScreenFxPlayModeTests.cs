#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Combat.Tests
{
    /// <summary>빙의 1회당 흔들림·플래시 1회, 겹친 흔들림의 복귀, 정지·새 런·게임 오버에서의 정리를 확인한다(#347).</summary>
    public sealed class PossessionScreenFxPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Component shake;
        private Component follow;
        private Component possession;
        private Component fx;
        private float previousScale;
        private bool previousIgnore;

        private static Type Core(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Call(object instance, string name, params object[] args) => instance.GetType().GetMethods(Any)
            .First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(instance, args);
        private static T Prop<T>(object instance, string name) => (T)instance.GetType().GetProperty(name, Any).GetValue(instance);
        private static void Set(object instance, string name, object value) => instance.GetType().GetField(name, Any).SetValue(instance, value);
        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }

        [SetUp]
        public void SetUp()
        {
            previousScale = Time.timeScale;
            previousIgnore = LogAssert.ignoreFailingMessages;
            // PossessionSystem은 입력 액션이 비어 있으면 오류 로그를 남긴다. 이 테스트의 관심사가 아니다.
            LogAssert.ignoreFailingMessages = true;
            Time.timeScale = 1f;

            flow = Keep(new GameObject("FxTestFlow")).AddComponent(Core("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");

            // 필드를 연결한 뒤에 Awake가 돌도록 꺼 둔 채 만든다.
            var cameraObject = Keep(new GameObject("FxTestCamera", typeof(Camera)));
            cameraObject.SetActive(false);
            follow = cameraObject.AddComponent(Core("SoulShift.Core.CameraFollow2D"));
            shake = cameraObject.AddComponent(Core("SoulShift.Core.CameraShake"));
            Set(shake, "gameFlow", flow);
            Set(shake, "follow", follow);
            cameraObject.SetActive(true);

            var playerObject = Keep(new GameObject("FxTestPlayer"));
            playerObject.SetActive(false);
            possession = playerObject.AddComponent(Core("SoulShift.Player.PossessionSystem"));
            fx = playerObject.AddComponent(Core("SoulShift.Combat.PossessionScreenFx"));
            playerObject.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = previousScale;
            LogAssert.ignoreFailingMessages = previousIgnore;
        }

        private void Possess()
        {
            var handler = (Delegate)possession.GetType().GetField("Possessed", Any).GetValue(possession);
            // 구독자가 없으면 델리게이트가 null이다(= 아무도 반응하지 않음).
            handler?.DynamicInvoke(null, Enum.ToObject(Core("SoulShift.Player.PossessionKind"), 0));
        }

        private bool Shaking => Prop<bool>(shake, "IsShaking");
        private bool Flashing => Prop<bool>(fx, "IsFlashing");
        private int FlashCount => Prop<int>(fx, "FlashCount");
        private int ShakeCount => Prop<int>(fx, "ShakeRequestCount");
        private float Opacity => Prop<float>(fx, "CurrentOpacity");
        private Vector2 Offset => Prop<Vector2>(follow, "ShakeOffset");

        [UnityTest]
        public IEnumerator Possession_StartsOneShakeAndOneFlash_ThenReturnsToOrigin()
        {
            Possess();
            yield return null;

            Assert.That(ShakeCount, Is.EqualTo(1));
            Assert.That(FlashCount, Is.EqualTo(1));
            Assert.That(Shaking, Is.True);
            Assert.That(Flashing, Is.True);
            Assert.That(Opacity, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.35f), "플래시는 접근성 상한을 넘지 않는다.");

            yield return new WaitForSeconds(0.6f);

            Assert.That(Shaking, Is.False);
            Assert.That(Flashing, Is.False);
            Assert.That(Opacity, Is.Zero);
            Assert.That(Offset, Is.EqualTo(Vector2.zero), "흔들림이 끝나면 카메라가 원위치로 돌아온다.");
            Assert.That(FlashCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator OverlappingBossShake_StillReturnsToOrigin_AndDoesNotAddShake()
        {
            // 보스 등장급 흔들림(0.5초)이 진행 중일 때 빙의가 와도 CameraShake는 하나만 유지하고, 끝나면 0으로 돌아온다.
            Call(shake, "Shake", Enum.Parse(Core("SoulShift.Core.ShakeLevel"), "Boss"));
            yield return null;
            var before = Prop<float>(shake, "Remaining");
            Possess();
            yield return null;
            Assert.That(Prop<float>(shake, "Remaining"), Is.LessThanOrEqualTo(before + 0.0001f), "약한 요청이 진행 중인 강한 흔들림을 늘리지 않는다.");
            Assert.That(FlashCount, Is.EqualTo(1), "플래시는 흔들림과 별개로 1회 재생된다.");

            yield return new WaitForSeconds(0.8f);

            Assert.That(Shaking, Is.False);
            Assert.That(Offset, Is.EqualTo(Vector2.zero));
        }

        [UnityTest]
        public IEnumerator Pause_ClearsShakeAndFlash_AndNothingRemainsAfterResume()
        {
            Possess();
            yield return null;
            Assert.That(Shaking && Flashing, Is.True);

            Call(flow, "Pause");
            yield return null;
            Assert.That(Shaking, Is.False);
            Assert.That(Flashing, Is.False);
            Assert.That(Opacity, Is.Zero);
            Assert.That(Offset, Is.EqualTo(Vector2.zero));

            Call(flow, "Resume");
            yield return new WaitForSeconds(0.1f);
            Assert.That(Shaking, Is.False, "재개해도 지워진 흔들림이 되살아나지 않는다.");
            Assert.That(Flashing, Is.False);
        }

        [UnityTest]
        public IEnumerator PossessionWhilePaused_PlaysNothing()
        {
            Call(flow, "Pause");
            yield return null;
            Possess();
            yield return null;

            Assert.That(ShakeCount, Is.Zero);
            Assert.That(FlashCount, Is.Zero);
            Assert.That(Shaking, Is.False);
            Assert.That(Opacity, Is.Zero);
        }

        [UnityTest]
        public IEnumerator GameOver_ThenNewRun_ClearsEverything()
        {
            Possess();
            yield return null;
            Call(flow, "GameOver");
            yield return null;
            Assert.That(Shaking, Is.False);
            Assert.That(Flashing, Is.False);
            Assert.That(Opacity, Is.Zero);
            Assert.That(Offset, Is.EqualTo(Vector2.zero));

            Call(flow, "BackToStart");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Shaking, Is.False);
            Assert.That(Flashing, Is.False, "새 런에 이전 런의 플래시가 남지 않는다.");
            Possess();
            yield return null;
            Assert.That(FlashCount, Is.EqualTo(2), "새 런의 첫 빙의는 간격 제한 없이 재생된다.");
        }

        [UnityTest]
        public IEnumerator HitStopLikeTimeScaleZero_FreezesFlashClock_AndResumes()
        {
            Possess();
            yield return null;
            Time.timeScale = 0f; // 히트스톱(#348)과 같은 timeScale 0 상태
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Flashing, Is.True, "정지된 동안 플래시 시간이 흐르지 않는다.");
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(Flashing, Is.False);
            Assert.That(Offset, Is.EqualTo(Vector2.zero));
        }

        [UnityTest]
        public IEnumerator RapidSecondPossession_DoesNotRestartFlash()
        {
            Possess();
            yield return null;
            Possess();
            yield return null;
            Assert.That(FlashCount, Is.EqualTo(1), "최소 간격 안의 연속 빙의는 플래시를 다시 시작하지 않는다(초당 3회 제한).");
        }

        [UnityTest]
        public IEnumerator DisabledFx_PlaysNothing()
        {
            Set(fx, "fxEnabled", false);
            Possess();
            yield return null;
            Assert.That(ShakeCount, Is.Zero);
            Assert.That(FlashCount, Is.Zero);
            Assert.That(Shaking, Is.False);
        }

        [UnityTest]
        public IEnumerator DisablingComponent_RemovesOverlayAndUnsubscribes()
        {
            Possess();
            yield return null;
            ((Behaviour)fx).enabled = false;
            Assert.That(Opacity, Is.Zero);
            var before = FlashCount;
            Possess();
            Assert.That(FlashCount, Is.EqualTo(before), "비활성이면 빙의 이벤트에 반응하지 않는다.");
        }
    }
}
#endif
