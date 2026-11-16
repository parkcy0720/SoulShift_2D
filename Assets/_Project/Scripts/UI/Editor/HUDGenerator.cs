using System.IO;
using System.Linq;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > UI 메뉴로 HUD.prefab과 확인용 HUDTest Scene을 만든다.
    /// HUD.prefab은 Canvas 아래에 놓는 패널이다. GameFlow·플레이어는 Scene 오브젝트라 Prefab에는 비워 두고,
    /// 배치한 Scene에서 연결한다(테스트 Scene은 이 도구가 연결한다).
    /// 다시 실행하면 같은 경로의 결과물을 덮어쓴다.
    /// </summary>
    public static class HUDGenerator
    {
        private const string WhiteSpritePath = "Assets/_Project/Art/UI/UI_White.png";
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/HUD.prefab";
        private const string TestScenePath = "Assets/Scenes/Test/HUDTest.unity";
        private const string TestBodyPath = "Assets/Scenes/Test/Body__TestKnight.asset";
        private const string TestMarkerPath = "Assets/_Project/Art/Map/Test_SoulMarker.png";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string SoulUIRoot = SoulUIAssetValidation.ArtRoot;
        private const string BodyFramePath = SoulUIRoot + "/SoulUI_BodyStatusFrame_v1.png";
        private const string BossFramePath = SoulUIRoot + "/SoulUI_BossTimerFrame_v1.png";
        private const string CounterPath = SoulUIRoot + "/SoulUI_CounterBadges_v1.png";
        private const string CollapsePath = SoulUIRoot + "/SoulUI_CollapseGaugeStates_v1.png";
        private const string SlotFramePath = SkillSelectionAssetImporter.ArtRoot + "/SoulUI_ReplaceSlot_Normal_v1.png";

        private const int PassiveSlotCount = 10; // FR-U02
        private const float TestCollapseSeconds = 10f;
        private const float TestRunClockScale = 60f;

        private static readonly Color BarBackColor = new Color(0.15f, 0.15f, 0.15f, 1f);
        private static readonly Color HpColor = new Color(0.85f, 0.2f, 0.2f, 1f);
        private static readonly Color SoulColor = new Color(0.45f, 0.95f, 0.9f, 1f); // 플레이어 청록과 맞춘다.

        private static readonly Vector2 PortraitPosition = new Vector2(13f, -25f);
        private static readonly Vector2 PortraitSize = new Vector2(32f, 32f);
        private static readonly string[] PortraitBodyIds = { "knight", "mage", "assassin", "golem" };
        private static readonly string[] PortraitFiles = { "Knight", "Mage", "Assassin", "Golem" };

        private static Font smallFont;
        private static Font nameFont;
        private static Sprite white;

        // ---------------------------------------------------------------- 메뉴

        [MenuItem("Tools/SoulShift/UI/Create HUD Prefab and Test Scene", priority = 0)]
        public static void CreateHUD()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // 새 Scene을 먼저 열어, Prefab을 만드는 임시 오브젝트가 기존 Scene에 남지 않게 한다.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);
            white = LoadOrCreateWhiteSprite();

            CreateCamera();
            var gameFlow = CreateGameFlow();
            var player = CreateTestPlayer();
            var canvas = CreateCanvas();

            var hud = BuildHUD(canvas.transform);
            // v1 구조를 만든 뒤 v2 배치(#368)를 얹는다. 기존 Prefab에 적용하는 메뉴와 결과가 같다.
            HUDLayoutV2Builder.ApplyLayout(hud);
            EnsureFolder(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAssetAndConnect(hud, PrefabPath, InteractionMode.AutomatedAction);

            // Scene 오브젝트 참조는 Prefab에 저장되지 않으므로 저장 후 Scene 인스턴스에만 연결한다.
            var controller = hud.GetComponent<HUDController>();
            SetSerialized(controller, "gameFlow", gameFlow);
            SetSerialized(controller, "player", player);
            SetSerialized(controller, "runClock", gameFlow.GetComponent<RunClock>());

            EnsureFolder(Path.GetDirectoryName(TestScenePath));
            EditorSceneManager.SaveScene(scene, TestScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[HUD] 생성 완료: {PrefabPath}, {TestScenePath}. " +
                      "Play → 오른쪽 StartGame 버튼, B: 육체 전환, K: 피해, ESC: 일시정지로 확인한다.");
        }

        /// <summary>
        /// 이미 있는 HUD.prefab에 초상화(육체 문장)와 처치 수 글자 연결만 덧붙인다(#366).
        /// 다시 생성하지 않아 Prefab 내부 ID와 Main 배치가 그대로다. 여러 번 실행해도 결과가 같다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply HUD Portraits and Kill Counter (existing prefab)", priority = 1)]
        public static void ApplyPortraitsAndKillCounter()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[HUD] Play 중에는 적용할 수 없습니다.");
                return;
            }

            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var controller = root.GetComponent<HUDController>();
                var portrait = root.transform.Find("PlayerStatus/BodyGroup/Portrait");
                var killText = root.transform.Find("KillCounter/Value");
                if (controller == null || portrait == null || killText == null)
                    throw new System.InvalidOperationException("HUD.prefab 구조가 예상과 다릅니다(HUDController, Portrait, KillCounter/Value).");

                portrait.GetComponent<Image>().color = Color.white;
                Place((RectTransform)portrait, new Vector2(0f, 1f), PortraitPosition, PortraitSize);
                SetSerialized(controller, "placeholderPortrait", null);
                SetSerialized(controller, "killText", killText.GetComponent<Text>());
                WritePortraits(controller);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[HUD] 초상화·처치 수 연결 적용: {PrefabPath}");
        }

        private static void WritePortraits(HUDController controller)
        {
            var so = new SerializedObject(controller);
            var array = so.FindProperty("bodyPortraits");
            array.arraySize = PortraitBodyIds.Length;
            for (var index = 0; index < PortraitBodyIds.Length; index++)
            {
                var path = $"{SkillSelectionAssetImporter.ArtRoot}/SoulUI_BodyCrest_{PortraitFiles[index]}_v1.png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new FileNotFoundException($"육체 문장 이미지가 없습니다: {path}");
                var element = array.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("bodyId").stringValue = PortraitBodyIds[index];
                element.FindPropertyRelative("sprite").objectReferenceValue = sprite;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- HUD Prefab

        private static GameObject BuildHUD(Transform canvas)
        {
            var root = CreateRect("HUD", canvas);
            Stretch(root);
            root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.AddComponent<UIPanel>();
            var controller = root.gameObject.AddComponent<HUDController>();

            BuildPlayerStatus(root, controller);
            BuildRunTime(root, controller);
            BuildKillCoin(root, controller);
            BuildBottomCenter(root, controller);

            return root.gameObject;
        }

        /// <summary>
        /// 좌상단: 육체(초상화·이름·HP·붕괴)와 영혼(남은 시간) 중 하나만 보인다.
        /// 좌표는 프레임 이미지(320x160을 160x80으로 표시)의 칸 위치에 맞춘 값이다.
        /// 위 칸(x 55~147, y 36~45)은 HP·영혼 시간, 아래 칸(x 55~108, y 52~60)은 붕괴·영혼 시간 게이지.
        /// </summary>
        private static void BuildPlayerStatus(RectTransform root, HUDController controller)
        {
            var area = CreateImage("PlayerStatus", root, LoadSprite(BodyFramePath, "SoulUI_BodyStatusFrame_v1"), Color.white);
            Place(area, new Vector2(0f, 1f), new Vector2(6f, -4f), new Vector2(160f, 80f));

            // 육체. 초상화와 붕괴 링은 프레임 링 중심(29, 41)에 맞춘다.
            var body = CreateRect("BodyGroup", area);
            Stretch(body);

            // 육체 문장(32x32)을 1배로 그린다. 링 중심(29, 41)에 맞추면 왼쪽 위가 (13, 25)다.
            var portrait = CreateImage("Portrait", body, Color.white);
            Place(portrait, new Vector2(0f, 1f), PortraitPosition, PortraitSize);

            var bodyName = CreateText("BodyName", body, "육체", nameFont, NameFontSize, TextAnchor.LowerLeft, Color.white);
            Place(bodyName, new Vector2(0f, 1f), new Vector2(59f, -22f), new Vector2(88f, 12f));

            var hpBack = CreateImage("HpBar", body, BarBackColor);
            Place(hpBack, new Vector2(0f, 1f), new Vector2(57f, -37f), new Vector2(88f, 6f));
            var hpFill = CreateFill("Fill", hpBack, HpColor, 1f);

            var hpText = CreateText("HpText", body, "0 / 0", smallFont, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
            Place(hpText, new Vector2(0f, 1f), new Vector2(56f, -34f), new Vector2(90f, 12f));

            var collapseBack = CreateImage("CollapseBar", body, BarBackColor);
            Place(collapseBack, new Vector2(0f, 1f), new Vector2(57f, -53f), new Vector2(50f, 6f));
            var collapseFill = CreateFill("Fill", collapseBack, SoulColor, 1f);

            var collapseSprites = new[]
            {
                LoadSprite(CollapsePath, "Collapse_Normal"),
                LoadSprite(CollapsePath, "Collapse_Warning"),
                LoadSprite(CollapsePath, "Collapse_Danger")
            };
            var collapse = CreateImage("CollapseState", body, collapseSprites[0], Color.white);
            Place(collapse, new Vector2(0f, 1f), new Vector2(-1f, -11f), new Vector2(60f, 60f));

            // 영혼. 같은 두 칸에 남은 시간 글자와 게이지를 둔다.
            var soul = CreateRect("SoulGroup", area);
            Stretch(soul);

            var soulLabel = CreateText("SoulLabel", soul, "영혼", nameFont, NameFontSize, TextAnchor.LowerLeft, SoulColor);
            Place(soulLabel, new Vector2(0f, 1f), new Vector2(59f, -22f), new Vector2(88f, 12f));

            var soulTime = CreateText("SoulTime", soul, "1:00", smallFont, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
            Place(soulTime, new Vector2(0f, 1f), new Vector2(56f, -34f), new Vector2(90f, 12f));

            var soulBack = CreateImage("SoulTimeBar", soul, BarBackColor);
            Place(soulBack, new Vector2(0f, 1f), new Vector2(57f, -53f), new Vector2(50f, 6f));
            var soulFill = CreateFill("Fill", soulBack, SoulColor, 1f);

            SetSerialized(controller, "hudPanel", root.GetComponent<UIPanel>());
            SetSerialized(controller, "bodyGroup", body.gameObject);
            SetSerialized(controller, "portraitImage", portrait.GetComponent<Image>());
            SetSerialized(controller, "bodyNameText", bodyName.GetComponent<Text>());
            SetSerialized(controller, "hpFillImage", hpFill);
            SetSerialized(controller, "hpText", hpText.GetComponent<Text>());
            SetSerialized(controller, "placeholderPortrait", null);
            WritePortraits(controller);
            SetSerialized(controller, "soulGroup", soul.gameObject);
            SetSerialized(controller, "soulTimeText", soulTime.GetComponent<Text>());
            SetSerialized(controller, "soulFillImage", soulFill);
            SetSerialized(controller, "collapseFillImage", collapseFill);
            SetSerialized(controller, "collapseStateImage", collapse.GetComponent<Image>());
            SetObjectArray(controller, "collapseStateSprites", collapseSprites);
        }

        /// <summary>
        /// 상단 중앙: 진행 시간·다음 보스. RunClock은 Scene 오브젝트라 배치한 Scene에서 연결한다.
        /// 좌표는 프레임 이미지(360x120을 180x60으로 표시) 기준: 시간 칸 안쪽 x 29~88·y 20~31(왼쪽은 모래시계 장식),
        /// 아래 긴 칸 안쪽 y 36~42(7px라 7px 글자가 꽉 찬다. 위 장식선·아래 테두리에 걸치지 않게 맞춤), 보스 링 중심 x 116·139·163.
        /// </summary>
        private static void BuildRunTime(RectTransform root, HUDController controller)
        {
            var area = CreateImage("RunTime", root, LoadSprite(BossFramePath, "SoulUI_BossTimerFrame_v1"), Color.white);
            Place(area, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(180f, 60f));

            var time = CreateText("PlayTime", area, "--:--", smallFont, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
            Place(time, new Vector2(0f, 1f), new Vector2(30f, -18f), new Vector2(58f, 14f));

            var boss = CreateText("NextBoss", area, "다음 보스 --:--", smallFont, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
            Place(boss, new Vector2(0f, 1f), new Vector2(34f, -33f), new Vector2(109f, 12f));

            float[] ringCenters = { 116f, 139f, 163f };
            var bossStates = new Image[ringCenters.Length];
            for (var index = 0; index < bossStates.Length; index++)
            {
                var marker = CreateImage($"BossState_{index + 1}", area, white, new Color(0.2f, 0.25f, 0.32f, 0.75f));
                Place(marker, new Vector2(0f, 1f), new Vector2(ringCenters[index] - 2f, -21f), new Vector2(5f, 5f));
                bossStates[index] = marker.GetComponent<Image>();
            }

            SetSerialized(controller, "playTimeText", time.GetComponent<Text>());
            SetSerialized(controller, "nextBossText", boss.GetComponent<Text>());
            SetObjectArray(controller, "bossStateImages", bossStates);
        }

        /// <summary>
        /// 우상단: 처치 수·코인. 처치 수는 Scene의 RunKillCounter를 읽고, 없으면 "-"로 남는다.
        /// 좌표는 배지 이미지(192x64를 96x32로 표시)의 어두운 칸 기준: x 34~81, 처치 y 12~24, 코인 y 6~19.
        /// </summary>
        private static void BuildKillCoin(RectTransform root, HUDController controller)
        {
            var kills = CreateImage("KillCounter", root, LoadSprite(CounterPath, "KillBadge"), Color.white);
            Place(kills, new Vector2(1f, 1f), new Vector2(-6f, -4f), new Vector2(96f, 32f));
            var killText = CreateText("Value", kills, "-", smallFont, SmallFontSize, TextAnchor.MiddleRight, Color.white);
            Place(killText, new Vector2(0f, 1f), new Vector2(35f, -11f), new Vector2(44f, 14f));
            SetSerialized(controller, "killText", killText.GetComponent<Text>());

            var coins = CreateImage("CoinCounter", root, LoadSprite(CounterPath, "CoinBadge"), Color.white);
            Place(coins, new Vector2(1f, 1f), new Vector2(-6f, -36f), new Vector2(96f, 32f));
            var coinText = CreateText("Value", coins, "-", smallFont, SmallFontSize, TextAnchor.MiddleRight, Color.white);
            Place(coinText, new Vector2(0f, 1f), new Vector2(35f, -6f), new Vector2(44f, 14f));
            SetSerialized(controller, "coinText", coinText.GetComponent<Text>());
        }

        /// <summary>
        /// 하단 중앙: 패시브 10슬롯(FR-U02). 칸 틀은 스킬 교체 화면과 같은 SoulUI 슬롯(64x64를 32x32로 표시)이고,
        /// 아이콘은 틀 안쪽 24x24에 둔다. 빈 칸은 HUDController가 아이콘·레벨을 숨긴다.
        /// </summary>
        private static void BuildBottomCenter(RectTransform root, HUDController controller)
        {
            const float slotSize = 32f;
            const float spacing = 2f;
            var width = PassiveSlotCount * slotSize + (PassiveSlotCount - 1) * spacing;

            var slots = CreateRect("PassiveSlots", root);
            Place(slots, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(width, slotSize));
            var layout = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var frame = AssetDatabase.LoadAssetAtPath<Sprite>(SlotFramePath);
            if (frame == null)
            {
                throw new InvalidDataException($"[HUD] 슬롯 틀을 찾지 못했습니다: {SlotFramePath}");
            }

            var icons = new Image[PassiveSlotCount];
            var levels = new Text[PassiveSlotCount];
            for (var i = 0; i < PassiveSlotCount; i++)
            {
                var slot = CreateImage($"Slot_{i:00}", slots, frame, Color.white);
                slot.sizeDelta = new Vector2(slotSize, slotSize);

                var icon = CreateImage("Icon", slot, null, Color.white);
                Stretch(icon, 4f);
                var iconImage = icon.GetComponent<Image>();
                iconImage.enabled = false;
                icons[i] = iconImage;

                var level = CreateText("Level", slot, string.Empty, smallFont, SmallFontSize, TextAnchor.LowerRight, Color.white);
                Stretch(level, 3f);
                levels[i] = level.GetComponent<Text>();
            }

            SetObjectArray(controller, "skillIconImages", icons);
            SetObjectArray(controller, "skillLevelTexts", levels);
        }

        // ---------------------------------------------------------------- 확인용 Scene

        private static void CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 360f / 2f / 32f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.18f, 0.14f);
            go.AddComponent<AudioListener>();
        }

        private static GameFlow CreateGameFlow()
        {
            var go = new GameObject("GameFlow");
            var flow = go.AddComponent<GameFlow>();

            // 디버그 패널은 오른쪽에 두어 HUD 좌상단을 가리지 않게 한다.
            var panel = go.AddComponent<GameFlowDebugPanel>();
            var so = new SerializedObject(panel);
            so.FindProperty("gameFlow").objectReferenceValue = flow;
            so.FindProperty("area").rectValue = new Rect(10, 80, 240, 400);
            so.FindProperty("alignRight").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 5·10·15분 보스 시각을 15초 안에 확인하도록 테스트 Scene에서만 시간을 빠르게 돌린다.
            var clock = new SerializedObject(go.AddComponent<RunClock>());
            clock.FindProperty("gameFlow").objectReferenceValue = flow;
            clock.FindProperty("debugTimeScale").floatValue = TestRunClockScale;
            clock.ApplyModifiedPropertiesWithoutUndo();
            return flow;
        }

        /// <summary>A 담당의 플레이어 컴포넌트와 테스트 키를 그대로 붙여 쓰고 코드는 고치지 않는다.</summary>
        private static PlayerStateController CreateTestPlayer()
        {
            var go = new GameObject("TestPlayer (HUD 확인용)");

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TestMarkerPath);

            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.25f;

            var movement = go.AddComponent<PlayerMovement>();
            var move = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath)
                .OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && r.action.name == "Move"
                                     && r.action.actionMap != null && r.action.actionMap.name == "Player");
            if (move != null)
            {
                SetSerialized(movement, "moveAction", move);
            }

            var state = go.AddComponent<PlayerStateController>();

            // 육체 → 영혼 전환을 HUD에서 빨리 보도록 테스트 Scene에서만 붕괴 시간을 줄인다(기본 120초).
            var collapse = new SerializedObject(go.AddComponent<CollapseSystem>());
            collapse.FindProperty("durationSeconds").floatValue = TestCollapseSeconds;
            collapse.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<CoinWallet>();
            go.AddComponent<SkillInventory>();

            var keys = go.AddComponent<PlayerTestBodyKeys>();
            SetSerialized(keys, "player", state);
            var testBody = AssetDatabase.LoadAssetAtPath<BodyDefinition>(TestBodyPath);
            if (testBody != null)
            {
                SetSerialized(keys, "testBody", testBody);
            }
            else
            {
                Debug.LogWarning($"[HUD] 테스트 육체를 찾지 못했습니다: {TestBodyPath}. PlayerTestBodyKeys의 Test Body를 직접 연결하세요.");
            }

            return state;
        }

        /// <summary>640x360 기준 Canvas(NFR-02). TitleShopTest와 같은 설정이다.</summary>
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

        // ---------------------------------------------------------------- 도우미

        /// <summary>
        /// 막대·임시 초상화에 쓰는 흰색 4x4 이미지. Filled 이미지는 스프라이트가 있어야 fillAmount가 적용된다.
        /// </summary>
        private static Sprite LoadOrCreateWhiteSprite()
        {
            if (!File.Exists(WhiteSpritePath))
            {
                EnsureFolder(Path.GetDirectoryName(WhiteSpritePath));
                var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
                File.WriteAllBytes(WhiteSpritePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(WhiteSpritePath);
            }

            if (AssetImporter.GetAtPath(WhiteSpritePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
        }

        private static RectTransform CreateImage(string name, Transform parent, Color color)
        {
            return CreateImage(name, parent, white, color);
        }

        private static RectTransform CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false; // HUD는 클릭을 받지 않는다.
            return rect;
        }

        private static Sprite LoadSprite(string path, string name)
        {
            var sprite = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .FirstOrDefault(candidate => candidate.name == name);
            if (sprite == null)
            {
                throw new InvalidDataException($"[HUD] SoulUI 스프라이트를 찾지 못했습니다: {path}/{name}");
            }

            return sprite;
        }

        private static void SetObjectArray(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidDataException($"[HUD] {target.GetType().Name}.{field} 배열을 찾지 못했습니다.");
            }

            property.arraySize = values.Length;
            for (var index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>부모 막대를 꽉 채우는 Filled(가로) 이미지. 값은 fillAmount로 바꾼다.</summary>
        private static Image CreateFill(string name, Transform parent, Color color, float amount)
        {
            var rect = CreateImage(name, parent, color);
            Stretch(rect);
            var image = rect.GetComponent<Image>();
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = amount;
            return image;
        }

        // HUD 텍스트(1px 그림자). 배치에 쓰도록 RectTransform을 돌려준다.
        private static RectTransform CreateText(string name, Transform parent, string value, Font font, int fontSize,
            TextAnchor alignment, Color color)
        {
            return CreateShadowText(name, parent, value, font, fontSize, alignment, color).rectTransform;
        }
    }
}
