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
    /// <summary>#552: 용암 맵을 사냥꾼 맵 핸들로 켜고 끄는 어댑터(WardenLavaMap.Activate/Deactivate)를 실제 Main에서 검증한다.</summary>
    public sealed class HunterLavaAdapterPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Component flow, player, map, lava;
        private GameObject encounterOwner;

        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(TypeOf(name), FindObjectsInactive.Include);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Any)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(matches => matches))
            .Invoke(target, args);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetProperty(name, Any).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetProperty(name, Any).SetValue(target, value);

        private bool Active => Read<bool>(lava, "IsActive");
        private bool Damage => Read<bool>(lava, "DamageActive");
        private float Hp => Read<float>(player, "CurrentHp");
        private static bool VisualsExist => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == "WardenLavaVisuals");

        private IEnumerator Prepare()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); map = Find("Core.MapBounds");
            lava = Find("WardenLava.WardenLavaMap");
            Assert.That(lava, Is.Not.Null);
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
            encounterOwner = new GameObject("LavaAdapterTestEncounter");
            Call(map, "SetEncounterArea", encounterOwner, new Rect(playable.min - Vector2.one * 3f, playable.size + Vector2.one * 6f), playable);
            ((Behaviour)Find("HunterMapChange.HunterMapChangeController")).enabled = false;
            Enter("Mage");
        }

        private void Enter(string body)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + body + ".asset");
            Assert.That(Call(player, "EnterBody", asset), Is.EqualTo(true));
        }

        private Vector3 HotPoint()
        {
            var area = Read<Rect>(map, "PlayableArea");
            for (var y = area.yMin + .5f; y < area.yMax; y++)
                for (var x = area.xMin + .5f; x < area.xMax; x++)
                    if ((bool)Call(lava, "IsHotAt", new Vector2(x, y))) return new Vector3(x, y, 0);
            Assert.Fail("No molten ground generated in the arena.");
            return Vector3.zero;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HunterLava_UsesDedicatedArtAndTheSameDamageMask()
        {
            yield return Prepare();
            Call(lava, "Activate");
            yield return null; // Allow the regular LateUpdate to reveal newly activated tiles.
            var floor = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None)
                .Single(t => t.name == "AshGround");
            var sprite = floor.GetSprite(Vector3Int.zero);
            Assert.That(AssetDatabase.GetAssetPath(sprite), Does.Contain("Hunter_Final_Lava_v1/Ground/"));
            Assert.That(floor.GetColor(Vector3Int.zero).r, Is.EqualTo(.5f).Within(.001));
            Assert.That(AssetDatabase.GetAssetPath(floor.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>().sharedMaterial), Does.Contain("Hunter_Final_Lava_v1/Materials/"));
            var layout = Read<object>(lava, "Layout");
            Assert.That(Read<bool>(layout, "IsCoverageWithinTolerance"), Is.True, "#628 Hunter lava uses the same cellular generator (50% target).");
            var rift = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None).Single(t => t.name == "Lava");
            Assert.That(rift.GetUsedTilesCount(), Is.GreaterThan(0));
            var area = Read<Rect>(map, "PlayableArea");
            for (var y = 0; y < area.height; y++) for (var x = 0; x < area.width; x++)
            {
                var rendered = rift.GetSprite(new Vector3Int(x, y, 0));
                var hotPixel = rendered != null && rendered.texture.GetPixel((int)rendered.rect.x + 16, (int)rendered.rect.y + 16).a > .99f;
                Assert.That((bool)Call(lava, "IsHotAt", area.min + new Vector2(x + .5f, y + .5f)), Is.EqualTo(hotPixel), "Damage must match rendered lava.");
            }
            yield return null;
            HunterRuntimeArtCapture.Save("Lava", area);
            Call(lava, "Deactivate");
            yield return null;
            Assert.That(VisualsExist, Is.False);
        }

        [UnityTest]
        public IEnumerator Lava_IsAHunterMapHandle_ForTheLavaEffectMap()
        {
            yield return Prepare();
            Assert.That(TypeOf("HunterMapChange.IHunterMapHandle").IsInstanceOfType(lava), Is.True);
            Assert.That(Read<SoulShift.MapEffects.MapEffectMap>(lava, "Map"), Is.EqualTo(SoulShift.MapEffects.MapEffectMap.Lava));
            Assert.That(Active, Is.False, "lava is off until the Hunter map change turns it on");
            Assert.That(Damage, Is.False);
        }

        [UnityTest]
        public IEnumerator Activate_BuildsLavaInTheArena_Deactivate_RemovesEverything()
        {
            yield return Prepare();
            Call(lava, "Activate");
            Assert.That(Active, Is.True);
            Assert.That(Damage, Is.True);
            Assert.That(VisualsExist, Is.True);
            var area = Read<Rect>(map, "PlayableArea");
            Assert.That(area.size, Is.EqualTo(new Vector2(50f, 34f)), "lava uses the current boss arena");
            Assert.That(area.Contains(HotPoint()), Is.True);
            Call(lava, "Activate");
            Assert.That(Active, Is.True, "activating twice changes nothing");
            Call(lava, "Deactivate");
            Assert.That(Active, Is.False);
            Assert.That(Damage, Is.False);
            yield return null;
            Assert.That(VisualsExist, Is.False, "lava ground and generated art are removed");
            Call(lava, "Deactivate");
        }

        [UnityTest]
        public IEnumerator HunterLava_DamagesAMageStandingOnLava_ButNotGolem()
        {
            yield return Prepare();
            Call(lava, "Activate");
            Write(player, "IsDamageBlockedForTesting", false);
            var hot = HotPoint();
            player.transform.position = hot;
            var before = Hp;
            for (var i = 0; i < 30; i++) Call(lava, "Advance", .1f);
            Assert.That(Hp, Is.LessThan(before), "a mage on lava is hurt even though the first-boss theme is not active");
            Enter("Golem");
            player.transform.position = hot;
            var golem = Hp;
            for (var i = 0; i < 30; i++) Call(lava, "Advance", .1f);
            Assert.That(Hp, Is.EqualTo(golem), "the golem is immune");
        }

        [UnityTest]
        public IEnumerator HunterLava_DoesNotBurnWhilePaused_AndNotAfterDeactivate()
        {
            yield return Prepare();
            Call(lava, "Activate");
            Write(player, "IsDamageBlockedForTesting", false);
            player.transform.position = HotPoint();
            Call(flow, "Pause");
            var before = Hp;
            for (var i = 0; i < 40; i++) Call(lava, "Advance", .1f);
            Assert.That(Hp, Is.EqualTo(before), "a paused game does not burn");
            Call(flow, "Resume");
            Call(lava, "Deactivate");
            for (var i = 0; i < 40; i++) Call(lava, "Advance", .1f);
            Assert.That(Hp, Is.EqualTo(before), "deactivated lava never burns");
        }

        [UnityTest]
        public IEnumerator GameOverAndRestart_ClearHunterLava()
        {
            yield return Prepare();
            Call(lava, "Activate");
            Call(flow, "GameOver");
            yield return null;
            Assert.That(Active, Is.True, "#781: 게임 오버 창 뒤에 용암 맵이 그대로 남는다.");
            Assert.That(VisualsExist, Is.True);
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Active, Is.False);
            Assert.That(Damage, Is.False);
            Assert.That(VisualsExist, Is.False);
        }

        [UnityTest]
        public IEnumerator HunterLava_BodyImmunity_GolemAndSoulImmune_KnightMageAssassinBurn()
        {
            yield return Prepare();
            Call(lava, "Activate");
            Write(player, "IsDamageBlockedForTesting", false);
            var hot = HotPoint();
            foreach (var body in new[] { "Warrior", "Mage", "Assassin" })
            {
                Enter(body);
                player.transform.position = hot;
                var before = Hp;
                for (var i = 0; i < 30; i++) Call(lava, "Advance", .1f);
                Assert.That(Hp, Is.LessThan(before), body + " is hurt by lava");
            }
            Enter("Golem");
            player.transform.position = hot;
            var golem = Hp;
            for (var i = 0; i < 30; i++) Call(lava, "Advance", .1f);
            Assert.That(Hp, Is.EqualTo(golem), "Golem is immune");
            Enter("Mage");
            Call(player, "LeaveBody", Enum.Parse(TypeOf("Player.BodyLeaveReason"), "Voluntary"));
            player.transform.position = hot;
            var soul = Hp;
            for (var i = 0; i < 30; i++) Call(lava, "Advance", .1f);
            Assert.That(Hp, Is.EqualTo(soul), "Soul is immune");
        }
    }
}
#endif
