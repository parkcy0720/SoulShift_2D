#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.MapEffects;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace SoulShift.ShopShield.Tests
{
    /// <summary>
    /// 상점 쉴드 확장(#556) 통합 인수 시험. 스텁 대신 실제 Player 프리팹(PlayerStateController)·실제 <see cref="ShopShieldEffect"/>·
    /// 실제 용암 맵(#548)·실제 입력 반전 상태(#555)를 한 흐름으로 묶어, 쉴드가 용암 피해와 입력 반전을 함께 막고
    /// 쉴드가 끝나면(사용 종료·시간 만료) 둘 다 정상으로 돌아오는지 확인한다.
    /// Main에서는 상점 슬롯을 통해 공포 둔화(#550)·마력 폭발(#551)·발판(#549)과 방어막 표시를 확인한다.
    /// Player·Core 코드는 Assembly-CSharp에 있어 리플렉션으로 접근한다(WardenLava 시험과 같은 방식).
    /// </summary>
    public sealed class ShopShieldEnvironmentAcceptancePlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const float LavaDamage = 10f; // LavaExposure.Damage
        private const float BodyHp = 100f;

        private readonly List<Object> owned = new List<Object>();
        private Component flow, player, theme, lava;
        private ShopShieldEffect shield;

        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any).Invoke(o, args);
        private static T Get<T>(object o, string name) => (T)o.GetType().GetProperty(name).GetValue(o);
        private static void Set(object o, string name, object value) => o.GetType().GetField(name, Any).SetValue(o, value);

        private float Hp => Get<float>(player, "CurrentHp");
        private bool PlayerShielded => Get<bool>(player, "IsShielded");

        [UnitySetUp]
        public IEnumerator IsolatePreviousMain()
        {
            var previous = SceneManager.GetSceneByPath("Assets/Scenes/Main.unity");
            if (previous.IsValid() && previous.isLoaded)
            {
                var empty = SceneManager.CreateScene("ShopShieldAcceptanceIsolation");
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(previous);
            }

            yield return null;
        }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            PlayerInputReversal.ResetAllForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            for (var i = owned.Count - 1; i >= 0; i--)
            {
                if (owned[i] != null) Object.DestroyImmediate(owned[i]);
            }

            owned.Clear();
            PlayerInputReversal.ResetAllForTests();
        }

        // 용암 맵을 만들고 용암 면역이 아닌 육체(마법사)를 입혀 용암 위에 세운다. 첫 접촉 피해는 Advance(0)에서 바로 들어간다.
        private void SetupLavaMapWithMage()
        {
            flow = Make("AcceptanceFlow", "Core.GameFlow");
            Call(flow, "StartGame");

            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var playerObject = Object.Instantiate(playerPrefab);
            owned.Add(playerObject);
            player = playerObject.GetComponent(Find("Player.PlayerStateController"));

            var bounds = Make("AcceptanceBounds", "Core.MapBounds");
            var grid = new GameObject("Grid", typeof(Grid));
            owned.Add(grid);
            grid.transform.SetParent(bounds.transform);
            var floor = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer));
            floor.transform.SetParent(grid.transform);
            var tile = ScriptableObject.CreateInstance<Tile>();
            owned.Add(tile);
            floor.GetComponent<Tilemap>().SetTile(new Vector3Int(40, 28, 0), tile);
            floor.GetComponent<Tilemap>().SetTile(new Vector3Int(70, 45, 0), tile);
            var material = new Material(Shader.Find("Sprites/Default"));
            owned.Add(material);
            floor.GetComponent<TilemapRenderer>().sharedMaterial = material;

            theme = Make("AcceptanceTheme", "Core.BossMapThemeController");
            var themeAsset = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/BossThemes/Warden.asset");
            var themes = Array.CreateInstance(themeAsset.GetType(), 1);
            themes.SetValue(themeAsset, 0);
            Set(theme, "themes", themes);
            Set(theme, "gameFlow", flow);
            Call(theme, "Initialize", bounds);

            var root = new GameObject("AcceptanceLavaRuntime");
            owned.Add(root);
            var lavaType = Type.GetType("SoulShift.WardenLava.WardenLavaMap, Assembly-CSharp", true);
            lava = (Component)root.AddComponent(lavaType);
            var art = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/WardenLavaArt.asset");
            Assert.That(art, Is.Not.Null, "용암 아트 에셋이 있어야 한다");
            Call(lava, "Configure", bounds, theme, player, flow, art);
            Call(lava, "Apply", 556);
            Call(theme, "ShowTheme", 0, new Vector2(40, 28), true);

            var body = ScriptableObject.CreateInstance(Find("Player.BodyDefinition"));
            owned.Add(body);
            Set(body, "id", "mage");
            Set(body, "maxHp", BodyHp);
            Set(body, "moveSpeed", 3f);
            Assert.That(Call(player, "EnterBody", body), Is.True);
            Assert.That(Hp, Is.EqualTo(BodyHp));

            player.transform.position = HotPoint();

            var go = new GameObject("ShopShieldAcceptance");
            owned.Add(go);
            shield = go.AddComponent<ShopShieldEffect>();
            shield.Bind((IPlayerShieldHost)player);
        }

        private Component Make(string name, string type)
        {
            var go = new GameObject(name);
            owned.Add(go);
            return go.AddComponent(Find(type));
        }

        private Vector3 HotPoint()
        {
            for (var y = 5.5f; y < 51; y++)
            {
                for (var x = 5.5f; x < 75; x++)
                {
                    if ((bool)Call(lava, "IsHotAt", new Vector2(x, y))) return new Vector3(x, y, 0);
                }
            }

            Assert.Fail("용암 바닥이 만들어지지 않았다");
            return Vector3.zero;
        }

        private void AdvanceLava(float seconds) => Call(lava, "Advance", seconds);

        [Test]
        public void Lava_ShieldBlocksDamage_AndItReturnsAfterTheShieldEnds()
        {
            SetupLavaMapWithMage();
            Assert.That(shield.Use(), Is.True);
            Assert.That(PlayerShielded, Is.True, "실제 플레이어가 쉴드 상태다");

            AdvanceLava(0f); // 용암 첫 접촉
            AdvanceLava(1f);
            AdvanceLava(1f);
            Assert.That(Hp, Is.EqualTo(BodyHp), "쉴드 지속 중에는 용암 피해가 없다");

            shield.End();
            Assert.That(PlayerShielded, Is.False);
            AdvanceLava(1f);
            Assert.That(Hp, Is.EqualTo(BodyHp - LavaDamage), "쉴드가 끝나면 용암 피해가 다시 들어간다");
        }

        [Test]
        public void InputReversal_ShieldUseClearsIt_BlocksNewOnes_AndTheyReturnAfterEnd()
        {
            SetupLavaMapWithMage();
            Assert.That(PlayerInputReversal.TryApply(PlayerInputReversal.DefaultDurationSeconds), Is.True);
            Assert.That(PlayerInputReversal.Apply(new Vector2(1f, 0f)), Is.EqualTo(new Vector2(-1f, 0f)), "반전 중이면 입력이 뒤집힌다");

            Assert.That(shield.Use(), Is.True);
            Assert.That(PlayerInputReversal.IsActive, Is.False, "쉴드 사용 즉시 기존 반전 해제");
            Assert.That(PlayerInputReversal.Apply(new Vector2(1f, 0f)), Is.EqualTo(new Vector2(1f, 0f)));

            Assert.That(PlayerInputReversal.TryApply(PlayerInputReversal.DefaultDurationSeconds), Is.False, "쉴드 지속 중 새 반전 차단");

            shield.End();
            Assert.That(PlayerInputReversal.TryApply(PlayerInputReversal.DefaultDurationSeconds), Is.True, "쉴드가 끝나면 다시 걸린다");
            Assert.That(PlayerInputReversal.Apply(new Vector2(0f, 1f)), Is.EqualTo(new Vector2(0f, -1f)));
        }

        [Test]
        public void LavaAndReversalTogether_ShieldHandlesBoth_ThenBothReturn()
        {
            SetupLavaMapWithMage();
            PlayerInputReversal.TryApply(PlayerInputReversal.DefaultDurationSeconds);

            shield.Use();
            AdvanceLava(0f);
            AdvanceLava(1f);
            Assert.That(Hp, Is.EqualTo(BodyHp), "용암 무효");
            Assert.That(PlayerInputReversal.IsActive, Is.False, "반전 해제");
            Assert.That(PlayerInputReversal.TryApply(1f), Is.False, "반전 차단");

            shield.End();
            AdvanceLava(1f);
            Assert.That(Hp, Is.EqualTo(BodyHp - LavaDamage), "용암 복귀");
            Assert.That(PlayerInputReversal.TryApply(1f), Is.True, "반전 복귀");
        }

        [Test]
        public void ShieldReuseWhileActive_KeepsTheItemAndDoesNotExtendProtection()
        {
            SetupLavaMapWithMage();
            Assert.That(shield.Use(0.5f), Is.True);
            Assert.That(shield.Use(60f), Is.False, "지속 중 다시 쓸 수 없다(아이템 유지)");
            Assert.That(shield.Duration, Is.EqualTo(0.5f).Within(0.0001f), "지속 시간이 늘어나지 않는다");
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator Expiry_ByDuration_RestoresLavaDamageAndReversal()
        {
            SetupLavaMapWithMage();
            Assert.That(shield.Use(0.3f), Is.True);
            var hpAtUse = Hp;
            AdvanceLava(0f);
            Assert.That(Hp, Is.EqualTo(hpAtUse), "지속 중 용암 무효");

            var until = Time.realtimeSinceStartup + 5f;
            while (shield.IsActive && Time.realtimeSinceStartup < until)
            {
                Assert.That(Hp, Is.EqualTo(hpAtUse), "만료 전까지 HP가 줄지 않는다");
                yield return null;
            }

            Assert.That(shield.IsActive, Is.False, "시간이 지나면 쉴드가 스스로 끝난다");
            Assert.That(PlayerShielded, Is.False, "플레이어 쪽 쉴드 상태도 같이 꺼진다");
            Assert.That(PlayerInputReversal.IsBlocked, Is.False);
            Assert.That(PlayerInputReversal.TryApply(1f), Is.True, "만료 뒤 반전이 다시 걸린다");

            AdvanceLava(1f);
            Assert.That(Hp, Is.LessThan(hpAtUse), "만료 뒤 용암 피해가 다시 들어간다");
        }

        [UnityTest]
        public IEnumerator Fear_ShieldRemovesTheSlow_AndItReturnsAfterTheShieldEnds()
        {
            yield return PrepareMain("Mage");
            Call(FindMain("HunterCemetery.HunterCemeteryMap"), "Activate");
            var status = player.GetComponent(Find("Player.PlayerStatusEffects"));
            var manager = MainMapEffects();

            manager.Tick(.02f);
            Assert.That(Get<float>(status, "EffectiveSlowMultiplier"), Is.EqualTo(.7f).Within(.0001f));

            var visual = UseMainShopShield();
            manager.Tick(.02f);
            Assert.That(Get<float>(status, "EffectiveSlowMultiplier"), Is.EqualTo(1f));
            Assert.That(visual.IsShown, Is.True);
            var barrier = player.transform.Find(ShopShieldPlaceholderVisual.VisualName);
            Assert.That(barrier, Is.Not.Null);
            Assert.That(Resources.LoadAll<Sprite>(ShopShieldPlaceholderVisual.BarrierSheet),
                Does.Contain(barrier.GetComponent<SpriteRenderer>().sprite));

            shield.End();
            manager.Tick(.02f);
            Assert.That(Get<float>(status, "EffectiveSlowMultiplier"), Is.EqualTo(.7f).Within(.0001f));
            Assert.That(visual.IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator ManaBlast_ShieldBlocksDamage_AndTheNextBlastHitsAfterItEnds()
        {
            yield return PrepareMain("Warrior");
            var ruins = FindMain("HunterRuins.HunterRuinsMap");
            Call(ruins, "SetRandomForTesting", new System.Random(556));
            Call(ruins, "Activate");
            var manager = MainMapEffects();
            var effect = Get<IMapEffect>(ruins, "Effect");
            var hpBefore = Hp;
            UseMainShopShield();

            manager.Tick(3.01f);
            player.transform.position = Get<IReadOnlyList<Vector2>>(effect, "LastRoundCenters")[0];
            manager.Tick(1.01f);
            Assert.That(Get<int>(effect, "RoundsDetonated"), Is.EqualTo(1));
            Assert.That(Hp, Is.EqualTo(hpBefore));

            shield.End();
            manager.Tick(2.01f);
            player.transform.position = Get<IReadOnlyList<Vector2>>(effect, "LastRoundCenters")[0];
            manager.Tick(1.01f);
            Assert.That(Get<int>(effect, "RoundsDetonated"), Is.EqualTo(2));
            Assert.That(hpBefore - Hp, Is.EqualTo(20f).Within(.0001f));
        }

        [UnityTest]
        public IEnumerator Platform_ShieldDoesNotStopThePlateFromTriggeringABoost()
        {
            yield return PrepareMain("Warrior");
            var platform = FindMain("InspectorMap.InspectorObservationMap");
            Call(platform, "Activate");
            var plate = Get<Vector2[]>(platform, "PlatePositions")[0];
            UseMainShopShield();

            player.transform.position = plate;
            Call(platform, "Advance", .1f);
            Assert.That(PlayerShielded, Is.True);
            Assert.That(Get<int>(platform, "TriggerCount"), Is.EqualTo(1));
            Assert.That(Get<float>(platform, "SpeedMultiplier"), Is.EqualTo(3f));
            Assert.That(Get<Vector2[]>(platform, "PlatePositions")[0], Is.Not.EqualTo(plate));
        }

        private IEnumerator PrepareMain(string bodyName)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            flow = FindMain("Core.GameFlow");
            player = FindMain("Player.PlayerStateController");
            Call(flow, "StartGame");
            var story = FindMain("UI.Story.StoryGameplayController");
            if (Get<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)FindMain("Core.SpawnDirector")).enabled = false;
            ((Behaviour)FindMain("Player.CollapseSystem")).enabled = false;
            ((Behaviour)FindMain("Bosses.BossArrivalSequence")).enabled = false;
            ((Behaviour)FindMain("HunterMapChange.HunterMapChangeController")).enabled = false;

            var bounds = FindMain("Core.MapBounds");
            var center = Get<Rect>(bounds, "ExplorationPlayableArea").center;
            var arena = new Rect(center - new Vector2(20f, 14f), new Vector2(40f, 28f));
            var encounter = new GameObject("ShieldAcceptanceEncounter");
            owned.Add(encounter);
            Call(bounds, "SetEncounterArea", encounter, new Rect(arena.min - Vector2.one * 3f, arena.size + Vector2.one * 6f), arena);
            var body = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + bodyName + ".asset");
            Assert.That(Call(player, "EnterBody", body), Is.True);
            player.transform.position = center;
            yield return null;
        }

        private static Component FindMain(string name)
        {
            var result = (Component)Object.FindFirstObjectByType(Find(name), FindObjectsInactive.Include);
            Assert.That(result, Is.Not.Null, name);
            return result;
        }

        private static MapEffectManager MainMapEffects() =>
            Get<MapEffectManager>(FindMain("MapEffectsIntegration.MapEffectHost"), "Manager");

        private ShopShieldPlaceholderVisual UseMainShopShield()
        {
            var wiring = Object.FindFirstObjectByType<ShopShieldWiring>();
            Assert.That(wiring, Is.Not.Null);
            var shop = wiring.RegisteredInventory;
            Assert.That(shop, Is.Not.Null);
            Assert.That(shop.TryGrant(ShopProductIds.Shield), Is.True);
            var slot = 0;
            while (slot < ShopInventory.SlotCount && shop.GetSlot(slot).ProductId != ShopProductIds.Shield) slot++;
            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));
            Assert.That(PlayerShielded, Is.True);
            shield = wiring.Effect;
            Assert.That(shield, Is.Not.Null);
            var visual = shield.GetComponent<ShopShieldPlaceholderVisual>();
            Assert.That(visual, Is.Not.Null);
            return visual;
        }

        [UnityTearDown]
        public IEnumerator UnloadMain()
        {
            yield return IsolatePreviousMain();
        }
    }
}
#endif
