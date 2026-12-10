#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.MapEffects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace SoulShift.HunterCemetery.Tests
{
    /// <summary>#550: 실제 Main에서 묘지 배치·충돌체, 이동 속도 30% 감소와 기사·영혼 면역, 둔화 비중첩, 쉴드, 해제를 검증한다.</summary>
    public sealed class HunterCemeteryPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, map, runtime, status, movement;
        private GameObject encounterOwner;
        private MapEffectManager manager;

        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(TypeOf(name), FindObjectsInactive.Include);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Any)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(matches => matches))
            .Invoke(target, args);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetProperty(name, Any).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetProperty(name, Any).SetValue(target, value);

        private float Effective => Read<float>(status, "EffectiveSlowMultiplier");
        private float BaseSpeed => Read<float>(movement, "MoveSpeed");
        private void Tick(float seconds = .02f) => manager.Tick(seconds);
        private Rect Playable => Read<Rect>(map, "PlayableArea");

        private void Enter(string body)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset");
            Assert.That(Call(player, "EnterBody", asset), Is.EqualTo(true));
        }

        private IEnumerator Prepare(bool activate = true)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); map = Find("Core.MapBounds");
            runtime = Find("HunterCemetery.HunterCemeteryMap");
            Assert.That(runtime, Is.Not.Null, "Main must contain the installed cemetery adapter prefab.");
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Core.SpawnDirector")).enabled = false;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            Write(player, "IsDamageBlockedForTesting", true); Write(player, "IsSoulTimerSuspended", true);
            status = player.GetComponent(TypeOf("Player.PlayerStatusEffects"));
            movement = player.GetComponent(TypeOf("Player.PlayerMovement"));
            manager = Read<MapEffectManager>(Find("MapEffectsIntegration.MapEffectHost"), "Manager");
            // 기존 용암·발판 Hunter 맵과 같은 40×28 전투 영역(탐험 영역 중심).
            var center = Read<Rect>(map, "ExplorationPlayableArea").center;
            var playable = new Rect(center - new Vector2(20f, 14f), new Vector2(40f, 28f));
            var world = new Rect(playable.min - Vector2.one * 3f, playable.size + Vector2.one * 6f);
            encounterOwner = new GameObject("CemeteryTestEncounter");
            Call(map, "SetEncounterArea", encounterOwner, world, playable);
            Enter("Warrior");
            if (activate) { Call(runtime, "Activate"); yield return null; }
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActualMain_BuildsApprovedLayout_WithCollidersOnlyOnOuterStructures_AndOpenCenter()
        {
            yield return Prepare();
            var area = Playable;
            Assert.That(area.size, Is.EqualTo(new Vector2(40, 28)));
            Assert.That(Read<bool>(runtime, "IsActive"), Is.True);
            var visuals = Read<object>(runtime, "Visuals");
            var root = Read<GameObject>(visuals, "Root");
            Assert.That(Read<int>(runtime, "PropCount"), Is.GreaterThan(60));
            var colliders = root.GetComponentsInChildren<Collider2D>();
            Assert.That(colliders.Length, Is.EqualTo(Read<int>(runtime, "ColliderCount")).And.GreaterThan(10));
            var obstacle = LayerMask.NameToLayer("Obstacle");
            var open = new Rect(area.center - new Vector2(14f, 8f), new Vector2(28f, 16f));
            foreach (var collider in colliders)
            {
                Assert.That(collider.isTrigger, Is.False);
                Assert.That(collider.gameObject.layer, Is.EqualTo(obstacle));
                Assert.That(open.Overlaps(Rect.MinMaxRect(collider.bounds.min.x, collider.bounds.min.y, collider.bounds.max.x, collider.bounds.max.y)), Is.False,
                    collider.name + " blocks the central combat space.");
            }

            foreach (var name in new[] { "CoffinSlab", "GraveMound", "FlagstonePatch", "GraveRubble", "FuneralFlowers", "Bones", "ThornBush", "SmallHeadstone", "BrokenCross" })
                foreach (var prop in root.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name == name))
                    Assert.That(prop.GetComponent<Collider2D>(), Is.Null, name + " must be passable.");
            // Physics query: nothing solid from the cemetery inside the open combat rectangle.
            var hits = Physics2D.OverlapBoxAll(open.center, open.size, 0f, LayerMask.GetMask("Obstacle"));
            Assert.That(hits.Any(h => h.transform.IsChildOf(root.transform)), Is.False);

            var ground = root.GetComponentInChildren<Tilemap>();
            Assert.That(ground.cellBounds.size.x, Is.GreaterThanOrEqualTo(46), "ground covers the world area (playable + 3 margin)");
            Assert.That(ground.cellBounds.size.y, Is.GreaterThanOrEqualTo(34));
            var distinct = ground.GetTilesBlock(ground.cellBounds).Where(t => t != null).Select(t => ((Tile)t).sprite.name).Distinct().Count();
            Assert.That(ground.GetComponent<TilemapRenderer>().sortingOrder, Is.LessThan(-90));
            Assert.That(ground.GetTile(new Vector3Int(0, 0, 0)), Is.Not.Null);
            // 원본 좌상단 행 우선 → 셀 (0,0)은 원본 마지막 행(15)의 첫 조각이다.
            Assert.That(((Tile)ground.GetTile(new Vector3Int(0, 0, 0))).sprite.name, Does.EndWith("Ground_15_00"));
            Assert.That(((Tile)ground.GetTile(new Vector3Int(1, 15, 0))).sprite.name, Does.EndWith("Ground_00_01"));
            Assert.That(distinct, Is.EqualTo(256));
            foreach (var fx in root.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("Mist_") || r.name.StartsWith("Mote_")))
                Assert.That(fx.sortingOrder, Is.LessThan(0), "Fog must stay below characters, enemies and projectiles.");
            foreach (var tall in root.GetComponentsInChildren<SpriteRenderer>().Where(r => r.GetComponent<Collider2D>() != null))
                Assert.That(tall.sortingOrder, Is.EqualTo(0), "Solid structures Y-sort with characters like other blocking props.");
        }

        [UnityTest]
        public IEnumerator FearEffect_SlowsMageAssassinGolemByThirtyPercent_KnightAndSoulAreImmune()
        {
            yield return Prepare();
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.FearGraveyard));
            Tick(); Assert.That(Effective, Is.EqualTo(1f), "Knight is immune.");
            Assert.That(Read<bool>(runtime, "IsSlowing"), Is.False);

            Enter("Mage"); Tick();
            Assert.That(BaseSpeed * Effective, Is.EqualTo(3.5f).Within(1e-4f));
            Assert.That(Read<bool>(runtime, "IsSlowing"), Is.True);
            Enter("Assassin"); Tick();
            Assert.That(BaseSpeed * Effective, Is.EqualTo(4.2f).Within(1e-4f));
            Enter("Golem"); Tick();
            Assert.That(BaseSpeed * Effective, Is.EqualTo(2.8f).Within(1e-4f));
            Enter("Warrior"); Tick();
            Assert.That(Effective, Is.EqualTo(1f), "Switching back to the knight releases the slow.");
            Enter("Mage"); Tick(); Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f));
            Call(player, "LeaveBody", Enum.Parse(TypeOf("Player.BodyLeaveReason"), "Voluntary")); Tick();
            Assert.That(Effective, Is.EqualTo(1f), "Soul is immune.");
        }

        [UnityTest]
        public IEnumerator FearVision_NarrowsOnMapEntry_WidensAfterKnightPossession_AndClearsOnExitAndRestart()
        {
            yield return Prepare(activate: false);
            var mask = Find("UI.CollapseVisionMask");
            var image = (Behaviour)mask.GetType().GetField("maskImage", Any).GetValue(mask);
            var material = (Material)mask.GetType().GetField("runtimeMaterial", Any).GetValue(mask);
            var fearRadius = (float)mask.GetType().GetField("fearRadius", Any).GetValue(mask);
            var transition = (float)mask.GetType().GetField("fearTransitionSeconds", Any).GetValue(mask);
            float Radius() => material.GetFloat("_Radius") * Camera.main.orthographicSize * 2f;

            Enter("Mage");
            yield return new WaitForSecondsRealtime(0.5f);
            Call(runtime, "Activate");
            yield return new WaitForSeconds(transition * 0.5f);
            Assert.That(image.enabled, Is.True);
            Assert.That(Radius(), Is.GreaterThan(fearRadius), "맵 진입과 동시에 최소 반경으로 줄어들지 않는다.");
            yield return new WaitForSeconds(transition);
            Assert.That(Radius(), Is.EqualTo(fearRadius).Within(0.01f));

            Write(player, "IsPossessionAnimating", true);
            Enter("Warrior");
            yield return new WaitForSeconds(transition);
            Assert.That(image.enabled, Is.True, "빙의 연출 중에도 공포 시야 마스크를 유지한다.");
            Assert.That(Radius(), Is.EqualTo(fearRadius).Within(0.01f), "빙의 연출이 끝나기 전에는 시야가 넓어지지 않는다.");
            Assert.That(material.GetFloat("_Fade"), Is.Zero, "공포 시야에 별도 암전을 얹지 않는다.");
            Write(player, "IsPossessionAnimating", false);
            yield return new WaitForSeconds(transition * 0.5f);
            Assert.That(image.enabled, Is.True);
            Assert.That(Radius(), Is.GreaterThan(fearRadius));
            yield return new WaitForSeconds(transition);
            Assert.That(image.enabled, Is.False, "기사의 시야가 완전히 열린다.");

            Enter("Mage");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(image.enabled, Is.True, "면역이 아닌 육체로 바꾸면 다시 좁아진다.");
            manager.SetMap(MapEffectMap.Lava);
            yield return null;
            Assert.That(image.enabled, Is.False, "다른 맵에는 공포 시야가 남지 않는다.");

            Call(runtime, "Activate");
            yield return new WaitForSeconds(transition);
            Assert.That(image.enabled, Is.True);
            Assert.That(Call(flow, "GameOver"), Is.True);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.FearGraveyard), "결과 화면에 들어갈 때 맵은 유지된다.");
            Assert.That(Call(flow, "StartGame"), Is.True);
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(Radius(), Is.GreaterThan(fearRadius), "새 런의 영혼 시야에는 공포 제한이 남지 않는다.");
        }

        [UnityTest]
        public IEnumerator FearEffect_AppliesEverywhere_NotOnlyOnSpecificGravesOrTiles()
        {
            yield return Prepare();
            Enter("Mage");
            var area = Playable;
            foreach (var point in new[] { area.center, area.min + Vector2.one * 2f, area.max - Vector2.one * 2f, area.center + new Vector2(8, -5) })
            {
                player.transform.position = point; Tick();
                Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f), "slow must not depend on position " + point);
            }
        }

        [UnityTest]
        public IEnumerator FearEffect_StrongestSlowOnly_NeverMultiplied()
        {
            yield return Prepare();
            Enter("Mage"); Tick();
            Assert.That(Call(status, "ApplySlow", .8f, 3f), Is.EqualTo(true));
            Tick(); Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f), "0.7 and 0.8 must not become 0.56.");
            Assert.That(Call(status, "ApplySlow", .5f, 3f), Is.EqualTo(true));
            Tick(); Assert.That(Effective, Is.EqualTo(.5f).Within(1e-4f), "the stronger one wins and is not combined with the map slow.");
            Call(status, "ClearAll");
            Tick(); Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f), "after the timed slow ends only the map slow remains.");
        }

        [UnityTest]
        public IEnumerator FearEffect_ShopShieldBlocksIt_AndItReturnsWhenShieldEnds()
        {
            yield return Prepare();
            Enter("Mage");
            Call(player, "SetShielded", true); Tick();
            Assert.That(Effective, Is.EqualTo(1f));
            Assert.That(Read<bool>(runtime, "IsSlowing"), Is.False);
            Call(player, "SetShielded", false); Tick();
            Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator Deactivate_MapSwitch_Restart_RemoveSlowCollidersAndFog()
        {
            yield return Prepare();
            Enter("Golem"); Tick();
            var root = Read<GameObject>(Read<object>(runtime, "Visuals"), "Root");
            Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f));

            manager.SetMap(MapEffectMap.Lava); yield return null;
            Assert.That(Effective, Is.EqualTo(1f), "Leaving the map releases the slow at once.");
            Assert.That(Read<bool>(runtime, "IsActive"), Is.False);
            Assert.That(root == null, Is.True, "Props, colliders and fog are destroyed.");
            Assert.That(Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Any(c => c.name == "CrossHeadstone" || c.name == "CryptDoor"), Is.False);
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r => r.name.StartsWith("Mist_") || r.name.StartsWith("Mote_")), Is.False);

            Call(runtime, "Activate"); yield return null; Tick();
            Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f));
            Call(runtime, "Deactivate"); yield return null;
            Assert.That(Effective, Is.EqualTo(1f)); Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));

            Call(runtime, "Activate"); yield return null; Tick();
            Call(flow, "GameOver"); yield return null;
            Assert.That(Read<bool>(runtime, "IsActive"), Is.True, "#781: 게임 오버 창 뒤에 묘지 맵이 그대로 남는다.");
            Call(flow, "StartGame"); yield return null;
            Assert.That(Effective, Is.EqualTo(1f), "다시 시작하면 둔화가 사라진다.");
            Assert.That(Read<bool>(runtime, "IsActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
        }

        [UnityTest]
        public IEnumerator Activate_Twice_DoesNotDuplicateVisuals()
        {
            yield return Prepare();
            var first = Read<GameObject>(Read<object>(runtime, "Visuals"), "Root");
            Call(runtime, "Activate");
            Assert.That(Read<GameObject>(Read<object>(runtime, "Visuals"), "Root"), Is.SameAs(first));
            Assert.That(runtime.GetComponentsInChildren<Tilemap>().Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Pause_KeepsTheSlow_ThenResumeAndRemoveRestoreMovement()
        {
            yield return Prepare();
            Enter("Mage"); Tick();
            manager.HoldPause(this);
            Tick(5f);
            Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f), "A paused transition keeps the state; it does not reapply or leak.");
            manager.ReleasePause(this); Tick();
            Assert.That(Effective, Is.EqualTo(.7f).Within(1e-4f));
            manager.ClearMap();
            Assert.That(Effective, Is.EqualTo(1f));
        }

        // 증빙 이미지: SOULSHIFT_CAPTURE=1일 때만 Docs/HunterCemetery/Previews에 쓴다.
        [UnityTest]
        public IEnumerator Capture_OverviewAndPlayerCamera()
        {
            if (Environment.GetEnvironmentVariable("SOULSHIFT_CAPTURE") != "1" || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Set SOULSHIFT_CAPTURE=1 with a graphics device to refresh the review images.");
            yield return Prepare();
            ((Behaviour)Find("Bosses.BossArrivalSequence")).enabled = false;
            var area = Playable;
            player.transform.position = area.center + new Vector2(-2f, -3f);
            Physics2D.SyncTransforms();
            for (var i = 0; i < 6; i++) yield return null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/HunterCemetery/Previews"));
            Directory.CreateDirectory(dir);
            Capture(Path.Combine(dir, "Hunter_Cemetery_UnityOverview.png"), new Vector3(area.center.x, area.center.y, -10), 15.75f, 1792, 1008);
            Capture(Path.Combine(dir, "Hunter_Cemetery_Unity640.png"), player.transform.position + new Vector3(0, 0, -10), 5.625f, 640, 360);
            Capture(Path.Combine(dir, "Hunter_Cemetery_UnityNorthWest.png"), new Vector3(area.xMin + 8f, area.yMax - 4.5f, -10), 5.625f, 640, 360);
        }

        private static void Capture(string path, Vector3 at, float size, int width, int height)
        {
            var go = new GameObject("CemeteryCapture");
            var camera = go.AddComponent<Camera>(); camera.CopyFrom(Camera.main); camera.enabled = false;
            camera.transform.position = at; camera.orthographicSize = size; camera.aspect = (float)width / height;
            camera.rect = new Rect(0, 0, 1, 1); camera.ResetWorldToCameraMatrix(); camera.ResetProjectionMatrix(); camera.ResetCullingMatrix();
            var source = Camera.main.GetUniversalAdditionalCameraData();
            var data = camera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = source.renderPostProcessing; data.volumeLayerMask = source.volumeLayerMask;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture); Object.DestroyImmediate(go); }
        }

        // #630: 회색 필터는 캐릭터 스프라이트(플레이어·적의 Visual)에만, 맵이 켜진 동안만 적용된다.
        private const string GrayShader = "SoulShift/2D/FearGrayscaleSprite";

        [UnityTest]
        public IEnumerator Grayscale_AppliesToPlayerAndEnemyVisuals_KeepsColorAndSpecialMaterials_AndRestoresOnDeactivate()
        {
            yield return Prepare(false);
            var visual = player.GetComponent<SpriteRenderer>();
            var playerOriginal = visual.sharedMaterial;
            var originalColor = visual.color;
            var fakeEnemy = new GameObject("FakeEnemy");
            var enemyVisual = new GameObject("Visual"); enemyVisual.transform.SetParent(fakeEnemy.transform, false);
            var enemyRenderer = enemyVisual.AddComponent<SpriteRenderer>();
            enemyRenderer.sprite = visual.sprite;
            enemyRenderer.sharedMaterial = playerOriginal;
            var enemyOriginal = enemyRenderer.sharedMaterial;

            Call(runtime, "Activate");
            yield return null; yield return null;
            var filter = Read<Component>(runtime, "Grayscale");
            Assert.That(filter, Is.Not.Null);
            Assert.That(visual.sharedMaterial.shader.name, Is.EqualTo(GrayShader), "플레이어 몸 스프라이트가 회색조여야 한다.");
            Assert.That(visual.color, Is.EqualTo(originalColor), "색은 건드리지 않는다(영혼 투명도·피격 색 유지).");
            Call(filter, "TrackRoot", fakeEnemy.transform);
            yield return null;
            Assert.That(enemyRenderer.sharedMaterial.shader.name, Is.EqualTo(GrayShader), "적 몸 스프라이트도 회색조여야 한다.");

            // 피격 점멸처럼 색을 바꿔도 필터가 유지된다.
            enemyRenderer.color = Color.red; visual.color = new Color(1, 1, 1, .5f);
            yield return null;
            Assert.That(enemyRenderer.sharedMaterial.shader.name, Is.EqualTo(GrayShader));
            Assert.That(visual.sharedMaterial.shader.name, Is.EqualTo(GrayShader));
            Assert.That(enemyRenderer.color, Is.EqualTo(Color.red));
            // 다른 효과의 특수 머티리얼은 덮지 않고, 원래대로 돌려놓으면 다시 회색으로 덮는다.
            var special = new Material(Shader.Find("Hidden/InternalErrorShader") ?? Shader.Find("Sprites/Default")) { name = "Special" };
            var gray = enemyRenderer.sharedMaterial;
            enemyRenderer.sharedMaterial = special;
            yield return null;
            if (special.shader.name != "Sprites/Default") Assert.That(enemyRenderer.sharedMaterial, Is.SameAs(special));
            enemyRenderer.sharedMaterial = enemyOriginal;
            yield return null;
            Assert.That(enemyRenderer.sharedMaterial.shader.name, Is.EqualTo(GrayShader));

            visual.color = originalColor;
            Call(runtime, "Deactivate");
            yield return null;
            Assert.That(visual.sharedMaterial, Is.SameAs(playerOriginal), "맵을 나가면 원래 머티리얼로 돌아온다.");
            Assert.That(enemyRenderer.sharedMaterial, Is.SameAs(enemyOriginal));
            Assert.That(Read<Component>(runtime, "Grayscale"), Is.Null);
            Object.Destroy(special);
        }

        // #742: 확장 연출이 없는 일반 활성화는 기존처럼 즉시 전체 세기, 페이드 인을 요청하면 0에서 시작해 전체 세기에 도달한다.
        [UnityTest]
        public IEnumerator Grayscale_ActivatedWithoutExpansion_IsFullStrengthAtOnce_FadeInStartsFromZero()
        {
            yield return Prepare(false);
            Call(runtime, "Activate");
            Assert.That(Read<bool>(runtime, "IsGrayscalePending"), Is.False, "연출이 없으면 대기하지 않는다.");
            var filter = Read<Component>(runtime, "Grayscale");
            Assert.That(filter, Is.Not.Null);
            Assert.That(Read<bool>(filter, "IsFading"), Is.False);
            Assert.That(Read<float>(filter, "CurrentStrength"), Is.EqualTo(Read<float>(filter, "Strength")));
            yield return null; yield return null;
            Assert.That(player.GetComponent<SpriteRenderer>().sharedMaterial.shader.name, Is.EqualTo(GrayShader));
            Call(runtime, "Deactivate");

            // 페이드 인: 0에서 시작해 실시간으로 올라 전체 세기에서 멈춘다.
            var visual = player.GetComponent<SpriteRenderer>();
            var host = new GameObject("FadeHost");
            var fade = host.AddComponent(filter.GetType());
            Call(fade, "Configure", player, 1f);
            Call(fade, "BeginFadeIn", .4f);
            Assert.That(Read<float>(fade, "CurrentStrength"), Is.EqualTo(0f));
            Assert.That(Read<bool>(fade, "IsFading"), Is.True);
            var deadline = Time.realtimeSinceStartup + 10f;
            while (Read<bool>(fade, "IsFading") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Read<bool>(fade, "IsFading"), Is.False);
            Assert.That(Read<float>(fade, "CurrentStrength"), Is.EqualTo(1f).Within(1e-4f));
            Object.Destroy(host);
        }

        [UnityTest]
        public IEnumerator Grayscale_StrengthIsAnInspectorValue_ZeroTurnsItOff()
        {
            yield return Prepare(false);
            var field = runtime.GetType().GetField("grayscaleStrength", Any);
            Assert.That(field, Is.Not.Null, "grayscaleStrength must be a serialized Inspector value.");
            Assert.That((float)field.GetValue(runtime), Is.EqualTo(1f));
            field.SetValue(runtime, 0f);
            Call(runtime, "Activate");
            yield return null;
            Assert.That(Read<Component>(runtime, "Grayscale"), Is.Null);
            var visual = player.GetComponent<SpriteRenderer>();
            Assert.That(visual.sharedMaterial.shader.name, Is.Not.EqualTo(GrayShader));
        }

        // #659 리뷰: 같은 프레임에 활성→정리→재활성이 반복돼도(Destroy는 프레임 끝에 처리됨) 필터가 하나만 있고 NRE가 없어야 한다.
        [UnityTest]
        public IEnumerator Grayscale_ReactivatedInTheSameFrame_ReusesOneFilter_WithoutErrors()
        {
            yield return Prepare(false);
            var visual = player.GetComponent<SpriteRenderer>();
            var original = visual.sharedMaterial;
            for (int i = 0; i < 3; i++)
            {
                Call(runtime, "Activate");
                Assert.That(Read<Component>(runtime, "Grayscale"), Is.Not.Null, "활성 직후 필터가 있어야 한다(" + i + ").");
                Call(runtime, "Deactivate");
                Assert.That(Read<Component>(runtime, "Grayscale"), Is.Null);
            }
            Call(runtime, "Activate");
            yield return null; yield return null;
            var filter = Read<Component>(runtime, "Grayscale");
            Assert.That(filter, Is.Not.Null);
            Assert.That(runtime.GetComponents(filter.GetType()).Length, Is.EqualTo(1), "필터 컴포넌트는 하나만 있어야 한다.");
            Assert.That(Read<int>(filter, "TrackedCount"), Is.GreaterThan(0));
            Assert.That(visual.sharedMaterial.shader.name, Is.EqualTo(GrayShader));
            Call(runtime, "Deactivate");
            yield return null;
            Assert.That(visual.sharedMaterial, Is.SameAs(original), "다시 나가면 원래 머티리얼로 돌아온다.");
        }

        // #659 리뷰: 회색 적이 얼고, 얼린 채 공포 맵을 나간 뒤 해동되면 원래(회색 아닌) 머티리얼로 돌아와야 한다.
        [UnityTest]
        public IEnumerator Grayscale_EnemyFrozenThenMapLeft_ThawsToOriginalMaterial()
        {
            yield return Prepare(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var enemy = Object.Instantiate(prefab, new Vector2(Playable.center.x + 6f, Playable.center.y), Quaternion.identity);
            var renderer = enemy.GetComponentsInChildren<SpriteRenderer>().First(r => r.sharedMaterial != null);
            var original = renderer.sharedMaterial;
            var effects = enemy.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusEffects");
            Assert.That(effects, Is.Not.Null);
            Call(runtime, "Activate");
            for (int i = 0; i < 20 && renderer.sharedMaterial.shader.name != GrayShader; i++) yield return null;
            Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo(GrayShader), "얼리기 전에 적이 회색이어야 한다.");
            Assert.That(Call(effects, "ApplyFreeze", 5f), Is.EqualTo(true));
            yield return null; yield return null;
            Assert.That(renderer.sharedMaterial.shader.name, Is.Not.EqualTo(GrayShader), "얼리기 머티리얼이 회색을 덮는다.");
            var frozenMaterial = renderer.sharedMaterial;

            Call(runtime, "Deactivate");
            yield return null;
            Assert.That(renderer.sharedMaterial, Is.SameAs(frozenMaterial), "맵을 나가도 얼린 적은 얼림 표시를 유지한다.");
            Call(effects, "ReleaseFreeze");
            yield return null; yield return null;
            Assert.That(renderer.sharedMaterial != null, Is.True, "해동 뒤 머티리얼이 삭제되면 안 된다.");
            Assert.That(renderer.sharedMaterial, Is.SameAs(original), "맵 밖에서 해동되면 원래 머티리얼로 돌아온다(회색 아님).");
            Object.Destroy(enemy);
        }

        // #659 2차 리뷰: 맵 이탈과 해동이 같은 프레임이면(회색 머티리얼 Destroy는 프레임 끝) 삭제 예정 회색 대신 원본으로 돌아와야 한다.
        private IEnumerator FrozenInGrayMap_ThenSameFrame(bool leaveFirst)
        {
            yield return Prepare(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var enemy = Object.Instantiate(prefab, new Vector2(Playable.center.x + 6f, Playable.center.y), Quaternion.identity);
            var renderer = enemy.GetComponentsInChildren<SpriteRenderer>().First(r => r.sharedMaterial != null);
            var original = renderer.sharedMaterial;
            var effects = enemy.GetComponents<Component>().First(c => c != null && c.GetType().Name == "EnemyStatusEffects");
            Call(runtime, "Activate");
            for (int i = 0; i < 20 && renderer.sharedMaterial.shader.name != GrayShader; i++) yield return null;
            Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo(GrayShader), "얼리기 전에 적이 회색이어야 한다.");
            Assert.That(Call(effects, "ApplyFreeze", 5f), Is.EqualTo(true));
            yield return null; yield return null;

            if (leaveFirst) { Call(runtime, "Deactivate"); Call(effects, "ReleaseFreeze"); }
            else { Call(effects, "ReleaseFreeze"); Call(runtime, "Deactivate"); }
            yield return null; yield return null;
            Assert.That(renderer.sharedMaterial != null, Is.True, "삭제된 회색 머티리얼이 남으면 안 된다.");
            Assert.That(renderer.sharedMaterial, Is.SameAs(original), "같은 프레임 이탈·해동 뒤 원래 머티리얼이어야 한다.");
            Object.Destroy(enemy);
        }

        [UnityTest]
        public IEnumerator Grayscale_MapLeftAndThawedInTheSameFrame_LeaveFirst_RestoresOriginal() => FrozenInGrayMap_ThenSameFrame(true);

        [UnityTest]
        public IEnumerator Grayscale_MapLeftAndThawedInTheSameFrame_ThawFirst_RestoresOriginal() => FrozenInGrayMap_ThenSameFrame(false);
    }
}
#endif
