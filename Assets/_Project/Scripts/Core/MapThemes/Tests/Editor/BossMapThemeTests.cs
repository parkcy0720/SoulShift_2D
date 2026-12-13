using System;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    public class BossMapThemeTests
    {
        private static Type Find(string name) => Type.GetType(name + ", Assembly-CSharp", false);

        [Test]
        public void ThemeController_IsAvailableWithoutChangingTheSharedScene()
        {
            Assert.That(Find("SoulShift.Core.BossMapThemeController"), Is.Not.Null,
                "맵 전용 Prefab에서 기존 보스 이벤트를 연결하는 컴포넌트가 필요하다.");
        }

        [Test]
        public void OverlappingBosses_UseHighestIndexAndReturnToPreviousLivingBoss()
        {
            var type = Find("SoulShift.Core.BossMapThemePolicy");
            Assert.That(type, Is.Not.Null);
            var policy = Activator.CreateInstance(type);
            type.GetMethod("Spawn").Invoke(policy, new object[] { 0 });
            type.GetMethod("Spawn").Invoke(policy, new object[] { 2 });
            type.GetMethod("Spawn").Invoke(policy, new object[] { 1 });
            Assert.That(type.GetProperty("ActiveIndex").GetValue(policy), Is.EqualTo(2));
            type.GetMethod("Defeat").Invoke(policy, new object[] { 2 });
            Assert.That(type.GetProperty("ActiveIndex").GetValue(policy), Is.EqualTo(1));
            type.GetMethod("Defeat").Invoke(policy, new object[] { 1 });
            Assert.That(type.GetProperty("ActiveIndex").GetValue(policy), Is.EqualTo(0));
            type.GetMethod("Reset").Invoke(policy, null);
            Assert.That(type.GetProperty("ActiveIndex").GetValue(policy), Is.EqualTo(-1));
        }

        [Test]
        public void FieldFront_WaitsThenAcceleratesWithStableJaggedEdgeAndFinishesBright()
        {
            var type = Find("SoulShift.Core.BossMapThemePolicy");
            Assert.That(type, Is.Not.Null);
            var front = type.GetMethod("FrontRadius");
            float Radius(float t) => (float)front.Invoke(null, new object[] { t, 1.2f, 4f, 8f });
            Assert.That(Radius(-0.1f), Is.LessThan(0f), "등장 연출을 기다리는 동안은 아무 칸도 바뀌지 않는다.");
            Assert.That(Radius(0f), Is.EqualTo(1.2f).Within(0.0001f), "보스 발밑 크기에서 시작한다.");
            Assert.That(Radius(1f) - Radius(0.5f), Is.GreaterThan(Radius(0.5f) - Radius(0f)), "갈수록 빨라진다.");

            var edge = type.GetMethod("EdgeOffset");
            float Edge(float angle, int seed) => (float)edge.Invoke(null, new object[] { angle, seed, 0.9f });
            var differs = false;
            for (var a = 0f; a < 6.28f; a += 0.1f)
            {
                Assert.That(Mathf.Abs(Edge(a, 3)), Is.LessThanOrEqualTo(0.9f + 0.0001f), "들쭉날쭉함은 설정 폭 안이다.");
                differs |= Mathf.Abs(Edge(a, 3) - Edge(0f, 3)) > 0.05f;
            }
            Assert.That(differs, Is.True, "경계가 완전한 원이 아니다.");
            Assert.That(Edge(0f, 3), Is.EqualTo(Edge(Mathf.PI * 2f, 3)).Within(0.0001f), "한 바퀴 돌아도 끊기지 않는다.");
            Assert.That(Edge(1f, 3), Is.EqualTo(Edge(1f, 3)), "같은 seed는 같은 모양이라 타일과 테두리가 맞는다.");

            var shade = type.GetMethod("EdgeShade");
            float Shade(float radius, float distance) => (float)shade.Invoke(null, new object[] { radius, distance, 2.5f, 0.3f });
            Assert.That(Shade(5f, 5f), Is.EqualTo(0.3f).Within(0.0001f), "경계 바로 안쪽은 어둡다.");
            Assert.That(Shade(10f, 5f), Is.EqualTo(1f), "띠를 벗어나면 목표색으로 정확히 멈춘다.");
        }

        // #638: 최종 보스(사냥꾼)만 경계 테두리를 끄고, 중간 보스 두 명의 등장 테두리는 그대로 둔다.
        [TestCase("Warden", true)]
        [TestCase("Inspector", true)]
        [TestCase("Hunter", false)]
        public void ThemeAssets_OnlyTheFinalBossHidesTheFieldRim(string name, bool showsRim)
        {
            var theme = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/" + name + ".asset");
            Assert.That(theme, Is.Not.Null);
            Assert.That(theme.GetType().GetField("showFieldRim").GetValue(theme), Is.EqualTo(showsRim));
        }

        [TestCase(0, "Warden")]
        [TestCase(1, "Inspector")]
        [TestCase(2, "Hunter")]
        public void ThemeAssets_HaveAllSourcesAndCorrectBossIndex(int index, string name)
        {
            var theme = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/" + name + ".asset");
            Assert.That(theme, Is.Not.Null);
            Assert.That(theme.GetType().GetField("bossIndex").GetValue(theme), Is.EqualTo(index));
            Assert.That(theme.GetType().GetField("bossEnemy").GetValue(theme), Is.Not.Null);
            var rules = (Array)theme.GetType().GetField("replacements").GetValue(theme);
            Assert.That(rules.Length, Is.EqualTo(12));
            foreach (var rule in rules) Assert.That(rule.GetType().GetField("sprite").GetValue(rule), Is.Not.Null);
            var sprites = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/_Project/Art/Map/BossThemes_v1/Sprites/" + name });
            Assert.That(sprites.Length, Is.EqualTo(16));
            foreach (var guid in sprites)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(32));
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(importer.mipmapEnabled, Is.False);
            }
        }

        [Test]
        public void CenterPivotReplacement_MatchesOriginalBottomEvenWithFlipsAndScale()
        {
            var root = new GameObject("TestForest", Find("SoulShift.Core.MapBounds"));
            var controllerObject = new GameObject("TestTheme");
            var texture = new Texture2D(16, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 8), new Vector2(0.5f, 0.2f), 8);
            sprite.name = "stone_steps_0";
            try
            {
                var steps = new GameObject("Steps", typeof(SpriteRenderer)); steps.transform.SetParent(root.transform);
                steps.transform.localScale = new Vector3(1.2f, 0.8f, 1f);
                var renderer = steps.GetComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.flipX = true; renderer.flipY = true;
                var type = Find("SoulShift.Core.BossMapThemeController");
                var controller = controllerObject.AddComponent(type);
                var theme = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/Hunter.asset");
                var themes = Array.CreateInstance(theme.GetType(), 1); themes.SetValue(theme, 0);
                type.GetField("themes", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, themes);
                type.GetMethod("Initialize").Invoke(controller, new object[] { root.GetComponent(Find("SoulShift.Core.MapBounds")) });
                var originalBottom = renderer.bounds.min.y;
                type.GetMethod("ShowTheme").Invoke(controller, new object[] { 2, Vector2.zero, true });
                var replacement = steps.transform.GetChild(0).GetComponent<SpriteRenderer>();
                Assert.That(replacement.bounds.min.y, Is.EqualTo(originalBottom).Within(0.001f));
                Assert.That(steps.transform.localScale, Is.EqualTo(new Vector3(1.2f, 0.8f, 1f)));
                type.GetMethod("ShowTheme").Invoke(controller, new object[] { -1, Vector2.zero, false });
                type.GetMethod("AdvanceTransition").Invoke(controller, new object[] { 0.1f });
                type.GetMethod("ResetMap").Invoke(controller, null);
                Assert.That(renderer.enabled, Is.True);
                Assert.That(replacement.enabled, Is.False);
            }
            finally { Object.DestroyImmediate(controllerObject); Object.DestroyImmediate(root); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
        }

        [Test]
        public void Transition_SpreadsFromTheBossAndBackFromTheDeathPoint()
        {
            var root = new GameObject("TestForest", Find("SoulShift.Core.MapBounds"));
            var controllerObject = new GameObject("TestTheme");
            var tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                var grid = new GameObject("Grid", typeof(Grid)); grid.transform.SetParent(root.transform);
                var map = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
                map.transform.SetParent(grid.transform);
                var near = new Vector3Int(0, 0, 0);
                var far = new Vector3Int(30, 0, 0);
                var original = new Color(0.7f, 0.8f, 0.6f, 1f);
                foreach (var cell in new[] { near, far })
                {
                    map.SetTile(cell, tile);
                    map.SetTileFlags(cell, TileFlags.None);
                    map.SetColor(cell, original);
                    map.SetTileFlags(cell, TileFlags.LockColor);
                }
                var type = Find("SoulShift.Core.BossMapThemeController");
                var controller = controllerObject.AddComponent(type);
                var theme = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/Warden.asset");
                var themes = Array.CreateInstance(theme.GetType(), 1); themes.SetValue(theme, 0);
                type.GetField("themes", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, themes);
                Assert.That(type.GetMethod("Initialize").Invoke(controller, new object[] { root.GetComponent(Find("SoulShift.Core.MapBounds")) }), Is.True);
                var tint = (Color)theme.GetType().GetField("groundTint").GetValue(theme);

                // 앞으로: 보스 위치(near 쪽)에서 가까운 타일이 먼저 바뀐다.
                type.GetMethod("ShowTheme").Invoke(controller, new object[] { 0, new Vector2(0.5f, 0.5f), false });
                var nearFirst = float.MaxValue; var farFirst = float.MaxValue;
                for (var t = 0.05f; t < 12f; t += 0.05f)
                {
                    type.GetMethod("AdvanceTransition").Invoke(controller, new object[] { 0.05f });
                    if (nearFirst == float.MaxValue && map.GetColor(near) != original) nearFirst = t;
                    if (farFirst == float.MaxValue && map.GetColor(far) != original) farFirst = t;
                }
                Assert.That(nearFirst, Is.LessThan(farFirst), "보스에 가까운 타일이 먼저 바뀐다.");
                Assert.That(nearFirst, Is.LessThan(1f), "가까운 타일은 바로 반응한다.");
                Assert.That(map.GetColor(near), Is.EqualTo(original * tint), "경계가 지나간 타일은 목표색에 정확히 멈춘다(어두운 띠에 남지 않는다).");
                Assert.That(map.GetColor(far), Is.EqualTo(original * tint));
                Assert.That((bool)type.GetProperty("IsTransitioning").GetValue(controller), Is.False);

                // 되돌아가기: 보스가 죽은 자리(far 쪽)에서 가까운 타일이 먼저 원래대로 돌아온다.
                var themed = original * tint;
                type.GetMethod("ShowTheme").Invoke(controller, new object[] { -1, new Vector2(30.5f, 0.5f), false });
                var nearBack = float.MaxValue; var farBack = float.MaxValue;
                for (var t = 0.05f; t < 12f; t += 0.05f)
                {
                    type.GetMethod("AdvanceTransition").Invoke(controller, new object[] { 0.05f });
                    if (farBack == float.MaxValue && map.GetColor(far) != themed) farBack = t;
                    if (nearBack == float.MaxValue && map.GetColor(near) != themed) nearBack = t;
                }
                Assert.That(farBack, Is.LessThan(nearBack), "죽은 위치에서 가까운 타일이 먼저 돌아온다.");
                Assert.That(map.GetColor(near), Is.EqualTo(original));
                Assert.That(map.GetColor(far), Is.EqualTo(original));
                Assert.That(map.GetTileFlags(near), Is.EqualTo(TileFlags.LockColor), "원래 타일 플래그로 복원된다.");
                Assert.That(map.GetTileFlags(far), Is.EqualTo(TileFlags.LockColor));
            }
            finally { Object.DestroyImmediate(controllerObject); Object.DestroyImmediate(root); Object.DestroyImmediate(tile); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ResetAndDisable_RestoreTileFlagsRenderersAndKeepLightAndColliders(bool disable)
        {
            Object themeClone = null;
            var root = new GameObject("TestForest", Find("SoulShift.Core.MapBounds"));
            var controllerObject = new GameObject("TestTheme");
            var tile = ScriptableObject.CreateInstance<Tile>();
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0f), 8);
            sprite.name = "forest_tree_0";
            try
            {
                var grid = new GameObject("Grid", typeof(Grid)); grid.transform.SetParent(root.transform);
                var map = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
                map.transform.SetParent(grid.transform);
                map.SetTile(Vector3Int.zero, tile);
                map.SetTileFlags(Vector3Int.zero, TileFlags.None);
                var originalColor = new Color(0.7f, 0.8f, 0.6f, 1f);
                map.SetColor(Vector3Int.zero, originalColor);
                map.SetTileFlags(Vector3Int.zero, TileFlags.LockColor | TileFlags.LockTransform);
                var tree = new GameObject("Tree", typeof(SpriteRenderer), typeof(BoxCollider2D)); tree.transform.SetParent(root.transform);
                var renderer = tree.GetComponent<SpriteRenderer>(); renderer.sprite = sprite;
                var disabledTree = new GameObject("HiddenTree", typeof(SpriteRenderer)); disabledTree.transform.SetParent(root.transform);
                var hidden = disabledTree.GetComponent<SpriteRenderer>(); hidden.sprite = sprite; hidden.enabled = false;
                var lightType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEngine.Rendering.Universal.Light2D")).First(t => t != null);
                var light = new GameObject("OriginalLight", lightType).GetComponent(lightType); light.transform.SetParent(root.transform);
                lightType.GetProperty("intensity").SetValue(light, 0.24f);
                var originalLightColor = new Color(0.5f, 0.62f, 0.78f);
                lightType.GetProperty("color").SetValue(light, originalLightColor);
                var controllerType = Find("SoulShift.Core.BossMapThemeController");
                var controller = controllerObject.AddComponent(controllerType);
                // Restoration must exercise a non-identity tint independent of an authored palette.
                // #549 intentionally preserves source floor color beneath its separate terrain layer.
                var theme = themeClone = Object.Instantiate(AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/Inspector.asset"));
                theme.GetType().GetField("groundTint").SetValue(theme, new Color(.7f, .6f, .8f, 1f));
                var themes = Array.CreateInstance(theme.GetType(), 1); themes.SetValue(theme, 0);
                controllerType.GetField("themes", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, themes);
                Assert.That(controllerType.GetMethod("Initialize").Invoke(controller, new object[] { root.GetComponent(Find("SoulShift.Core.MapBounds")) }), Is.True);
                controllerType.GetMethod("ShowTheme").Invoke(controller, new object[] { 1, Vector2.zero, true });
                Assert.That(map.GetColor(Vector3Int.zero), Is.Not.EqualTo(originalColor));
                Assert.That(renderer.enabled, Is.False);
                Assert.That(tree.GetComponent<BoxCollider2D>().enabled, Is.True);
                Assert.That(hidden.enabled, Is.False);
                Assert.That(hidden.transform.GetChild(0).GetComponent<SpriteRenderer>().enabled, Is.False);
                Assert.That(lightType.GetProperty("intensity").GetValue(light), Is.EqualTo(0.24f));
                Assert.That(lightType.GetProperty("color").GetValue(light), Is.EqualTo(originalLightColor));
                if (disable) controllerObject.SetActive(false); else controllerType.GetMethod("ResetMap").Invoke(controller, null);
                Assert.That(map.GetColor(Vector3Int.zero), Is.EqualTo(originalColor));
                Assert.That(map.GetTileFlags(Vector3Int.zero), Is.EqualTo(TileFlags.LockColor | TileFlags.LockTransform));
                Assert.That(renderer.enabled, Is.True);
                Assert.That(hidden.enabled, Is.False);
                Assert.That(tree.transform.localScale, Is.EqualTo(Vector3.one));
                Assert.That(controllerType.GetProperty("ActiveThemeIndex").GetValue(controller), Is.EqualTo(-1));
            }
            finally
            {
                Object.DestroyImmediate(controllerObject); Object.DestroyImmediate(root);
                Object.DestroyImmediate(tile); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture);
                if (themeClone != null) Object.DestroyImmediate(themeClone);
            }
        }
    }
}
