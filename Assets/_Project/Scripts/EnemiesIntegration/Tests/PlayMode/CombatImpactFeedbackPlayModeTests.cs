#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    public sealed class CombatImpactFeedbackPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Component feedback;
        private EnemyHealth health;
        private SpriteRenderer body;
        private int count;
        private bool lethal;

        private static Type Core(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Call(object instance, string name, params object[] args) => instance.GetType().GetMethods(Any)
            .First(m => m.Name == name && m.GetParameters().Length == args.Length
                && m.GetParameters().Select((p, i) => p.ParameterType.IsInstanceOfType(args[i])).All(v => v)).Invoke(instance, args);
        private static T Field<T>(object instance, string name) => (T)instance.GetType().GetField(name, Any).GetValue(instance);
        private static void Set(object instance, string name, object value) => instance.GetType().GetField(name, Any).SetValue(instance, value);
        private static T Property<T>(object instance, string name) => (T)instance.GetType().GetProperty(name, Any).GetValue(instance);
        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            flow = Keep(new GameObject("ImpactTestFlow")).AddComponent(Core("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");
            feedback = Keep(new GameObject("Feedback")).AddComponent(Core("SoulShift.Player.CombatImpactFeedback"));
            Set(feedback, "soundVolume", 0f);
            Set(feedback, "heavyCameraShake", false);
            var target = Keep(new GameObject("HitTarget"));
            health = target.AddComponent<EnemyHealth>();
            health.Initialize(Keep(ScriptableObject.CreateInstance<EnemyDefinition>()));
            var texture = Keep(new Texture2D(16, 16));
            var pixels = new Color[256];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels); texture.Apply();
            var sprite = Keep(Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * 0.5f, 32f));
            body = target.AddComponent<SpriteRenderer>(); body.sprite = sprite;
            body.color = new Color(0.4f, 0.5f, 0.6f);
            ImpactEvents.Accepted += Observe;
            count = 0;
        }

        private void Observe(GameObject target, DamageInfo info, bool killed) { count++; lethal = killed; }

        [TearDown]
        public void TearDown()
        {
            ImpactEvents.Accepted -= Observe;
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = 1f;
        }

        [Test]
        public void AcceptedDamage_EmitsOnce_IncludingLethal_ButRejectsDeadInvalidAndInvulnerable()
        {
            Assert.That(health.TryTakeDamage(new DamageInfo(float.NaN)), Is.False);
            health.IsInvulnerable = true;
            Assert.That(health.TryTakeDamage(new DamageInfo(10)), Is.False);
            Assert.That(count, Is.Zero);
            health.IsInvulnerable = false;
            Assert.That(health.TryTakeDamage(new DamageInfo(10)), Is.True);
            Assert.That(count, Is.EqualTo(1)); Assert.That(lethal, Is.False);
            bool notifiedBeforeDeath = false;
            health.Died += _ => notifiedBeforeDeath = count == 2;
            health.TryTakeDamage(new DamageInfo(1000));
            Assert.That(count, Is.EqualTo(2)); Assert.That(lethal, Is.True);
            Assert.That(notifiedBeforeDeath, Is.True);
            Assert.That(health.TryTakeDamage(new DamageInfo(1)), Is.False);
            Assert.That(count, Is.EqualTo(2));
        }

        [TestCase(ImpactStyle.Slash)]
        [TestCase(ImpactStyle.Pierce)]
        [TestCase(ImpactStyle.Heavy)]
        [TestCase(ImpactStyle.Soul)]
        [TestCase(ImpactStyle.Magic)]
        public void HitStyle_PreservesDamageAndSpriteColor_AndCreatesVisibleFlashAndSparks(ImpactStyle style)
        {
            var originalColor = body.color;
            // 플래시 지속 시간(기본 0.05초)이 시험 직전 프레임 시간(Time.deltaTime)보다 짧으면 LateUpdate 한 번에 끝나 버린다.
            // 클래스 전체를 돌릴 때 그 프레임이 0.053초까지 늘어 실패한 적이 있어, 프레임 시간과 무관하게 판정하도록 길게 잡는다.
            Set(feedback, "flashSeconds", 1f);
            health.TryTakeDamage(new DamageInfo(10, null, style));
            Call(feedback, "LateUpdate");
            Assert.That(health.CurrentHealth, Is.EqualTo(90));
            Assert.That(body.color, Is.EqualTo(originalColor));
            var flashes = Field<IList>(feedback, "flashes");
            Assert.That(flashes.Count, Is.EqualTo(1));
            var overlay = Field<SpriteRenderer>(flashes[0], "Overlay");
            Assert.That(overlay.enabled, Is.True);
            Assert.That(overlay.sprite, Is.EqualTo(body.sprite));
            Assert.That(overlay.sharedMaterial.shader.name, Is.EqualTo("SoulShift/PlayerSilhouette"));
            Assert.That(Property<int>(feedback, "ActiveBurstCount"), Is.EqualTo(1));
        }

        [UnityTest, Timeout(10000)]
        public IEnumerator Pause_FreezesBurstAndFlash_ResumeExpires_WithoutChangingTimeScale()
        {
            health.TryTakeDamage(new DamageInfo(10));
            yield return null;
            var burst = Field<IList>(feedback, "bursts")[0];
            Call(flow, "Pause", new object[0]);
            yield return null;
            float age = Field<float>(burst, "Age");
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.That(Field<float>(burst, "Age"), Is.EqualTo(age));
            Assert.That(Time.timeScale, Is.Zero);
            Call(flow, "Resume", new object[0]);
            yield return new WaitForSeconds(0.35f);
            Assert.That(Property<int>(feedback, "ActiveBurstCount"), Is.Zero);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void ManySimultaneousHits_AreCapped_AndResetClearsEverything()
        {
            for (int i = 0; i < 80; i++) ImpactEvents.Raise(health.gameObject, new DamageInfo(1), false);
            Call(feedback, "LateUpdate");
            Assert.That(Field<IList>(feedback, "bursts").Count, Is.EqualTo(24));
            Assert.That(Field<IList>(feedback, "flashes").Count, Is.EqualTo(1));
            Call(flow, "GameOver");
            Assert.That(Property<int>(feedback, "ActiveBurstCount"), Is.Zero);
            Call(flow, "StartGame");
            Assert.That(Property<int>(feedback, "AcceptedHitCount"), Is.Zero);
            health.TryTakeDamage(new DamageInfo(1));
            Assert.That(Property<int>(feedback, "AcceptedHitCount"), Is.EqualTo(1));
        }

        [Test]
        public void LethalHit_CancelsExistingWhiteFlash_AndKeepsDeathTint()
        {
            health.TryTakeDamage(new DamageInfo(10));
            Call(feedback, "LateUpdate");
            health.Died += _ => body.color = Color.gray;
            health.TryTakeDamage(new DamageInfo(1000));
            var overlay = Field<SpriteRenderer>(Field<IList>(feedback, "flashes")[0], "Overlay");
            Assert.That(overlay.enabled, Is.False);
            Assert.That(body.color, Is.EqualTo(Color.gray));
        }

        [Test]
        public void Disable_Unsubscribes_AndReenableDoesNotDuplicate()
        {
            ((Behaviour)feedback).enabled = false;
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1), false);
            Assert.That(Property<int>(feedback, "AcceptedHitCount"), Is.Zero);
            ((Behaviour)feedback).enabled = true;
            ImpactEvents.Raise(health.gameObject, new DamageInfo(1), false);
            Assert.That(Property<int>(feedback, "AcceptedHitCount"), Is.EqualTo(1));
        }

        [Test]
        public void ReplacementImpactClips_AreNonSilentAndBounded_WithoutPerPlayerAudioPools()
        {
            foreach (var id in new[] { "magic", "slash", "pierce", "heavy", "soul", "finish" })
            {
                var clip = Resources.Load<AudioClip>("SoulSfx/impact." + id);
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.length, Is.InRange(0.15f, 0.5f));
                var data = new float[clip.samples];
                Assert.That(clip.GetData(data, 0), Is.True);
                Assert.That(data.Max(v => Mathf.Abs(v)), Is.InRange(0.01f, 0.43f));
            }
            Assert.That(feedback.GetComponentsInChildren<AudioSource>(), Is.Empty);
        }

        [Test]
        public void PlayerPrefab_PossessionAndHealingDoNotCountAsHits_RealDamageDoes()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var root = Keep(Object.Instantiate(prefab));
            var state = root.GetComponent(Core("SoulShift.Player.PlayerStateController"));
            foreach (var component in root.GetComponents<MonoBehaviour>()) if (component != state) component.enabled = false;
            var playerFeedback = root.AddComponent(Core("SoulShift.Player.CombatImpactFeedback"));
            Set(playerFeedback, "soundVolume", 0f);
            // 이 시험은 '타격 횟수'만 본다. 피격 히트스톱(0.06초)이 걸리면 PlayerPauseRule이 정지로 보고 Heal을 거절하므로 끈다.
            Set(playerFeedback, "hitStopEnabled", false);
            var definition = Keep(ScriptableObject.CreateInstance(Core("SoulShift.Player.BodyDefinition")));
            Assert.That(Call(state, "EnterBody", definition), Is.EqualTo(true));
            Assert.That(Field<IList>(playerFeedback, "bursts").Count, Is.Zero);
            Assert.That(Call(state, "TakeDamage", 10f), Is.EqualTo(true));
            Assert.That(Field<IList>(playerFeedback, "bursts").Count, Is.EqualTo(1));
            Call(state, "Heal", 10f);
            Assert.That(Field<IList>(playerFeedback, "bursts").Count, Is.EqualTo(1));
            Call(state, "EnterBody", definition);
            Assert.That(Property<float>(state, "CurrentHp"), Is.EqualTo(100f));
        }
    }
}
#endif
