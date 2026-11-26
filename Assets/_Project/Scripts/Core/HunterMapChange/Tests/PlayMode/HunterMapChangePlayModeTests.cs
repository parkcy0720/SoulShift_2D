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
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>())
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
            Call(controller, "BeginEncounter", new object[] { null });
            var covered = new HashSet<MapEffectMap>();
            for (var round = 0; round < 8; round++)
            {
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
                        if (tilemap.GetColor(cell) != Color.white) Assert.Fail(tilemap.name + " colour not restored " + cell + " " + tilemap.GetColor(cell));
                    }
                Assert.That(handle.GetComponentsInChildren<SpriteRenderer>().Any(s => s.forceRenderingOff), Is.False);
            }
            Assert.That(covered.Count, Is.EqualTo(4), "all four maps were revealed at least once");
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
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Call(flow, "StartGame"); yield return null;
            Assert.That(Read<bool>(controller, "IsEncounterActive"), Is.False);
            Assert.That(manager.Map, Is.EqualTo(MapEffectMap.None));
            Assert.That(Paused, Is.False, "the cinematic pause never outlives the run (GameFlow clears reasons on restart)");
        }
    }
}
#endif
