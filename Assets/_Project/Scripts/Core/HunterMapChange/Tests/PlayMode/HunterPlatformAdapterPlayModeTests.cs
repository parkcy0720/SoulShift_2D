#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.HunterMapChange.Tests
{
    /// <summary>#552: 발판 맵을 사냥꾼 맵 핸들로 켜고 끄는 어댑터(InspectorObservationMap.Activate/Deactivate)를 실제 Main에서 검증한다.</summary>
    public sealed class HunterPlatformAdapterPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, map, platform;
        private GameObject encounterOwner;

        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(TypeOf(name), FindObjectsInactive.Include);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Any)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(matches => matches))
            .Invoke(target, args);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetProperty(name, Any).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetProperty(name, Any).SetValue(target, value);

        private bool Active => Read<bool>(platform, "IsActive");
        private int Plates => Read<int>(platform, "PlateCount");
        private static bool Exists(string name) => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == name);
        private Vector2[] Positions => Read<Vector2[]>(platform, "PlatePositions");

        private IEnumerator Prepare()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); map = Find("Core.MapBounds");
            platform = Find("InspectorMap.InspectorObservationMap");
            Assert.That(platform, Is.Not.Null);
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Core.SpawnDirector")).enabled = false;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            ((Behaviour)Find("Bosses.BossArrivalSequence")).enabled = false;
            Write(player, "IsSoulTimerSuspended", true);
            var center = Read<Rect>(map, "ExplorationPlayableArea").center;
            var playable = new Rect(center - new Vector2(25f, 17f), new Vector2(50f, 34f));
            encounterOwner = new GameObject("PlatformAdapterTestEncounter");
            Call(map, "SetEncounterArea", encounterOwner, new Rect(playable.min - Vector2.one * 3f, playable.size + Vector2.one * 6f), playable);
            ((Behaviour)Find("HunterMapChange.HunterMapChangeController")).enabled = false;
            Enter("Warrior");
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

        [UnityTest]
        public IEnumerator HunterPlatform_UsesWhiteTreesEyeSensorsAndFaintWisp()
        {
            yield return Prepare();
            Call(platform, "Activate");
            var tree = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Single(r => r.name == "LeftCanopy");
            Assert.That(AssetDatabase.GetAssetPath(tree.sprite), Does.Contain("Hunter_Final_Platform_v1/"));
            Assert.That(AssetDatabase.GetAssetPath(tree.sharedMaterial), Does.Contain("Hunter_Final_Platform_v1/Materials/"));
            var sensor = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Single(r => r.name == "Sensor_0");
            Assert.That(AssetDatabase.GetAssetPath(sensor.sprite), Does.Contain("Hunter_Final_Platform_v1/"));
            var wisp = sensor.transform.Find("Wisp").GetComponent<SpriteRenderer>();
            Assert.That(wisp.color.a, Is.EqualTo(.28f).Within(.001));
            Assert.That(sensor.transform.Find("Halo").GetComponent<SpriteRenderer>().color.a, Is.EqualTo(1));
            yield return null;
            HunterRuntimeArtCapture.Save("Platform", Read<Rect>(map, "PlayableArea"));
            Call(platform, "Deactivate");
            yield return null;
            Assert.That(Exists("InspectorSensorPlates"), Is.False);
        }

        [UnityTest]
        public IEnumerator Platform_IsAHunterMapHandle_ForThePlatformEffectMap()
        {
            yield return Prepare();
            Assert.That(TypeOf("HunterMapChange.IHunterMapHandle").IsInstanceOfType(platform), Is.True);
            Assert.That(Read<SoulShift.MapEffects.MapEffectMap>(platform, "Map"), Is.EqualTo(SoulShift.MapEffects.MapEffectMap.Platform));
            Assert.That(Active, Is.False, "platforms are off until the Hunter map change turns them on");
            Assert.That(Plates, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Activate_BuildsPlatesInTheArena_Deactivate_RemovesEverything()
        {
            yield return Prepare();
            Call(platform, "Activate");
            Assert.That(Active, Is.True);
            Assert.That(Plates, Is.EqualTo(SoulShift.MapEffects.InspectorPlateBoost.PlateCount));
            Assert.That(Exists("InspectorObservationVisuals"), Is.True);
            Assert.That(Exists("InspectorSensorPlates"), Is.True);
            var area = Read<Rect>(map, "PlayableArea");
            Assert.That(area.size, Is.EqualTo(new Vector2(50f, 34f)), "platforms use the current boss arena");
            foreach (var point in Positions) Assert.That(area.Contains(point), Is.True);
            Call(platform, "Activate");
            Assert.That(Active, Is.True, "activating twice changes nothing");
            Call(platform, "Deactivate");
            Assert.That(Active, Is.False);
            Assert.That(Plates, Is.Zero);
            yield return null;
            Assert.That(Exists("InspectorObservationVisuals"), Is.False, "platform ground and props are removed");
            Assert.That(Exists("InspectorSensorPlates"), Is.False, "sensors are removed");
            Call(platform, "Deactivate");
        }

        [UnityTest]
        public IEnumerator HunterPlatform_StepOnASensor_StartsTheBoost_AndItReplacesTheSensor()
        {
            yield return Prepare();
            Call(platform, "Activate");
            var first = Positions[0];
            player.transform.position = first;
            Call(platform, "Advance", .1f);
            Assert.That(Read<int>(platform, "TriggerCount"), Is.EqualTo(1));
            Assert.That(Read<float>(platform, "BoostRemaining"), Is.GreaterThan(4f));
            Assert.That(Read<float>(platform, "SpeedMultiplier"), Is.EqualTo(3f));
            Assert.That(Positions[0], Is.Not.EqualTo(first), "the consumed sensor moves to a new spot");
            Assert.That(Plates, Is.EqualTo(SoulShift.MapEffects.InspectorPlateBoost.PlateCount));
        }

        [UnityTest]
        public IEnumerator HunterPlatform_StepOnASensor_ShakesTheHud_AndHoldsStillWhilePaused()
        {
            yield return Prepare();
            var hud = Find("UI.HUDController");
            var shake = hud.GetComponent(TypeOf("UI.PlateStepHudShake"));
            var rect = (RectTransform)hud.transform;
            yield return null;
            var home = rect.anchoredPosition;
            Call(platform, "Activate");
            player.transform.position = Positions[0];
            Call(platform, "Advance", .1f);
            Assert.That(Read<bool>(shake, "IsShaking"), Is.True);

            Call(flow, "Pause");
            for (var i = 0; i < 5; i++)
            {
                yield return null;
                Assert.That(rect.anchoredPosition, Is.EqualTo(home), "일시정지 중에는 흔들리지 않는다");
            }
            Call(flow, "Resume");
            Call(platform, "Deactivate");
            var until = Time.realtimeSinceStartup + 5f;
            while (Read<bool>(shake, "IsShaking") && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            Assert.That(Read<bool>(shake, "IsShaking"), Is.False);
            Assert.That(rect.anchoredPosition, Is.EqualTo(home), "끝나면 원래 자리");
        }

        [UnityTest]
        public IEnumerator HunterPlatform_NoBoostWhilePaused_AndNotAfterDeactivate()
        {
            yield return Prepare();
            Call(platform, "Activate");
            player.transform.position = Positions[0];
            Call(flow, "Pause");
            for (var i = 0; i < 5; i++) Call(platform, "Advance", .1f);
            Assert.That(Read<int>(platform, "TriggerCount"), Is.Zero, "a paused game triggers nothing");
            Call(flow, "Resume");
            Call(platform, "Deactivate");
            for (var i = 0; i < 5; i++) Call(platform, "Advance", .1f);
            Assert.That(Read<int>(platform, "TriggerCount"), Is.Zero);
            Assert.That(Read<float>(platform, "SpeedMultiplier"), Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator GameOverAndRestart_ClearHunterPlatforms()
        {
            yield return Prepare();
            Call(platform, "Activate");
            Call(flow, "GameOver");
            yield return null;
            Assert.That(Active, Is.True, "#781: 게임 오버 창 뒤에 발판 맵이 그대로 남는다.");
            Assert.That(Plates, Is.GreaterThan(0));
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Active, Is.False);
            Assert.That(Plates, Is.Zero);
            Assert.That(Exists("InspectorObservationVisuals"), Is.False);
        }

        [UnityTest]
        public IEnumerator HunterPlatform_BodyImmunity_AssassinAndSoulDoNotTrigger_OthersDo_ChangingBodyRechecks()
        {
            yield return Prepare();
            Call(platform, "Activate");
            Enter("Assassin");
            var at = Positions[0];
            player.transform.position = at;
            Call(platform, "Advance", .1f);
            Assert.That(Read<int>(platform, "TriggerCount"), Is.Zero, "Assassin does not trigger");
            Assert.That(Positions[0], Is.EqualTo(at), "the sensor stays");
            Call(player, "LeaveBody", Enum.Parse(TypeOf("Player.BodyLeaveReason"), "Voluntary"));
            Call(platform, "Advance", .1f);
            Assert.That(Read<int>(platform, "TriggerCount"), Is.Zero, "Soul does not trigger");
            var triggers = 0;
            foreach (var body in new[] { "Warrior", "Mage", "Golem" })
            {
                Enter(body);
                player.transform.position = Positions[0];
                Call(platform, "Advance", .1f);
                triggers++;
                Assert.That(Read<int>(platform, "TriggerCount"), Is.EqualTo(triggers), body + " triggers a sensor");
            }
        }
    }
}
#endif
