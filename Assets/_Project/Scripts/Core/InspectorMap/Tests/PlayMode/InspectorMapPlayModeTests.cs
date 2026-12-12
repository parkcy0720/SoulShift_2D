#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using SoulShift.MapEffects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.InspectorMap.Tests
{
    public sealed class InspectorMapPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, map, theme, runtime, director;
        private EnemyLifecycle2D boss;
        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(TypeOf(name));
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Any)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(matches => matches))
            .Invoke(target, args);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
        private Vector2[] Positions => Read<Vector2[]>(runtime, "PlatePositions");
        private void Advance(float seconds) => Call(runtime, "Advance", seconds);
        private void Enter(string body)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset");
            Assert.That(Call(player, "EnterBody", asset), Is.EqualTo(true));
        }

        private IEnumerator Prepare()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); map = Find("Core.MapBounds");
            theme = Find("Core.BossMapThemeController"); runtime = Find("InspectorMap.InspectorObservationMap");
            Assert.That(runtime, Is.Not.Null, "Main must contain the installed platform map prefab.");
            Assert.That(Read<int>(runtime, "PlateCount"), Is.Zero, "Ordinary forest must have no active sensors.");
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Core.SpawnDirector")).enabled = false;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            ((Behaviour)Find("Bosses.BossArrivalSequence")).enabled = false;
            Write(player, "IsDamageBlockedForTesting", true); Write(player, "IsSoulTimerSuspended", true);
            Enter("Warrior");
            director = Find("Bosses.BossDirector");
            Call(director, "OnBossTimeReached", 1);
            boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).First(a => a.Definition.Id == "boss.mid2");
            Call(boss.GetComponent(TypeOf("Integration.BossEntrance")), "Skip");
            Call(theme, "ShowTheme", 1, (Vector2)boss.transform.position, true);
            Advance(.001f);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActualMain_TwentyEightRandomPlates_WithSafeClearanceAndNoColliders()
        {
            yield return Prepare();
            var area = Read<Rect>(map, "PlayableArea");
            Assert.That(area, Is.EqualTo(Read<Rect>(map, "ExplorationPlayableArea")), "#779: 보스전 맵은 기존 맵과 같은 크기다.");
            Assert.That(Positions.Length, Is.EqualTo(InspectorPlateBoost.PlateCount));
            for (var i = 0; i < Positions.Length; i++)
            {
                var p = Positions[i]; Assert.That(area.Contains(p), Is.True);
                Assert.That(p.x, Is.InRange(area.xMin + .6f, area.xMax - .6f));
                Assert.That(p.y, Is.InRange(area.yMin + .6f, area.yMax - .6f));
                Assert.That(Vector2.Distance(p, player.transform.position), Is.GreaterThanOrEqualTo(2f));
                for (var j = 0; j < i; j++) Assert.That(Vector2.Distance(p, Positions[j]), Is.GreaterThanOrEqualTo(1.5f));
            }
            Assert.That(runtime.GetComponentsInChildren<Collider2D>(), Is.Empty, "Sensors and observation ruins are passable.");
            var before = Positions;
            player.transform.position = before[0]; Advance(.01f);
            var after = Positions;
            Assert.That(after.Length, Is.EqualTo(InspectorPlateBoost.PlateCount)); Assert.That(after[0], Is.Not.EqualTo(before[0]));
            Assert.That(Vector2.Distance(after[0], player.transform.position), Is.GreaterThanOrEqualTo(2f));
            for (var i = 1; i < InspectorPlateBoost.PlateCount; i++) Assert.That(after[i], Is.EqualTo(before[i]), "Only consumed plate relocates.");
        }

        [UnityTest]
        public IEnumerator ActualMain_PlatesAreAllPlaced_ForManySeeds_AndAfterReactivation()
        {
            yield return Prepare();
            var area = Read<Rect>(map, "PlayableArea");
            for (var seed = 0; seed < 20; seed++)
            {
                Call(runtime, "ActivateForBoss", boss.gameObject, 789 + seed * 7919);
                Advance(.001f);
                var plates = Positions;
                Assert.That(plates.Length, Is.EqualTo(InspectorPlateBoost.PlateCount), "seed #" + seed);
                for (var i = 0; i < plates.Length; i++)
                {
                    Assert.That(area.Contains(plates[i]), Is.True, "seed #" + seed);
                    Assert.That(Vector2.Distance(plates[i], player.transform.position), Is.GreaterThanOrEqualTo(2f), "seed #" + seed);
                    for (var j = 0; j < i; j++)
                        Assert.That(Vector2.Distance(plates[i], plates[j]), Is.GreaterThanOrEqualTo(1.5f), "seed #" + seed);
                }
            }
        }

        [UnityTest]
        public IEnumerator Trigger_ChangesMovementOnly_RefreshesAndExpires_EvenThroughShield()
        {
            yield return Prepare();
            var brain = boss.Brain; var baseSpeed = boss.Definition.MoveSpeed;
            var attackInterval = boss.Definition.AttackInterval;
            Assert.That(baseSpeed, Is.EqualTo(1.8f));
            Call(player, "SetShielded", true);
            player.transform.position = Positions[0]; Advance(.01f);
            Assert.That(brain.MapMoveSpeedMultiplier, Is.EqualTo(3f));
            Assert.That(baseSpeed * brain.MapMoveSpeedMultiplier, Is.EqualTo(5.4f).Within(.0001f));
            Assert.That(brain.ActionTimeScale, Is.EqualTo(1f)); Assert.That(boss.Definition.AttackInterval, Is.EqualTo(attackInterval));
            foreach (var behaviour in boss.GetComponents<Behaviour>())
                if (behaviour.GetType().Name == "BossPatternController") behaviour.enabled = false;
            brain.enabled = true; brain.ActionLocked = false;
            var interior = Read<Rect>(map, "PlayableArea").center;
            boss.transform.position = interior;
            player.transform.position = interior + Vector2.right * 6;
            boss.GetComponent<Rigidbody2D>().simulated = true;
            brain.SetTarget(player.transform); Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.That(boss.GetComponent<Rigidbody2D>().linearVelocity.magnitude, Is.EqualTo(5.4f).Within(.05f),
                "Real FixedUpdate must move at the multiplied speed without changing attack timing. " +
                $"enabled={brain.enabled}, locked={brain.ActionLocked}, scale={Time.timeScale}, state={brain.State}");
            Advance(4f); player.transform.position = Positions[1]; Advance(.01f);
            Assert.That(Read<float>(runtime, "BoostRemaining"), Is.EqualTo(5f));
            Assert.That(brain.MapMoveSpeedMultiplier, Is.EqualTo(3f));
            player.transform.position = Read<Rect>(map, "PlayableArea").center;
            Advance(5.1f);
            Assert.That(brain.MapMoveSpeedMultiplier, Is.EqualTo(1f));
        }

        private SpriteRenderer StepPart(string name) => runtime.GetComponentsInChildren<SpriteRenderer>(true).SingleOrDefault(r => r.name == name);
        private static bool Shown(SpriteRenderer renderer) => renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy;

        [UnityTest]
        public IEnumerator SteppingOnAPlate_ShowsAlertAndRing_ShakesAndReports_ThenClears()
        {
            yield return Prepare();
            var stepped = new System.Collections.Generic.List<Vector2>();
            var hook = map.GetType().Assembly.GetType("SoulShift.InspectorMap.InspectorObservationMap").GetEvent("PlateStepped");
            Assert.That(hook, Is.Not.Null, "사운드를 연결할 호출 지점(#636)");
            hook.AddEventHandler(runtime, (Action<Vector2>)(at => stepped.Add(at)));
            var shake = Find("Core.CameraShake");
            Call(shake, "Cancel");
            var plate = Positions[0];
            player.transform.position = plate;
            Advance(.01f);

            var alert = StepPart("PlateStepAlert");
            var ring = StepPart("PlateStepRing");
            Assert.That(Shown(alert) && Shown(ring), Is.True, "밟은 순간 느낌표와 고리가 보인다");
            Assert.That(alert.sprite, Is.Not.Null);
            Assert.That(alert.transform.position.y, Is.GreaterThan(player.transform.position.y + .5f), "느낌표는 머리 위");
            Assert.That((Vector2)ring.transform.position, Is.EqualTo(plate), "고리는 밟은 발판 자리");
            Assert.That(stepped, Is.EqualTo(new[] { plate }));
            Assert.That((float)shake.GetType().GetField("remaining", Any).GetValue(shake), Is.GreaterThan(0f), "화면이 짧게 흔들린다");

            var size = ring.transform.localScale.x;
            Enter("Assassin"); // 옮긴 자리의 다른 발판이 다시 작동해 효과가 처음부터 시작하지 않게 면역 육체로 바꾼다.
            player.transform.position = Read<Rect>(map, "PlayableArea").center + Vector2.right * 3f;
            Advance(.2f);
            Assert.That(ring.transform.localScale.x, Is.GreaterThan(size), "고리가 퍼진다");
            Assert.That(alert.transform.position.x, Is.EqualTo(player.transform.position.x).Within(.01f), "느낌표는 플레이어를 따라간다");

            Call(flow, "Pause");
            var held = ring.transform.localScale.x;
            Advance(5f);
            Assert.That(Shown(ring) && ring.transform.localScale.x == held, Is.True, "일시정지 중에는 멈춘다");
            Call(flow, "Resume");
            player.transform.position = Read<Rect>(map, "PlayableArea").center;
            Advance(1f);
            Assert.That(Shown(StepPart("PlateStepAlert")) || Shown(StepPart("PlateStepRing")), Is.False, "시간이 지나면 사라진다");
            Assert.That(stepped.Count, Is.GreaterThanOrEqualTo(1));
        }

        // #770: 발판은 click 3단계 그림을 쓴다. 평소 그림으로 깔리고, 밟은 자리에는 눌리는 중 → 눌림 그림이 차례로 보인 뒤 사라진다.
        [UnityTest]
        public IEnumerator SteppingOnAPlate_ShowsPressingThenActiveClickFrames()
        {
            yield return Prepare();
            // 이 테스트 어셈블리는 Assembly-CSharp를 참조하지 않아 이름으로 읽는다.
            var effect = runtime.GetType().GetField("effect", Any).GetValue(runtime);
            Assert.That(effect, Is.Not.Null);
            Sprite Flash() => (Sprite)effect.GetType().GetProperty("FlashShown").GetValue(effect);
            var art = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/ScriptableObjects/Map/InspectorObservationArt.asset");
            Sprite ArtSprite(string field) => (Sprite)art.GetType().GetField(field).GetValue(art);
            var dormant = ArtSprite("plateDormant"); var pressing = ArtSprite("platePressing"); var active = ArtSprite("plateActive");
            Assert.That(dormant.name, Is.EqualTo("Inspector_plate_dormant_click_v1"));
            Assert.That(pressing.name, Is.EqualTo("Inspector_plate_pressing_click_v1"));
            Assert.That(active.name, Is.EqualTo("Inspector_plate_active_click_v1"));
            var sensors = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.name.StartsWith("Sensor_", StringComparison.Ordinal)).ToArray();
            Assert.That(sensors.Length, Is.EqualTo(InspectorPlateBoost.PlateCount));
            Assert.That(sensors.All(r => r.sprite == dormant), Is.True, "발판은 모두 평소(보라) 그림이다.");
            Assert.That(sensors[0].bounds.size.x, Is.EqualTo(1.2f).Within(.01f), "발판 크기(지름 1.2칸)는 그대로다.");

            player.transform.position = Positions[0];
            Advance(.01f);
            Assert.That(Flash(), Is.SameAs(pressing), "밟은 직후에는 눌리는 중(주황) 그림이다.");
            Enter("Assassin"); // 옮긴 발판이 다시 작동하지 않게 면역 육체로 바꾼다.
            player.transform.position = Read<Rect>(map, "PlayableArea").center + Vector2.right * 3f;
            Advance(.06f);
            Assert.That(Flash(), Is.SameAs(pressing), "0.12초까지는 눌리는 중 그림이 이어진다(잘 보이게 늘림).");
            Advance(.08f);
            Assert.That(Flash(), Is.SameAs(active), "0.12초 뒤에는 눌림(금색) 그림이다.");
            Advance(.18f);
            Assert.That(Flash(), Is.SameAs(active), "0.36초 전까지 눌림 그림이 남아 있다.");
            Advance(.06f);
            Assert.That(Flash(), Is.Null, "0.36초가 지나면 사라진다.");
        }

        [UnityTest]
        public IEnumerator ImmuneBody_GetsNoStepEffect()
        {
            yield return Prepare();
            Enter("Assassin");
            player.transform.position = Positions[0];
            Advance(.5f);
            Assert.That(Shown(StepPart("PlateStepAlert")) || Shown(StepPart("PlateStepRing")), Is.False);
        }

        [UnityTest]
        public IEnumerator SteppingOnAPlate_ShakesTheHud_ThenSettles_ButNotForTheAssassin()
        {
            yield return Prepare();
            // 시험은 보스 등장 연출을 꺼 두므로, 연출이 가린 HUD가 있으면 다시 켠다.
            var hud = (Component)Object.FindFirstObjectByType(TypeOf("UI.HUDController"), FindObjectsInactive.Include);
            Assert.That(hud, Is.Not.Null);
            for (var node = hud.transform; node != null; node = node.parent) node.gameObject.SetActive(true);
            yield return null;
            var shake = hud.GetComponent(TypeOf("UI.PlateStepHudShake"));
            Assert.That(shake, Is.Not.Null);

            // 프레임을 넘기는 동안 뜬 이야기가 게임을 멈추면 발판이 작동하지 않으므로 넘기고 시작한다.
            var story = Find("UI.Story.StoryGameplayController");
            for (var i = 0; i < 5 && story != null && Read<bool>(story, "IsShowing"); i++) { Call(story, "SkipCurrentStory"); yield return null; }
            Assert.That(Read<object>(flow, "State").ToString(), Is.EqualTo("Play"));

            Enter("Assassin");
            player.transform.position = Positions[0]; Advance(.1f);
            Assert.That(Read<bool>(shake, "IsShaking"), Is.False, "암살자는 발판 디버프가 없어 흔들리지 않는다");

            Enter("Mage"); player.transform.position = Positions[0]; Advance(.01f);
            Assert.That(Read<int>(runtime, "TriggerCount"), Is.EqualTo(1));
            Assert.That(Read<bool>(shake, "IsShaking"), Is.True);
            Enter("Assassin"); // 옮긴 발판이 다시 작동하지 않게 한다.
            var until = Time.realtimeSinceStartup + 5f;
            while (Read<bool>(shake, "IsShaking") && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(Read<bool>(shake, "IsShaking"), Is.False, "곧 제자리로 돌아온다");
        }

        [UnityTest]
        public IEnumerator AssassinAndSoul_LeaveSensorAndTimerUntouched_ChangingBodyRechecksImmunity()
        {
            yield return Prepare();
            Enter("Assassin");
            var at = Positions[0]; player.transform.position = at; Advance(1f);
            Assert.That(Positions[0], Is.EqualTo(at)); Assert.That(Read<int>(runtime, "TriggerCount"), Is.Zero);
            Assert.That(boss.Brain.MapMoveSpeedMultiplier, Is.EqualTo(1f));
            var reasonType = TypeOf("Player.BodyLeaveReason");
            Call(player, "LeaveBody", Enum.Parse(reasonType, "Voluntary")); Advance(1f);
            Assert.That(Positions[0], Is.EqualTo(at)); Assert.That(Read<int>(runtime, "TriggerCount"), Is.Zero);
            Enter("Mage"); Advance(.01f);
            Assert.That(Positions[0], Is.Not.EqualTo(at)); Assert.That(Read<int>(runtime, "TriggerCount"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PauseAndFieldTransition_StopTimers_ThenDeathRestoresSpeedAndRemovesSensors()
        {
            yield return Prepare();
            player.transform.position = Positions[0]; Advance(.01f);
            var remaining = Read<float>(runtime, "BoostRemaining");
            Call(flow, "Pause"); Advance(20f);
            Assert.That(Read<float>(runtime, "BoostRemaining"), Is.EqualTo(remaining));
            Call(flow, "Resume");
            Call(theme, "ShowTheme", 1, (Vector2)boss.transform.position, false); Advance(20f);
            Assert.That(Read<float>(runtime, "BoostRemaining"), Is.EqualTo(remaining));
            Call(theme, "ShowTheme", 1, (Vector2)boss.transform.position, true); Advance(1f);
            Assert.That(Read<float>(runtime, "BoostRemaining"), Is.EqualTo(remaining - 1f).Within(.001f));
            var exploration = Read<Rect>(map, "ExplorationPlayableArea");
            boss.Health.IsInvulnerable = false;
            boss.Health.TryTakeDamage(new DamageInfo(100000, runtime.gameObject));
            Assert.That(Read<int>(runtime, "PlateCount"), Is.Zero);
            Assert.That(boss.Brain.MapMoveSpeedMultiplier, Is.EqualTo(1f));
            Assert.That(Read<Rect>(map, "PlayableArea"), Is.EqualTo(exploration), "Defeat restores the original exploration bounds.");
            Call(theme, "AdvanceTransition", 100f); yield return null;
            Assert.That(runtime.transform.Find("InspectorObservationVisuals"), Is.Null);
        }

        [UnityTest]
        public IEnumerator SharedManager_MapSwitchAndRestart_RemoveOnlyOwnedEffects()
        {
            yield return Prepare();
            player.transform.position = Positions[0]; Advance(.01f);
            var host = Find("MapEffectsIntegration.MapEffectHost");
            var manager = Read<MapEffectManager>(host, "Manager");
            manager.SetMap(MapEffectMap.ManaRuins);
            Assert.That(boss.Brain.MapMoveSpeedMultiplier, Is.EqualTo(1f));
            yield return null;
            Assert.That(Read<int>(runtime, "PlateCount"), Is.Zero);
            manager.SetMap(MapEffectMap.Platform);
            Assert.That(Read<int>(runtime, "PlateCount"), Is.EqualTo(InspectorPlateBoost.PlateCount), "The registered factory must survive a previous effect's removal.");
            manager.SetMap(MapEffectMap.ManaRuins); yield return null;
            Call(runtime, "ResetMap");
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.ManaRuins), "An inactive map must not clear another owner's effect.");
            Call(flow, "GameOver"); Call(flow, "StartGame");
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(Read<int>(runtime, "PlateCount"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator DisabledBoss_ReleasesBoostAndAllSensors_WithoutDefeatEvent()
        {
            yield return Prepare();
            player.transform.position = Positions[0]; Advance(.01f);
            Assert.That(boss.Brain.MapMoveSpeedMultiplier, Is.EqualTo(3f));
            boss.gameObject.SetActive(false); yield return null;
            Assert.That(Read<int>(runtime, "PlateCount"), Is.Zero);
            Assert.That(boss.Brain.MapMoveSpeedMultiplier, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator Sensors_DoNotHideUnderTallObservationRuinsOrCanopies()
        {
            yield return Prepare();
            Call(runtime, "ActivateForBoss", boss.gameObject, 549);
            var raised = runtime.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r.gameObject.activeInHierarchy &&
                    (r.name.Contains("Canopy") || r.name == "CrescentObservationArch" || r.name == "BrokenEyeShrine")).ToArray();
            Assert.That(raised.Length, Is.EqualTo(6));
            foreach (var point in Positions) foreach (var prop in raised)
            {
                var nearest = prop.bounds.ClosestPoint(new Vector3(point.x, point.y, prop.bounds.center.z));
                Assert.That(Vector2.Distance(point, nearest), Is.GreaterThan(.6f),
                    "A hidden sensor under " + prop.name + " would be unreadable in combat.");
            }
        }

        [UnityTest]
        public IEnumerator LargeProps_StayOnOuterLine_AndRepeatedConsumptionReplenishesSensors()
        {
            yield return Prepare();
            var area = Read<Rect>(map, "PlayableArea");
            var clear = new Rect(area.xMin + 5, area.yMin + 5, area.width - 10, area.height - 10);
            var raised = runtime.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r.name.Contains("Canopy") || r.name == "CrescentObservationArch" || r.name == "BrokenEyeShrine").ToArray();
            Assert.That(raised.Length, Is.EqualTo(6));
            foreach (var prop in raised)
            {
                var b = prop.bounds;
                Assert.That(clear.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y)), Is.False,
                    prop.name + " must leave the inner combat rectangle open.");
            }
            for (var n = 0; n < 40; n++)
            {
                var before = Positions;
                var i = n % before.Length;
                player.transform.position = before[i]; Advance(.01f);
                var after = Positions;
                Assert.That(after.Length, Is.EqualTo(InspectorPlateBoost.PlateCount));
                Assert.That(Vector2.Distance(after[i], before[i]), Is.GreaterThanOrEqualTo(2f));
                Assert.That(area.Contains(after[i]), Is.True);
                for (var j = 0; j < after.Length; j++)
                    if (j != i) Assert.That(after[j], Is.EqualTo(before[j]));
            }
        }

        [UnityTest]
        public IEnumerator ArenaReenable_PreservesFullMapBounds()
        {
            yield return Prepare();
            var arena = (Behaviour)Find("WardenLava.BossCombatArena");
            Assert.That(arena, Is.Not.Null);
            var before = Read<Rect>(map, "PlayableArea");
            arena.enabled = false; yield return null;
            arena.enabled = true; yield return null;
            Assert.That(Read<Rect>(map, "PlayableArea"), Is.EqualTo(before));
            Assert.That(before, Is.EqualTo(Read<Rect>(map, "ExplorationPlayableArea")));
        }

        [UnityTest]
        public IEnumerator Capture_ActualURPView_AndFullArena()
        {
            yield return Prepare();
            var area = Read<Rect>(map, "PlayableArea");
            Enter("Warrior");
            foreach (var behaviour in boss.GetComponents<Behaviour>())
                if (behaviour.GetType().Name == "BossPatternController") behaviour.enabled = false;
            boss.Brain.enabled = false;
            player.transform.position = area.center + new Vector2(-1.5f, -2);
            boss.transform.position = area.center + new Vector2(0, 1);
            Advance(.001f); yield return null;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            Assert.That(Read<object>(player, "Form").ToString(), Is.EqualTo("Body"));
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../reports/InspectorMap_v2")); Directory.CreateDirectory(folder);
            Capture(Path.Combine(folder, "gameplay.png"), area.center + new Vector2(0, -.2f), 5.625f, 640, 360);
            Capture(Path.Combine(folder, "arena-overview.png"), area.center, area.height * .5f + 3, 1000, 720);
        }

        private static void Capture(string path, Vector2 center, float size, int width, int height)
        {
            var go = new GameObject("InspectorCapture"); var camera = go.AddComponent<Camera>();
            camera.CopyFrom(Camera.main); camera.enabled = false; camera.transform.position = new Vector3(center.x, center.y, -10);
            camera.orthographicSize = size; camera.aspect = (float)width / height; camera.rect = new Rect(0, 0, 1, 1);
            camera.ResetWorldToCameraMatrix(); camera.ResetProjectionMatrix(); camera.ResetCullingMatrix();
            var source = Camera.main.GetUniversalAdditionalCameraData();
            var data = camera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = source.renderPostProcessing; data.volumeLayerMask = source.volumeLayerMask;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false); var previous = RenderTexture.active;
            try
            {
                target.Create(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture); Object.DestroyImmediate(go); }
        }
    }
}
#endif
