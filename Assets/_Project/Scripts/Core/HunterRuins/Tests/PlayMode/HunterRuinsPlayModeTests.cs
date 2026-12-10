#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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

namespace SoulShift.HunterRuins.Tests
{
    /// <summary>#551: 실제 Main에서 유적 배치·충돌체, 3초 주기·회차당 5개·화면 안 위치·고정, 1초 예고·폭발 반경·회차당 피해 상한, 면역, 정지·전환 정리를 검증한다.</summary>
    public sealed class HunterRuinsPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, map, runtime;
        private GameObject encounterOwner;
        private MapEffectManager manager;
        private Camera camera;

        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(TypeOf(name), FindObjectsInactive.Include);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Any)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(matches => matches))
            .Invoke(target, args);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetProperty(name, Any).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetProperty(name, Any).SetValue(target, value);

        private Rect Playable => Read<Rect>(map, "PlayableArea");
        private object Effect => Read<object>(runtime, "Effect");
        private int Spawned => Read<int>(Effect, "RoundsSpawned");
        private int Active => Read<int>(Effect, "ActiveGlyphCount");
        private List<Vector2> Centers => ((IEnumerable<Vector2>)Read<object>(Effect, "LastRoundCenters")).ToList();
        private float Hp => Read<float>(player, "CurrentHp");
        // 기본은 관리자를 시험이 직접 멈춰 두고(frozen) 효과의 Tick을 시험이 정확한 시간만큼 부른다. 실제 프레임(MapEffectHost.Update)이 시간을 더하지 못한다.
        private readonly object frozen = new object();
        private bool isFrozen;
        private void Tick(float seconds)
        {
            if (isFrozen) ((IMapEffect)Effect).Tick(seconds); else manager.Tick(seconds);
        }

        private void Enter(string body)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset");
            Assert.That(Call(player, "EnterBody", asset), Is.EqualTo(true));
        }

        private void SetBattleArea(Vector2 size)
        {
            var center = Read<Rect>(map, "ExplorationPlayableArea").center;
            var playable = new Rect(center - size * .5f, size);
            var world = new Rect(playable.min - Vector2.one * 3f, playable.size + Vector2.one * 6f);
            if (encounterOwner != null) { Call(map, "ClearEncounterArea", encounterOwner); Object.Destroy(encounterOwner); }
            encounterOwner = new GameObject("RuinsTestEncounter");
            Call(map, "SetEncounterArea", encounterOwner, world, playable);
        }

        private IEnumerator Prepare(bool damageEnabled = false, bool freeze = true)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); map = Find("Core.MapBounds");
            runtime = Find("HunterRuins.HunterRuinsMap");
            Assert.That(runtime, Is.Not.Null, "Main must contain the installed ruins adapter prefab.");
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Core.SpawnDirector")).enabled = false;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            Write(player, "IsDamageBlockedForTesting", !damageEnabled); Write(player, "IsSoulTimerSuspended", true);
            manager = Read<MapEffectManager>(Find("MapEffectsIntegration.MapEffectHost"), "Manager");
            camera = Camera.main;
            SetBattleArea(new Vector2(40f, 28f));
            Enter("Warrior");
            Call(runtime, "SetRandomForTesting", new System.Random(551));
            Call(runtime, "Activate");
            isFrozen = freeze;
            if (freeze) manager.HoldPause(frozen);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            yield return null;
        }

        private static Rect View(Camera cam)
        {
            var height = cam.orthographicSize * 2f; var width = height * cam.aspect;
            return new Rect(cam.transform.position.x - width / 2f, cam.transform.position.y - height / 2f, width, height);
        }

        [UnityTest]
        public IEnumerator ActualMain_BuildsApprovedRuins_CollidersOnlyOnOuterStructures_CenterOpen_NoGlyphsYet()
        {
            yield return Prepare();
            var area = Playable;
            Assert.That(area.size, Is.EqualTo(new Vector2(40, 28)));
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.ManaRuins));
            Assert.That(Read<bool>(runtime, "IsActive"), Is.True);
            var root = Read<GameObject>(Read<object>(runtime, "Visuals"), "Root");
            Assert.That(Read<int>(runtime, "PropCount"), Is.GreaterThan(60));
            var colliders = root.GetComponentsInChildren<Collider2D>();
            Assert.That(colliders.Length, Is.EqualTo(Read<int>(runtime, "ColliderCount")).And.GreaterThan(15));
            var obstacle = LayerMask.NameToLayer("Obstacle");
            var open = new Rect(area.center - new Vector2(14f, 8f), new Vector2(28f, 16f));
            foreach (var collider in colliders)
            {
                Assert.That(collider.isTrigger, Is.False);
                Assert.That(collider.gameObject.layer, Is.EqualTo(obstacle));
                Assert.That(open.Overlaps(Rect.MinMaxRect(collider.bounds.min.x, collider.bounds.min.y, collider.bounds.max.x, collider.bounds.max.y)), Is.False,
                    collider.name + " blocks the central combat space.");
            }

            foreach (var name in new[] { "ColumnDrum", "MarbleRubble", "StoneFragments", "BooksScrolls", "FlagstonePatch", "ConduitStraight", "ConduitCorner", "ConduitJunction" })
                foreach (var prop in root.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name == name))
                    Assert.That(prop.GetComponent<Collider2D>(), Is.Null, name + " must be passable.");
            var ground = root.GetComponentInChildren<Tilemap>();
            Assert.That(ground.cellBounds.size.x, Is.GreaterThanOrEqualTo(46)); Assert.That(ground.cellBounds.size.y, Is.GreaterThanOrEqualTo(34));
            Assert.That(((Tile)ground.GetTile(new Vector3Int(0, 0, 0))).sprite.name, Does.EndWith("Ground_15_00"), "cell (0,0) is the last source row");
            Assert.That(((Tile)ground.GetTile(new Vector3Int(1, 15, 0))).sprite.name, Does.EndWith("Ground_00_01"));
            Assert.That(ground.GetTilesBlock(ground.cellBounds).Where(t => t != null).Select(t => ((Tile)t).sprite.name).Distinct().Count(), Is.EqualTo(256));
            Assert.That(Active, Is.Zero, "No glyph exists before the first round; glyphs are never permanent tiles.");
            Assert.That(root.GetComponentsInChildren<SpriteRenderer>().Any(r => r.sprite != null && r.sprite.name.Contains("telegraph")), Is.False);
        }

        [UnityTest]
        public IEnumerator Rounds_EveryThreeSeconds_ExactlyTwelveGlyphsAtOnce_InsideCameraAndBattleArea_FixedInWorld()
        {
            yield return Prepare();
            player.transform.position = Playable.center;
            yield return null;
            Tick(2.99f);
            Assert.That(Spawned, Is.Zero, "no round before 3 seconds");
            Tick(0.02f);
            Assert.That(Spawned, Is.EqualTo(1)); Assert.That(Active, Is.EqualTo(12), "twelve glyphs in the same round at the same moment");
            var first = Centers; Assert.That(first.Count, Is.EqualTo(12));
            var view = View(camera); var area = Playable;
            foreach (var center in first)
            {
                Assert.That(view.Contains(center) && area.Contains(center), Is.True, "inside camera view and battle area: " + center);
                Assert.That(center.x, Is.InRange(view.xMin + 1.5f - .01f, view.xMax - 1.5f + .01f), "whole glyph visible (radius margin)");
                Assert.That(center.y, Is.InRange(view.yMin + 1.5f - .01f, view.yMax - 1.5f + .01f));
            }

            // 위치 고정: 플레이어와 카메라가 움직여도 문양의 월드 좌표는 그대로다.
            var glyphs = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r => r.name == "RuinsGlyph").Select(r => r.transform).ToArray();
            Assert.That(glyphs.Length, Is.EqualTo(12));
            var before = glyphs.Select(g => g.position).ToArray();
            player.transform.position += new Vector3(6f, 3f, 0f); camera.transform.position += new Vector3(4f, -2f, 0f);
            yield return null; Tick(0.3f);
            for (var i = 0; i < glyphs.Length; i++) Assert.That(glyphs[i].position, Is.EqualTo(before[i]), "glyph " + i + " must not follow the player or the camera");
            Assert.That(glyphs.All(g => g.parent != player.transform && g.parent != camera.transform));

            // 다음 회차는 3초 뒤이고 위치는 새로 뽑는다(이전 회차 반복 아님). 한 회차는 늘 12개.
            Tick(2.4f);
            Assert.That(Spawned, Is.EqualTo(1), "still the first cycle at 2.99s");
            Tick(0.31f);
            Assert.That(Spawned, Is.EqualTo(2));
            Assert.That(Centers, Is.Not.EqualTo(first), "positions are re-rolled every round");
            Assert.That(Centers.Count, Is.EqualTo(12));
            Tick(3f); Tick(3f);
            Assert.That(Spawned, Is.EqualTo(4), "three seconds per round of combat time");
        }

        [UnityTest]
        public IEnumerator Rounds_ReRollInsideTheCurrentCameraView_AfterTheCameraMoves()
        {
            yield return Prepare();
            var seenInLeft = false; var seenInRight = false;
            for (var round = 0; round < 12; round++)
            {
                var focus = round % 2 == 0 ? Playable.min + new Vector2(8f, 7f) : Playable.max - new Vector2(8f, 7f);
                camera.transform.position = new Vector3(focus.x, focus.y, camera.transform.position.z);
                Tick(3f);
                var view = View(camera);
                foreach (var center in Centers)
                    Assert.That(view.Contains(center) && Playable.Contains(center), Is.True, "round " + round + " " + center);
                if (round % 2 == 0) seenInLeft = true; else seenInRight = true;
                Tick(1.5f);
            }

            Assert.That(seenInLeft && seenInRight, Is.True);
        }

        [UnityTest]
        public IEnumerator Blast_AfterOneSecondTelegraph_RadiusOnePointFive_DamageTwentyOncePerRound_EvenWithOverlaps()
        {
            yield return Prepare(damageEnabled: true);
            // 문양들이 거의 한 점에 겹치게 아주 좁은 전투 영역을 만든다.
            SetBattleArea(new Vector2(3.2f, 3.2f));
            Call(runtime, "Deactivate"); Call(runtime, "SetRandomForTesting", new System.Random(7)); Call(runtime, "Activate");
            camera.transform.position = new Vector3(Playable.center.x, Playable.center.y, camera.transform.position.z);
            yield return null;
            var hpStart = Hp;
            Tick(3.01f);
            Assert.That(Spawned, Is.EqualTo(1));
            var centers = Centers;
            Assert.That(centers.Max(c => Vector2.Distance(c, centers[0])), Is.LessThan(3f), "overlapping glyphs");
            player.transform.position = centers[0];
            Tick(0.98f);
            Assert.That(Hp, Is.EqualTo(hpStart), "no damage during the 1 second telegraph");
            Assert.That(Read<int>(Effect, "RoundsDetonated"), Is.Zero);
            Tick(0.02f);
            Assert.That(Read<int>(Effect, "RoundsDetonated"), Is.EqualTo(1), "detonates exactly 1 second after creation");
            Assert.That(hpStart - Hp, Is.EqualTo(20f).Within(1e-3f), "several overlapping glyphs still deal 20 once");
            Assert.That(Read<float>(Effect, "LastRoundDamage"), Is.EqualTo(20f).Within(1e-3f));
            Tick(.5f);
            Assert.That(Hp, Is.EqualTo(hpStart - 20f).Within(1e-3f), "the burst animation does not hit again");
            Assert.That(Active, Is.Zero, "burst frames are cleaned up");
        }

        [UnityTest]
        public IEnumerator Blast_OutsideRadius_DoesNothing_AndEdgeOfTheVisibleCircleHits()
        {
            yield return Prepare(damageEnabled: true);
            // 반경 경계만 재려고 원을 하나로 줄인다(원이 여러 개면 옆 원에 맞을 수 있다).
            Call(runtime, "Deactivate");
            runtime.GetType().GetField("glyphsPerRound", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(runtime, 1);
            Call(runtime, "Activate");
            player.transform.position = Playable.center; yield return null;
            Tick(3.01f);
            var center = Centers[0];
            var hp = Hp;
            player.transform.position = center + Vector2.right * 1.6f;
            Tick(1f);
            Assert.That(Hp, Is.EqualTo(hp), "1.6 units away is outside the 1.5 radius");
            Tick(2.05f);
            var next = Centers[0];
            hp = Hp;
            player.transform.position = next + Vector2.up * 1.45f;
            Tick(1f);
            Assert.That(hp - Hp, Is.EqualTo(20f).Within(1e-3f), "1.45 units away is inside the visible circle");
        }

        [UnityTest]
        public IEnumerator Immunity_MageAndSoulTakeNoDamage_OtherBodiesDo_ShieldBlocks_BodyIsReadAtTheBlast()
        {
            yield return Prepare(damageEnabled: true);
            Enter("Mage");
            player.transform.position = Playable.center; yield return null;
            Tick(3.01f); player.transform.position = Centers[0]; var hp = Hp; Tick(1f);
            Assert.That(Hp, Is.EqualTo(hp), "Mage is immune");
            Call(player, "LeaveBody", Enum.Parse(TypeOf("Player.BodyLeaveReason"), "Voluntary"));
            Tick(2.05f); player.transform.position = Centers[0]; Tick(1f);
            Assert.That(Read<float>(Effect, "LastRoundDamage"), Is.Zero, "Soul is immune");

            foreach (var body in new[] { "Warrior", "Assassin", "Golem" })
            {
                Enter(body);
                Tick(2.05f); player.transform.position = Centers[0]; var before = Hp; Tick(1f);
                Assert.That(before - Hp, Is.EqualTo(20f).Within(1e-3f), body + " takes the fixed 20");
            }

            // 쉴드는 폭발을 막는다.
            Enter("Warrior"); Call(player, "SetShielded", true);
            Tick(2.05f); player.transform.position = Centers[0]; var shielded = Hp; Tick(1f);
            Assert.That(Hp, Is.EqualTo(shielded), "shop shield blocks the blast");
            Call(player, "SetShielded", false);

            // 맞는 순간 몸으로 판정: 예고 중 마법사로 빙의하면 면역이다.
            Enter("Warrior"); Tick(2.05f); player.transform.position = Centers[0]; Tick(.5f);
            Enter("Mage"); var swapped = Hp; Tick(.5f);
            Assert.That(Hp, Is.EqualTo(swapped), "immunity is read at the moment of the blast");
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTheRoundClockTelegraphAndBlast_ThenResumes()
        {
            // 실제 관리자 경로(HoldPause)를 쓰므로 호스트가 프레임마다 더하는 짧은 시간은 허용 오차로 본다.
            yield return Prepare(damageEnabled: true, freeze: false);
            player.transform.position = Playable.center; yield return null;
            Tick(2f);
            manager.HoldPause(this);
            var clock = Read<float>(Effect, "SecondsUntilNextRound");
            Tick(30f); yield return null; yield return null;
            Assert.That(Spawned, Is.Zero, "no round while paused");
            Assert.That(Read<float>(Effect, "SecondsUntilNextRound"), Is.EqualTo(clock).Within(1e-4f), "the round clock stays frozen");
            manager.ReleasePause(this);
            Tick(clock + .05f);
            Assert.That(Spawned, Is.EqualTo(1), "resumes from where it stopped");
            player.transform.position = Centers[0]; var hp = Hp;
            manager.HoldPause(this); Tick(30f); yield return null;
            Assert.That(Read<int>(Effect, "RoundsDetonated"), Is.Zero, "the telegraph does not advance while paused"); Assert.That(Hp, Is.EqualTo(hp));
            manager.ReleasePause(this); Tick(1.05f);
            Assert.That(Read<int>(Effect, "RoundsDetonated"), Is.EqualTo(1));
            Assert.That(hp - Hp, Is.EqualTo(20f).Within(1e-3f));
            // 실제 게임 정지(일시정지)에서는 피해도 막힌다.
            Tick(3f); player.transform.position = Centers[0]; hp = Hp;
            Call(player, "ClearInvincibility");
            Call(flow, "Pause"); Tick(1.1f);
            Call(flow, "Resume");
            Assert.That(Hp, Is.EqualTo(hp), "no damage while the game is paused");
        }

        [UnityTest]
        public IEnumerator MapSwitch_Deactivate_GameOver_RemoveEveryGlyphBlastAndScheduledRound()
        {
            yield return Prepare(damageEnabled: true);
            player.transform.position = Playable.center; yield return null;
            Tick(3.01f);
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(r => r.name == "RuinsGlyph"), Is.EqualTo(12));
            var effect = Effect; var root = Read<GameObject>(Read<object>(runtime, "Visuals"), "Root");
            manager.SetMap(MapEffectMap.Lava); yield return null;
            Assert.That(Read<bool>(runtime, "IsActive"), Is.False); Assert.That(root == null, Is.True);
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r => r.name == "RuinsGlyph"), Is.False, "pending telegraphs are cleared");
            Assert.That(Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Any(c => c.name == "MarbleColumn" || c.name == "AstralArch"), Is.False);
            ((IMapEffect)effect).Tick(10f);
            Assert.That(Read<int>(effect, "RoundsSpawned"), Is.Zero, "a removed effect schedules nothing");
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r => r.name == "RuinsGlyph"), Is.False);

            Call(runtime, "SetRandomForTesting", new System.Random(3)); Call(runtime, "Activate"); yield return null;
            Tick(3.01f); Tick(.5f); Call(runtime, "Deactivate"); yield return null;
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r => r.name == "RuinsGlyph"), Is.False);

            Call(runtime, "Activate"); yield return null; Tick(3.01f);
            Call(flow, "GameOver"); yield return null;
            Assert.That(Read<bool>(runtime, "IsActive"), Is.True, "#781: 게임 오버 창 뒤에 폐허 맵이 그대로 남는다.");
            Call(flow, "StartGame"); yield return null;
            Assert.That(Read<bool>(runtime, "IsActive"), Is.False);
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r => r.name == "RuinsGlyph"), Is.False);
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

        // 증빙 이미지: SOULSHIFT_CAPTURE=1일 때만 Docs/HunterRuins/Previews에 쓴다.
        [UnityTest]
        public IEnumerator Capture_OverviewAndPlayerCamera()
        {
            if (Environment.GetEnvironmentVariable("SOULSHIFT_CAPTURE") != "1" || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Set SOULSHIFT_CAPTURE=1 with a graphics device to refresh the review images.");
            yield return Prepare();
            ((Behaviour)Find("Bosses.BossArrivalSequence")).enabled = false;
            var area = Playable;
            player.transform.position = area.center + new Vector2(-2f, -3f);
            camera.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, camera.transform.position.z);
            Physics2D.SyncTransforms();
            for (var i = 0; i < 6; i++) yield return null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/HunterRuins/Previews"));
            Directory.CreateDirectory(dir);
            Capture(Path.Combine(dir, "Hunter_Ruins_UnityOverview.png"), new Vector3(area.center.x, area.center.y, -10), 15.75f, 1792, 1008);
            Tick(3.01f); Tick(.75f);   // 예고 문양이 거의 완성된 순간
            Capture(Path.Combine(dir, "Hunter_Ruins_UnityTelegraphOverview.png"), new Vector3(area.center.x, area.center.y, -10), 15.75f, 1792, 1008);
            Capture(Path.Combine(dir, "Hunter_Ruins_UnityPlayerCamera640.png"), camera.transform.position, 5.625f, 640, 360);
            Tick(.3f);
            Capture(Path.Combine(dir, "Hunter_Ruins_UnityBurstPlayerCamera640.png"), camera.transform.position, 5.625f, 640, 360);
        }

        private static void Capture(string path, Vector3 at, float size, int width, int height)
        {
            var go = new GameObject("RuinsCapture");
            var shot = go.AddComponent<Camera>(); shot.CopyFrom(Camera.main); shot.enabled = false;
            shot.transform.position = at; shot.orthographicSize = size; shot.aspect = (float)width / height;
            shot.rect = new Rect(0, 0, 1, 1); shot.ResetWorldToCameraMatrix(); shot.ResetProjectionMatrix(); shot.ResetCullingMatrix();
            var source = Camera.main.GetUniversalAdditionalCameraData();
            var data = shot.GetUniversalAdditionalCameraData(); data.renderPostProcessing = source.renderPostProcessing; data.volumeLayerMask = source.volumeLayerMask;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create(); RenderPipeline.SubmitRenderRequest(shot, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture); Object.DestroyImmediate(go); }
        }
    }
}
#endif
