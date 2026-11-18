#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>타격 히트스톱(CombatImpactFeedback)과 피격 붉은 화면(PlayerHurtScreenFlash) 시험. 어셈블리 참조 없이 리플렉션으로 쓴다.</summary>
    public sealed class HitStopFeedbackPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Component feedback;
        private EnemyHealth health;
        private GameObject playerSource;

        private static Type Core(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Call(object instance, string name, params object[] args) => instance.GetType().GetMethods(Any)
            .First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(instance, args);
        private static void Set(object instance, string name, object value) => instance.GetType().GetField(name, Any).SetValue(instance, value);
        private static T Property<T>(object instance, string name) => (T)instance.GetType().GetProperty(name, Any).GetValue(instance);
        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            flow = Keep(new GameObject("HitStopTestFlow")).AddComponent(Core("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");
            feedback = Keep(new GameObject("HitStopFeedback")).AddComponent(Core("SoulShift.Player.CombatImpactFeedback"));
            Set(feedback, "soundVolume", 0f);
            Set(feedback, "heavyCameraShake", false);
            var target = Keep(new GameObject("HitStopTarget"));
            health = target.AddComponent<EnemyHealth>();
            health.Initialize(Keep(ScriptableObject.CreateInstance<EnemyDefinition>()));
            var texture = Keep(new Texture2D(16, 16));
            var sprite = Keep(Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * 0.5f, 32f));
            target.AddComponent<SpriteRenderer>().sprite = sprite;
            // 피해 출처가 '플레이어'로 인식되려면 PlayerStateController만 있으면 된다. 비활성으로 붙여 필수 컴포넌트(PlayerMovement 등)의 OnEnable 오류를 피한다.
            playerSource = Keep(new GameObject("HitStopPlayerSource"));
            playerSource.SetActive(false);
            playerSource.AddComponent(Core("SoulShift.Player.PlayerStateController"));
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = 1f;
        }

        private bool HitStopActive => Property<bool>(flow, "IsHitStopActive");

        [Test]
        public void HitStopFor_FollowsRules_PlayerOnly_NoSoul_KillLongest()
        {
            var type = Core("SoulShift.Player.CombatImpactFeedback");
            float For(bool fromPlayer, ImpactStyle style, bool lethal) =>
                (float)type.GetMethod("HitStopFor").Invoke(null, new object[] { fromPlayer, style, lethal, 0.03f, 0.05f, 0.07f });
            Assert.That(For(false, ImpactStyle.Slash, false), Is.Zero, "내 공격이 아니면 멈추지 않는다");
            Assert.That(For(true, ImpactStyle.Soul, false), Is.Zero, "영혼 공격은 흐름을 끊지 않는다");
            Assert.That(For(true, ImpactStyle.Soul, true), Is.Zero);
            Assert.That(For(true, ImpactStyle.Slash, false), Is.EqualTo(0.03f));
            Assert.That(For(true, ImpactStyle.Heavy, false), Is.EqualTo(0.05f));
            Assert.That(For(true, ImpactStyle.Slash, true), Is.EqualTo(0.07f), "처치가 가장 길다");
        }

        [Test]
        public void HurtFlash_OpacityIsCappedAndFades()
        {
            var type = Core("SoulShift.Player.PlayerHurtScreenFlash");
            float At(float remaining, float duration, float max) =>
                (float)type.GetMethod("OpacityAt").Invoke(null, new object[] { remaining, duration, max });
            Assert.That(At(0.18f, 0.18f, 5f), Is.EqualTo(0.35f).Within(1e-5f), "안전 상한 0.35를 넘지 않는다");
            Assert.That(At(0.09f, 0.18f, 0.3f), Is.EqualTo(0.15f).Within(1e-5f), "절반 시점에 절반");
            Assert.That(At(0f, 0.18f, 0.3f), Is.Zero);
        }

        [Test]
        public void PlayerHit_RequestsHitStop_ThenIsThrottled()
        {
            Assert.That(HitStopActive, Is.False);
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), false);
            Assert.That(HitStopActive, Is.False, "피해 처리 중에는 멈추지 않는다(후속 처리가 막히지 않게 LateUpdate에서 적용)");
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.True, "내 공격이 맞으면 짧게 멈춘다");
            Assert.That(Time.timeScale, Is.Zero);
        }

        [Test]
        public void Review_PlayerDamage_DefersHitStop_SoLaterDamagedHandlersStillRun()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var root = Keep(Object.Instantiate(prefab));
            var state = root.GetComponent(Core("SoulShift.Player.PlayerStateController"));
            foreach (var component in root.GetComponents<MonoBehaviour>()) if (component != state) component.enabled = false;
            var playerFeedback = root.AddComponent(Core("SoulShift.Player.CombatImpactFeedback"));
            Set(playerFeedback, "soundVolume", 0f);
            var definition = Keep(ScriptableObject.CreateInstance(Core("SoulShift.Player.BodyDefinition")));
            Assert.That(Call(state, "EnterBody", definition), Is.EqualTo(true));

            // 피드백이 먼저 구독했으므로 이 시험용 핸들러는 그 뒤에 불린다(가시 갑주가 Damaged에서 반사하는 순서와 같다).
            var timeScaleInsideLaterHandler = -1f;
            var paused = true;
            var hpChanged = state.GetType().GetEvent("HpChanged");
            hpChanged.AddEventHandler(state, (Action<float, float>)((current, max) =>
            {
                timeScaleInsideLaterHandler = Time.timeScale;
                paused = Core("SoulShift.Player.PlayerPauseRule").GetMethod("IsGamePaused").Invoke(null, null) is bool b && b;
            }));

            Assert.That(Call(state, "TakeDamage", 10f), Is.EqualTo(true));
            Assert.That(timeScaleInsideLaterHandler, Is.EqualTo(1f), "뒤따르는 후속 처리 시점에는 게임 시간이 흐른다");
            Assert.That(paused, Is.False, "PlayerPauseRule도 정지로 보지 않는다(반사·회복이 거절되지 않는다)");
            Assert.That(HitStopActive, Is.False, "TakeDamage가 끝날 때까지 멈추지 않는다");

            Call(playerFeedback, "LateUpdate");
            Assert.That(HitStopActive, Is.True, "프레임 끝에 짧게 멈춘다");
        }

        [Test]
        public void EnemyHitOnNonPlayerSource_DoesNotHitStop()
        {
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, null, ImpactStyle.Slash), false);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void HitStopDisabled_NeverStops()
        {
            Set(feedback, "hitStopEnabled", false);
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Heavy), true);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.False);
        }

        [UnityTest, Timeout(10000)]
        public IEnumerator HitStop_EndsOnItsOwn_AndRestoresTimeScale()
        {
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), true);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.True);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(HitStopActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "끝나면 게임 시간이 돌아온다");
        }

        [UnityTest, Timeout(10000)]
        public IEnumerator Review_ConsecutiveKills_StopAtMostOncePerKillInterval()
        {
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), true);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.True, "첫 처치는 멈춘다");
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(HitStopActive, Is.False);

            // 0.15초 일반 간격은 지났지만 처치 간격(0.5초) 안이다: 연속 처치는 멈추지 않는다.
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), true);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.False, "0.5초 안의 두 번째 처치는 멈추지 않는다");

            // 일반 타격은 처치 간격에 막히지 않는다.
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), false);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.True, "일반 타격은 자체 간격(0.15초)만 따른다");
        }

        [UnityTest, Timeout(10000)]
        public IEnumerator SecondHitWithinInterval_DoesNotExtendOrRestart()
        {
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), false);
            Call(feedback, "LateUpdate");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(HitStopActive, Is.False, "0.03초 멈춤은 이미 끝났다");
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1, playerSource, ImpactStyle.Slash), false);
            Call(feedback, "LateUpdate");
            Assert.That(HitStopActive, Is.False, "0.15초 최소 간격 안의 두 번째 타격은 멈추지 않는다");
        }

        [UnityTest, Timeout(10000)]
        public IEnumerator HurtFlash_RespectsMinIntervalAndStopsOutsidePlay()
        {
            var flash = feedback.gameObject.AddComponent(Core("SoulShift.Player.PlayerHurtScreenFlash"));
            Assert.That(flash, Is.Not.Null);
            Assert.That(Call(flash, "Flash"), Is.EqualTo(true));
            Assert.That(Call(flash, "Flash"), Is.EqualTo(false), "최소 간격 안에서는 다시 번쩍이지 않는다");
            Assert.That(Property<float>(flash, "CurrentOpacity"), Is.LessThanOrEqualTo(0.35f));

            Call(flow, "Pause", new object[0]);
            yield return null;
            Assert.That(Property<bool>(flash, "IsFlashing"), Is.False, "일시정지에서는 플래시가 지워진다");
        }
    }
}
#endif
