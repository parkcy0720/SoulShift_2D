#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SoulShift.MapEffects;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests.Debuff
{
    public sealed class GraveSlowIndicatorTests
    {
        private GameObject player, flow;
        private Component state, status, indicator;
        private IMapEffect effect;
        private float priorTimeScale;

        [SetUp]
        public void Prepare()
        {
            priorTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            flow = new GameObject("Debuff Test Flow");
            Call(flow.AddComponent(TypeOf("SoulShift.Core.GameFlow")), "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            indicator = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusIndicator"));
            Call(state, "EnterBody", Body("Mage"));
            effect = (IMapEffect)Activator.CreateInstance(TypeOf("SoulShift.HunterCemetery.HunterFearGraveyardEffect"), new object[] { state });
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            effect?.Remove();
            Time.timeScale = priorTimeScale;
            Object.Destroy(player);
            Object.Destroy(flow);
            yield return null;
        }

        private void Apply() => effect.Apply(new Context(state));

        [UnityTest]
        public IEnumerator MapSlowCreatesNewMarkerAndRemovalHidesItWithoutChangingIsSlowed()
        {
            Apply();
            yield return null;
            Assert.That(Read<bool>(status, "IsSlowed"), Is.False);
            Assert.That(Read<bool>(status, "IsMapSlowed"), Is.True);
            Assert.That(Read<bool>(indicator, "IsSlowShown"), Is.False);
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.True);
            Assert.That(player.transform.Find("StatusGraveSlow").position.y, Is.GreaterThan(player.transform.position.y));
            effect.Remove();
            yield return null;
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.False);
        }

        [UnityTest]
        public IEnumerator TimedAndMapSlowHaveSeparateMarkersAndIndependentRemoval()
        {
            Apply();
            Assert.That(Call(status, "ApplySlow", .6f, 10f), Is.EqualTo(true));
            yield return null;
            Assert.That(Read<bool>(indicator, "IsSlowShown"), Is.True);
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.True);
            var grave = player.transform.Find("StatusGraveSlow").GetComponent<SpriteRenderer>();
            var timed = player.transform.Find("StatusSlow").GetComponentInChildren<SpriteRenderer>();
            Assert.That(grave.bounds.Intersects(timed.bounds), Is.False);
            effect.Remove();
            yield return null;
            Assert.That(Read<bool>(indicator, "IsSlowShown"), Is.True);
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.False);
            Apply();
            Call(status, "ClearAll");
            yield return null;
            Assert.That(Read<bool>(indicator, "IsSlowShown"), Is.False);
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.True);
        }

        [UnityTest]
        public IEnumerator ActualGraveEffectReevaluatesKnightSoulAndShieldImmunity()
        {
            Apply();
            foreach (string body in new[] { "Warrior", "Mage", "Assassin", "Golem" })
            {
                Call(state, "EnterBody", Body(body));
                effect.Tick(0f);
                yield return null;
                Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.EqualTo(body != "Warrior"), body);
            }
            Call(state, "EnterSoul");
            effect.Tick(0f);
            yield return null;
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.False);
            Call(state, "EnterBody", Body("Mage"));
            effect.Tick(0f);
            Call(state, "SetShielded", true);
            effect.Tick(0f);
            yield return null;
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.False);
            Call(state, "SetShielded", false);
            effect.Tick(0f);
            yield return null;
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.True);
        }

        [UnityTest]
        public IEnumerator AnimationPausesAndResumesAndMarkerIsReusedAfterHide()
        {
            Apply();
            yield return null;
            var marker = player.transform.Find("StatusGraveSlow");
            var animator = marker.GetComponent<Animator>();
            yield return new WaitForSeconds(.18f);
            Time.timeScale = 0f;
            yield return null;
            float time = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            var sprite = marker.GetComponent<SpriteRenderer>().sprite;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(animator.speed, Is.Zero);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(time).Within(.001f));
            Assert.That(marker.GetComponent<SpriteRenderer>().sprite, Is.SameAs(sprite));
            Time.timeScale = 1f;
            yield return new WaitForSeconds(.18f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.GreaterThan(time));
            effect.Remove();
            yield return null;
            Apply();
            yield return null;
            Assert.That(player.transform.Find("StatusGraveSlow"), Is.SameAs(marker));
            Call(status, "ApplyStun", 5f);
            yield return null;
            Assert.That(Vector3.Distance(marker.position, player.transform.Find("PlayerSoulMarker").position), Is.LessThan(.001f));
            player.SetActive(false);
            Assert.That(Read<bool>(indicator, "IsGraveSlowShown"), Is.False);
        }

        [Test]
        public void FourFramesAreLinkedAsPointUncompressed32PPUSpritesWithLoopAnimation()
        {
            const string root = "Assets/_Project/Art/CombatFeedback/v2/";
            for (int i = 0; i < 4; i++)
            {
                string path = root + "Sprites/Status_GraveSlow_" + i + ".png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.That(sprite, Is.Not.Null);
                Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(64, 64)));
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(32));
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/Status_GraveSlow.prefab");
            var clip = prefab.GetComponent<Animator>().runtimeAnimatorController.animationClips[0];
            Assert.That(clip.isLooping, Is.True);
            var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
            Assert.That(keys.Length, Is.EqualTo(5));
            Assert.That(keys[0].value, Is.SameAs(keys[4].value));
            Assert.That(keys[3].value, Is.Not.SameAs(keys[0].value));
        }

        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static Object Body(string name) => AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + name + ".asset");
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(owner, args);
        private static T Read<T>(object owner, string name) => (T)owner.GetType().GetProperty(name).GetValue(owner);

        private sealed class Context : IMapEffectContext
        {
            private readonly Component player;
            public Context(Component target) => player = target;
            public MapEffectMap Map => MapEffectMap.FearGraveyard;
            public MapEffectBody CurrentBody
            {
                get
                {
                    var body = Read<object>(player, "CurrentBody");
                    return MapImmunity.BodyFromId(body != null ? Read<string>(body, "Id") : null,
                        Read<object>(player, "Form").ToString() == "Soul");
                }
            }
            public bool IsImmune => IsImmuneTo(CurrentBody);
            public bool IsImmuneTo(MapEffectBody body) => MapImmunity.IsImmune(Map, body);
        }
    }
}
#endif
