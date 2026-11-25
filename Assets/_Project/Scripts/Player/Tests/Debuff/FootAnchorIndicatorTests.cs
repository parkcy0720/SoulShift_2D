#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests.Debuff
{
    public sealed class FootAnchorIndicatorTests
    {
        private const string DataPath = "Assets/_Project/Art/CombatFeedback/v2/Status_PlayerFootAnchors.asset";
        private const string PlayerPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private GameObject player, flow;

        private static Dictionary<Sprite, Vector2> Anchors(bool stable = false)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(DataPath);
            Assert.That(asset, Is.Not.Null);
            var entries = new SerializedObject(asset).FindProperty("entries");
            var result = new Dictionary<Sprite, Vector2>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                result.Add((Sprite)entry.FindPropertyRelative("sprite").objectReferenceValue,
                    entry.FindPropertyRelative(stable ? "stablePoint" : "localPoint").vector2Value);
            }
            return result;
        }

        [Test]
        public void EveryPlayerAnimationFrameHasAnAnchorOnItsLowestOpaquePixelRow()
        {
            var anchors = Anchors();
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var type = Type.GetType("SoulShift.Player.PlayerSpriteAnimator, Assembly-CSharp", true);
            var forms = new SerializedObject(playerPrefab.GetComponent(type)).FindProperty("forms");
            var expected = new HashSet<Sprite>();
            for (int i = 0; i < forms.arraySize; i++)
            {
                var controller = forms.GetArrayElementAtIndex(i).FindPropertyRelative("controller").objectReferenceValue as RuntimeAnimatorController;
                if (controller == null) continue;
                foreach (var clip in controller.animationClips)
                    foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                        foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                            if (key.value is Sprite sprite) expected.Add(sprite);
            }
            CollectionAssert.AreEquivalent(expected, anchors.Keys);
            var textures = new Dictionary<string, Texture2D>();
            var source = new Dictionary<string, Color32[]>();
            try
            {
                foreach (var item in anchors)
                {
                    var sprite = item.Key;
                    var path = AssetDatabase.GetAssetPath(sprite);
                    if (!textures.ContainsKey(path))
                    {
                        var texture = new Texture2D(2, 2);
                        Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True);
                        textures.Add(path, texture);
                        source.Add(path, texture.GetPixels32());
                    }
                    var rect = sprite.rect;
                    var point = item.Value * sprite.pixelsPerUnit + sprite.pivot;
                    int footRow = Mathf.FloorToInt(point.y);
                    Assert.That(point.y - footRow, Is.EqualTo(.5f).Within(.001f));
                    bool occupied = false;
                    bool solidBelow = false;
                    var pixels = source[path];
                    for (int y = 0; y <= footRow; y++)
                        for (int x = 0; x < (int)rect.width; x++)
                        {
                            bool solid = pixels[((int)rect.y + y) * textures[path].width + (int)rect.x + x].a >= 128;
                            if (y < footRow) solidBelow |= solid;
                            else occupied |= solid;
                        }
                    Assert.That(occupied, Is.True, sprite.name);
                    Assert.That(solidBelow, Is.False, sprite.name + ": foot must not include transparent canvas padding");
                    Assert.That(point.x, Is.InRange(0f, rect.width));
                }
            }
            finally { foreach (var texture in textures.Values) Object.DestroyImmediate(texture); }
        }

        [UnityTest]
        public IEnumerator FourBodyFormsUseFrameFeetPositionUnderScaleAndHorizontalFlip()
        {
            Time.timeScale = 1f;
            flow = new GameObject("Foot Anchor Flow");
            Call(flow.AddComponent(TypeOf("Core.GameFlow")), "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
            var state = player.GetComponent(TypeOf("Player.PlayerStateController"));
            var indicator = player.GetComponent(TypeOf("Player.PlayerStatusIndicator"));
            var anchors = Anchors(true);
            foreach (string body in new[] { "Mage", "Warrior", "Assassin", "Golem" })
            {
                Call(state, "EnterBody", AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset"));
                yield return null;
                yield return null;
                var renderer = player.GetComponent<SpriteRenderer>();
                Assert.That(anchors.ContainsKey(renderer.sprite), Is.True, body);
                var point = anchors[renderer.sprite];
                var formSprites = player.GetComponent<Animator>().runtimeAnimatorController.animationClips
                    .SelectMany(c => AnimationUtility.GetObjectReferenceCurveBindings(c)
                        .SelectMany(b => AnimationUtility.GetObjectReferenceCurve(c, b)))
                    .Select(k => k.value).OfType<Sprite>().Distinct().ToArray();
                var firstFoot = (Vector3)Call(indicator, "FeetPosition");
                var originalSprite = renderer.sprite;
                foreach (var sprite in formSprites)
                {
                    renderer.sprite = sprite;
                    Assert.That(anchors[sprite], Is.EqualTo(point), body + ": same ground anchor for every direction/frame");
                    Assert.That(Vector3.Distance((Vector3)Call(indicator, "FeetPosition"), firstFoot), Is.LessThan(.0001f),
                        body + ": fire must not hop between walking feet");
                }
                renderer.sprite = originalSprite;
                var originalScale = player.transform.localScale;
                foreach (float factor in new[] { .85f, 1f, 1.2f })
                    foreach (bool flip in new[] { false, true })
                    {
                        player.transform.localScale = Vector3.one * factor;
                        renderer.flipX = flip;
                        var local = new Vector3(flip ? -point.x : point.x, point.y);
                        var expected = renderer.transform.TransformPoint(local);
                        var actual = (Vector3)Call(indicator, "FeetPosition");
                        Assert.That(Vector3.Distance(expected, actual), Is.LessThan(.0001f), body);
                    }
                player.transform.localScale = originalScale;
                renderer.flipX = false;
            }
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            if (player != null) Object.Destroy(player);
            if (flow != null) Object.Destroy(flow);
            yield return null;
        }

        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Any).Invoke(owner, args);
    }
}
#endif
