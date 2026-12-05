#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace SoulShift.WardenLava.Tests
{
    public sealed class WardenLavaPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private readonly List<Object> owned = new List<Object>();
        private Component flow, player, theme, controller;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any).Invoke(o, args);
        private static T Get<T>(object o, string name) => (T)o.GetType().GetProperty(name).GetValue(o);
        private static void Set(object o, string name, object value) => o.GetType().GetField(name, Any).SetValue(o, value);

        [Test]
        public void Arena_KeepsExplorationMapSize_AndAddsNoWalls()
        {
            var type = Type.GetType("SoulShift.WardenLava.BossCombatArena, Assembly-CSharp", false);
            Assert.That(type, Is.Not.Null);
            var bounds = Make("ArenaBounds", "Core.MapBounds");
            var original = Get<Rect>(bounds, "PlayableArea");
            var originalWorld = Get<Rect>(bounds, "WorldArea");
            var go = new GameObject("ArenaTest"); owned.Add(go); var arena = go.AddComponent(type);
            Set(arena, "mapBounds", bounds);
            Call(arena, "Enter", new Vector2(8, 8));
            // #779: 보스전 맵 크기는 기존 맵과 완전히 같다(이동 범위·카메라 범위 모두).
            Assert.That(Get<bool>(arena, "IsActive"), Is.True);
            Assert.That(Get<Rect>(bounds, "PlayableArea"), Is.EqualTo(original));
            Assert.That(Get<Rect>(bounds, "WorldArea"), Is.EqualTo(originalWorld));
            Assert.That(Get<Rect>(arena, "Area"), Is.EqualTo(original));
            Assert.That(go.GetComponentsInChildren<Collider2D>(true), Is.Empty, "기존 맵 경계가 막으므로 보스전용 벽은 없다.");
            Assert.That(go.GetComponentsInChildren<SpriteRenderer>(true), Is.Empty, "보스전용 경계 바위도 없다.");
            Call(arena, "Exit");
            Assert.That(Get<bool>(arena, "IsActive"), Is.False);
            Assert.That(Get<Rect>(bounds, "PlayableArea"), Is.EqualTo(original));
            Call(arena, "Enter", original.center); go.SetActive(false);
            Assert.That(Get<Rect>(bounds, "PlayableArea"), Is.EqualTo(original));
        }

        [UnitySetUp]
        public IEnumerator IsolatePreviousMain()
        {
            var previous = SceneManager.GetSceneByPath("Assets/Scenes/Main.unity");
            if (previous.IsValid() && previous.isLoaded)
            {
                var empty = SceneManager.CreateScene("WardenLavaIsolation");
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(previous);
            }
            yield return null;
        }

        private Component Make(string name, string type)
        {
            var go = new GameObject(name); owned.Add(go); return go.AddComponent(Find(type));
        }

        private void SetupMap()
        {
            Time.timeScale = 1f;
            var type = Type.GetType("SoulShift.WardenLava.WardenLavaMap, Assembly-CSharp", false);
            Assert.That(type, Is.Not.Null, "#548 needs a real map runtime component.");
            flow = Make("LavaTestFlow", "Core.GameFlow");
            Call(flow, "StartGame");
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var playerObject = Object.Instantiate(playerPrefab); owned.Add(playerObject);
            player = playerObject.GetComponent(Find("Player.PlayerStateController"));
            var bounds = Make("LavaTestBounds", "Core.MapBounds");
            var grid = new GameObject("Grid", typeof(Grid)); owned.Add(grid);
            grid.transform.SetParent(bounds.transform);
            var floor = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer)); floor.transform.SetParent(grid.transform);
            var tile = ScriptableObject.CreateInstance<Tile>(); owned.Add(tile);
            floor.GetComponent<Tilemap>().SetTile(new Vector3Int(40, 28, 0), tile);
            floor.GetComponent<Tilemap>().SetTile(new Vector3Int(70, 45, 0), tile);
            floor.GetComponent<TilemapRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            owned.Add(floor.GetComponent<TilemapRenderer>().sharedMaterial);
            theme = Make("LavaTestTheme", "Core.BossMapThemeController");
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/Warden.asset");
            var list = Array.CreateInstance(asset.GetType(), 1); list.SetValue(asset, 0); Set(theme, "themes", list);
            Set(theme, "gameFlow", flow); Call(theme, "Initialize", bounds);
            var root = new GameObject("LavaTestRuntime"); owned.Add(root); controller = root.AddComponent(type);
            var art = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/WardenLavaArt.asset");
            Assert.That(art, Is.Not.Null);
            Call(controller, "Configure", bounds, theme, player, flow, art);
            Call(controller, "Apply", 548);
            Call(theme, "ShowTheme", 0, new Vector2(40, 28), true);
            Call(controller, "Advance", 0f);
        }

        private void Enter(string id)
        {
            var body = ScriptableObject.CreateInstance(Find("Player.BodyDefinition")); owned.Add(body);
            Set(body, "id", id); Set(body, "maxHp", 100f); Set(body, "moveSpeed", 3f);
            Assert.That(Call(player, "EnterBody", body), Is.True);
        }

        private Vector3 HotPoint()
        {
            for (var y = 5.5f; y < 51; y++) for (var x = 5.5f; x < 75; x++)
                if ((bool)Call(controller, "IsHotAt", new Vector2(x, y))) return new Vector3(x, y, 0);
            Assert.Fail("No actual molten ground generated."); return Vector3.zero;
        }

        [TearDown]
        public void Cleanup()
        {
            Time.timeScale = 1f;
            for (var i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
            owned.Clear();
        }

        [UnityTest]
        public IEnumerator MainScene_HasOneExplicitMapPrefab_WithValidArtAndOriginalColliders()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var type = Type.GetType("SoulShift.WardenLava.WardenLavaMap, Assembly-CSharp", false);
            Assert.That(type, Is.Not.Null);
            var maps = Object.FindObjectsByType(type, FindObjectsSortMode.None);
            Assert.That(maps.Length, Is.EqualTo(1));
            Assert.That(Get<bool>(maps[0], "IsConfigured"), Is.True);
            Assert.That(Get<bool>(maps[0], "DamageActive"), Is.False, "Lava must not be active before first boss.");
            var forest = (Component)Object.FindFirstObjectByType(Find("Core.MapBounds"));
            Assert.That(forest.GetComponentsInChildren<Collider2D>().Length, Is.GreaterThan(4), "Existing blocking props and boundaries are retained.");
        }

        [Test]
        public void ActualHp_ImmediateTen_StayTick_ReentryGate_AndPause()
        {
            SetupMap(); Enter("knight"); player.transform.position = HotPoint();
            Call(controller, "Advance", 0f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(90));
            Call(controller, "Advance", .5f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(90));
            var hot = player.transform.position; player.transform.position = new Vector3(-20, -20);
            Call(controller, "Advance", .1f); player.transform.position = hot;
            Call(controller, "Advance", .1f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(90));
            Time.timeScale = 0; Call(controller, "Advance", 5f); Time.timeScale = 1;
            Call(controller, "Advance", .3f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(80));
            Call(controller, "Advance", 1f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(70));
            Call(controller, "Clear"); Call(controller, "Advance", 2f);
            Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(70));
        }

        [Test]
        public void GolemSoul_Shield_AndFieldTransition_DoNotTakeLavaDamage()
        {
            SetupMap(); player.transform.position = HotPoint();
            Call(controller, "Advance", 0f); Assert.That(Get<float>(player, "CurrentHp"), Is.Zero, "Soul has no body HP.");
            Enter("golem"); Call(controller, "Advance", 1f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(100));
            Enter("mage");
            Call(theme, "ShowTheme", 0, new Vector2(40, 28), false);
            Call(controller, "Advance", 5f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(100));
            Call(theme, "ShowTheme", 0, new Vector2(40, 28), true);
            Call(controller, "Advance", 0f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(90));
            Call(player, "SetShielded", true);
            Call(controller, "Advance", 1f); Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(90));
            Call(player, "SetShielded", false);
            Call(controller, "ResetMap");
            Assert.That(Get<bool>(controller, "DamageActive"), Is.False);
            Assert.That(Get<object>(controller, "Layout"), Is.Null);
        }

        [Test]
        public void ThemeVisibilityQuery_FollowsExpansionAndRestoration()
        {
            SetupMap();
            var near = new Vector2(40, 28); var far = new Vector2(70, 45);
            Call(theme, "ResetMap");
            Call(theme, "ShowTheme", 0, near, false);
            Assert.That(Call(theme, "IsThemeVisibleAt", 0, far), Is.False);
            Call(theme, "AdvanceTransition", .2f);
            Assert.That(Call(theme, "IsThemeVisibleAt", 0, near), Is.True);
            Call(theme, "ShowTheme", 0, near, true);
            Call(theme, "ShowTheme", -1, near, false);
            Call(theme, "AdvanceTransition", .2f);
            Assert.That(Call(theme, "IsThemeVisibleAt", 0, near), Is.False);
            Assert.That(Call(theme, "IsThemeVisibleAt", 0, far), Is.True);
        }

        [Test]
        public void FinalTransitionFrame_RevealsAshFloorBeyondTheLastFieldFront()
        {
            SetupMap(); Call(theme, "ResetMap");
            Call(theme, "ShowTheme", 0, new Vector2(40, 28), false);
            Call(theme, "AdvanceTransition", .2f); Call(controller, "UpdateVisuals");
            Call(theme, "AdvanceTransition", 100f); Call(controller, "UpdateVisuals");
            Assert.That(Get<bool>(theme, "IsTransitioning"), Is.False);
            foreach (var map in controller.GetComponentsInChildren<Tilemap>())
            {
                if (map.name != "AshGround") continue;
                foreach (var cell in map.cellBounds.allPositionsWithin)
                    if (map.HasTile(cell)) Assert.That(map.GetColor(cell).a, Is.EqualTo(1), "Final field frame must repaint the remaining outer floor.");
            }
        }

        [UnityTest]
        public IEnumerator NormalEncounter_EntryCapture_OverlapRestoration_AndDefeatCleanup()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            player = (Component)Object.FindFirstObjectByType(Find("Player.PlayerStateController"));
            theme = (Component)Object.FindFirstObjectByType(Find("Core.BossMapThemeController"));
            controller = (Component)Object.FindFirstObjectByType(Find("WardenLava.WardenLavaMap"));
            var story = Object.FindFirstObjectByType(Find("UI.Story.StoryGameplayController"));
            var bounds = Object.FindFirstObjectByType(Find("Core.MapBounds"));
            var originalArea = Get<Rect>(bounds, "PlayableArea");
            Call(flow, "StartGame");
            if (Get<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            player.GetType().GetProperty("IsDamageBlockedForTesting").SetValue(player, true);
            player.GetType().GetProperty("IsSoulTimerSuspended").SetValue(player, true);
            var runClock = Object.FindFirstObjectByType(Find("Core.RunClock"));
            Call(runClock, "JumpTo", (float)Call(runClock, "GetBossTime", 0));
            var deadline = Time.realtimeSinceStartup + 60f;
            var arrival = Object.FindFirstObjectByType(Find("Bosses.BossArrivalSequence"));
            while (Time.realtimeSinceStartup < deadline)
            {
                if (Get<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
                if (Get<bool>(controller, "DamageActive") && !Get<bool>(theme, "IsTransitioning") && !Get<bool>(arrival, "IsCinematic")) break;
                yield return null;
            }
            Assert.That(Get<bool>(controller, "DamageActive"), Is.True);
            Assert.That(Get<bool>(theme, "IsTransitioning"), Is.False);
            Assert.That(Get<bool>(arrival, "IsCinematic"), Is.False);
            var layout = Get<object>(controller, "Layout");
            Assert.That(Get<int>(layout, "Width"), Is.EqualTo(70)); Assert.That(Get<int>(layout, "Height"), Is.EqualTo(46));
            Assert.That(Get<bool>(layout, "IsCoverageWithinTolerance"), Is.True, "#628 cellular lava stays near the 50% target fill.");
            var full = Get<Rect>(bounds, "PlayableArea");
            Assert.That(full, Is.EqualTo(Get<Rect>(bounds, "ExplorationPlayableArea")), "#779: 보스전 맵은 기존 맵과 같은 크기다.");
            var arena = Object.FindFirstObjectByType(Find("WardenLava.BossCombatArena"));
            Assert.That(Get<bool>(arena, "IsActive"), Is.True);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                yield return null;
                Capture("v2-gameplay", Camera.main.transform.position, 5.625f, 640, 360);
                var world = Get<Rect>(bounds, "WorldArea");
                Capture("v2-overview", new Vector3(world.center.x, world.center.y, -10), world.height / 2, 896, 640);
            }
            // Exercise the same overlap notifications without another long arrival cutscene.
            Call(controller, "OnBossSpawned", 1, null);
            Call(theme, "ShowTheme", 1, new Vector2(40, 28), true);
            Call(controller, "UpdateVisuals");
            Assert.That(Get<bool>(controller, "DamageActive"), Is.False);
            Assert.That(Get<object>(controller, "Layout"), Is.SameAs(layout));
            Call(theme, "ShowTheme", 0, new Vector2(40, 28), true);
            Call(controller, "OnBossDefeated", 1, 0, 0);
            Call(controller, "UpdateVisuals");
            Assert.That(Get<bool>(controller, "DamageActive"), Is.True);
            Assert.That(Get<object>(controller, "Layout"), Is.SameAs(layout));

            var bossObject = (GameObject)controller.GetType().GetField("boss", Any).GetValue(controller);
            var healthType = Type.GetType("SoulShift.Enemies.EnemyHealth, SoulShift.Enemies", true);
            var health = bossObject.GetComponent(healthType);
            var damageType = Type.GetType("SoulShift.Combat.DamageInfo, SoulShift.Combat", true);
            var damage = Activator.CreateInstance(damageType, new object[] { 100000f, null });
            Call(health, "TryTakeDamage", damage);
            Assert.That(Get<bool>(controller, "DamageActive"), Is.False, "Actual boss death must stop lava immediately.");
            deadline = Time.realtimeSinceStartup + 30f;
            while (Get<bool>(theme, "IsTransitioning") && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Assert.That(Get<object>(controller, "Layout"), Is.Null);
            Assert.That(Get<Rect>(bounds, "PlayableArea"), Is.EqualTo(originalArea));
            Assert.That(Get<bool>(arena, "IsActive"), Is.False);
        }

        // 리뷰 회귀: 보스 영역 컴포넌트를 껐다 켜서 BossSpawned 구독 순서가 뒤집혀도 용암이 보스 영역(50x34)과 같은 범위로 만들어져야 한다.
        [UnityTest]
        public IEnumerator ArenaReenabled_LavaUsesTheSameRangeAsTheBossArena()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var arena = (Behaviour)Object.FindFirstObjectByType(Find("WardenLava.BossCombatArena"));
            Assert.That(arena, Is.Not.Null);
            arena.enabled = false; arena.enabled = true;
            var gameFlow = Object.FindFirstObjectByType(Find("Core.GameFlow"));
            Call(gameFlow, "StartGame");
            var story = Object.FindFirstObjectByType(Find("UI.Story.StoryGameplayController"));
            if (story != null && Get<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Object.FindFirstObjectByType(Find("Core.SpawnDirector"))).enabled = false;
            ((Behaviour)Object.FindFirstObjectByType(Find("Player.CollapseSystem"))).enabled = false;
            // 등장 컷씬을 끄면 보스가 바로 만들어진다(등장 순서는 이 시험의 대상이 아니다).
            ((Behaviour)Object.FindFirstObjectByType(Find("Bosses.BossArrivalSequence"))).enabled = false;
            var director = Object.FindFirstObjectByType(Find("Bosses.BossDirector"));
            Call(director, "OnBossTimeReached", 0);
            yield return null;
            var lava = Object.FindFirstObjectByType(Find("WardenLava.WardenLavaMap"));
            var layout = Get<object>(lava, "Layout");
            Assert.That(layout, Is.Not.Null, "The first boss must create the lava layout.");
            var area = Get<Rect>(arena, "Area");
            Assert.That(area.size, Is.EqualTo(new Vector2(70, 46)));
            Assert.That(Get<int>(layout, "Width"), Is.EqualTo(70), "Layout width must equal the boss arena width even after re-enabling the arena.");
            Assert.That(Get<int>(layout, "Height"), Is.EqualTo(46));
        }

        private void Capture(string name, Vector3 position, float size, int width, int height)
        {
            var go = new GameObject("WardenCapture");
            var camera = go.AddComponent<Camera>(); camera.CopyFrom(Camera.main);
            camera.enabled = false; camera.transform.position = position; camera.orthographicSize = size; camera.aspect = (float)width / height;
            camera.rect = new Rect(0, 0, 1, 1); camera.ResetProjectionMatrix(); camera.ResetCullingMatrix();
            var source = Camera.main.GetUniversalAdditionalCameraData();
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = source.renderPostProcessing; data.volumeLayerMask = source.volumeLayerMask;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            target.Create();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active; RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
            var directory = Path.Combine(Path.GetDirectoryName(Application.dataPath), "reports/Warden548");
            Directory.CreateDirectory(directory); File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
            RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture); Object.DestroyImmediate(go);
        }
    }
}
#endif
