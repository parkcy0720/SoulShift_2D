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
    /// <summary>실제 Player 프리팹과 실제 용암 Layout/노출 판정. 맵 그림 생성은 별도 기존 시험에서 검사한다.</summary>
    public sealed class LavaIndicatorTests
    {
        private GameObject player, flow, mapObject, themeObject;
        private Component state, indicator, map, theme;
        private Vector3 hot;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            Time.timeScale = 1f;
            flow = new GameObject("Lava Indicator Flow");
            var gameFlow = flow.AddComponent(TypeOf("Core.GameFlow"));
            Call(gameFlow, "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("Player.PlayerStateController"));
            indicator = player.GetComponent(TypeOf("Player.PlayerStatusIndicator"));
            Enter("Mage");
            SetProperty(state, "IsDamageBlockedForTesting", true);
            themeObject = new GameObject("Lava Indicator Theme");
            theme = themeObject.AddComponent(TypeOf("Core.BossMapThemeController"));
            themeObject.SetActive(false); // 표현 생성 없이 기존 정지 상태 질의만 사용한다.
            mapObject = new GameObject("Lava Indicator Map");
            map = mapObject.AddComponent(TypeOf("WardenLava.WardenLavaMap"));
            Set(map, "theme", theme);
            Set(map, "player", state);
            Set(map, "gameFlow", gameFlow);
            Set(map, "hunterMode", true);
            Set(map, "playable", new Rect(0, 0, 50, 34));
            var layout = LavaRiftLayout.Generate(50, 34, 548, null);
            SetProperty(map, "Layout", layout);
            SetProperty(map, "DamageActive", true);
            for (float y = .5f; y < 34; y++)
                for (float x = .5f; x < 50; x++)
                    if (layout.IsHot(x, y)) { hot = new Vector3(x, y, 0); goto found; }
            Assert.Fail("No lava generated");
            found:
            player.transform.position = hot;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            Object.Destroy(mapObject);
            Object.Destroy(themeObject);
            Object.Destroy(player);
            Object.Destroy(flow);
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnActualHotGroundShowsFlamesBelowFeetAndLeavingHidesThem()
        {
            Assert.That(Exposed, Is.True);
            Assert.That(Shown, Is.True);
            var marker = player.transform.Find("StatusLavaBurn");
            Assert.That(marker.GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
            Assert.That(marker.position.y, Is.LessThan(player.transform.position.y));
            player.transform.position = new Vector3(-10, -10, 0);
            yield return null;
            Assert.That(Exposed, Is.False);
            Assert.That(Shown, Is.False);
            player.transform.position = hot;
            yield return null;
            Assert.That(Shown, Is.True);
            Assert.That(player.transform.Find("StatusLavaBurn"), Is.SameAs(marker));
            Call(map, "Clear");
            yield return null;
            Assert.That(Shown, Is.False);
        }

        [UnityTest]
        public IEnumerator GolemSoulAndShieldHideFlames()
        {
            foreach (string body in new[] { "Golem", "Warrior", "Mage", "Assassin" })
            {
                Enter(body);
                yield return null;
                Assert.That(Shown, Is.EqualTo(body != "Golem"), body);
            }
            Call(state, "EnterSoul");
            yield return null;
            Assert.That(Shown, Is.False);
            Enter("Mage");
            Call(state, "SetShielded", true);
            yield return null;
            Assert.That(Shown, Is.False);
            Call(state, "SetShielded", false);
            yield return null;
            Assert.That(Shown, Is.True);
            Call(state, "GrantInvincibility", 5f);
            yield return null;
            Assert.That(Shown, Is.False, "무적 중에는 피해가 없으므로 불꽃도 숨긴다");
            Call(state, "ClearInvincibility");
            yield return null;
            Assert.That(Shown, Is.True);
        }

        [UnityTest]
        public IEnumerator PauseFieldTransitionDisableAndGameOverHideFlames()
        {
            Assert.That(Shown, Is.True);
            Time.timeScale = 0;
            yield return null;
            Assert.That(Exposed, Is.False);
            Assert.That(Shown, Is.False);
            Time.timeScale = 1;
            yield return null;
            Assert.That(Shown, Is.True);
            Set(theme, "transitioning", true);
            yield return null;
            Assert.That(Shown, Is.False);
            Set(theme, "transitioning", false);
            yield return null;
            Assert.That(Shown, Is.True);
            ((Behaviour)map).enabled = false;
            yield return null;
            Assert.That(Shown, Is.False);
            Call(flow.GetComponent(TypeOf("Core.GameFlow")), "GameOver");
            yield return null;
            Assert.That(Shown, Is.False);
        }

        [Test]
        public void ReadingExposureDoesNotAdvanceDamageGateAndRealLavaDamageTriggersHurtFlash()
        {
            Enter("Mage");
            SetProperty(state, "IsDamageBlockedForTesting", false);
            var impact = player.GetComponent(TypeOf("Player.CombatImpactFeedback"));
            if (impact == null) player.AddComponent(TypeOf("Player.CombatImpactFeedback"));
            var exposure = map.GetType().GetField("exposure", Any).GetValue(map);
            Call(exposure, "Reset");
            float hp = Read<float>(state, "CurrentHp");
            for (int i = 0; i < 30; i++) Assert.That(Exposed, Is.True);
            Assert.That(Read<float>(state, "CurrentHp"), Is.EqualTo(hp));
            Call(map, "Advance", 0f);
            Assert.That(Read<float>(state, "CurrentHp"), Is.EqualTo(hp - 10));
            var flash = player.GetComponent(TypeOf("Player.PlayerHurtScreenFlash"));
            Assert.That(flash, Is.Not.Null);
            Assert.That(Read<int>(flash, "FlashCount"), Is.GreaterThan(0));
            for (int i = 0; i < 30; i++) Assert.That(Exposed, Is.True);
            Call(map, "Advance", .5f);
            Assert.That(Read<float>(state, "CurrentHp"), Is.EqualTo(hp - 10));
            Call(map, "Advance", .5f);
            Assert.That(Read<float>(state, "CurrentHp"), Is.EqualTo(hp - 20));
        }

        [TestCase("GraveSlow")]
        [TestCase("LavaBurn")]
        public void V2AssetsHaveFour64pxPoint32PPUFramesAndLoopAnimation(string kind)
        {
            const string root = "Assets/_Project/Art/CombatFeedback/v2/";
            var expected = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                string path = root + "Sprites/Status_" + kind + "_" + i + ".png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(64, 64)));
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(32));
                Assert.That(sprite.pivot, Is.EqualTo(new Vector2(32f, 64f * (kind == "LavaBurn" ? .43f : .5f))));
                expected[i] = sprite;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(importer.mipmapEnabled, Is.False);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/Status_" + kind + ".prefab");
            var clip = prefab.GetComponent<Animator>().runtimeAnimatorController.animationClips[0];
            Assert.That(clip.isLooping, Is.True);
            Assert.That(clip.frameRate, Is.EqualTo(8f));
            var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
            Assert.That(keys.Length, Is.EqualTo(5));
            for (int i = 0; i < 4; i++) Assert.That(keys[i].value, Is.SameAs(expected[i]));
            Assert.That(keys[4].value, Is.SameAs(expected[0]));
        }

        [UnityTest]
        public IEnumerator Visibility630_FlamesAreLargerAndDrawnFrontmost_LingerIsAnInspectorValueOffByDefault()
        {
            var marker = player.transform.Find("StatusLavaBurn");
            var body = player.GetComponent<SpriteRenderer>();
            var flame = marker.GetComponent<SpriteRenderer>();
            Assert.That(Get<float>(indicator, "lavaScaleBoost"), Is.GreaterThan(1f), "발바닥 불이 예전보다 커야 한다.");
            Assert.That(flame.sortingOrder, Is.GreaterThan(body.sortingOrder + Get<int>(indicator, "sortingBehind")), "몸보다 앞에 그린다.");
            Assert.That(Get<float>(indicator, "lavaLingerSeconds"), Is.Zero, "남기는 시간은 기본 꺼짐(예전 동작).");
            Set(indicator, "lavaLingerSeconds", .3f);
            yield return null; // 용암 위에서 한 프레임 지나 남는 시간이 채워진다
            Assert.That(Shown, Is.True);
            player.transform.position = new Vector3(-10, -10, 0);
            yield return null;
            Assert.That(Exposed, Is.False);
            Assert.That(Shown, Is.True, "벗어난 직후에도 남는 시간 동안 불꽃이 보인다.");
            yield return new WaitForSeconds(.5f);
            Assert.That(Shown, Is.False, "남는 시간이 지나면 숨는다.");
            player.transform.position = hot;
            yield return null;
            Call(state, "EnterSoul");
            player.transform.position = new Vector3(-10, -10, 0);
            yield return null;
            Assert.That(Shown, Is.False, "영혼 상태에서는 남는 시간이 있어도 숨긴다.");
        }

        private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Any).GetValue(owner);

        private bool Exposed => (bool)Call(map, "IsExposing", state);
        private bool Shown => Read<bool>(indicator, "IsLavaShown");
        private void Enter(string body) => Call(state, "EnterBody", AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset"));
        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Any).Invoke(owner, args);
        private static T Read<T>(object owner, string name) => (T)owner.GetType().GetProperty(name).GetValue(owner);
        private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Any).SetValue(owner, value);
        private static void SetProperty(object owner, string name, object value) => owner.GetType().GetProperty(name).SetValue(owner, value);
    }
}
#endif
