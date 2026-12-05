#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.MapEffects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.HunterMapChange.Tests
{
    /// <summary>#552: 실제 Main에서 첫 맵 선택, 30초 주기와 2.5초 전환 순서, 정지·재개, 직전 맵 제외, 보스 공격 대기, 이전 효과·화면 정리를 검증한다.</summary>
    public sealed class HunterMapChangePlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, map, controller, status;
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

        private MapEffectMap Current => Read<MapEffectMap>(controller, "CurrentMap");
        private MapEffectMap Target => Read<MapEffectMap>(controller, "TargetMap");
        private string Phase => Read<object>(controller, "Phase").ToString();
        private float Combat => Read<float>(controller, "CombatSeconds");
        private bool Paused => ((bool)Call(flow, "IsPausedFor", Enum.Parse(TypeOf("Core.PauseReason"), "MapChange")));
        private void Advance(float seconds) => Call(controller, "Advance", seconds);

        private IEnumerator Prepare(bool manual = true)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); map = Find("Core.MapBounds");
            controller = Find("HunterMapChange.HunterMapChangeController");
            Assert.That(controller, Is.Not.Null, "Main must contain the installed map change controller prefab.");
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Core.SpawnDirector")).enabled = false;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            ((Behaviour)Find("Bosses.BossArrivalSequence")).enabled = false;
            Write(player, "IsDamageBlockedForTesting", true); Write(player, "IsSoulTimerSuspended", true);
            status = player.GetComponent(TypeOf("Player.PlayerStatusEffects"));
            manager = Read<MapEffectManager>(Find("MapEffectsIntegration.MapEffectHost"), "Manager");
            var center = Read<Rect>(map, "ExplorationPlayableArea").center;
            var playable = new Rect(center - new Vector2(20f, 14f), new Vector2(40f, 28f));
            encounterOwner = new GameObject("MapChangeTestEncounter");
            Call(map, "SetEncounterArea", encounterOwner, new Rect(playable.min - Vector2.one * 3f, playable.size + Vector2.one * 6f), playable);
            Enter("Mage");
            // 시험이 시간을 정확히 준다: Update가 프레임 시간을 더하지 못하게 컨트롤러를 꺼 둔다(켜 둔 시험은 manual=false).
            if (manual) ((Behaviour)controller).enabled = false;
            Call(controller, "SetRandomForTesting", new System.Random(552));
        }

        private void Enter(string body)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset");
            Assert.That(Call(player, "EnterBody", asset), Is.EqualTo(true));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            yield return null;
        }

        private static readonly MapEffectMap[] Available = { MapEffectMap.Lava, MapEffectMap.FearGraveyard, MapEffectMap.ManaRuins, MapEffectMap.Platform };

        private Component BeginCameraEncounter()
        {
            var camera = Camera.main;
            Assert.IsNotNull(camera);
            camera.orthographicSize = 3f;
            var follow = camera.GetComponent(TypeOf("Core.CameraFollow2D"));
            var center = Read<Rect>(map, "ExplorationPlayableArea").center;
            player.transform.position = center;
            Call(follow, "SetTarget", player.transform, true);
            var actor = new GameObject("CameraFocusHunter");
            actor.transform.position = (Vector3)center + Vector3.right * 8f;
            Call(controller, "BeginEncounter", actor);
            Assert.That(Read<bool>(follow, "HasFocus"), Is.False, "첫 등장은 기존 BossArrivalSequence가 담당한다.");
            return follow;
        }

        [UnityTest]
        public IEnumerator CameraFocusDuringMapChangeUsesPausedPresentationTimeAndReturns()
        {
            yield return Prepare();
            var follow = BeginCameraEncounter();
            Advance(30f);
            Assert.That(Paused, Is.True);
            Assert.That(Read<bool>(follow, "HasFocus"), Is.True);
            var before = follow.transform.position;
            Advance(.35f);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(Vector2.Distance(before, follow.transform.position), Is.GreaterThan(.05f), "게임 시간이 0이어도 연출 시간으로 이동한다.");
            Advance(2.3f);
            Assert.That(Phase, Is.EqualTo("None"));
            Assert.That(Read<bool>(follow, "HasFocus"), Is.False);
            Assert.That(Read<bool>(follow, "IsReturning"), Is.True);
            Assert.That(Read<Transform>(follow, "Target"), Is.EqualTo(player.transform));
            Assert.That(Paused, Is.False);
        }

        [UnityTest]
        public IEnumerator CameraFocusReleasesOnEncounterInterruptionAndDisable()
        {
            yield return Prepare();
            var follow = BeginCameraEncounter();
            Advance(30f); Assert.That(Read<bool>(follow, "HasFocus"), Is.True);
            Call(controller, "EndEncounter"); Assert.That(Read<bool>(follow, "HasFocus"), Is.False);
            BeginCameraEncounter(); Advance(30f);
            ((Behaviour)controller).enabled = true;
            ((Behaviour)controller).enabled = false;
            Assert.That(Read<bool>(follow, "HasFocus"), Is.False);
            Assert.That(Paused, Is.False);
        }

        [UnityTest]
        public IEnumerator MenuPauseFreezesMapChangeCameraUntilItCloses()
        {
            yield return Prepare(manual: false);
            var follow = BeginCameraEncounter();
            Advance(30f);
            var menu = Enum.Parse(TypeOf("Core.PauseReason"), "Menu");
            Call(flow, "Pause", menu);
            yield return null;
            var before = follow.transform.position;
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(Vector2.Distance(before, follow.transform.position), Is.LessThan(.001f));
            Call(flow, "Resume", menu);
            Advance(.2f);
            Assert.That(Vector2.Distance(before, follow.transform.position), Is.GreaterThan(.01f));
        }
        // 용암은 자체 피해 규칙을 쓰므로 공통 맵 효과 관리자에 효과를 올리지 않는다(관리자 현재 맵은 None).
        private static MapEffectMap ManagerMapFor(MapEffectMap map) => map == MapEffectMap.Lava ? MapEffectMap.None : map;

        [UnityTest]
        public IEnumerator FirstMap_IsOneOfTheAvailableMaps_AndIsAppliedAtOnce()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.True);
            Assert.That(Read<IReadOnlyList<MapEffectMap>>(controller, "Pool").OrderBy(m => (int)m).ToArray(), Is.EqualTo(Available.OrderBy(m => (int)m).ToArray()));
            Assert.That(Available, Does.Contain(Current));
            Assert.That(manager.Map, Is.EqualTo(ManagerMapFor(Current)), "the first map and its effect are applied immediately");
            Assert.That(Combat, Is.Zero);
            Assert.That(Phase, Is.EqualTo("None"));
            Assert.That(Paused, Is.False);
        }

        [UnityTest]
        public IEnumerator ThirtySeconds_ThenRaiseFlashSpread_SwapsMapOnSpread_AndResumesWithAFreshThirtySeconds()
        {
            yield return Prepare();
            var phases = new List<string>();
            var maps = new List<MapEffectMap>();
            var changed = (Action<object, MapEffectMap>)((phase, map) => { });
            Call(controller, "BeginEncounter", new object[] { null });
            var first = Current;
            // PhaseChanged 이벤트(HunterMapChangePhase, MapEffectMap)를 반사로 구독한다.
            var phaseEvent = controller.GetType().GetEvent("PhaseChanged");
            var handlerType = phaseEvent.EventHandlerType;
            var phaseParam = System.Linq.Expressions.Expression.Parameter(handlerType.GetMethod("Invoke").GetParameters()[0].ParameterType, "p");
            var mapParam = System.Linq.Expressions.Expression.Parameter(typeof(MapEffectMap), "m");
            Action<object, MapEffectMap> record = (p, m) => { phases.Add(p.ToString()); maps.Add(m); };
            var body = System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(record),
                System.Linq.Expressions.Expression.Convert(phaseParam, typeof(object)), mapParam);
            phaseEvent.AddEventHandler(controller, System.Linq.Expressions.Expression.Lambda(handlerType, body, phaseParam, mapParam).Compile());

            Advance(29.9f);
            Assert.That(Read<bool>(controller, "IsTransitioning"), Is.False, "no change before 30 combat seconds");
            Assert.That(Paused, Is.False);
            Advance(0.2f);
            Assert.That(Phase, Is.EqualTo("Raise")); Assert.That(Paused, Is.True, "combat and timers stop during the transition");
            var target = Target;
            Assert.That(target, Is.Not.EqualTo(first), "the previous map is excluded");
            Assert.That(Available, Does.Contain(target));
            Assert.That(manager.Map, Is.EqualTo(ManagerMapFor(first)), "the old map stays while the scythe is raised");
            Advance(0.69f); Assert.That(Phase, Is.EqualTo("Raise"));
            Advance(0.02f); Assert.That(Phase, Is.EqualTo("Flash")); Assert.That(manager.Map, Is.EqualTo(ManagerMapFor(first)));
            Advance(0.3f);
            Assert.That(Phase, Is.EqualTo("Spread"));
            Assert.That(manager.Map, Is.EqualTo(ManagerMapFor(target)), "the old effect is removed and the new map applied when the spread starts");
            Advance(1.0f); Assert.That(Phase, Is.EqualTo("Spread"));
            Assert.That(Paused, Is.True);
            Advance(0.5f);
            Assert.That(Phase, Is.EqualTo("None")); Assert.That(Paused, Is.False, "combat resumes");
            Assert.That(Current, Is.EqualTo(target));
            Assert.That(Combat, Is.Zero, "the 30 seconds are counted from the resumed combat");
            Assert.That(Read<int>(controller, "ChangeCount"), Is.EqualTo(1));
            Assert.That(phases, Is.EqualTo(new[] { "Raise", "Flash", "Spread", "None" }));
            Advance(29.9f); Assert.That(Read<bool>(controller, "IsTransitioning"), Is.False);
            Advance(0.2f); Assert.That(Phase, Is.EqualTo("Raise"));
            Assert.That(Target, Is.Not.EqualTo(target), "the map just shown is excluded from the next change");
        }

        [UnityTest]
        public IEnumerator NeverRepeatsThePreviousMap_AcrossManyChanges()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            var previous = Current;
            for (var i = 0; i < 8; i++)
            {
                Advance(30f); Advance(2.6f);
                Assert.That(Current, Is.Not.EqualTo(previous), "change " + i);
                Assert.That(manager.Map, Is.EqualTo(ManagerMapFor(Current)));
                previous = Current;
            }

            Assert.That(Read<int>(controller, "ChangeCount"), Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator ChangeWaitsForARunningBossAttack_ThenStarts()
        {
            yield return Prepare();
            var busy = true;
            Call(controller, "SetPatternBusyForTesting", (Func<bool>)(() => busy));
            Call(controller, "BeginEncounter", new object[] { null });
            Advance(45f);
            Assert.That(Read<bool>(controller, "IsTransitioning"), Is.False, "waits for the attack to finish");
            Assert.That(Paused, Is.False);
            busy = false; Advance(0.01f);
            Assert.That(Phase, Is.EqualTo("Raise"));
        }

        [UnityTest]
        public IEnumerator PauseStopsTheThirtySecondClock_AndTheTransitionKeepsEverythingElseStopped()
        {
            yield return Prepare(manual: false);
            Call(controller, "BeginEncounter", new object[] { null });
            Call(flow, "Pause");   // 메뉴 일시정지
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Combat, Is.Zero, "paused game does not count combat time");
            Call(flow, "Resume");
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Combat, Is.GreaterThan(0f), "real frames count combat time while playing");
            // 전환 중에는 게임이 멈추고(PauseReason.MapChange) 연출만 실제 시간으로 진행한다.
            Advance(31f);
            Assert.That(Phase, Is.EqualTo("Raise"));
            Assert.That((bool)Read<bool>(flow, "IsPlaying"), Is.False, "the game is paused for the cinematic");
            Assert.That(Paused, Is.True);
            Call(controller, "BeginEncounter", new object[] { null });   // 재시작: 이전 연출은 정리되고 정지가 풀린다.
            Assert.That(Paused, Is.False); Assert.That(Phase, Is.EqualTo("None"));
        }

        [UnityTest]
        public IEnumerator OldMapEffectsAreRemoved_NewMapEffectsApply_NoVisualsLeftBehind()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            for (var round = 0; round < 4; round++)
            {
                var old = Current;
                Advance(30f); Advance(1.05f);   // Spread 시작: 이전 맵을 지우고 새 맵을 켠다.
                var now = Current;
                Assert.That(now, Is.Not.EqualTo(old));
                manager.Tick(0.01f);   // 새 맵 효과는 정지가 풀린 뒤 적용되지만, 관리자가 정지 중이어도 상태는 일관되어야 한다.
                bool Exists(params string[] names) => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => names.Contains(t.name));
                if (now != MapEffectMap.FearGraveyard) Assert.That(Exists("HunterCemeteryVisuals"), Is.False, "cemetery visuals are gone");
                if (now != MapEffectMap.ManaRuins) Assert.That(Exists("HunterRuinsVisuals", "HunterManaGlyphs"), Is.False, "ruins visuals and glyphs are gone");
                if (now != MapEffectMap.Platform) Assert.That(Exists("InspectorObservationVisuals", "InspectorSensorPlates"), Is.False, "platform art and sensors are gone");
                if (now != MapEffectMap.Lava) Assert.That(Exists("WardenLavaVisuals"), Is.False, "lava visuals are gone");
                else Assert.That(Exists("WardenLavaVisuals"), Is.True, "lava visuals are built when the lava map starts");
                if (now != MapEffectMap.FearGraveyard) Assert.That(Read<float>(status, "MapSlowMultiplier"), Is.EqualTo(1f), "the fear slow is removed with the old map");

                Advance(2f);   // 연출 끝
                yield return null;
                if (now == MapEffectMap.FearGraveyard)
                {
                    manager.Tick(0.05f);
                    Assert.That(Read<float>(status, "MapSlowMultiplier"), Is.EqualTo(.7f).Within(1e-4f), "the mage is slowed on the graveyard");
                }
            }
        }

        private static readonly Dictionary<MapEffectMap, string> Handles = new Dictionary<MapEffectMap, string>
        {
            { MapEffectMap.Lava, "WardenLava.WardenLavaMap" }, { MapEffectMap.Platform, "InspectorMap.InspectorObservationMap" },
            { MapEffectMap.FearGraveyard, "HunterCemetery.HunterCemeteryMap" }, { MapEffectMap.ManaRuins, "HunterRuins.HunterRuinsMap" },
        };

        private static Transform Ghost() => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "HunterMapGhost");
        private static bool FrontExists() => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == "HunterMapSpread");

        // 경계에서 이만큼 떨어진 칸은 들쭉날쭉함·석판 크기·석판별 시차와 상관없이 결과가 정해진다.
        private const float Margin = 3.2f, Band = 3f;

        // 전투 영역 벽(BossCombatArena)은 용암 맵과 같은 오브젝트에 있지만 맵 화면이 아니다.
        private const string ArenaWall = "Arena basalt boundary";

        private static void AssertWallsStay()
        {
            var walls = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(s => s.name == ArenaWall).ToArray();
            Assert.That(walls.Any(s => s.forceRenderingOff), Is.False, "arena walls are never hidden by the map reveal");
        }

        private static void AssertFaces(Transform root, Vector2 origin, float radius, bool isNew, string label)
        {
            var far = 0;
            foreach (var tilemap in root.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>())
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    if (!tilemap.HasTile(cell)) continue;
                    var distance = Vector2.Distance(origin, tilemap.GetCellCenterWorld(cell));
                    var behind = distance < radius - Band - Margin;
                    if (!behind && distance <= radius + Margin) continue;
                    if (!behind) far++;
                    var matrix = tilemap.GetTransformMatrix(cell);
                    var area = Mathf.Abs(matrix.m00 * matrix.m11);
                    if (Mathf.Abs(area - (behind == isNew ? 1f : 0f)) > .01f)
                        Assert.Fail(label + " " + tilemap.name + " at distance " + distance + " (front " + radius + ") shows area " + area);
                }
            Assert.That(far, Is.GreaterThan(0), label + " has tiles ahead of the front");
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name != ArenaWall))
            {
                var distance = Vector2.Distance(origin, sprite.transform.position);
                if (distance < radius - Band - Margin) Assert.That(sprite.forceRenderingOff, Is.EqualTo(!isNew), label + " near " + sprite.name);
                else if (distance > radius + Margin) Assert.That(sprite.forceRenderingOff, Is.EqualTo(isNew), label + " far " + sprite.name);
            }
        }

        [UnityTest]
        public IEnumerator Spread_RevealsTheNewMapBehindAGrowingFront_WhileTheOldMapStaysAhead()
        {
            yield return Prepare();
            // 실제 보스전처럼 전투 영역 벽이 먼저 서 있는 상태에서 맵을 바꾼다.
            Call(map, "ClearEncounterArea", encounterOwner);
            Call(Find("WardenLava.BossCombatArena"), "EnsureEncounter");
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(s => s.name == ArenaWall), Is.GreaterThan(0));
            Call(controller, "BeginEncounter", new object[] { null });
            var covered = new HashSet<MapEffectMap>();
            for (var round = 0; round < 8; round++)
            {
                var previous = Current;
                Advance(30f); Advance(1.05f);
                var now = Current;
                covered.Add(now);
                var handle = Find(Handles[now]).transform;
                var origin = Read<Vector2>(controller, "SpreadOrigin");
                var early = Read<float>(controller, "SpreadFrontRadius");
                Advance(.85f);
                yield return null;   // 맵 컴포넌트의 LateUpdate가 지나가도 가린 상태가 유지되어야 한다.
                var radius = Read<float>(controller, "SpreadFrontRadius");
                Assert.That(radius, Is.GreaterThan(early));
                var ghost = Ghost();
                Assert.That(ghost, Is.Not.Null, "the previous map is still drawn ahead of the front (" + now + ")");
                Assert.That(FrontExists(), Is.True);
                Assert.That(ghost.GetComponentsInChildren<Collider2D>().Any(c => c.enabled), Is.False, "the old map no longer blocks anything");
                AssertFaces(handle, origin, radius, true, "new " + now);
                AssertWallsStay();
                // 복사해 두는 옛 그림은 발판 효과의 발판뿐이다. 벽 같은 다른 시스템의 그림은 복사하지 않는다.
                if (previous != MapEffectMap.Platform)
                    Assert.That(ghost.GetComponentsInChildren<SpriteRenderer>().Count(s => s.name == "OldMapSprite"), Is.Zero, "copies after " + previous);
                AssertFaces(ghost, origin, radius, false, "old before " + now);

                Advance(1f);
                Assert.That(Phase, Is.EqualTo("None"));
                yield return null;
                Assert.That(Ghost(), Is.Null, "nothing of the old map is left after the spread");
                Assert.That(FrontExists(), Is.False, "front effects are removed");
                foreach (var tilemap in handle.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>())
                    foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                    {
                        if (!tilemap.HasTile(cell)) continue;
                        if (tilemap.GetTransformMatrix(cell) != Matrix4x4.identity) Assert.Fail(tilemap.name + " cell not restored " + cell);
                        // 맵마다 바닥 밝기(회색)가 다르다. 연출의 보랏빛이 남으면 세 채널이 어긋난다.
                        var color = tilemap.GetColor(cell);
                        if (color.a != 1f || color.r != color.g || color.g != color.b) Assert.Fail(tilemap.name + " colour not restored " + cell + " " + color);
                    }
                Assert.That(handle.GetComponentsInChildren<SpriteRenderer>().Any(s => s.forceRenderingOff), Is.False);
            }
            Assert.That(covered.Count, Is.EqualTo(4), "all four maps were revealed at least once");
        }

        // 용암의 사냥꾼 그림을 빼서 켜기가 실패하게 한다.
        private void BreakHunterLava()
        {
            var lava = Find("WardenLava.WardenLavaMap");
            lava.GetType().GetField("hunterArt", Any).SetValue(lava, null);
        }

        private int PoolIndex(MapEffectMap map)
        {
            var pool = Read<IReadOnlyList<MapEffectMap>>(controller, "Pool");
            for (var i = 0; i < pool.Count; i++) if (pool[i] == map) return i;
            Assert.Fail(map + " is not in the pool");
            return -1;
        }

        [UnityTest]
        public IEnumerator FirstMapActivationFailure_LeavesNoHeldEffectsOrSpread()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            var lavaIndex = PoolIndex(MapEffectMap.Lava);
            Call(controller, "EndEncounter");
            yield return null;
            Assert.That(manager.IsPaused, Is.False);
            BreakHunterLava();
            Call(controller, "SetRandomForTesting", new FixedPick(lavaIndex));
            var actor = new GameObject("FailingHunter");
            Assert.Throws<TargetInvocationException>(() => Call(controller, "BeginEncounter", actor));
            yield return null;
            Assert.That(manager.IsPaused, Is.False, "the map effect hold is released");
            Assert.That(FrontExists(), Is.False, "no spread object is left behind");
        }

        [UnityTest]
        public IEnumerator ChangeActivationFailure_LeavesNoOldPictureBehind()
        {
            yield return Prepare();
            Call(controller, "SetRandomForTesting", new FixedPick(0));
            Call(controller, "BeginEncounter", new object[] { null });
            var lavaIndex = PoolIndex(MapEffectMap.Lava);
            if (Current == MapEffectMap.Lava) { Call(controller, "SetRandomForTesting", new FixedPick(0)); Advance(30f); Advance(2.6f); }
            Assert.That(Current, Is.Not.EqualTo(MapEffectMap.Lava));
            BreakHunterLava();
            // 다음 맵 목록은 현재 맵을 뺀 순서다.
            var others = Read<IReadOnlyList<MapEffectMap>>(controller, "Pool").Where(m => m != Current).ToList();
            Call(controller, "SetRandomForTesting", new FixedPick(others.IndexOf(MapEffectMap.Lava)));
            Advance(30f);
            Assert.That(Target, Is.EqualTo(MapEffectMap.Lava));
            Assert.Throws<TargetInvocationException>(() => Advance(1.05f));
            yield return null;
            Assert.That(Ghost(), Is.Null, "the captured old map is disposed");
            Assert.That(FrontExists(), Is.False);
            Call(controller, "EndEncounter");
        }

        [UnityTest]
        public IEnumerator Spread_NeverChangesTheCollidersOfTheNewMap()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            var checkedColliders = 0;
            for (var round = 0; round < 8; round++)
            {
                Advance(30f); Advance(1.05f);
                var handle = Find(Handles[Current]).transform;
                var samples = new List<Dictionary<Collider2D, Bounds>>();
                for (var step = 0; step < 13; step++)
                {
                    Advance(.1f);
                    Physics2D.SyncTransforms();
                    samples.Add(handle.GetComponentsInChildren<Collider2D>().Where(c => c.enabled).ToDictionary(c => c, c => c.bounds));
                }
                Advance(1f);
                yield return null;
                Physics2D.SyncTransforms();
                foreach (var sample in samples)
                    foreach (var pair in sample)
                    {
                        checkedColliders++;
                        if ((pair.Key.bounds.size - pair.Value.size).sqrMagnitude > 1e-6f || (pair.Key.bounds.center - pair.Value.center).sqrMagnitude > 1e-6f)
                            Assert.Fail(Current + " collider " + pair.Key.name + " was " + pair.Value + " during the spread, " + pair.Key.bounds + " after");
                    }
            }
            Assert.That(checkedColliders, Is.GreaterThan(0), "at least one map has blocking props");
        }

        [UnityTest]
        public IEnumerator DisablingTheControllerDuringTheSpread_DisposesTheOldPicture()
        {
            yield return Prepare(manual: false);
            Call(controller, "BeginEncounter", new object[] { null });
            Advance(30f); Advance(1.2f);
            Assert.That(Ghost(), Is.Not.Null);
            ((Behaviour)controller).enabled = false;
            yield return null;
            Assert.That(Ghost(), Is.Null);
            Assert.That(FrontExists(), Is.False);
            Assert.That(Paused, Is.False);
        }

        // 필드 테마의 경계 모습을 읽지 못하게 만들어 확산 연출 준비만 실패시킨다. 맵·판정은 정상이다.
        private void BreakSpreadPresentation()
        {
            var theme = Find("Core.BossMapThemeController");
            theme.GetType().GetField("usePortalRimColor", Any).SetValue(theme, false);
            theme.GetType().GetField("themes", Any).SetValue(theme, null);
        }

        private static void ExpectPresentationError() =>
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("NullReferenceException"));

        [UnityTest]
        public IEnumerator PresentationFailureAtTheStart_StillTurnsTheFirstMapOn()
        {
            yield return Prepare();
            BreakSpreadPresentation();
            ExpectPresentationError();
            Call(controller, "BeginEncounter", new GameObject("Hunter"));
            yield return null;
            Assert.That(Available, Does.Contain(Current), "the map is on");
            Assert.That(manager.IsPaused, Is.False, "no effect hold is left");
            Assert.That(FrontExists(), Is.False);
        }

        [UnityTest]
        public IEnumerator PresentationFailureAtAChange_StillCompletesTheChange()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            var first = Current;
            BreakSpreadPresentation();
            ExpectPresentationError();
            Advance(30f); Advance(1.05f); Advance(2f);
            yield return null;
            Assert.That(Phase, Is.EqualTo("None")); Assert.That(Paused, Is.False);
            Assert.That(Current, Is.Not.EqualTo(first));
            Assert.That(FrontExists(), Is.False);
        }

        [UnityTest]
        public IEnumerator PresentationFailureAtTheDefeat_StillEndsTheEncounter()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            BreakSpreadPresentation();
            ExpectPresentationError();
            // 보스 처치 알림은 보상 등 다른 처리도 함께 받으므로 연출 실패가 밖으로 나가면 안 된다.
            Call(controller, "OnBossDefeated", 2, 0, 0);
            yield return null;
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(manager.IsPaused, Is.False);
            Assert.That(FrontExists(), Is.False);
        }

        [UnityTest]
        public IEnumerator HunterMapObjects_AreDrawnAboveTheDarkFieldCover_WhileGroundStaysBelow()
        {
            yield return Prepare();
            var ground = ((Component)map).GetComponentInChildren<UnityEngine.Tilemaps.TilemapRenderer>();
            var cover = ground.sortingOrder + 11; // BossMapThemeController의 색 덮개 순서
            Call(controller, "BeginEncounter", new object[] { null });
            var seen = new HashSet<MapEffectMap>();
            for (var round = 0; round < 12 && seen.Count < 4; round++)
            {
                if (round > 0) { Advance(30f); Advance(2.6f); }
                yield return null;
                seen.Add(Current);
                var renderers = Find(Handles[Current]).GetComponentsInChildren<Renderer>(true)
                    .Where(r => r is SpriteRenderer || r is UnityEngine.Tilemaps.TilemapRenderer).ToArray();
                var covered = renderers.Where(r => r.sortingOrder > ground.sortingOrder + 4 && r.sortingOrder <= cover)
                    .Select(r => r.name + "@" + r.sortingOrder).Distinct().ToArray();
                Assert.That(covered, Is.Empty, Current + ": 물체는 어두운 덮개 위에 그린다(#636)");
                Assert.That(renderers.Any(r => r.sortingOrder < cover), Is.True, Current + ": 바닥은 덮개 아래 그대로다");
                Assert.That(renderers.Any(r => r.sortingOrder > cover), Is.True, Current + ": 물체가 있다");
            }

            Assert.That(seen.Count, Is.EqualTo(4), "네 맵 모두 확인");
            Call(controller, "EndEncounter");
        }

        // 첫 맵·다음 맵 선택을 목록의 정해진 번호로 고정한다.
        private sealed class FixedPick : System.Random
        {
            private readonly int index;
            public FixedPick(int value) { index = value; }
            public override int Next(int maxValue) => index % maxValue;
        }

        // 실제 등장 흐름: 최종 보스 시각으로 건너뛰어 BossDirector·등장 연출·필드 확장을 그대로 돌린다.
        private IEnumerator SpawnHunterForReal(int pick, System.Random rng = null)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); controller = Find("HunterMapChange.HunterMapChangeController");
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Core.SpawnDirector")).enabled = false;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            Write(player, "IsDamageBlockedForTesting", true); Write(player, "IsSoulTimerSuspended", true);
            Enter("Mage");
            manager = Read<MapEffectManager>(Find("MapEffectsIntegration.MapEffectHost"), "Manager");
            Call(controller, "SetRandomForTesting", rng ?? new FixedPick(pick));
            var theme = Find("Core.BossMapThemeController");
            for (var i = 0; i < 10; i++) yield return null;
            var clock = Find("Core.RunClock");
            Call(clock, "JumpTo", (float)Call(clock, "GetBossTime", 2) - .1f);
            yield return Until(() => Read<bool>(controller, "IsEncounterActive"), "the hunter appears");
        }

        private static IEnumerator Until(Func<bool> condition, string what)
        {
            var deadline = Time.realtimeSinceStartup + 25f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, what);
        }

        private static int VisibleCells(Transform root)
        {
            var visible = 0;
            foreach (var tilemap in root.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>())
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    if (!tilemap.HasTile(cell)) continue;
                    var matrix = tilemap.GetTransformMatrix(cell);
                    if (Mathf.Abs(matrix.m00 * matrix.m11) > .01f) visible++;
                }
            return visible;
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator FirstMap_UnfoldsWithTheEntranceFront_AndItsEffectWaitsForIt([Values(0, 1, 2, 3)] int pick)
        {
            yield return SpawnHunterForReal(pick);
            var theme = Find("Core.BossMapThemeController");
            var handle = Find(Handles[Current]).transform;
            yield return null;
            Assert.That(Read<float>(theme, "FrontRadius"), Is.LessThan(0f), "the entrance front has not started yet");
            Assert.That(VisibleCells(handle), Is.Zero, "the first map must not pop in before the front");
            Assert.That(handle.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name != ArenaWall && !s.forceRenderingOff).Select(s => s.name).ToArray(), Is.Empty, "no prop pops in either (" + Current + ")");
            AssertWallsStay();
            Assert.That(manager.IsPaused, Is.True, "map effects wait until the map is shown");

            yield return Until(() => Read<float>(theme, "FrontRadius") > 9f, "the front reaches the screen");
            AssertFaces(handle, Read<Vector2>(theme, "FrontOrigin"), Read<float>(theme, "FrontRadius"), true, "first map");

            yield return Until(() => !Read<bool>(theme, "IsTransitioning"), "the field expansion ends");
            yield return null; yield return null;
            var total = handle.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>()
                .Sum(m => { var n = 0; foreach (var c in m.cellBounds.allPositionsWithin) if (m.HasTile(c)) n++; return n; });
            Assert.That(VisibleCells(handle), Is.EqualTo(total), "the whole first map is shown");
            Assert.That(handle.GetComponentsInChildren<SpriteRenderer>().Any(s => s.forceRenderingOff), Is.False);
            Assert.That(manager.IsPaused, Is.False, "effects run once the fight starts");
            Assert.That(FrontExists(), Is.False);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator DefeatingTheHunter_FoldsTheMapAwayWithTheRestoringFront([Values(0, 1, 2, 3)] int pick)
        {
            yield return SpawnHunterForReal(pick);
            var theme = Find("Core.BossMapThemeController");
            var arrival = Find("Bosses.BossArrivalSequence");
            yield return Until(() => !Read<bool>(arrival, "IsCinematic") && !Read<bool>(theme, "IsTransitioning"), "the fight starts");
            var last = Current;
            var handle = Find(Handles[last]).transform;
            var health = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(c => c.GetType().Name == "EnemyHealth" && c.name.StartsWith("Boss_"));
            var take = health.GetType().GetMethod("TryTakeDamage");
            var ctor = take.GetParameters()[0].ParameterType.GetConstructors().OrderBy(c => c.GetParameters().Length).First();
            var args = ctor.GetParameters().Select((p, i) => i == 0 ? (object)100000f : p.HasDefaultValue ? p.DefaultValue :
                p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            Assert.That(take.Invoke(health, new[] { ctor.Invoke(args) }), Is.EqualTo(true));
            yield return null;
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None), "gameplay effects stop at once");
            var ghost = Ghost();
            Assert.That(ghost, Is.Not.Null, "the picture of the last map stays until the front passes (" + last + ")");
            Assert.That(ghost.GetComponentsInChildren<Collider2D>().Any(c => c.enabled), Is.False);
            Assert.That(VisibleCells(ghost), Is.GreaterThan(0));
            Assert.That(handle.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>(), Is.Empty);

            yield return Until(() => Read<float>(theme, "FrontRadius") > 9f, "the restoring front moves out");
            AssertFaces(Ghost(), Read<Vector2>(theme, "FrontOrigin"), Read<float>(theme, "FrontRadius"), false, "retiring " + last);
            yield return Until(() => Ghost() == null, "nothing of the map is left afterwards");
            Assert.That(FrontExists(), Is.False);
        }

        // ---- #742: 공포 묘지 회색 필터는 필드 확장·맵 확산이 끝난 뒤(짧은 페이드 인)에 적용된다 ----
        private const string FearGrayShader = "SoulShift/2D/FearGrayscaleSprite";

        // 공포 묘지가 뽑히게 하는 난수: 첫 맵 선택과 다음 맵 선택 모두 목록에서 공포 묘지의 번호를 돌려준다.
        private sealed class WantCemetery : System.Random
        {
            private readonly Func<IReadOnlyList<MapEffectMap>> pool;
            private readonly Func<MapEffectMap> current;
            public WantCemetery(Func<IReadOnlyList<MapEffectMap>> poolSource, Func<MapEffectMap> currentSource) { pool = poolSource; current = currentSource; }
            public override int Next(int maxValue)
            {
                var all = pool();
                var list = maxValue == all.Count ? all.ToList() : all.Where(m => m != current()).ToList();
                var index = list.IndexOf(MapEffectMap.FearGraveyard);
                return index < 0 ? 0 : index;
            }
        }

        private WantCemetery CemeteryPick() => new WantCemetery(() => Read<IReadOnlyList<MapEffectMap>>(controller, "Pool"), () => Current);
        private Component Cemetery() => Find("HunterCemetery.HunterCemeteryMap");
        private bool Revealing => Read<bool>(controller, "IsRevealing");
        private bool IsGray(SpriteRenderer renderer) => renderer.sharedMaterial != null && renderer.sharedMaterial.shader.name == FearGrayShader;

        [UnityTest, Timeout(90000)]
        public IEnumerator FearFirstMap_StaysInOriginalColorUntilTheFieldExpansionEnds_ThenFadesToGray()
        {
            yield return SpawnHunterForReal(0, CemeteryPick());
            Assert.That(Current, Is.EqualTo(MapEffectMap.FearGraveyard));
            var cemetery = Cemetery();
            var visual = player.GetComponent<SpriteRenderer>();
            var theme = Find("Core.BossMapThemeController");
            Assert.That(Revealing, Is.True, "the field expansion is still running");
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.True);
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null, "no gray before the field expands");
            Assert.That(IsGray(visual), Is.False);

            yield return Until(() => Read<float>(theme, "FrontRadius") > 9f, "the front reaches the screen");
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null, "still original color while the front is moving");
            Assert.That(IsGray(visual), Is.False);
            Call(cemetery, "Activate");   // 중복 호출은 대기·적용 상태를 바꾸지 않는다.
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.True);
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null);

            yield return Until(() => !Revealing, "the field expansion ends");
            yield return null; yield return null;
            var filter = Read<Component>(cemetery, "Grayscale");
            Assert.That(filter, Is.Not.Null, "gray turns on once the expansion is over");
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.False);
            Assert.That(IsGray(visual), Is.True);
            Assert.That(cemetery.GetComponents(filter.GetType()).Length, Is.EqualTo(1), "one filter only");
            yield return Until(() => !Read<bool>(filter, "IsFading"), "the fade-in completes");
            Assert.That(Read<float>(filter, "CurrentStrength"), Is.EqualTo(Read<float>(filter, "Strength")).Within(1e-4f));
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator FearFirstMap_RestartDuringTheExpansion_CancelsTheGrayAndLeavesOriginalColor()
        {
            yield return SpawnHunterForReal(0, CemeteryPick());
            var cemetery = Cemetery();
            var visual = player.GetComponent<SpriteRenderer>();
            var original = visual.sharedMaterial;
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.True);
            Call(flow, "GameOver");
            yield return null;
            Call(flow, "StartGame");
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.False, "the scheduled gray is cancelled");
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null);
            Assert.That(IsGray(visual), Is.False);
            Assert.That(visual.sharedMaterial, Is.SameAs(original), "no gray is left after the restart");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator FearFirstMap_MapDeactivatedDuringTheExpansion_NeverTurnsGrayAfterwards()
        {
            yield return SpawnHunterForReal(0, CemeteryPick());
            var cemetery = Cemetery();
            var visual = player.GetComponent<SpriteRenderer>();
            Call(cemetery, "Deactivate");
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.False);
            var theme = Find("Core.BossMapThemeController");
            yield return Until(() => !Read<bool>(theme, "IsTransitioning"), "the field expansion ends");
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null);
            Assert.That(IsGray(visual), Is.False);
        }

        [UnityTest]
        public IEnumerator FearMap_WithoutAnyExpansion_TurnsGrayAtOnceLikeBefore()
        {
            yield return Prepare();
            Call(controller, "SetRandomForTesting", CemeteryPick());
            Call(controller, "BeginEncounter", new object[] { null });   // 보스가 없어 확장 연출이 없다.
            Assert.That(Current, Is.EqualTo(MapEffectMap.FearGraveyard));
            Assert.That(Revealing, Is.False);
            var cemetery = Cemetery();
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.False);
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Not.Null, "applied in the same call, no delay");
            var filter = Read<Component>(cemetery, "Grayscale");
            Assert.That(Read<bool>(filter, "IsFading"), Is.False, "no fade without an expansion");
            yield return null; yield return null;
            Assert.That(IsGray(player.GetComponent<SpriteRenderer>()), Is.True);
        }

        [UnityTest]
        public IEnumerator FearMapChange_BecomesGrayOnlyAfterTheSpreadEnds_AndRestoresWhenLeft()
        {
            yield return Prepare();
            var cemetery = Cemetery();
            var visual = player.GetComponent<SpriteRenderer>();
            var original = visual.sharedMaterial;
            Call(controller, "SetRandomForTesting", new System.Random(552));
            Call(controller, "BeginEncounter", new object[] { null });
            var wanted = CemeteryPick();
            Call(controller, "SetRandomForTesting", wanted);
            // 공포 묘지로 바뀌는 변경이 올 때까지 주기를 넘긴다(첫 맵이 공포 묘지면 한 번 다른 맵으로 보냈다가 온다).
            for (var i = 0; i < 6 && Target != MapEffectMap.FearGraveyard; i++)
            {
                if (Phase != "None") Advance(10f);
                Advance(30f);
                if (Target != MapEffectMap.FearGraveyard) Advance(10f);
            }
            Assert.That(Target, Is.EqualTo(MapEffectMap.FearGraveyard), "a change to the graveyard is under way");
            Advance(1.2f);   // Spread 단계에서 새 맵이 켜진다.
            Assert.That(Phase, Is.EqualTo("Spread"));
            Assert.That(Current, Is.EqualTo(MapEffectMap.FearGraveyard));
            Assert.That(Revealing, Is.True);
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.True, "gray waits for the spread");
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null);
            yield return null;
            Assert.That(IsGray(visual), Is.False);

            Advance(10f);   // 확산이 끝나 전투가 재개된다.
            Assert.That(Revealing, Is.False);
            yield return null; yield return null;
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Not.Null, "gray applies after the spread");
            Assert.That(IsGray(visual), Is.True);

            Call(controller, "EndEncounter");   // 맵을 나가면 기존 Restore가 원래 색으로 돌린다.
            yield return null;
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null);
            Assert.That(visual.sharedMaterial, Is.SameAs(original));
        }

        [UnityTest]
        public IEnumerator FearMapChange_EndedDuringTheSpread_CancelsTheScheduledGray()
        {
            yield return Prepare();
            var cemetery = Cemetery();
            var visual = player.GetComponent<SpriteRenderer>();
            var original = visual.sharedMaterial;
            Call(controller, "SetRandomForTesting", new System.Random(552));
            Call(controller, "BeginEncounter", new object[] { null });
            Call(controller, "SetRandomForTesting", CemeteryPick());
            for (var i = 0; i < 6 && Target != MapEffectMap.FearGraveyard; i++)
            {
                if (Phase != "None") Advance(10f);
                Advance(30f);
                if (Target != MapEffectMap.FearGraveyard) Advance(10f);
            }
            Advance(1.2f);
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.True);
            Call(controller, "EndEncounter");
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Read<bool>(cemetery, "IsGrayscalePending"), Is.False);
            Assert.That(Read<Component>(cemetery, "Grayscale"), Is.Null);
            Assert.That(visual.sharedMaterial, Is.SameAs(original));
        }

        [UnityTest]
        public IEnumerator EndDuringTheSpread_ReleasesThePause_AndClearsTheMapAndEveryEffect()
        {
            yield return Prepare();
            Call(controller, "BeginEncounter", new object[] { null });
            Advance(30f); Advance(1.2f);
            Assert.That(Phase, Is.EqualTo("Spread")); Assert.That(Paused, Is.True);
            Call(controller, "EndEncounter");
            Assert.That(Paused, Is.False); Assert.That(Read<bool>(flow, "IsPlaying"), Is.True);
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(Read<float>(status, "MapSlowMultiplier"), Is.EqualTo(1f));
            yield return null;
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == "HunterCemeteryVisuals" || t.name == "HunterRuinsVisuals" || t.name == "HunterManaGlyphs" || t.name == "WardenLavaVisuals" || t.name == "InspectorObservationVisuals" || t.name == "InspectorSensorPlates"), Is.False);
            Assert.That(Ghost(), Is.Null, "the old map copy is removed with the encounter");
            Assert.That(FrontExists(), Is.False);
            Advance(100f);
            Assert.That(Phase, Is.EqualTo("None"), "a finished encounter schedules nothing");
            Call(controller, "EndEncounter");   // 여러 번 불려도 안전
        }

        [UnityTest]
        public IEnumerator GameOverAndRestart_EndTheEncounterAndClearTheMap()
        {
            yield return Prepare(manual: false);   // 게임 흐름 이벤트를 받으려면 컨트롤러가 켜져 있어야 한다.
            Call(controller, "BeginEncounter", new object[] { null });
            Advance(29f);   // 전투 중 사망(전환 연출 중에는 전투가 멈춰 있어 사망할 수 없다)
            Call(flow, "GameOver"); yield return null;
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.True, "#781: 게임 오버 창 뒤에 사냥꾼 맵이 그대로 남는다.");
            Assert.That(manager.Map, Is.Not.EqualTo(MapEffectMap.None));
            Call(flow, "StartGame"); yield return null;
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(Paused, Is.False, "the cinematic pause never outlives the run (GameFlow clears reasons on restart)");
        }
    }
}
#endif
