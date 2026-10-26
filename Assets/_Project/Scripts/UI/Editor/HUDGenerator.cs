using System.IO;
using System.Linq;
using SoulShift.Core;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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

        private const int PassiveSlotCount = 10; // FR-U02
        private const int FontSize = 10;
        private const float TestCollapseSeconds = 10f;
        private const float TestRunClockScale = 60f;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color BarBackColor = new Color(0.15f, 0.15f, 0.15f, 1f);
        private static readonly Color HpColor = new Color(0.85f, 0.2f, 0.2f, 1f);
        private static readonly Color CollapseColor = new Color(0.55f, 0.35f, 0.85f, 1f);
        private static readonly Color SoulColor = new Color(0.45f, 0.95f, 0.9f, 1f); // 플레이어 청록과 맞춘다.
        private static readonly Color PlaceholderColor = new Color(1f, 1f, 1f, 0.45f);

        private static Font font;
        private static Sprite white;

        // ---------------------------------------------------------------- 메뉴

        [MenuItem("Tools/SoulShift/UI/Create HUD Prefab and Test Scene", priority = 0)]
        public static void CreateHUD()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // 새 Scene을 먼저 열어, Prefab을 만드는 임시 오브젝트가 기존 Scene에 남지 않게 한다.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = LoadOrCreateWhiteSprite();

            CreateCamera();
            var gameFlow = CreateGameFlow();
            var player = CreateTestPlayer();
            var canvas = CreateCanvas();

            var hud = BuildHUD(canvas.transform);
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
            BuildKillCoin(root);
            BuildBottomCenter(root);

            return root.gameObject;
        }

        /// <summary>좌상단: 육체(초상화·이름·HP)와 영혼(남은 시간) 중 하나만 보인다.</summary>
        private static void BuildPlayerStatus(RectTransform root, HUDController controller)
        {
            var area = CreateImage("PlayerStatus", root, PanelColor);
            Place(area, new Vector2(0f, 1f), new Vector2(8f, -8f), new Vector2(150f, 40f));

            // 육체
            var body = CreateRect("BodyGroup", area);
            Stretch(body);

            var portrait = CreateImage("Portrait", body, Color.gray);
            Place(portrait, new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(32f, 32f));

            var bodyName = CreateText("BodyName", body, "육체", TextAnchor.UpperLeft, Color.white);
            Place(bodyName, new Vector2(0f, 1f), new Vector2(40f, -3f), new Vector2(106f, 14f));

            var hpBack = CreateImage("HpBar", body, BarBackColor);
            Place(hpBack, new Vector2(0f, 1f), new Vector2(40f, -19f), new Vector2(106f, 6f));
            var hpFill = CreateFill("Fill", hpBack, HpColor, 1f);

            var hpText = CreateText("HpText", body, "0 / 0", TextAnchor.UpperLeft, Color.white);
            Place(hpText, new Vector2(0f, 1f), new Vector2(40f, -26f), new Vector2(106f, 12f));

            // 영혼
            var soul = CreateRect("SoulGroup", area);
            Stretch(soul);

            var soulLabel = CreateText("SoulLabel", soul, "영혼", TextAnchor.UpperLeft, SoulColor);
            Place(soulLabel, new Vector2(0f, 1f), new Vector2(8f, -4f), new Vector2(134f, 14f));

            var soulTime = CreateText("SoulTime", soul, "1:00", TextAnchor.UpperLeft, Color.white);
            Place(soulTime, new Vector2(0f, 1f), new Vector2(8f, -20f), new Vector2(134f, 14f));

            SetSerialized(controller, "hudPanel", root.GetComponent<UIPanel>());
            SetSerialized(controller, "bodyGroup", body.gameObject);
            SetSerialized(controller, "portraitImage", portrait.GetComponent<Image>());
            SetSerialized(controller, "bodyNameText", bodyName.GetComponent<Text>());
            SetSerialized(controller, "hpFillImage", hpFill);
            SetSerialized(controller, "hpText", hpText.GetComponent<Text>());
            SetSerialized(controller, "placeholderPortrait", white);
            SetSerialized(controller, "soulGroup", soul.gameObject);
            SetSerialized(controller, "soulTimeText", soulTime.GetComponent<Text>());
        }

        /// <summary>상단 중앙: 진행 시간·다음 보스. RunClock은 Scene 오브젝트라 배치한 Scene에서 연결한다.</summary>
        private static void BuildRunTime(RectTransform root, HUDController controller)
        {
            var area = CreateImage("RunTime", root, PanelColor);
            Place(area, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(110f, 32f));

            var time = CreateText("PlayTime", area, "--:--", TextAnchor.UpperCenter, Color.white);
            Place(time, new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(106f, 14f));

            var boss = CreateText("NextBoss", area, "다음 보스 --:--", TextAnchor.UpperCenter, Color.white);
            Place(boss, new Vector2(0.5f, 1f), new Vector2(0f, -17f), new Vector2(106f, 14f));

            SetSerialized(controller, "playTimeText", time.GetComponent<Text>());
            SetSerialized(controller, "nextBossText", boss.GetComponent<Text>());
        }

        /// <summary>우상단: 처치 수·코인. 데이터 연결 전까지 자리만 둔다.</summary>
        private static void BuildKillCoin(RectTransform root)
        {
            var area = CreateImage("KillCoin", root, PanelColor);
            Place(area, new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(80f, 32f));

            var kills = CreateText("KillCount", area, "처치 -", TextAnchor.UpperLeft, PlaceholderColor);
            Place(kills, new Vector2(0f, 1f), new Vector2(6f, -3f), new Vector2(70f, 14f));

            var coins = CreateText("CoinCount", area, "코인 -", TextAnchor.UpperLeft, PlaceholderColor);
            Place(coins, new Vector2(0f, 1f), new Vector2(6f, -17f), new Vector2(70f, 14f));
        }

        /// <summary>하단 중앙: HP와 분리된 붕괴 게이지와 패시브 10슬롯(FR-U02). 연결 전까지 자리만 둔다.</summary>
        private static void BuildBottomCenter(RectTransform root)
        {
            const float slotSize = 20f;
            const float spacing = 4f;
            var width = PassiveSlotCount * slotSize + (PassiveSlotCount - 1) * spacing;

            var collapse = CreateImage("CollapseGauge", root, BarBackColor);
            Place(collapse, new Vector2(0.5f, 0f), new Vector2(0f, 8f + slotSize + 6f), new Vector2(width, 5f));
            CreateFill("Fill", collapse, CollapseColor, 0f);

            var slots = CreateRect("PassiveSlots", root);
            Place(slots, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(width, slotSize));
            var layout = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            for (var i = 0; i < PassiveSlotCount; i++)
            {
                var slot = CreateImage($"Slot_{i:00}", slots, PanelColor);
                slot.sizeDelta = new Vector2(slotSize, slotSize);

                var icon = CreateImage("Icon", slot, Color.white);
                Stretch(icon, 2f);
                icon.GetComponent<Image>().enabled = false; // 스킬이 들어오면 켠다.
            }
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

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform CreateImage(string name, Transform parent, Color color)
        {
            var rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = white;
            image.color = color;
            image.raycastTarget = false; // HUD는 클릭을 받지 않는다.
            return rect;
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

        private static RectTransform CreateText(string name, Transform parent, string value, TextAnchor alignment, Color color)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = FontSize;
            text.text = value;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return rect;
        }

        /// <summary>anchor 한 점 기준으로 배치한다. pivot도 같은 점에 둬서 offset이 화면 가장자리로부터의 거리가 된다.</summary>
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        private static void SetSerialized(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[HUD] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
