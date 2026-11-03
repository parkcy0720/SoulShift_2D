using System;
using System.IO;
using System.Linq;
using SoulShift.Bosses;
using SoulShift.Player;
using SoulShift.UI;
using SoulShift.UI.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
        private const string ShopPanelPath = UiRoot + "/ShopPanel.prefab";
        private const string GameOverPanelPath = UiRoot + "/GameOverPanel.prefab";
        private const string ClearPanelPath = UiRoot + "/ClearPanel.prefab";
        private const int TilePixels = 32;
        private const int FontSize = 16;
        private static readonly Vector2 ButtonSize = new Vector2(160f, 30f);
        private static readonly Color TitleBackground = new Color(0.08f, 0.08f, 0.12f, 1f);
        private static readonly Color ButtonColor = new Color(0.25f, 0.25f, 0.35f, 1f);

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
            LoadRequired<GameObject>(UiRoot + "/PausePanel.prefab");
            LoadRequired<GameObject>(UiRoot + "/VisionMask.prefab");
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

            var camera = CreateCamera(flow, bounds, player.transform, start);

            var enemies = new GameObject("Enemies");
            var director = new GameObject("SpawnDirector").AddComponent<SpawnDirector>();
            SetSerialized(director, "gameFlow", flow);
            SetSerialized(director, "runClock", clock);
            SetSerialized(director, "mapBounds", bounds);
            SetSerialized(director, "settings", spawnSettings);
            SetSerialized(director, "viewCamera", camera);
            SetSerialized(director, "enemyParent", enemies.transform);

            var bossDirector = BuildBossDirector(flow, clock, bounds, player.transform);
            SetSerialized(runReset, "drops", BuildDrops(flow, player, wallet));

            // 화면 흔들림(FR-W04)은 카메라 추적 위에 오프셋만 더한다. 연결 대상은 공개 이벤트뿐이다.
            var shake = camera.gameObject.AddComponent<CameraShake>();
            SetSerialized(shake, "gameFlow", flow);
            SetSerialized(shake, "follow", camera.GetComponent<CameraFollow2D>());
            SetSerialized(shake, "player", state);
            SetSerialized(shake, "bossDirector", bossDirector);

            BuildUi(flow, clock, state, camera, bossDirector);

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
            RequireComponentInScene<PixelPerfectCamera>(scene, "PixelPerfectCamera");
            var hud = RequireComponentInScene<HUDController>(scene, "HUDController");
            var vision = RequireComponentInScene<CollapseVisionMask>(scene, "CollapseVisionMask");
            var screens = RequireComponentInScene<GameScreenController>(scene, "GameScreenController");
            RequireComponentInScene<EventSystem>(scene, "EventSystem");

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

            RequireSceneReferences(scene, dropCollector, "drops", "wallet", "source");
            if (new SerializedObject(dropCollector).FindProperty("drops").objectReferenceValue != dropSystem)
                throw new InvalidOperationException("DropCollector가 Main의 DropSystem을 가리키지 않습니다.");
            RequireSceneReferences(scene, RequireComponentInScene<SoulShift.SkillsIntegration.PlayerDropCollectionSource>(
                scene, "PlayerDropCollectionSource"), "gameFlow");
            RequireSceneReferences(scene, follow, "target", "bounds", "gameFlow");
            RequireSceneReferences(scene, hud, "gameFlow", "player", "runClock", "bossDirector");
            RequireSceneReferences(scene, vision, "gameFlow", "player", "collapse", "viewCamera", "maskImage");
            if (vision.transform.GetSiblingIndex() != 0)
                throw new InvalidOperationException("VisionMask가 Canvas 첫 자식이 아니라 HUD·화면 패널을 덮습니다.");
            RequireSceneReferences(scene, screens, "gameFlow", "startPanel", "shopPanel", "pausePanel", "gameOverPanel",
                "clearPanel", "startGameButton", "openShopButton", "quitButton", "shopBackButton", "resumeButton",
                "pauseSettingsButton", "pauseTitleButton", "gameOverRestartButton", "gameOverTitleButton", "clearTitleButton");
            foreach (var result in scene.GetRootGameObjects())
            foreach (var view in result.GetComponentsInChildren<ResultScreenView>(true))
                RequireSceneReferences(scene, view, "gameFlow", "runClock", "player", "wallet", "bossDirector");

            var buildScenes = EditorBuildSettings.scenes;
            if (buildScenes.Length == 0 || !buildScenes[0].enabled || buildScenes[0].path != ScenePath)
                throw new InvalidOperationException("Main.unity가 Build Settings의 활성 첫 Scene이 아닙니다.");

            Debug.Log("[MainScene] 정적 연결 검사 통과");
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

        // C의 드롭 구성 요소를 배치한다. DropItem Prefab·DropSettings·자석 수치는 C 에셋/미정(TBD)이라 비워 두고,
        // 이 상태에서는 DropSystem이 드롭을 만들지 않고 DropCollector도 동작하지 않는다(Inspector에서 채우면 켜진다).
        private static SoulShift.Skills.DropSystem BuildDrops(GameFlow flow, GameObject player,
            SoulShift.Skills.CoinWallet wallet)
        {
            var source = player.AddComponent<SoulShift.SkillsIntegration.PlayerDropCollectionSource>();
            SetSerialized(source, "gameFlow", flow);

            var root = new GameObject("Drops");
            var system = root.AddComponent<SoulShift.Skills.DropSystem>();
            var collector = root.AddComponent<SoulShift.Skills.DropCollector>();
            SetSerialized(collector, "drops", system);
            SetSerialized(collector, "wallet", wallet);
            SetSerialized(collector, "source", source);
            return system;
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

            // 시작·게임 오버·클리어는 SoulUI 화면(#131) 생성 함수로 매번 다시 만들어 Prefab과 Scene을 함께 맞춘다.
            var startPanel = RebuildPanel(StartPanelPath, canvas.transform, GameScreenBuilder.BuildStartPanel);
            var shopPanel = RebuildPanel(ShopPanelPath, canvas.transform, BuildShopPanel);
            var pause = Instantiate(UiRoot + "/PausePanel.prefab", canvas.transform);
            var gameOver = RebuildPanel(GameOverPanelPath, canvas.transform, GameScreenBuilder.BuildGameOverPanel);
            var clear = RebuildPanel(ClearPanelPath, canvas.transform, GameScreenBuilder.BuildClearPanel);
            var wallet = player.GetComponent<SoulShift.Skills.CoinWallet>();
            GameScreenBuilder.ConnectResult(gameOver, flow, clock, player, wallet);
            GameScreenBuilder.ConnectResult(clear, flow, clock, player, wallet);
            // 결과 카드의 '처치한 보스'는 BossDirector가 있어야 나타난다.
            SetSerialized(gameOver.GetComponent<ResultScreenView>(), "bossDirector", bossDirector);
            SetSerialized(clear.GetComponent<ResultScreenView>(), "bossDirector", bossDirector);

            var controller = new GameObject("GameScreenController").AddComponent<GameScreenController>();
            SetSerialized(controller, "gameFlow", flow);
            SetSerialized(controller, "startPanel", startPanel.GetComponent<UIPanel>());
            SetSerialized(controller, "shopPanel", shopPanel.GetComponent<UIPanel>());
            SetSerialized(controller, "pausePanel", pause.GetComponent<UIPanel>());
            SetSerialized(controller, "gameOverPanel", gameOver.GetComponent<UIPanel>());
            SetSerialized(controller, "clearPanel", clear.GetComponent<UIPanel>());
            SetSerialized(controller, "startGameButton", FindButton(startPanel, "StartGameButton"));
            SetSerialized(controller, "openShopButton", FindButton(startPanel, "OpenShopButton"));
            SetSerialized(controller, "quitButton", FindButton(startPanel, "QuitButton"));
            SetSerialized(controller, "shopBackButton", FindButton(shopPanel, "ShopBackButton"));
            SetSerialized(controller, "resumeButton", FindButton(pause, "ResumeButton"));
            SetSerialized(controller, "pauseSettingsButton", FindButton(pause, "SettingsButton"));
            SetSerialized(controller, "pauseTitleButton", FindButton(pause, "TitleButton"));
            SetSerialized(controller, "gameOverRestartButton", FindButton(gameOver, "RestartButton"));
            SetSerialized(controller, "gameOverTitleButton", FindButton(gameOver, "TitleButton"));
            SetSerialized(controller, "clearTitleButton", FindButton(clear, "TitleButton"));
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

        private static GameObject BuildShopPanel(Transform parent)
        {
            var font = LoadDefaultFont();
            var root = CreateScreenPanel("ShopPanel", parent, TitleBackground, 90);
            var title = CreateText("Title", root, "SHOP", font, FontSize * 2, TextAnchor.MiddleCenter, Color.white);
            Place(title.rectTransform, Vector2.one * 0.5f, new Vector2(0f, 80f), new Vector2(300f, 40f));
            CreateCenterButton("ShopBackButton", root, "BACK", font, FontSize, ButtonSize, ButtonColor, -60f);
            return root.gameObject;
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
