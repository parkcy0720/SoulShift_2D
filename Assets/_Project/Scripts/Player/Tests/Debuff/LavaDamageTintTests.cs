#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SoulShift.WardenLava;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests.Debuff
{
    public sealed class LavaDamageTintTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameObject player, flow, mapObject, themeObject;
        private Component state, map, theme, tint;
        private Vector3 hot;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            Time.timeScale = 1f;
            flow = new GameObject("Lava Tint Flow");
            var gameFlow = flow.AddComponent(TypeOf("Core.GameFlow"));
            Call(gameFlow, "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("Player.PlayerStateController"));
            tint = player.GetComponent(TypeOf("Player.PlayerLavaDamageTint"));
            Assert.That(tint, Is.Not.Null);
            Enter("Mage");
            SetProperty(state, "IsDamageBlockedForTesting", true);
            themeObject = new GameObject("Lava Tint Theme");
            theme = themeObject.AddComponent(TypeOf("Core.BossMapThemeController"));
            themeObject.SetActive(false);
            mapObject = new GameObject("Lava Tint Map");
            map = mapObject.AddComponent(TypeOf("WardenLava.WardenLavaMap"));
            Set(map, "theme", theme); Set(map, "player", state); Set(map, "gameFlow", gameFlow);
            Set(map, "hunterMode", true); Set(map, "playable", new Rect(0, 0, 50, 34));
            var layout = LavaRiftLayout.Generate(50, 34, 548, null);
            SetProperty(map, "Layout", layout); SetProperty(map, "DamageActive", true);
            for (float y = .5f; y < 34; y++)
                for (float x = .5f; x < 50; x++)
                    if (layout.IsHot(x, y)) { hot = new Vector3(x, y, 0); goto found; }
            Assert.Fail("No lava generated");
            found:
            player.transform.position = hot;
            yield return null;
            yield return null;
        }

        private void Damage()
        {
            SetProperty(state, "IsDamageBlockedForTesting", false);
            Call(map.GetType().GetField("exposure", Any).GetValue(map), "Reset");
            Call(map, "Advance", 0f);
        }

        [UnityTest]
        public IEnumerator ActualLavaDamageAddsOneRedFilterPerTickAndFadesBetweenTicks()
        {
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
            float hp = Read<float>(state, "CurrentHp");
            Damage();
            Assert.That(Read<int>(tint, "FlashCount"), Is.EqualTo(1));
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.True);
            Assert.That(Read<float>(state, "CurrentHp"), Is.EqualTo(hp - 10));
            Assert.That(Read<float>(tint, "CurrentOpacity"), Is.GreaterThan(.5f));
            var overlay = player.transform.Find("LavaDamageTint");
            // 고정 시간 대기는 프레임이 느린 환경에서 필터 지속(0.25초)과의 여유가 작아 흔들린다. 꺼질 때까지 프레임 단위로 기다리되 상한을 둔다.
            float waited = 0f;
            while (Read<bool>(tint, "IsTintShown") && waited < 1f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False, "0.25초 필터는 1초 안에 꺼진다");
            Assert.That(Read<int>(tint, "FlashCount"), Is.EqualTo(1));
            Call(map, "Advance", 1f);
            Assert.That(Read<int>(tint, "FlashCount"), Is.EqualTo(2));
            Assert.That(Read<float>(state, "CurrentHp"), Is.EqualTo(hp - 20));
            Assert.That(player.transform.Find("LavaDamageTint"), Is.SameAs(overlay));
            var indicator = player.GetComponent(TypeOf("Player.PlayerStatusIndicator"));
            Assert.That(Read<bool>(indicator, "IsLavaShown"), Is.True, "발밑 불꽃도 함께 유지한다.");
        }

        [UnityTest]
        public IEnumerator LavaDamageShowsScreenFilterThatSurvivesHitStopAndFades()
        {
            Assert.That(Read<bool>(tint, "IsScreenFilterShown"), Is.False);
            Damage();
            Assert.That(Read<bool>(tint, "IsScreenFilterShown"), Is.True);
            Assert.That(Read<float>(tint, "ScreenOpacity"), Is.InRange(.1f, .35f));
            Assert.That(Read<bool>(tint, "IsScreenFireShown"), Is.True);
            var pixels = new Color32[160 * 90];
            TypeOf("Player.LavaScreenFire").GetMethod("Paint").Invoke(null, new object[] { pixels, 1.3f });
            Assert.That(pixels[80].a, Is.GreaterThan(0), "아래 가장자리는 탄다.");
            Assert.That(pixels[45 * 160 + 80].a, Is.Zero, "화면 가운데는 비워 둔다.");
            var gameFlow = flow.GetComponent(TypeOf("Core.GameFlow"));
            Assert.That((bool)Call(gameFlow, "RequestHitStop", .06f), Is.True);
            yield return null;
            Assert.That(Read<bool>(tint, "IsScreenFilterShown"), Is.True, "히트스톱은 필터를 지우지 않는다.");
            float waited = 0f;
            while (Read<bool>(tint, "IsScreenFilterShown") && waited < 1.5f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.That(Read<bool>(tint, "IsScreenFilterShown"), Is.False);
        }

        [UnityTest]
        public IEnumerator ScreenFireIsRepaintedAtAFixedIntervalNotEveryFrame()
        {
            Damage();
            var painted = Read<int>(tint, "FirePaintCount");
            Assert.That(painted, Is.GreaterThan(0), "불길이 켜지는 순간 바로 그린다.");
            var frames = 0;
            var started = Time.time;
            while (Time.time - started < .2f) { frames++; yield return null; }
            Assert.That(Read<int>(tint, "FirePaintCount") - painted, Is.LessThanOrEqualTo(Mathf.Min(frames, 5)));
        }

        [UnityTest]
        public IEnumerator ImmuneSoulGolemShieldAndRejectedDamageNeverTint()
        {
            SetProperty(state, "IsDamageBlockedForTesting", false);
            Enter("Golem"); Damage(); yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
            Call(state, "EnterSoul"); Damage(); yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
            Enter("Mage"); Call(state, "SetShielded", true); Damage(); yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
            Call(state, "SetShielded", false);
            SetProperty(state, "IsDamageBlockedForTesting", true);
            Call(map, "Advance", 1f); yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator PauseAndFieldTransitionNeverStartTintAndPauseClearsAnExistingPulse()
        {
            SetProperty(state, "IsDamageBlockedForTesting", false);
            Set(theme, "transitioning", true); Call(map, "Advance", 1f); yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
            Set(theme, "transitioning", false);
            Time.timeScale = 0f; Call(map, "Advance", 1f); yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
            Time.timeScale = 1f; Damage();
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.True);
            Time.timeScale = 0f; yield return null; yield return null;
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
            Assert.That(Read<bool>(tint, "IsScreenFilterShown"), Is.False);
        }

        [UnityTest]
        public IEnumerator OrdinaryDamageDoesNotMasqueradeAsLavaDamage()
        {
            player.transform.position = new Vector3(-10, -10, 0);
            SetProperty(state, "IsDamageBlockedForTesting", false);
            bool accepted = (bool)state.GetType().GetMethod("TakeDamage", new[] { typeof(float) }).Invoke(state, new object[] { 10f });
            Assert.That(accepted, Is.True);
            yield return null;
            Assert.That(Read<int>(tint, "FlashCount"), Is.Zero);
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
        }

        [UnityTest]
        public IEnumerator TintMatchesBodySpriteWithoutChangingBaseColorAndClearsOnFormChangeOrDisable()
        {
            var source = player.GetComponent<SpriteRenderer>();
            var original = source.color;
            Damage(); yield return null;
            var overlay = player.transform.Find("LavaDamageTint").GetComponent<SpriteRenderer>();
            Assert.That(overlay.sprite, Is.SameAs(source.sprite));
            Assert.That(source.color, Is.EqualTo(original));
            Assert.That(overlay.sortingOrder, Is.GreaterThan(source.sortingOrder));
            source.flipX = true; Call(tint, "LateUpdate");
            Assert.That(overlay.flipX, Is.True);
            Enter("Assassin");
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
            Damage();
            ((Behaviour)tint).enabled = false;
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
            Call(map, "Advance", 1f);
            Assert.That(Read<bool>(tint, "IsTintShown"), Is.False);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            Object.Destroy(mapObject); Object.Destroy(themeObject); Object.Destroy(player); Object.Destroy(flow);
            yield return null;
        }

        private void Enter(string body) => Call(state, "EnterBody", AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset"));
        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Any).Invoke(owner, args);
        private static T Read<T>(object owner, string name) => (T)owner.GetType().GetProperty(name).GetValue(owner);
        private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Any).SetValue(owner, value);
        private static void SetProperty(object owner, string name, object value) => owner.GetType().GetProperty(name).SetValue(owner, value);
    }
}
#endif
