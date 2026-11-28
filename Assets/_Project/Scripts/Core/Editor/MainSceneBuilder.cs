using System;
using System.IO;
using System.Linq;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.UI;
using SoulShift.UI.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 각 담당의 Prefab을 Scene 인스턴스에서 연결해 재현 가능한 메인 Scene을 만든다.
    /// 다른 담당의 Prefab 원본은 수정하지 않는다.
    /// </summary>
    public static class MainSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string MapPrefabPath = "Assets/_Project/Prefabs/Map/ForestMap.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string SpawnSettingsPath = "Assets/_Project/ScriptableObjects/Spawn/SpawnSettings.asset";
        private const string BossRoot = "Assets/_Project/Data/Bosses";
        // RunClock 보스 시각 번호(0·1·2)와 BossDefinition.SpawnIndex가 같은 순서다.
        private static readonly string[] BossAssets = { "Boss_Mid1", "Boss_Mid2", "Boss_Final" };
        // 투사체 최종 아트가 없어 PlayerCombatTest와 같은 흰 사각형을 발사기 색으로 칠해 쓴다(임시).
        private const string ProjectileSpritePath = "Assets/_Project/Art/UI/UI_White.png";
        private const string UiRoot = "Assets/_Project/Prefabs/UI";
        private const string StartPanelPath = UiRoot + "/StartPanel.prefab";
        private const string SkillSelectionPanelPath = UiRoot + "/SkillSelectionPanel.prefab";
        private const string ChestSelectionPanelPath = UiRoot + "/ChestSelectionPanel.prefab";

        // 보스 상자 환경 공격(#423)의 슬롯 키와 HUD 아이콘. 키는 B의 ShopSlotWiringRules(#467) 상수와 같아야 한다.
        // 아이콘은 상자 선택창(#461)과 같은 HUD_v2 그림의 작은 판이다.
        private static readonly (string itemId, string icon)[] EnvironmentSlotIcons =
        {
            ("env.brazier_flame", "BrazierFlame"),
            ("env.watcher_beam", "SurveillanceBeams"),
            ("env.soul_rift", "SoulRift"),
        };
        private const string BossChestSettingsPath = "Assets/_Project/Data/Bosses/Resources/BossChestSettings.asset";
        // C의 스킬·드롭 구성. 육체별 카탈로그가 아니라 4개 육체를 모두 담은 통합 카탈로그를 쓴다(Skills/Automatic/Characters README).
        private const string SkillRoot = "Assets/_Project/Scripts/Skills/Automatic/Characters";
        private const string CatalogPath = SkillRoot + "/BodySkillCandidates_All.asset";
        private const string AutomaticSkillsPath = SkillRoot + "/PlayerAutomaticSkills.prefab";
        private const string DropsPrefabPath = "Assets/_Project/Prefabs/Drops/DropSystemWithFeedback.prefab";
        // 드롭 자석 수치는 팀 합의 전(TBD-12)이다. 획득이 동작하도록 정한 임시값이며 Inspector에서 바꾼다.
        private const float MagnetRadius = 3f;
        private const float MagnetSpeed = 8f;
        private const float PickupRadius = 0.5f;
        private const float DropSleepMargin = 2f;
        // 효과음 크기 기준 약 -20(03 문서 표). 획득음 원본이 UI 효과음보다 14dB 작아 볼륨을 높게 둔다(TBD-12).
        private const float PickupSfxVolume = 0.9f;
        // 육체 지속 시간 목표 약 1분(01 §7). 값은 Player.prefab에 있고 Main은 덮어쓰지 않는다.
        private const float CollapseDurationSeconds = 60f;
        // 인게임 상점(#413). 타이틀 SHOP 화면(ShopPanel.prefab)은 폐기돼 Main에 두지 않는다.
        private const string InGameShopPanelPath = UiRoot + "/InGameShopPanel.prefab";
        // 효과음 묶음(#326, A). 배치 방침 ②: Main에는 D가 배치하고, 자동 생성은 시험 Scene 대체 경로로만 남는다.
        private const string SoulSfxRigPath = "Assets/_Project/Scripts/Player/Resources/SoulSfxRig.prefab";
        private const string PausePanelPath = UiRoot + "/PausePanel.prefab";
        private const string GameOverPanelPath = UiRoot + "/GameOverPanel.prefab";
        private const string ClearPanelPath = UiRoot + "/ClearPanel.prefab";
        private const string SettingsPanelPath = UiRoot + "/SettingsPanel.prefab";
        private const int TilePixels = 32;

        // 맵 분위기(#271). 기획서 그림 4의 밝기에 맞춘 임시값이며 Main의 조명·Volume Inspector에서 조정한다.
        private const string MoodProfilePath = "Assets/_Project/ScriptableObjects/Map/MapMoodVolumeProfile.asset";
        private const string MoodVolumeName = "MapMoodVolume";
        private const string BossHudPath = UiRoot + "/BossHealthHUD.prefab";
        private const string HazardRoot = "Assets/_Project/Data/Bosses";
        private const string AreaTelegraphPath = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab";
        private const string LineTelegraphPath = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab";
        private const string BossThemesPath = "Assets/_Project/Prefabs/Map/BossThemes/BossMapThemes.prefab";
        private const string PlayerLightName = "PlayerLight";
        private const string PlayerGlowName = "PlayerSoulGlow";
        private const float MoodContrast = 12f;
        private const float MoodSaturation = 8f;

        [MenuItem("Tools/SoulShift/Main/Create Main Scene", priority = 0)]
        public static void CreateMainScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 생성할 수 없습니다.");
                return;
            }

            // Scene 교체 전에 경로 누락만 검사한다. 실제 참조는 새 Scene을 연 뒤 다시 불러와야 한다.
            // Scene 전환 과정에서 아직 배치되지 않은 ScriptableObject가 언로드될 수 있다.
            var mapPrefab = LoadRequired<GameObject>(MapPrefabPath);
            var playerPrefab = LoadRequired<GameObject>(PlayerPrefabPath);
            var spawnSettings = LoadRequired<SpawnSettings>(SpawnSettingsPath);
            LoadRequired<GameObject>(UiRoot + "/HUD.prefab");
            LoadRequired<GameObject>(UiRoot + "/VisionMask.prefab");
            LoadRequired<GameObject>(SkillSelectionPanelPath);
            LoadRequired<GameObject>(AutomaticSkillsPath);
            LoadRequired<GameObject>(DropsPrefabPath);
            LoadRequired<SoulShift.Skills.BodySkillCandidateCatalog>(CatalogPath);
            if (mapPrefab == null || playerPrefab == null || spawnSettings == null) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            mapPrefab = LoadRequired<GameObject>(MapPrefabPath);
            playerPrefab = LoadRequired<GameObject>(PlayerPrefabPath);
            spawnSettings = LoadRequired<SpawnSettings>(SpawnSettingsPath);
            if (mapPrefab == null || playerPrefab == null || spawnSettings == null)
                throw new InvalidOperationException("Scene 전환 후 필수 에셋을 다시 불러오지 못했습니다.");

            var flowObject = new GameObject("GameFlow");
            var flow = flowObject.AddComponent<GameFlow>();
            flowObject.AddComponent<SoulShift.UI.Story.StoryGameplayController>();
            var clock = flowObject.AddComponent<RunClock>();
            SetSerialized(clock, "gameFlow", flow);

            var map = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab);
            map.name = "ForestMap";
            var bounds = map.GetComponent<MapBounds>();
            if (bounds == null) throw new InvalidOperationException("ForestMap.prefab에 MapBounds가 없습니다.");
            var start = bounds.WorldArea.center;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.name = "Player";
            player.transform.position = new Vector3(start.x, start.y, 0f);
            var state = player.GetComponent<PlayerStateController>();
            if (state == null) throw new InvalidOperationException("Player.prefab에 PlayerStateController가 없습니다.");
            var attack = player.AddComponent<SoulShift.Integration.PlayerAutoAttackController>();
            SetSerialized(attack, "player", state);
            // 마법사 육체의 투사체 공격은 발사기가 같은 오브젝트에 있어야 한다(PlayerCombatTest와 같은 배치).
            var launcher = player.AddComponent<SoulShift.Integration.PlayerProjectileLauncher>();
            SetSerialized(launcher, "mapBounds", bounds);
            SetSerialized(launcher, "projectileSprite", LoadRequired<Sprite>(ProjectileSpritePath));
            SetSerialized(attack, "projectileLauncher", launcher);
            player.AddComponent<SoulShift.SkillsIntegration.PlayerSkillLossBinding>();
            // 스킬 상실이 자동 추가한 인벤토리와 같은 오브젝트에 코인 지갑을 두고, 새 런 초기화를 D가 연결한다.
            var wallet = player.AddComponent<SoulShift.Skills.CoinWallet>();
            var runReset = player.AddComponent<RunInventoryReset>();
            SetSerialized(runReset, "gameFlow", flow);
            SetSerialized(runReset, "inventory", player.GetComponent<SoulShift.Skills.SkillInventory>());
            SetSerialized(runReset, "wallet", wallet);

            // 빙의 후 스킬 선택 세션(C). 후보는 통합 카탈로그이고, 새 런 초기화에도 같은 세션을 연결한다.
            var selection = player.AddComponent<SoulShift.SkillsIntegration.PlayerSkillSelectionBinding>();
            SetSerialized(selection, "catalog", LoadRequired<SoulShift.Skills.BodySkillCandidateCatalog>(CatalogPath));
            SetSerialized(runReset, "selection", selection);
            BuildAutomaticSkills(flow, player, bounds);

            var camera = CreateCamera(flow, bounds, player.transform, start);
            BuildMapMood(camera, player);

            var enemies = new GameObject("Enemies");
            var director = new GameObject("SpawnDirector").AddComponent<SpawnDirector>();
            SetSerialized(director, "gameFlow", flow);
            SetSerialized(director, "runClock", clock);
            SetSerialized(director, "mapBounds", bounds);
            SetSerialized(director, "settings", spawnSettings);
            SetSerialized(director, "viewCamera", camera);
            SetSerialized(director, "enemyParent", enemies.transform);

            var bossDirector = BuildBossDirector(flow, clock, bounds, player.transform);
            SetSerialized(runReset, "drops", BuildDrops(flow, player, wallet, camera));

            // 화면 흔들림(FR-W04)은 카메라 추적 위에 오프셋만 더한다. 연결 대상은 공개 이벤트뿐이다.
            var shake = camera.gameObject.AddComponent<CameraShake>();
            SetSerialized(shake, "gameFlow", flow);
            SetSerialized(shake, "follow", camera.GetComponent<CameraFollow2D>());
            SetSerialized(shake, "player", state);
            SetSerialized(shake, "bossDirector", bossDirector);

            // BGM(FR-W05)은 구간 전환만 맡는다. 클립은 최종 음원이 정해지면(TBD-12) Inspector에서 넣는다.
            var bgm = new GameObject("BgmDirector").AddComponent<BgmDirector>();
            SetSerialized(bgm, "gameFlow", flow);
            SetSerialized(bgm, "runClock", clock);
            SetSerialized(bgm, "bossDirector", bossDirector);

            BuildUi(flow, clock, state, camera, bossDirector);
            BuildRunStats();
            BuildBossPresentation();
            BuildPossessionHitStop();
            BuildInGameShop();
            BuildSoulSfxRig();
            BuildPossessionHeal();
            BuildShopInventory();
            BuildShopMeteor();
            BuildBossChest();
            BuildShopFreeze();

            EnsureFolder(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            SetFirstBuildScene();
            AssetDatabase.SaveAssets();
            ValidateMainScene();
            Debug.Log($"[MainScene] 생성 완료: {ScenePath} (Build Settings 첫 Scene)");
        }

        /// <summary>배치 실행과 수동 QA에서 같은 정적 연결 검사를 사용한다.</summary>
        [MenuItem("Tools/SoulShift/Main/Validate Main Scene", priority = 1)]
        public static void ValidateMainScene()
        {
            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (sceneAsset == null) throw new FileNotFoundException($"메인 Scene이 없습니다: {ScenePath}");

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RequireComponentInScene<GameFlow>(scene, "GameFlow");
            RequireComponentInScene<RunClock>(scene, "RunClock");
            RequireComponentInScene<MapBounds>(scene, "MapBounds");
            RequireComponentInScene<PlayerStateController>(scene, "PlayerStateController");
            var attack = RequireComponentInScene<SoulShift.Integration.PlayerAutoAttackController>(scene, "PlayerAutoAttackController");
            var launcher = RequireComponentInScene<SoulShift.Integration.PlayerProjectileLauncher>(scene, "PlayerProjectileLauncher");
            RequireComponentInScene<SoulShift.SkillsIntegration.PlayerSkillLossBinding>(scene, "PlayerSkillLossBinding");
            var director = RequireComponentInScene<SpawnDirector>(scene, "SpawnDirector");
            var bossDirector = RequireComponentInScene<BossDirector>(scene, "BossDirector");
            var dropSystem = RequireComponentInScene<SoulShift.Skills.DropSystem>(scene, "DropSystem");
            var dropCollector = RequireComponentInScene<SoulShift.Skills.DropCollector>(scene, "DropCollector");
            var follow = RequireComponentInScene<CameraFollow2D>(scene, "CameraFollow2D");
            var shake = RequireComponentInScene<CameraShake>(scene, "CameraShake");
            RequireSceneReferences(scene, shake, "gameFlow", "follow", "player", "bossDirector");
            var bgm = RequireComponentInScene<BgmDirector>(scene, "BgmDirector");
            RequireSceneReferences(scene, bgm, "gameFlow", "runClock", "bossDirector");
            RequireComponentInScene<PixelPerfectCamera>(scene, "PixelPerfectCamera");
            var hud = RequireComponentInScene<HUDController>(scene, "HUDController");
            var vision = RequireComponentInScene<CollapseVisionMask>(scene, "CollapseVisionMask");
            var screens = RequireComponentInScene<GameScreenController>(scene, "GameScreenController");
            RequireComponentInScene<EventSystem>(scene, "EventSystem");
            var hitStop = RequireComponentInScene<PossessionHitStop>(scene, "PossessionHitStop");
            RequireSceneReferences(scene, hitStop, "gameFlow", "possession");
            var possessionHeal = RequireComponentInScene<PossessionHeal>(scene, "PossessionHeal");
            RequireSceneReferences(scene, possessionHeal, "gameFlow", "possession", "player");
            if (possessionHeal.gameObject != hitStop.gameObject)
                throw new InvalidOperationException("PossessionHeal은 빙의 히트스톱과 같은 Player 인스턴스에 있어야 합니다.");

            RequireReferences(director, "settings");
            RequireSceneReferences(scene, director, "gameFlow", "runClock", "mapBounds", "viewCamera", "enemyParent");
            RequireSceneReferences(scene, attack, "player", "projectileLauncher");
            RequireSceneReferences(scene, launcher, "mapBounds");
            RequireReferences(launcher, "projectileSprite");
            var runReset = RequireComponentInScene<RunInventoryReset>(scene, "RunInventoryReset");
            RequireSceneReferences(scene, runReset, "gameFlow", "inventory", "wallet", "drops");
            RequireSceneReferences(scene, bossDirector, "gameFlow", "runClock", "mapBounds", "target", "bossParent");
            var bossList = new SerializedObject(bossDirector).FindProperty("bosses");
            if (bossList.arraySize != BossAssets.Length)
                throw new InvalidOperationException($"BossDirector.bosses가 {BossAssets.Length}개가 아닙니다.");
            for (var i = 0; i < bossList.arraySize; i++)
            {
                var definition = bossList.GetArrayElementAtIndex(i).objectReferenceValue as BossDefinition;
                if (definition == null || definition.SpawnIndex != i || definition.Prefab == null)
                    throw new InvalidOperationException($"BossDirector.bosses[{i}]가 비었거나 SpawnIndex/Prefab이 맞지 않습니다.");
            }

            RequireSceneReferences(scene, dropCollector, "drops", "wallet", "source", "sleepCamera");
            if (new SerializedObject(dropCollector).FindProperty("drops").objectReferenceValue != dropSystem)
                throw new InvalidOperationException("DropCollector가 Main의 DropSystem을 가리키지 않습니다.");
            // 자석 수치가 비면 획득이 막힌다(IsConfigured). Item Prefab이 비면 드롭이 생성되지 않는다.
            if (!dropCollector.IsConfigured)
                throw new InvalidOperationException("DropCollector가 구성되지 않았습니다(자석 반경·속도·획득 거리 확인).");
            RequireReferences(dropSystem, "itemPrefab");
            var feedback = dropSystem.GetComponent<SoulShift.Skills.DropCollectionFeedback>();
            if (feedback == null) throw new InvalidOperationException("Drops에 DropCollectionFeedback이 없습니다.");
            RequireSceneReferences(scene, RequireComponentInScene<SfxPauseGate>(scene, "SfxPauseGate"), "gameFlow");
            var pickupSource = dropSystem.GetComponentInChildren<AudioSource>(true);
            if (pickupSource == null || !Mathf.Approximately(pickupSource.volume, PickupSfxVolume))
                throw new InvalidOperationException($"획득음 볼륨이 {PickupSfxVolume}이 아닙니다.");
            var collapseDuration = new SerializedObject(RequireComponentInScene<CollapseSystem>(scene, "CollapseSystem"))
                .FindProperty("durationSeconds").floatValue;
            if (!Mathf.Approximately(collapseDuration, CollapseDurationSeconds))
                throw new InvalidOperationException($"붕괴 시간이 {CollapseDurationSeconds}초가 아닙니다({collapseDuration}초).");

            // 선택 UI·자동 스킬: 플레이어에 한 번만, 같은 인벤토리·적 레이어로 연결되어야 한다.
            var selectionBinding = RequireComponentInScene<SoulShift.SkillsIntegration.PlayerSkillSelectionBinding>(
                scene, "PlayerSkillSelectionBinding");
            RequireReferences(selectionBinding, "catalog");
            var selectionController = RequireComponentInScene<SkillSelectionController>(scene, "SkillSelectionController");
            RequireSceneReferences(scene, selectionController, "gameFlow", "selection");
            if (new SerializedObject(selectionController).FindProperty("selection").objectReferenceValue != selectionBinding)
                throw new InvalidOperationException("SkillSelectionController가 플레이어의 선택 Binding을 가리키지 않습니다.");
            if (new SerializedObject(runReset).FindProperty("selection").objectReferenceValue != selectionBinding)
                throw new InvalidOperationException("RunInventoryReset이 플레이어의 선택 Binding을 가리키지 않습니다.");
            var autoSource = RequireComponentInScene<SoulShift.SkillsIntegration.PlayerAutoSkillSource>(
                scene, "PlayerAutoSkillSource");
            RequireSceneReferences(scene, autoSource, "gameFlow", "mapBounds");
            var skillSets = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<SoulShift.Skills.Automatic.AutoSkillSetBinding>(true)).ToArray();
            if (skillSets.Length != 1)
                throw new InvalidOperationException($"AutoSkillSetBinding이 {skillSets.Length}개입니다(1개여야 중복 발동하지 않습니다).");
            RequireSceneReferences(scene, skillSets[0], "inventory", "source");
            var skillSerialized = new SerializedObject(skillSets[0]);
            if (skillSerialized.FindProperty("source").objectReferenceValue != autoSource
                || skillSerialized.FindProperty("inventory").objectReferenceValue != runReset.GetComponent<SoulShift.Skills.SkillInventory>())
                throw new InvalidOperationException("자동 스킬이 플레이어의 인벤토리·공급자와 연결되지 않았습니다.");
            if (skillSerialized.FindProperty("targetLayers").intValue != LayerMask.GetMask("Enemy"))
                throw new InvalidOperationException("자동 스킬의 대상 레이어가 Enemy가 아닙니다.");
            RequireSceneReferences(scene, RequireComponentInScene<SoulShift.SkillsIntegration.PlayerDropCollectionSource>(
                scene, "PlayerDropCollectionSource"), "gameFlow");
            RequireSceneReferences(scene, follow, "target", "bounds", "gameFlow");
            ValidateMapMood(scene, follow.GetComponent<Camera>(), RequireComponentInScene<PlayerStateController>(scene, "PlayerStateController"));
            RequireSceneReferences(scene, hud, "gameFlow", "player", "runClock", "bossDirector", "killCounter");
            var kills = RequireComponentInScene<RunKillCounter>(scene, "RunKillCounter");
            RequireSceneReferences(scene, kills, "gameFlow");
            var results = UnityEngine.Object.FindObjectsByType<ResultScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (results.Length == 0) throw new InvalidOperationException("Main.unity에 결과 화면(ResultScreenView)이 없습니다.");
            foreach (var result in results) RequireSceneReferences(scene, result, "killCounter");
            RequireSceneReferences(scene, vision, "gameFlow", "player", "collapse", "viewCamera", "maskImage");
            if (vision.transform.GetSiblingIndex() != 0)
                throw new InvalidOperationException("VisionMask가 Canvas 첫 자식이 아니라 HUD·화면 패널을 덮습니다.");
            RequireSceneReferences(scene, screens, "gameFlow", "startPanel", "pausePanel", "gameOverPanel",
                "clearPanel", "startGameButton", "quitButton", "resumeButton",
                "pauseSettingsButton", "pauseTitleButton", "gameOverRestartButton", "gameOverTitleButton", "clearTitleButton");
            ValidateInGameShop(scene, screens, hud);
            ValidateSoulSfxRig(scene);
            ValidateShopInventory(scene);
            ValidateShopMeteor(scene, follow.GetComponent<Camera>());
            ValidateBossChest(scene, bossDirector);
            ValidateShopFreeze(scene, follow.GetComponent<Camera>());
            ValidateSettings(scene, screens);
            foreach (var result in scene.GetRootGameObjects())
            foreach (var view in result.GetComponentsInChildren<ResultScreenView>(true))
                RequireSceneReferences(scene, view, "gameFlow", "runClock", "player", "wallet", "bossDirector");

            var bossHud = RequireComponentInScene<BossHealthHUD>(scene, "BossHealthHUD");
            RequireSceneReferences(scene, bossHud, "gameFlow", "bossDirector");
            // HUD v2(#368): 체력판은 카운트다운 아래 정해진 자리여야 한다. Prefab을 바꿨는데 Main 인스턴스가 예전 값이면 잡는다.
            var bossHudSource = (RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(BossHudPath).transform;
            var bossHudRect = (RectTransform)bossHud.transform;
            if (bossHudRect.anchoredPosition != bossHudSource.anchoredPosition || bossHudRect.sizeDelta != bossHudSource.sizeDelta)
                throw new InvalidOperationException("BossHealthHUD 위치·크기가 Prefab과 다릅니다. 'Apply HUD Layout v2 To Main'을 실행하세요.");
            var themes = RequireComponentInScene<BossMapThemeController>(scene, "BossMapThemeController");
            RequireSceneReferences(scene, themes, "mapBounds", "bossDirector", "gameFlow");
            var hazardDirector = RequireComponentInScene<BossEnvironmentHazardDirector>(scene, "BossEnvironmentHazardDirector");
            RequireSceneReferences(scene, hazardDirector, "bossDirector", "gameFlow", "mapBounds", "player");
            RequireReferences(hazardDirector, "areaTelegraphPrefab", "lineTelegraphPrefab");
            if (new SerializedObject(hazardDirector).FindProperty("settings").arraySize != BossAssets.Length)
                throw new InvalidOperationException("BossEnvironmentHazardDirector.settings가 보스 수와 다릅니다.");
            var arrival = RequireComponentInScene<BossArrivalSequence>(scene, "BossArrivalSequence");
            RequireSceneReferences(scene, arrival, "flow", "clock", "spawner", "collapse", "movement", "view", "shake", "dialogue", "timeoutFlash");
            RequireReferences(arrival, "alertSprite", "alertMaterial");
            RequireSceneReferences(scene, vision, "bossArrival");
            if (arrival.gameObject != bossDirector.gameObject)
                throw new InvalidOperationException("BossArrivalSequence는 BossDirector와 같은 오브젝트에 있어야 합니다.");
            // 등장 포탈이 화면 밖에 생기지 않게 생성 거리가 카메라 세로 반경보다 작아야 한다.
            var bossSpawnDistance = new SerializedObject(bossDirector).FindProperty("spawnDistance").floatValue;
            var viewCamera = follow.GetComponent<Camera>();
            if (viewCamera == null || bossSpawnDistance >= viewCamera.orthographicSize)
                throw new InvalidOperationException($"BossDirector.spawnDistance({bossSpawnDistance})가 카메라 세로 반경 이상이라 보스 등장이 화면 밖에서 일어날 수 있습니다.");

            var buildScenes = EditorBuildSettings.scenes;
            if (buildScenes.Length == 0 || !buildScenes[0].enabled || buildScenes[0].path != ScenePath)
                throw new InvalidOperationException("Main.unity가 Build Settings의 활성 첫 Scene이 아닙니다.");

            Debug.Log("[MainScene] 정적 연결 검사 통과");
        }

        // 보스 등장 연출(#287·#288). 기존 BossDirector에 붙이고 진행·생성·붕괴·이동·카메라 참조를 Scene 안 오브젝트로 연결한다.
        // 보스 시각 300·600·900초는 Main 값 그대로다(테스트 씬만 25·175·325초).
        // 보스 생성 거리는 연출 테스트 씬과 같은 값으로 맞춘다. BossDirector가 후보를 맵 안으로 당기므로
        // 보스는 항상 플레이어에서 이 거리 이내에 생기고, 카메라 세로 반경(5.625)보다 작아 포탈이 화면 안에 보인다(PR #335 리뷰 P2).
        // 너무 가까운지는 직접 플레이로 확인한다(임시값).
        public const float BossArrivalSpawnDistance = 4f;

        private static void BuildBossArrival(GameFlow flow, BossDirector bossDirector)
        {
            foreach (var old in UnityEngine.Object.FindObjectsByType<BossArrivalSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(old);
            var overlay = GameObject.Find("BossArrivalOverlay");
            if (overlay != null) UnityEngine.Object.DestroyImmediate(overlay);

            var shake = UnityEngine.Object.FindFirstObjectByType<CameraShake>();
            var arrival = bossDirector.gameObject.AddComponent<BossArrivalSequence>();
            SetSerialized(arrival, "flow", flow);
            SetSerialized(arrival, "clock", UnityEngine.Object.FindFirstObjectByType<RunClock>());
            SetSerialized(arrival, "spawner", UnityEngine.Object.FindFirstObjectByType<SpawnDirector>());
            SetSerialized(arrival, "collapse", UnityEngine.Object.FindFirstObjectByType<CollapseSystem>());
            SetSerialized(arrival, "movement", UnityEngine.Object.FindFirstObjectByType<PlayerMovement>());
            SetSerialized(arrival, "view", shake.GetComponent<Camera>());
            SetSerialized(arrival, "shake", shake);
            SetSerialized(arrival, "alertSprite", LoadRequired<Sprite>("Assets/_Project/Art/CombatFeedback/v1/BossEntranceAlert.png"));
            SetSerialized(arrival, "alertMaterial", LoadRequired<Material>("Assets/_Project/Art/CombatFeedback/v1/Materials/CombatFeedback_Unlit.mat"));
            var serialized = new SerializedObject(arrival);
            SoulShift.EditorTools.BossArrivalTestScene.AddOverlay(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var director = new SerializedObject(bossDirector);
            director.FindProperty("spawnDistance").floatValue = BossArrivalSpawnDistance;
            director.ApplyModifiedPropertiesWithoutUndo();

            // 등장 연출 동안 붕괴 시야가 포탈을 가리지 않게 시야 마스크에 연출을 연결한다(PR #335 리뷰 P2).
            var vision = UnityEngine.Object.FindFirstObjectByType<CollapseVisionMask>(FindObjectsInactive.Include);
            if (vision != null) SetSerialized(vision, "bossArrival", arrival);
        }

        /// <summary>
        /// 이미 있는 Main에 보스 체력바와 보스별 맵 테마만 덧붙인다(#327). 다시 생성하지 않아 패널 Prefab ID가 바뀌지 않는다.
        /// 등장 연출(BossArrivalSequence)도 함께 둔다(#329): 중간 보스 120초·최종 보스 무제한, 등장 연출(컷씬·필드 확장) 동안만 일반 적 생성·붕괴를 멈추고 전투가 시작되면 재개한다(2026-11-12 개정, 01 §17).
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Boss Presentation To Main", priority = 3)]
        public static void ApplyBossPresentationToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildBossPresentation();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // 여러 번 실행해도 같은 결과가 되도록 이전 배치를 지우고 다시 둔다. Scene을 연 뒤에 에셋을 불러야 연결이 비지 않는다.
        private static void BuildBossPresentation()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var bossDirector = UnityEngine.Object.FindFirstObjectByType<BossDirector>();
            var bounds = UnityEngine.Object.FindFirstObjectByType<MapBounds>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HUDController>();
            if (flow == null || bossDirector == null || bounds == null || hud == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·BossDirector·MapBounds·HUDController가 먼저 있어야 합니다.");

            foreach (var old in UnityEngine.Object.FindObjectsByType<BossHealthHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            foreach (var old in UnityEngine.Object.FindObjectsByType<BossMapThemeController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            // 체력바는 HUD와 같은 Canvas 아래, HUD 바로 다음 순서에 둔다(시야 마스크 위, 메뉴 패널 아래).
            var canvasTransform = hud.GetComponentInParent<Canvas>().transform;
            var barObject = Instantiate(BossHudPath, canvasTransform);
            barObject.transform.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1);
            var bar = barObject.GetComponent<BossHealthHUD>();
            SetSerialized(bar, "gameFlow", flow);
            SetSerialized(bar, "bossDirector", bossDirector);

            var themeObject = Instantiate(BossThemesPath, null);
            var themes = themeObject.GetComponent<BossMapThemeController>();
            SetSerialized(themes, "mapBounds", bounds);
            SetSerialized(themes, "bossDirector", bossDirector);
            SetSerialized(themes, "gameFlow", flow);
            // 등장 연출의 포탈 색·불씨 설정은 연출 테스트 씬(BossArrivalTest)과 같다.
            var themeSettings = new SerializedObject(themes);
            themeSettings.FindProperty("usePortalRimColor").boolValue = true;
            themeSettings.FindProperty("usePortalEmbers").boolValue = true;
            themeSettings.FindProperty("rimWidth").floatValue = 0.25f;
            themeSettings.FindProperty("rimShadowColor").colorValue = new Color(0.025f, 0.012f, 0.035f, 0.94f);
            themeSettings.ApplyModifiedPropertiesWithoutUndo();

            BuildBossArrival(flow, bossDirector);

            // 보스별 환경 공격(#286, B). 설정 3개는 BossDefinition.SpawnIndex 순서(집행관·감찰관·사냥꾼)로 연결한다.
            foreach (var old in UnityEngine.Object.FindObjectsByType<BossEnvironmentHazardDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            var hazard = new GameObject("BossEnvironmentHazardDirector").AddComponent<BossEnvironmentHazardDirector>();
            SetSerialized(hazard, "bossDirector", bossDirector);
            SetSerialized(hazard, "gameFlow", flow);
            SetSerialized(hazard, "mapBounds", bounds);
            SetSerialized(hazard, "player", UnityEngine.Object.FindFirstObjectByType<PlayerStateController>());
            var settings = new SerializedObject(hazard).FindProperty("settings");
            var keys = new[] { "Mid1", "Mid2", "Final" };
            settings.serializedObject.Update();
            settings.arraySize = keys.Length;
            for (var i = 0; i < keys.Length; i++)
                settings.GetArrayElementAtIndex(i).objectReferenceValue = LoadRequired<BossHazardSettings>($"{HazardRoot}/BossHazard_{keys[i]}.asset");
            settings.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            SetSerialized(hazard, "areaTelegraphPrefab", LoadRequired<GameObject>(AreaTelegraphPath));
            SetSerialized(hazard, "lineTelegraphPrefab", LoadRequired<GameObject>(LineTelegraphPath));
        }

        /// <summary>
        /// 타이틀 SHOP을 걷어 내고 인게임 상점(#413)을 Main에 둔다. Main을 다시 생성하지 않는다.
        /// StartPanel.prefab은 그 자리에서 고쳐(SHOP 버튼 삭제·CREDITS·QUIT 위로) 다른 버튼의 내부 ID를 유지하고,
        /// Main의 ShopPanel 인스턴스와 GameScreenController의 SHOP 연결을 지운 뒤, 상점 패널을 HUD 상점 버튼에 연결한다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply In-Game Shop To Main", priority = 7)]
        public static void ApplyInGameShopToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // Prefab을 먼저 고친 뒤 Scene을 열어, 인스턴스가 고친 Prefab을 읽게 한다.
            GameScreenBuilder.RemoveTitleShopFromStartPanel(StartPanelPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RemoveTitleShopFromMain();
            BuildInGameShop();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        /// <summary>
        /// 상점을 다시 만들지 않고 Main의 상점에 상점 키(#633)를 연결한다.
        /// 설정 화면의 키 줄 수가 KeyBindingRules.Rebindable과 다를 때만 설정 화면도 새로 만든다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Shop Key To Main", priority = 15)]
        public static void ApplyShopKeyToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GameScreenBuilder.ApplyTitleSettingsButton(StartPanelPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shop = RequireComponentInScene<InGameShopController>(scene, "InGameShopController");
            GameScreenBuilder.ConnectShopKey(shop);
            var settings = RequireComponentInScene<SettingsView>(scene, "SettingsView");
            if (new SerializedObject(settings).FindProperty("keyRows").arraySize != KeyBindingRules.Rebindable.Length)
                BuildSettings(rebuild: true);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        private static void RemoveTitleShopFromMain()
        {
            var screens = UnityEngine.Object.FindFirstObjectByType<GameScreenController>(FindObjectsInactive.Include);
            if (screens == null) throw new InvalidOperationException("Main.unity에 GameScreenController가 없습니다.");
            var serialized = new SerializedObject(screens);
            var shopPanel = serialized.FindProperty("shopPanel").objectReferenceValue as UIPanel;
            if (shopPanel != null) UnityEngine.Object.DestroyImmediate(shopPanel.gameObject);
            SetSerialized(screens, "shopPanel", null);
            SetSerialized(screens, "openShopButton", null);
            SetSerialized(screens, "shopBackButton", null);
        }

        // 상점 패널은 Prefab을 새로 저장하고 Scene 인스턴스를 바꿔 끼운다. 여러 번 실행해도 하나만 남는다.
        private static void BuildInGameShop()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerStateController>();
            if (flow == null || hud == null || player == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·HUDController·Player가 먼저 있어야 합니다.");

            foreach (var old in UnityEngine.Object.FindObjectsByType<InGameShopController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            GameScreenBuilder.SaveInGameShopPrefab(InGameShopPanelPath);
            var canvas = hud.GetComponentInParent<Canvas>(true).rootCanvas;
            var shop = Instantiate(InGameShopPanelPath, canvas.transform);
            GameScreenBuilder.ConnectInGameShop(shop, FindButton(hud.gameObject, "ShopButton"), flow,
                UnityEngine.Object.FindFirstObjectByType<BossArrivalSequence>(), player.GetComponent<PossessionEffect>());
        }

        // 타이틀 SHOP이 남지 않았는지, 상점이 HUD 상점 버튼과 열기 금지 연출을 읽는지 확인한다.
        private static void ValidateInGameShop(UnityEngine.SceneManagement.Scene scene, GameScreenController screens, HUDController hud)
        {
            var screenFields = new SerializedObject(screens);
            foreach (var field in new[] { "shopPanel", "openShopButton", "shopBackButton" })
                if (screenFields.FindProperty(field).objectReferenceValue != null)
                    throw new InvalidOperationException($"GameScreenController.{field}가 남아 있습니다. 타이틀 SHOP은 폐기됐습니다(#413).");
            var startPanel = (UIPanel)screenFields.FindProperty("startPanel").objectReferenceValue;
            if (startPanel.GetComponentsInChildren<Button>(true).Any(button => button.name == "OpenShopButton"))
                throw new InvalidOperationException("시작 화면에 SHOP 버튼이 남아 있습니다. 'Apply In-Game Shop To Main'을 실행하세요.");

            var shop = RequireComponentInScene<InGameShopController>(scene, "InGameShopController");
            RequireSceneReferences(scene, shop, "gameFlow", "panel", "openButton", "closeButton", "bossArrival", "possessionEffect", "shopKey");
            RequireReferences(RequireComponentInScene<ShopKeyInput>(scene, "ShopKeyInput"), "shopAction");
            var quickBuy = RequireComponentInScene<QuickBuyShopView>(scene, "QuickBuyShopView");
            RequireSceneReferences(scene, quickBuy, "controller", "gameFlow", "inventory", "wallet", "flyout", "openHandle", "buyButton");
            var openButton = (Button)new SerializedObject(shop).FindProperty("openButton").objectReferenceValue;
            if (!openButton.transform.IsChildOf(hud.transform) || openButton.name != "ShopButton")
                throw new InvalidOperationException("상점이 HUD의 ShopButton(코인 표시 옆)을 열기 버튼으로 쓰지 않습니다.");
            if (openButton.navigation.mode != Navigation.Mode.None)
                throw new InvalidOperationException("상점 버튼은 마우스 전용이라 키보드 이동(Navigation)이 꺼져 있어야 합니다.");
        }

        /// <summary>
        /// 이미 있는 Main의 Player 인스턴스에 빙의 히트스톱만 덧붙인다(#348). 다시 생성하지 않아 패널 Prefab ID가 바뀌지 않는다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Possession Hit Stop To Main", priority = 5)]
        public static void ApplyPossessionHitStopToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildPossessionHitStop();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        /// <summary>
        /// 효과음 묶음 SoulSfxRig(#326)를 Main에 둔다. Main을 다시 생성하지 않는다.
        /// Scene에 SoulSfx가 있으면 SoulSfxBindings의 자동 생성이 건너뛰므로 Main은 이 배치본을 쓴다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Soul SFX Rig To Main", priority = 8)]
        public static void ApplySoulSfxRigToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildSoulSfxRig();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // Prefab 인스턴스 하나만 Scene 최상위에 둔다. 이미 있으면 그대로 두어 여러 번 실행해도 같다.
        // 효과음 컴포넌트는 Start에서 플레이어·보스·지갑을 직접 찾으므로 Scene에서 연결할 값은 없다.
        // 지우는 것은 이 도구가 관리하는 리그(Scene 최상위의 SoulSfxRig.prefab 인스턴스)의 중복뿐이다(#440 리뷰).
        // 그 밖의 위치에 붙은 SoulSfx는 다른 컴포넌트·자식과 함께 있을 수 있으므로 지우지 않고, 저장 전에 멈춘다.
        private static void BuildSoulSfxRig()
        {
            var prefab = LoadRequired<GameObject>(SoulSfxRigPath);
            if (prefab == null) throw new FileNotFoundException(SoulSfxRigPath);
            var all = UnityEngine.Object.FindObjectsByType<SoulSfx>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var managed = all.Where(sfx => IsManagedSoulSfxRig(sfx.gameObject, prefab)).OrderBy(sfx => sfx.transform.GetSiblingIndex()).ToList();
            var foreign = all.Where(sfx => !managed.Contains(sfx)).ToList();
            if (foreign.Count > 0)
                throw new InvalidOperationException("[MainScene] 관리 대상이 아닌 SoulSfx가 있어 저장하지 않고 멈춥니다. 직접 확인해 정리하세요: "
                    + string.Join(", ", foreign.Select(sfx => HierarchyPath(sfx.transform))));

            for (var index = 1; index < managed.Count; index++) UnityEngine.Object.DestroyImmediate(managed[index].gameObject);
            if (managed.Count > 0) return;
            var rig = Instantiate(SoulSfxRigPath, null);
            rig.name = "SoulSfxRig";
        }

        // Scene 최상위에 놓인 SoulSfxRig.prefab의 바깥쪽 인스턴스 루트만 이 도구가 관리하는 리그로 본다.
        private static bool IsManagedSoulSfxRig(GameObject candidate, GameObject prefab)
        {
            return candidate.transform.parent == null
                && PrefabUtility.IsOutermostPrefabInstanceRoot(candidate)
                && PrefabUtility.GetCorrespondingObjectFromSource(candidate) == prefab;
        }

        private static string HierarchyPath(Transform transform)
        {
            var path = transform.name;
            for (var parent = transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
            return path;
        }

        // Main에 효과음 묶음이 하나만 있고, 세 컴포넌트를 모두 가진 Prefab 인스턴스인지 확인한다.
        private static void ValidateSoulSfxRig(UnityEngine.SceneManagement.Scene scene)
        {
            var sfx = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SoulSfx>(true)).ToArray();
            if (sfx.Length != 1)
                throw new InvalidOperationException($"Main의 SoulSfx가 {sfx.Length}개입니다(1개여야 효과음이 겹치지 않습니다). 'Apply Soul SFX Rig To Main'을 실행하세요.");
            var rig = sfx[0].gameObject;
            if (PrefabUtility.GetCorrespondingObjectFromSource(rig) != AssetDatabase.LoadAssetAtPath<GameObject>(SoulSfxRigPath))
                throw new InvalidOperationException("Main의 SoulSfx가 SoulSfxRig.prefab 인스턴스가 아닙니다.");
            if (rig.GetComponent<SoulSfxBindings>() == null || rig.GetComponent<SoulAmbientSfx>() == null)
                throw new InvalidOperationException("SoulSfxRig에 SoulSfxBindings·SoulAmbientSfx가 없습니다.");
        }

        /// <summary>
        /// 빙의할 때마다 현재 HP를 회복하는 PossessionHeal(#450)만 Main의 Player 인스턴스에 덧붙인다. Main을 다시 생성하지 않는다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Possession Heal To Main", priority = 9)]
        public static void ApplyPossessionHealToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildPossessionHeal();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        /// <summary>
        /// 상점 메테오 실행기(#417)를 Main에 둔다. Main을 다시 생성하지 않는다.
        /// 구매·숫자키 슬롯(#414)이 병합되면 그쪽이 이 컴포넌트의 Cast()를 상품 효과로 등록한다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Shop Meteor To Main", priority = 10)]
        public static void ApplyShopMeteorToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopMeteor();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        /// <summary>
        /// 보스 상자(#421, B의 BossChestSpawner)와 상자 선택창(#461, D)을 Main에 둔다. Main을 다시 생성하지 않는다.
        /// 생성기를 미리 두면 B의 자동 생성(EnsureForScene)은 같은 director를 보고 새로 만들지 않는다.
        /// 상자를 열면 선택창이 뜨게 하는 연결(BossChest.SelectionRequested → Open)은 B가 맡는다(#463 리뷰 합의).
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Boss Chest To Main", priority = 11)]
        public static void ApplyBossChestToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildBossChest();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // 생성기는 BossDirector와 같은 오브젝트에, 선택창은 Main Canvas에 Prefab 인스턴스로 둔다.
        // 이미 있으면 그 컴포넌트에 다시 연결하므로 여러 번 실행해도 하나씩만 남는다. 엉뚱한 곳에 있거나 여러 개면 저장하지 않고 멈춘다.
        private static void BuildBossChest()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var director = UnityEngine.Object.FindFirstObjectByType<BossDirector>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            if (flow == null || director == null || hud == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·BossDirector·HUD가 먼저 있어야 합니다.");

            var spawners = UnityEngine.Object.FindObjectsByType<BossChestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (spawners.Any(spawner => spawner.gameObject != director.gameObject))
                throw new InvalidOperationException("[MainScene] BossDirector가 아닌 곳에 BossChestSpawner가 있어 저장하지 않고 멈춥니다. 직접 확인하세요: "
                    + string.Join(", ", spawners.Select(spawner => HierarchyPath(spawner.transform))));
            var chestSpawner = director.GetComponent<BossChestSpawner>();
            if (chestSpawner == null) chestSpawner = director.gameObject.AddComponent<BossChestSpawner>();
            SetSerialized(chestSpawner, "director", director);
            // 비우면 Resources에서 읽지만, 어떤 설정을 쓰는지 Scene에서 보이게 직접 연결한다.
            SetSerialized(chestSpawner, "settings", LoadRequired<BossChestSettings>(BossChestSettingsPath));

            var panels = UnityEngine.Object.FindObjectsByType<ChestSelectionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (panels.Length > 1)
                throw new InvalidOperationException("[MainScene] 상자 선택창이 여러 개라 저장하지 않고 멈춥니다. 직접 확인해 하나만 남기세요: "
                    + string.Join(", ", panels.Select(panel => HierarchyPath(panel.transform))));
            var chestSelection = panels.Length == 1 ? panels[0] : null;
            if (chestSelection == null)
            {
                var canvas = hud.GetComponentInParent<Canvas>(true).rootCanvas;
                chestSelection = Instantiate(ChestSelectionPanelPath, canvas.transform).GetComponent<ChestSelectionController>();
                if (chestSelection == null)
                    throw new InvalidOperationException("ChestSelectionPanel.prefab에 ChestSelectionController가 없습니다.");
                // 스킬 선택창 바로 뒤에 둔다(그리는 순서는 두 Prefab의 정렬 90이 정한다).
                var skill = UnityEngine.Object.FindFirstObjectByType<SkillSelectionController>(FindObjectsInactive.Include);
                if (skill != null && skill.transform.parent == chestSelection.transform.parent)
                    chestSelection.transform.SetSiblingIndex(skill.transform.GetSiblingIndex() + 1);
            }

            SetSerialized(chestSelection, "gameFlow", flow);
        }

        // 상자 생성기·선택창이 하나씩 있고 Main의 BossDirector·GameFlow를 가리키는지 확인한다(자동 생성에 기대지 않는다).
        private static void ValidateBossChest(UnityEngine.SceneManagement.Scene scene, BossDirector bossDirector)
        {
            var spawners = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<BossChestSpawner>(true)).ToArray();
            if (spawners.Length != 1)
                throw new InvalidOperationException($"BossChestSpawner가 {spawners.Length}개입니다(1개). 'Apply Boss Chest To Main'을 실행하세요.");
            RequireSceneReferences(scene, spawners[0], "director");
            RequireReferences(spawners[0], "settings");
            if (new SerializedObject(spawners[0]).FindProperty("director").objectReferenceValue != bossDirector)
                throw new InvalidOperationException("BossChestSpawner가 Main의 BossDirector를 가리키지 않습니다.");

            var panels = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<ChestSelectionController>(true)).ToArray();
            if (panels.Length != 1)
                throw new InvalidOperationException($"상자 선택창(ChestSelectionController)이 {panels.Length}개입니다(1개). 'Apply Boss Chest To Main'을 실행하세요.");
            RequireSceneReferences(scene, panels[0], "gameFlow", "panel", "confirmButton", "closeButton");
            if (panels[0].GetComponentInParent<Canvas>(true) == null)
                throw new InvalidOperationException("상자 선택창이 Canvas 아래에 있지 않습니다.");
        }

        /// <summary>
        /// 시작 화면 CREDITS를 SETTINGS로 바꾸고 설정 화면(#518)을 Main에 둔다. Main을 다시 생성하지 않는다.
        /// StartPanel.prefab은 그 자리에서 고치고, 설정 Prefab은 없을 때만 만든다(있으면 배치·연결만 해 여러 번 실행해도 같다).
        /// Main의 예전 CreditsPanel은 지운다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Settings To Main", priority = 13)]
        public static void ApplySettingsToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // Prefab을 먼저 고친 뒤 Scene을 열어, 인스턴스가 고친 Prefab을 읽게 한다.
            GameScreenBuilder.ApplyTitleSettingsButton(StartPanelPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildSettings(rebuild: false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        /// <summary>
        /// 설정 화면 배치(GameScreenBuilder.BuildSettingsPanel)를 바꾼 뒤 Prefab과 Main 인스턴스를 새로 만든다.
        /// Prefab 내부 ID가 바뀌므로 Main과 함께 커밋한다(Prefab GUID는 유지).
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Rebuild Settings Panel In Main", priority = 14)]
        public static void RebuildSettingsPanelInMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GameScreenBuilder.ApplyTitleSettingsButton(StartPanelPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildSettings(rebuild: true);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        private static void BuildSettings(bool rebuild)
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var screens = UnityEngine.Object.FindFirstObjectByType<GameScreenController>();
            if (flow == null || screens == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·GameScreenController가 먼저 있어야 합니다.");
            var screenFields = new SerializedObject(screens);
            var startPanel = ((Component)screenFields.FindProperty("startPanel").objectReferenceValue).gameObject;
            var pausePanel = ((Component)screenFields.FindProperty("pausePanel").objectReferenceValue).gameObject;
            var canvas = startPanel.GetComponentInParent<Canvas>(true).rootCanvas;

            // 예전 크레딧 화면(#322)은 설정 화면 BGM 분류로 옮겼다.
            foreach (var old in canvas.GetComponentsInChildren<Transform>(true).Where(t => t.name == "CreditsPanel").ToArray())
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            var views = UnityEngine.Object.FindObjectsByType<SettingsView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (views.Length > 1)
                throw new InvalidOperationException("[MainScene] 설정 화면이 여러 개라 저장하지 않고 멈춥니다: "
                    + string.Join(", ", views.Select(view => HierarchyPath(view.transform))));
            if (rebuild)
            {
                foreach (var old in views) UnityEngine.Object.DestroyImmediate(old.gameObject);
                views = Array.Empty<SettingsView>();
            }

            GameObject settings;
            if (rebuild) settings = RebuildPanel(SettingsPanelPath, canvas.transform, GameScreenBuilder.BuildSettingsPanel);
            else if (views.Length == 1) settings = views[0].gameObject;
            else if (AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPanelPath) != null) settings = Instantiate(SettingsPanelPath, canvas.transform);
            else settings = RebuildPanel(SettingsPanelPath, canvas.transform, GameScreenBuilder.BuildSettingsPanel);

            GameScreenBuilder.ConnectSettings(settings, startPanel, pausePanel, flow);
            EnablePauseSettings(screens);
        }

        // 설정 화면이 하나 있고, 시작 화면·일시정지의 SETTINGS 두 버튼으로 열리며, 예전 크레딧 화면이 남지 않았는지 확인한다.
        private static void ValidateSettings(UnityEngine.SceneManagement.Scene scene, GameScreenController screens)
        {
            var views = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SettingsView>(true)).ToArray();
            if (views.Length != 1)
                throw new InvalidOperationException($"설정 화면(SettingsView)이 {views.Length}개입니다(1개). 'Apply Settings To Main'을 실행하세요.");
            var view = views[0];
            RequireSceneReferences(scene, view, "gameFlow", "panel", "backButton", "bgmSlider", "sfxSlider", "creditsText",
                "resetKeysButton", "storyToggleButton");
            RequireReferences(view, "inputActions");
            var fields = new SerializedObject(view);
            var openers = fields.FindProperty("openButtons");
            var screenFields = new SerializedObject(screens);
            var start = ((Component)screenFields.FindProperty("startPanel").objectReferenceValue).gameObject;
            var pauseSettings = screenFields.FindProperty("pauseSettingsButton").objectReferenceValue;
            var titleSettings = FindButton(start, "SettingsButton");
            var hasTitle = false;
            var hasPause = false;
            for (var i = 0; i < openers.arraySize; i++)
            {
                var opener = openers.GetArrayElementAtIndex(i).objectReferenceValue;
                hasTitle |= opener == titleSettings;
                hasPause |= opener == pauseSettings;
            }

            if (!hasTitle || !hasPause)
                throw new InvalidOperationException("설정 화면이 시작 화면·일시정지의 SETTINGS 버튼에 연결되지 않았습니다.");
            if (fields.FindProperty("keyRows").arraySize != KeyBindingRules.Rebindable.Length)
                throw new InvalidOperationException("설정 화면 키 줄 수가 KeyBindingRules.Rebindable과 다릅니다.");
            if (!screenFields.FindProperty("settingsEnabled").boolValue)
                throw new InvalidOperationException("일시정지 SETTINGS 버튼이 꺼져 있습니다(settingsEnabled).");
            if (start.GetComponentsInChildren<Button>(true).Any(button => button.name == "CreditsButton"))
                throw new InvalidOperationException("시작 화면에 예전 CREDITS 버튼이 남아 있습니다.");
            if (scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Any(t => t.name == "CreditsPanel"))
                throw new InvalidOperationException("Main에 예전 크레딧 화면(CreditsPanel)이 남아 있습니다.");
        }

        // Scene 최상위 "ShopEffects" 오브젝트에 실행기와 새 런 정리 연결을 함께 둔다.
        // 정리 연결은 실행기가 켜질 때 자동으로도 붙지만, Scene에 미리 두어 Validate로 확인할 수 있게 한다.
        // 카메라는 비워 두면 Camera.main을 읽지만, Main 카메라를 직접 연결해 다른 카메라가 생겨도 범위가 바뀌지 않게 한다.
        // 실행기가 이미 있으면 그 오브젝트를 다시 쓰므로 여러 번 실행해도 하나만 남는다.
        private static void BuildShopMeteor()
        {
            var follow = UnityEngine.Object.FindFirstObjectByType<CameraFollow2D>();
            if (follow == null) throw new InvalidOperationException("Main.unity에 CameraFollow2D 카메라가 먼저 있어야 합니다.");

            var all = UnityEngine.Object.FindObjectsByType<SoulShift.ShopEffects.ShopMeteorEffect>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Length > 1)
                throw new InvalidOperationException("[MainScene] ShopMeteorEffect가 여러 개라 저장하지 않고 멈춥니다. 직접 확인해 하나만 남기세요: "
                    + string.Join(", ", all.Select(effect => HierarchyPath(effect.transform))));

            var meteor = all.Length == 1 ? all[0] : new GameObject("ShopEffects").AddComponent<SoulShift.ShopEffects.ShopMeteorEffect>();
            if (meteor.GetComponent<SoulShift.Integration.ShopEffectRunResetBinding>() == null)
                meteor.gameObject.AddComponent<SoulShift.Integration.ShopEffectRunResetBinding>();
            SetSerialized(meteor, "viewCamera", follow.GetComponent<Camera>());
        }

        // Main에 메테오 실행기가 하나 있고, 새 런 정리 연결과 Main 카메라가 붙어 있는지 확인한다.
        private static void ValidateShopMeteor(UnityEngine.SceneManagement.Scene scene, Camera mainCamera)
        {
            var meteors = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<SoulShift.ShopEffects.ShopMeteorEffect>(true)).ToArray();
            if (meteors.Length != 1)
                throw new InvalidOperationException($"Main의 ShopMeteorEffect가 {meteors.Length}개입니다(1개여야 합니다). 'Apply Shop Meteor To Main'을 실행하세요.");
            var meteor = meteors[0];
            if (meteor.GetComponent<SoulShift.Integration.ShopEffectRunResetBinding>() == null)
                throw new InvalidOperationException("ShopMeteorEffect에 ShopEffectRunResetBinding이 없어 새 판에 운석이 남을 수 있습니다.");
            RequireSceneReferences(scene, meteor, "viewCamera");
            var assigned = new SerializedObject(meteor).FindProperty("viewCamera").objectReferenceValue;
            if (assigned != mainCamera)
                throw new InvalidOperationException("ShopMeteorEffect.viewCamera가 Main 카메라가 아닙니다.");
        }

        /// <summary>
        /// 상점 얼리기 실행기(#418, B의 ShopFreezeEffect)를 메테오와 같은 Main의 "ShopEffects" 오브젝트에 둔다. Main을 다시 생성하지 않는다.
        /// 숫자키 슬롯 연결(#467)은 Scene에 있는 실행기를 먼저 쓴다. 새 판 정리는 EnemyStatusEffects 쪽이 하므로 따로 붙이지 않는다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Shop Freeze To Main", priority = 12)]
        public static void ApplyShopFreezeToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopFreeze();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // 메테오 실행기 오브젝트에 함께 둔다(상점 효과 실행기를 한곳에 모음). 카메라는 비우면 Camera.main을 읽지만,
        // 메테오와 같이 Main 카메라를 직접 연결해 다른 카메라가 생겨도 얼리는 범위가 바뀌지 않게 한다.
        // 이미 있으면 그 컴포넌트에 다시 연결하므로 여러 번 실행해도 하나만 남는다. 엉뚱한 곳에 있거나 여러 개면 저장하지 않고 멈춘다.
        private static void BuildShopFreeze()
        {
            var follow = UnityEngine.Object.FindFirstObjectByType<CameraFollow2D>();
            var meteor = UnityEngine.Object.FindFirstObjectByType<SoulShift.ShopEffects.ShopMeteorEffect>(FindObjectsInactive.Include);
            if (follow == null || meteor == null)
                throw new InvalidOperationException("Main.unity에 CameraFollow2D 카메라와 상점 메테오 실행기(ShopEffects)가 먼저 있어야 합니다.");

            var all = UnityEngine.Object.FindObjectsByType<SoulShift.ShopFreeze.ShopFreezeEffect>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Any(effect => effect.gameObject != meteor.gameObject))
                throw new InvalidOperationException("[MainScene] ShopEffects가 아닌 곳에 ShopFreezeEffect가 있어 저장하지 않고 멈춥니다. 직접 확인하세요: "
                    + string.Join(", ", all.Select(effect => HierarchyPath(effect.transform))));

            var freeze = meteor.GetComponent<SoulShift.ShopFreeze.ShopFreezeEffect>();
            if (freeze == null) freeze = meteor.gameObject.AddComponent<SoulShift.ShopFreeze.ShopFreezeEffect>();
            SetSerialized(freeze, "viewCamera", follow.GetComponent<Camera>());
        }

        // Main에 얼리기 실행기가 하나 있고, 메테오와 같은 오브젝트에 Main 카메라로 연결돼 있는지 확인한다.
        private static void ValidateShopFreeze(UnityEngine.SceneManagement.Scene scene, Camera mainCamera)
        {
            var freezes = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<SoulShift.ShopFreeze.ShopFreezeEffect>(true)).ToArray();
            if (freezes.Length != 1)
                throw new InvalidOperationException($"Main의 ShopFreezeEffect가 {freezes.Length}개입니다(1개). 'Apply Shop Freeze To Main'을 실행하세요.");
            if (freezes[0].GetComponent<SoulShift.ShopEffects.ShopMeteorEffect>() == null)
                throw new InvalidOperationException("ShopFreezeEffect가 상점 메테오 실행기(ShopEffects)와 같은 오브젝트에 있지 않습니다.");
            RequireSceneReferences(scene, freezes[0], "viewCamera");
            if (new SerializedObject(freezes[0]).FindProperty("viewCamera").objectReferenceValue != mainCamera)
                throw new InvalidOperationException("ShopFreezeEffect.viewCamera가 Main 카메라가 아닙니다.");
        }

        // 빙의 히트스톱과 같이 Player.prefab(A)은 고치지 않고 Scene 인스턴스에만 붙인다. 여러 번 실행해도 하나만 남는다.
        private static void BuildPossessionHeal()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var possession = UnityEngine.Object.FindFirstObjectByType<PossessionSystem>();
            if (flow == null || possession == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·PossessionSystem이 먼저 있어야 합니다.");

            var heal = possession.GetComponent<PossessionHeal>();
            if (heal == null) heal = possession.gameObject.AddComponent<PossessionHeal>();
            SetSerialized(heal, "gameFlow", flow);
            SetSerialized(heal, "possession", possession);
            SetSerialized(heal, "player", possession.GetComponent<PlayerStateController>());
        }

        // Player.prefab(A)은 고치지 않고 Scene의 Player 인스턴스에만 붙인다. 여러 번 실행해도 하나만 남는다.
        private static void BuildPossessionHitStop()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var possession = UnityEngine.Object.FindFirstObjectByType<PossessionSystem>();
            if (flow == null || possession == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·PossessionSystem이 먼저 있어야 합니다.");

            var hitStop = possession.GetComponent<PossessionHitStop>();
            if (hitStop == null) hitStop = possession.gameObject.AddComponent<PossessionHitStop>();
            SetSerialized(hitStop, "gameFlow", flow);
            SetSerialized(hitStop, "possession", possession);
        }

        /// <summary>
        /// 이미 있는 Main에 처치 수 집계기만 덧붙이고 HUD에 연결한다(#366). 다시 생성하지 않아 패널 Prefab ID가 바뀌지 않는다.
        /// </summary>
        /// <summary>
        /// HUD v2(#368)를 Main에 맞춘다. HUD·보스 체력바 Prefab에 v2 배치를 적용한 뒤(Tools > SoulShift > UI > Apply HUD Layout v2),
        /// Main의 보스 체력바 인스턴스에 남은 예전 루트 위치·크기 덮어쓰기를 되돌려 Prefab 값을 쓰게 한다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply HUD Layout v2 To Main", priority = 6)]
        public static void ApplyHudLayoutV2ToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            SoulShift.UI.EditorTools.HUDLayoutV2Builder.ApplyToPrefab();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var bossHud = UnityEngine.Object.FindFirstObjectByType<BossHealthHUD>(FindObjectsInactive.Include);
            if (bossHud == null) throw new InvalidOperationException("Main.unity에 BossHealthHUD가 없습니다. 'Apply Boss Presentation To Main'을 먼저 실행하세요.");
            // 루트 RectTransform의 위치·크기는 인스턴스에 늘 저장되는 기본 덮어쓰기라 되돌릴 수 없다. Prefab 값을 그대로 써 넣는다.
            var rect = (RectTransform)bossHud.transform;
            var source = (RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(BossHudPath).transform;
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;
            rect.sizeDelta = source.sizeDelta;
            EditorUtility.SetDirty(rect);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        /// <summary>
        /// 상점 구매·보유·숫자키 슬롯(#414)을 이미 있는 Main에 덧붙인다. 여러 번 실행해도 같은 결과다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Shop Inventory To Main", priority = 7)]
        public static void ApplyShopInventoryToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopInventory();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // 구매 상태는 코인 지갑과 같은 플레이어 오브젝트에 둔다. 새 판 초기화는 RunInventoryReset이 부르고,
        // 슬롯 표시는 HUD 하단 아이템 칸(Item_1~6)에 붙는다. 이미 있으면 연결만 다시 맞춘다.
        private static void BuildShopInventory()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var wallet = UnityEngine.Object.FindFirstObjectByType<SoulShift.Skills.CoinWallet>();
            var runReset = UnityEngine.Object.FindFirstObjectByType<RunInventoryReset>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HUDController>();
            if (flow == null || wallet == null || runReset == null || hud == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·CoinWallet·RunInventoryReset·HUDController가 먼저 있어야 합니다.");

            var owner = wallet.gameObject;
            var shop = owner.GetComponent<SoulShift.Skills.ShopInventory>();
            if (shop == null) shop = owner.AddComponent<SoulShift.Skills.ShopInventory>();
            SetSerialized(shop, "wallet", wallet);

            var input = owner.GetComponent<SoulShift.SkillsIntegration.ShopSlotInput>();
            if (input == null) input = owner.AddComponent<SoulShift.SkillsIntegration.ShopSlotInput>();
            SetSerialized(input, "gameFlow", flow);
            SetSerialized(input, "inventory", shop);

            SetSerialized(runReset, "shop", shop);
            ApplyShopProductIcons(shop);

            var slotsRoot = hud.transform.Find("BottomPanel/ItemSlots");
            if (slotsRoot == null)
            {
                // 판 이름이 달라져도 찾도록 이름으로 한 번 더 찾는다.
                foreach (var candidate in hud.GetComponentsInChildren<Transform>(true))
                {
                    if (candidate.name == "ItemSlots") { slotsRoot = candidate; break; }
                }
            }

            if (slotsRoot == null)
                throw new InvalidOperationException("HUD에 ItemSlots가 없습니다. 'Apply HUD Layout v2 To Main'을 먼저 실행하세요.");

            var slotsHud = hud.GetComponent<ShopItemSlotsHud>();
            if (slotsHud == null) slotsHud = hud.gameObject.AddComponent<ShopItemSlotsHud>();
            SetSerialized(slotsHud, "inventory", shop);
            SetSerialized(slotsHud, "slotsRoot", slotsRoot);
            ApplyEnvironmentSlotIcons(slotsHud);
            QuickBuyShopBuilder.ConnectScene();
        }

        // HUD v2(#433) 아이템 아이콘(14px)을 상품에 연결한다. 이미 연결된 값도 같은 에셋으로 다시 맞추고,
        // 에셋이 없으면 임시 색 칸으로 남긴다. 상품 목록이 비어 있으면(기본값 사용 중) 건드리지 않는다.
        private static readonly (string productId, string asset)[] ShopIconAssets =
        {
            (SoulShift.Skills.ShopProductIds.HealthPotion, "HealthPotion"),
            (SoulShift.Skills.ShopProductIds.Teleport, "Teleport"),
            (SoulShift.Skills.ShopProductIds.MaxHealthUp, "MaxHealth"),
            (SoulShift.Skills.ShopProductIds.Shield, "Shield"),
            (SoulShift.Skills.ShopProductIds.Meteor, "Meteor"),
            (SoulShift.Skills.ShopProductIds.Freeze, "Freeze"),
            (SoulShift.Skills.ShopProductIds.ResurrectionTicket, "RevivalTicket"),
        };

        private static void ApplyShopProductIcons(SoulShift.Skills.ShopInventory shop)
        {
            var serialized = new SerializedObject(shop);
            var products = serialized.FindProperty("products");
            if (products == null || products.arraySize == 0) return;

            for (var i = 0; i < products.arraySize; i++)
            {
                var element = products.GetArrayElementAtIndex(i);
                var id = element.FindPropertyRelative("id").stringValue;
                foreach (var (productId, asset) in ShopIconAssets)
                {
                    if (productId != id) continue;
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/UI/HUD_v2/SoulUI_ItemIcon_{asset}_v1.png");
                    if (sprite == null) Debug.LogWarning($"[MainScene] 상점 아이콘이 없어 임시 색 칸으로 남깁니다: {asset}");
                    else element.FindPropertyRelative("icon").objectReferenceValue = sprite;
                    break;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // 상점 구매·보유·숫자키 슬롯(#414) 연결 검사. 재적용(Apply)이나 병합 뒤 연결이 빠진 경우를 잡는다.
        // 아이템 칸 HUD의 추가 아이콘 표를 환경 공격 3종으로 채운다(전체를 다시 쓰므로 여러 번 실행해도 같다).
        private static void ApplyEnvironmentSlotIcons(ShopItemSlotsHud slotsHud)
        {
            var serialized = new SerializedObject(slotsHud);
            var list = serialized.FindProperty("extraIcons");
            list.arraySize = EnvironmentSlotIcons.Length;
            for (var i = 0; i < EnvironmentSlotIcons.Length; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("itemId").stringValue = EnvironmentSlotIcons[i].itemId;
                entry.FindPropertyRelative("icon").objectReferenceValue =
                    LoadRequired<Sprite>($"Assets/_Project/Art/UI/HUD_v2/SoulUI_ItemIcon_{EnvironmentSlotIcons[i].icon}_v1.png");
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ValidateShopInventory(UnityEngine.SceneManagement.Scene scene)
        {
            var shop = RequireComponentInScene<SoulShift.Skills.ShopInventory>(scene, "ShopInventory");
            RequireSceneReferences(scene, shop, "wallet");
            var input = RequireComponentInScene<SoulShift.SkillsIntegration.ShopSlotInput>(scene, "ShopSlotInput");
            RequireSceneReferences(scene, input, "gameFlow", "inventory");
            var slotsHud = RequireComponentInScene<ShopItemSlotsHud>(scene, "ShopItemSlotsHud");
            RequireSceneReferences(scene, slotsHud, "inventory", "slotsRoot");
            var extraIcons = new SerializedObject(slotsHud).FindProperty("extraIcons");
            foreach (var (itemId, _) in EnvironmentSlotIcons)
            {
                var found = false;
                for (var i = 0; i < extraIcons.arraySize; i++)
                {
                    var entry = extraIcons.GetArrayElementAtIndex(i);
                    found |= entry.FindPropertyRelative("itemId").stringValue == itemId
                        && entry.FindPropertyRelative("icon").objectReferenceValue != null;
                }

                if (!found)
                    throw new InvalidOperationException($"아이템 칸 HUD에 '{itemId}' 아이콘이 없습니다. 'Apply Shop Inventory To Main'을 실행하세요.");
            }
            var runReset = RequireComponentInScene<RunInventoryReset>(scene, "RunInventoryReset");
            RequireSceneReferences(scene, runReset, "shop");
        }

        [MenuItem("Tools/SoulShift/Main/Apply Run Stats To Main", priority = 4)]
        public static void ApplyRunStatsToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildRunStats();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // 집계기는 GameFlow와 같은 오브젝트에 둔다. 여러 번 실행해도 하나만 남고 연결만 다시 맞춘다.
        private static void BuildRunStats()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HUDController>();
            if (flow == null || hud == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·HUDController가 먼저 있어야 합니다.");

            var kills = flow.GetComponent<RunKillCounter>();
            if (kills == null) kills = flow.gameObject.AddComponent<RunKillCounter>();
            SetSerialized(kills, "gameFlow", flow);
            SetSerialized(hud, "killCounter", kills);
            // 게임 오버·클리어 결과 카드도 같은 집계기를 읽는다(숨겨진 패널 포함).
            foreach (var result in UnityEngine.Object.FindObjectsByType<ResultScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                SetSerialized(result, "killCounter", kills);
        }

        /// <summary>
        /// 다시 생성하면 패널 Prefab 내부 ID가 바뀌므로, 이미 있는 Main에는 분위기 구성만 덧붙인다.
        /// 여러 번 실행해도 같은 결과가 되도록 이전 구성을 지우고 만든다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Main/Apply Map Mood To Main", priority = 2)]
        public static void ApplyMapMoodToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[MainScene] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var follow = RequireComponentInScene<CameraFollow2D>(scene, "CameraFollow2D");
            var state = RequireComponentInScene<PlayerStateController>(scene, "PlayerStateController");
            BuildMapMood(follow.GetComponent<Camera>(), state.gameObject);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");

            ValidateMainScene();
        }

        // 빛은 Player 인스턴스의 자식으로 둔다. Player.prefab(A)을 고치지 않고 이동·재시작을 그대로 따라간다.
        private static void BuildMapMood(Camera camera, GameObject player)
        {
            AddPlayerLight(player.transform, PlayerLightName, new Color(0.95f, 1f, 0.9f), 0.86f, 1.5f, 8.5f);
            AddPlayerLight(player.transform, PlayerGlowName, new Color(0.35f, 1f, 0.95f), 0.45f, 0f, 2.4f);

            var existing = GameObject.Find(MoodVolumeName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var volume = new GameObject(MoodVolumeName).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LoadOrCreateMoodProfile();

            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        private static void AddPlayerLight(Transform player, string name, Color color, float intensity, float inner, float outer)
        {
            var existing = player.Find(name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject(name);
            go.transform.SetParent(player, false);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightInnerRadius = inner;
            light.pointLightOuterRadius = outer;

            // 스크립트로 추가한 조명은 적용 정렬 레이어가 비어 있을 수 있어 모든 레이어를 명시한다.
            var serialized = new SerializedObject(light);
            var layers = serialized.FindProperty("m_ApplyToSortingLayers");
            var all = SortingLayer.layers;
            layers.arraySize = all.Length;
            for (var i = 0; i < all.Length; i++) layers.GetArrayElementAtIndex(i).intValue = all[i].id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static VolumeProfile LoadOrCreateMoodProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MoodProfilePath);
            if (profile != null) return profile;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, MoodProfilePath);
            var color = profile.Add<ColorAdjustments>();
            color.contrast.Override(MoodContrast);
            color.saturation.Override(MoodSaturation);
            AssetDatabase.AddObjectToAsset(color, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void ValidateMapMood(UnityEngine.SceneManagement.Scene scene, Camera camera, PlayerStateController player)
        {
            var lightObject = player.transform.Find(PlayerLightName);
            var glowObject = player.transform.Find(PlayerGlowName);
            if (lightObject == null || lightObject.GetComponent<Light2D>() == null
                || glowObject == null || glowObject.GetComponent<Light2D>() == null)
                throw new InvalidOperationException("Player 인스턴스에 분위기 조명이 없습니다.");

            var volume = RequireComponentInScene<Volume>(scene, "Volume");
            if (!volume.isGlobal || volume.sharedProfile == null || !volume.sharedProfile.Has<ColorAdjustments>())
                throw new InvalidOperationException("맵 분위기 Volume의 프로필이나 ColorAdjustments가 없습니다.");
            if (!camera.GetUniversalAdditionalCameraData().renderPostProcessing)
                throw new InvalidOperationException("Main Camera의 Post Processing이 꺼져 있어 분위기 보정이 적용되지 않습니다.");
        }

        private static Camera CreateCamera(GameFlow flow, MapBounds bounds, Transform target, Vector2 start)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(start.x, start.y, -10f);
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 360f / 2f / TilePixels;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.08f, 0.06f);
            go.AddComponent<AudioListener>();

            var pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = TilePixels;
            pixelPerfect.refResolutionX = 640;
            pixelPerfect.refResolutionY = 360;

            var follow = go.AddComponent<CameraFollow2D>();
            SetSerialized(follow, "target", target);
            SetSerialized(follow, "bounds", bounds);
            SetSerialized(follow, "gameFlow", flow);
            return camera;
        }

        // 보스 정의 3개를 RunClock 번호 순서로 연결한다. 보스는 일반 적과 따로 BossDirector가 만든다(FR-B04).
        private static BossDirector BuildBossDirector(GameFlow flow, RunClock clock, MapBounds bounds, Transform player)
        {
            var bosses = new GameObject("Bosses");
            var director = new GameObject("BossDirector").AddComponent<BossDirector>();
            SetSerialized(director, "gameFlow", flow);
            SetSerialized(director, "runClock", clock);
            SetSerialized(director, "mapBounds", bounds);
            SetSerialized(director, "target", player);
            SetSerialized(director, "bossParent", bosses.transform);

            var serialized = new SerializedObject(director);
            var list = serialized.FindProperty("bosses");
            list.arraySize = BossAssets.Length;
            for (var i = 0; i < BossAssets.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue =
                    LoadRequired<BossDefinition>($"{BossRoot}/{BossAssets[i]}.asset");
            // 생성 위치가 장애물·맵 경계와 겹치지 않게 한다(SpawnDirector와 같은 레이어).
            serialized.FindProperty("blockingLayers").intValue = LayerMask.GetMask("Obstacle", "MapBoundary");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return director;
        }

        // 플레이어 자동 스킬 12종. PlayerAutomaticSkills.prefab 하나만 플레이어 아래에 두고(개별 Prefab과 함께 두면 중복 발동),
        // 루트 AutoSkillSetBinding에 같은 플레이어의 인벤토리·공급자와 적 레이어를 연결한다. 기본 레이어 0은 연결 전 오작동 방지용이다.
        private static void BuildAutomaticSkills(GameFlow flow, GameObject player, MapBounds bounds)
        {
            var source = player.AddComponent<SoulShift.SkillsIntegration.PlayerAutoSkillSource>();
            SetSerialized(source, "gameFlow", flow);
            SetSerialized(source, "mapBounds", bounds);

            var skills = Instantiate(AutomaticSkillsPath, player.transform);
            skills.name = "PlayerAutomaticSkills";
            var binding = skills.GetComponent<SoulShift.Skills.Automatic.AutoSkillSetBinding>();
            if (binding == null) throw new InvalidOperationException("PlayerAutomaticSkills.prefab에 AutoSkillSetBinding이 없습니다.");
            SetSerialized(binding, "inventory", player.GetComponent<SoulShift.Skills.SkillInventory>());
            SetSerialized(binding, "source", source);
            var serialized = new SerializedObject(binding);
            serialized.FindProperty("targetLayers").intValue = LayerMask.GetMask("Enemy");
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // C의 드롭 구성. DropSystemWithFeedback Variant(Item Prefab·획득 파티클·효과음 포함) 하나만 쓰고, 수집은 Scene에서 연결한다.
        // 자석 수치는 합의 전(TBD-12)이라 임시값이다. 물약은 동일 플레이어의 회복 수신기에 연결한다.
        private static SoulShift.Skills.DropSystem BuildDrops(GameFlow flow, GameObject player,
            SoulShift.Skills.CoinWallet wallet, Camera camera)
        {
            var source = player.AddComponent<SoulShift.SkillsIntegration.PlayerDropCollectionSource>();
            SetSerialized(source, "gameFlow", flow);

            var root = Instantiate(DropsPrefabPath, null);
            root.name = "Drops";
            var system = root.GetComponent<SoulShift.Skills.DropSystem>();
            if (system == null) throw new InvalidOperationException("DropSystemWithFeedback.prefab에 DropSystem이 없습니다.");
            var collector = root.AddComponent<SoulShift.Skills.DropCollector>();
            SetSerialized(collector, "drops", system);
            SetSerialized(collector, "wallet", wallet);
            var potionReceiver = player.GetComponent<PlayerPotionReceiver>();
            if (potionReceiver == null) throw new InvalidOperationException("Player.prefab에 PlayerPotionReceiver가 없습니다.");
            SetSerialized(collector, "potionReceiver", potionReceiver);
            SetSerialized(collector, "source", source);
            SetSerialized(collector, "sleepCamera", camera);
            var serialized = new SerializedObject(collector);
            serialized.FindProperty("magnetRadius").floatValue = MagnetRadius;
            serialized.FindProperty("magnetSpeed").floatValue = MagnetSpeed;
            serialized.FindProperty("pickupRadius").floatValue = PickupRadius;
            serialized.FindProperty("sleepMargin").floatValue = DropSleepMargin;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // 획득음은 정지(PAUSE) 동안 멈춘다. 믹서는 없어 TBD-12로 둔다.
            var gate = root.AddComponent<SfxPauseGate>();
            SetSerialized(gate, "gameFlow", flow);
            ApplyPickupVolume(root);
            return system;
        }

        // C의 Prefab 원본은 그대로 두고 Main 인스턴스에서만 획득음 볼륨을 UI 효과음과 같은 크기로 맞춘다.
        public static void ApplyPickupVolume(GameObject drops)
        {
            var source = drops.GetComponentInChildren<AudioSource>(true);
            if (source == null) throw new InvalidOperationException("Drops에 획득음 AudioSource가 없습니다.");
            var serialized = new SerializedObject(source);
            serialized.FindProperty("m_Volume").floatValue = PickupSfxVolume;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildUi(GameFlow flow, RunClock clock, PlayerStateController player, Camera camera,
            BossDirector bossDirector)
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            var canvas = CreateCanvas();
            // 시야 마스크는 월드만 덮어야 하므로 Canvas 첫 자식으로 둬 HUD·화면 패널보다 먼저(뒤에) 그린다.
            var vision = Instantiate(UiRoot + "/VisionMask.prefab", canvas.transform).GetComponent<CollapseVisionMask>();
            SetSerialized(vision, "gameFlow", flow);
            SetSerialized(vision, "player", player);
            SetSerialized(vision, "collapse", player.GetComponent<CollapseSystem>());
            SetSerialized(vision, "viewCamera", camera);
            var hud = Instantiate(UiRoot + "/HUD.prefab", canvas.transform);
            var hudController = hud.GetComponent<HUDController>();
            SetSerialized(hudController, "gameFlow", flow);
            SetSerialized(hudController, "player", player);
            SetSerialized(hudController, "runClock", clock);
            SetSerialized(hudController, "bossDirector", bossDirector);

            // 스킬 선택·교체 화면(FR-S01·S03·S04). 정렬 순서가 PAUSE 아래, HUD 위로 Prefab에 정해져 있다.
            var selectionPanel = Instantiate(SkillSelectionPanelPath, canvas.transform);
            var selectionController = selectionPanel.GetComponent<SkillSelectionController>();
            if (selectionController == null)
                throw new InvalidOperationException("SkillSelectionPanel.prefab에 SkillSelectionController가 없습니다.");
            SetSerialized(selectionController, "gameFlow", flow);
            SetSerialized(selectionController, "selection",
                player.GetComponent<SoulShift.SkillsIntegration.PlayerSkillSelectionBinding>());

            // 시작·게임 오버·클리어는 SoulUI 화면(#131) 생성 함수로 매번 다시 만들어 Prefab과 Scene을 함께 맞춘다.
            var startPanel = RebuildPanel(StartPanelPath, canvas.transform, GameScreenBuilder.BuildStartPanel);
            var pause = RebuildPanel(PausePanelPath, canvas.transform, GameScreenBuilder.BuildPausePanel);
            var gameOver = RebuildPanel(GameOverPanelPath, canvas.transform, GameScreenBuilder.BuildGameOverPanel);
            var clear = RebuildPanel(ClearPanelPath, canvas.transform, GameScreenBuilder.BuildClearPanel);
            // 설정(#518): 시작 화면·일시정지의 SETTINGS가 연다. BGM 출처(예전 CREDITS)도 여기 있다.
            var settings = RebuildPanel(SettingsPanelPath, canvas.transform, GameScreenBuilder.BuildSettingsPanel);
            GameScreenBuilder.ConnectSettings(settings, startPanel, pause, flow);
            var wallet = player.GetComponent<SoulShift.Skills.CoinWallet>();
            GameScreenBuilder.ConnectResult(gameOver, flow, clock, player, wallet);
            GameScreenBuilder.ConnectResult(clear, flow, clock, player, wallet);
            // 결과 카드의 '처치한 보스'는 BossDirector가 있어야 나타난다.
            SetSerialized(gameOver.GetComponent<ResultScreenView>(), "bossDirector", bossDirector);
            SetSerialized(clear.GetComponent<ResultScreenView>(), "bossDirector", bossDirector);

            var controller = new GameObject("GameScreenController").AddComponent<GameScreenController>();
            SetSerialized(controller, "gameFlow", flow);
            SetSerialized(controller, "startPanel", startPanel.GetComponent<UIPanel>());
            SetSerialized(controller, "pausePanel", pause.GetComponent<UIPanel>());
            SetSerialized(controller, "gameOverPanel", gameOver.GetComponent<UIPanel>());
            SetSerialized(controller, "clearPanel", clear.GetComponent<UIPanel>());
            SetSerialized(controller, "startGameButton", FindButton(startPanel, "StartGameButton"));
            SetSerialized(controller, "quitButton", FindButton(startPanel, "QuitButton"));
            SetSerialized(controller, "resumeButton", FindButton(pause, "ResumeButton"));
            SetSerialized(controller, "pauseSettingsButton", FindButton(pause, "SettingsButton"));
            SetSerialized(controller, "pauseTitleButton", FindButton(pause, "TitleButton"));
            SetSerialized(controller, "gameOverRestartButton", FindButton(gameOver, "RestartButton"));
            SetSerialized(controller, "gameOverTitleButton", FindButton(gameOver, "TitleButton"));
            SetSerialized(controller, "clearTitleButton", FindButton(clear, "TitleButton"));
            EnablePauseSettings(controller);
        }

        // 일시정지 SETTINGS 버튼을 누를 수 있게 한다(#518, 예전 TBD-12로 꺼 둠). 누르면 SettingsView가 설정 화면을 연다.
        private static void EnablePauseSettings(GameScreenController controller)
        {
            var so = new SerializedObject(controller);
            so.FindProperty("settingsEnabled").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Canvas CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static GameObject RebuildPanel(string path, Transform parent, Func<Transform, GameObject> build)
        {
            var panel = build(parent);
            EnsureFolder(Path.GetDirectoryName(path));
            // 반환값은 저장된 Prefab 에셋이다. 화면 컨트롤러는 Scene 인스턴스를 가리켜야 하므로 panel을 돌려준다.
            if (PrefabUtility.SaveAsPrefabAssetAndConnect(panel, path, InteractionMode.AutomatedAction) == null)
                throw new InvalidOperationException($"Prefab 저장에 실패했습니다: {path}");
            return panel;
        }

        private static GameObject Instantiate(string path, Transform parent)
        {
            var prefab = LoadRequired<GameObject>(path);
            if (prefab == null) throw new FileNotFoundException(path);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        }

        private static Button FindButton(GameObject panel, string name)
        {
            var button = panel.GetComponentsInChildren<Button>(true).FirstOrDefault(candidate => candidate.name == name);
            if (button == null) throw new InvalidOperationException($"{panel.name}에서 {name} 버튼을 찾지 못했습니다.");
            return button;
        }

        private static T LoadRequired<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) Debug.LogError($"[MainScene] 필요한 에셋이 없습니다: {path}");
            return asset;
        }

        private static T RequireComponentInScene<T>(UnityEngine.SceneManagement.Scene scene, string label)
            where T : Component
        {
            var component = scene.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<T>(true))
                .FirstOrDefault(found => found != null);
            if (component == null) throw new InvalidOperationException($"Main.unity에 {label} 연결이 없습니다.");
            return component;
        }

        private static void RequireReferences(UnityEngine.Object target, params string[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var field in fields)
            {
                var property = serialized.FindProperty(field);
                if (property == null || property.objectReferenceValue == null)
                    throw new InvalidOperationException($"{target.GetType().Name}.{field} 참조가 비었습니다.");
            }
        }

        /// <summary>
        /// null 검사에 더해, 참조가 Prefab 에셋이 아니라 이 Scene 안의 오브젝트인지 확인한다.
        /// 에셋을 가리키면 버튼 리스너·패널 전환이 실제 화면에 반영되지 않는다.
        /// </summary>
        private static void RequireSceneReferences(UnityEngine.SceneManagement.Scene scene,
            UnityEngine.Object target, params string[] fields)
        {
            RequireReferences(target, fields);
            var serialized = new SerializedObject(target);
            foreach (var field in fields)
            {
                var value = serialized.FindProperty(field).objectReferenceValue;
                var owner = value is Component component ? component.gameObject : value as GameObject;
                if (owner == null || EditorUtility.IsPersistent(value) || owner.scene != scene)
                    throw new InvalidOperationException(
                        $"{target.GetType().Name}.{field}가 Main.unity 안의 오브젝트가 아닙니다: {AssetDatabase.GetAssetPath(value)}");
            }
        }

        private static void SetFirstBuildScene()
        {
            var others = EditorBuildSettings.scenes
                .Where(scene => scene.path != ScenePath)
                .Select(scene => new EditorBuildSettingsScene(scene.path, false));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(others).ToArray();
        }
    }
}
