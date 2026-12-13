using System.IO;
using System.Linq;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// 시작·게임 오버·클리어(#131)·Pause·상점(#160) 화면의 공통 생성 함수. MainSceneBuilder(Main)와 ResultPanelGenerator(TitleShopTest)가 함께 쓴다.
    /// 배치는 에셋 미리보기(SoulUI_*Screen_Preview)를 640x360 기준으로 잰 값이고 모두 정수다.
    /// 버튼 이름(StartGameButton·OpenShopButton·QuitButton·RestartButton·TitleButton)은 GameScreenController 연결에 쓰므로 바꾸지 않는다.
    /// </summary>
    public static class GameScreenBuilder
    {
        private const string Art = GameScreenAssetImporter.ArtRoot;
        private const string Sfx = "Assets/_Project/Audio/UI/GameScreens";

        // 1배 원본 9-slice를 그대로 두께로 그린다: 스프라이트 PPU 32 / Canvas 기준 PPU 100 × 배수 = 1.
        private const float OneToOneSliceMultiplier = 100f / 32f;

        private static readonly Vector2 MenuButtonSize = new Vector2(176f, 30f);

        // Pause 화면(#369): HUD v2의 위(프로필·보스 체력판, y 85까지)와 아래(하단 판, y 286부터) 사이에 둔다.
        // 일시정지 중에도 HUD는 뒤에 보이게 두므로 로고·메뉴가 HUD를 덮지 않게 한다. 위에서부터의 거리(px).
        // 제목 v3(#694)은 72px라서 메뉴 판(160) 위에 딱 붙도록 4px 올렸다(88+72=160). HUD 아래(85)는 넘지 않는다.
        private const int PauseTitleY = 88;
        private const int PausePanelY = 160;
        private static readonly Vector2 PausePanelSize = new Vector2(240f, 120f);
        private static readonly int[] PauseButtonY = { 170, 205, 240 };

        // 시작 화면 버튼 세로 위치(위에서부터). SHOP을 뺀 뒤 CREDITS·QUIT를 한 칸씩 올렸고(#413), CREDITS 자리는 SETTINGS가 됐다(#518).
        public const int StartButtonY = 184;
        public const int SettingsButtonY = 224;
        public const int QuitButtonY = 264;
        private static readonly Vector2 LogoSize = new Vector2(336f, 112f); // 원본 2172x724와 같은 3:1
        private static readonly Vector2 ResultTitleSize = new Vector2(320f, 64f); // v2 원본 1배(정수 배율 유지). 지금은 SHOP만 쓴다.
        // PAUSE·GAME OVER·CLEAR 제목 v3(#694): 글자가 눌려 보여 세로로 키운 그림. 높이 72로 맞추고 폭은 그림 비율을 따른다.
        // 결과 화면 판(y 86) 위에 들어간다(12+72=84). 원본은 화면 크기의 3배 해상도라 로고처럼 부드럽게 줄여 그린다(밉맵·3선형 필터).
        private const float TitleV3Height = 72f;
        private const string PauseTitleSprite = "SoulUI_Title_Pause_v3";
        private static string ResultTitleSprite(string suffix) => $"SoulUI_Title_{suffix}_v3";

        // 게임 오버 멘트(#694, AD-Q69 A 확정 문구). 제목(12~84) 바로 아래에 두고, 결과 판은 그만큼 내려 버튼(248) 위에서 끝나게 한다.
        public const string GameOverLineText = "영혼이 어둠 속으로 끌려갔다...";
        // #765: 게임 오버 화면이 위로 쏠려(위 여백 12, 아래 42) 전체를 내리고 간격을 넓혔다.
        // 제목 24~96 → 멘트 102~116 → 결과 판 124~250(두 줄) → RESTART 258~288 → TITLE 296~326. 위 여백 24, 아래 34.
        private const int GameOverTitleY = 24;
        private const int GameOverLineY = 102;
        // #765 후속: 결과 판 안쪽 여백을 16→10으로 줄여 판이 12px 짧아진 만큼 두 버튼을 올린다.
        private const int GameOverRestartY = 246;
        private const int GameOverTitleButtonY = 284;
        private static readonly Vector2 GameOverLineSize = new Vector2(320f, 14f);
        private static readonly Color GameOverLineColor = new Color(0.86f, 0.72f, 0.78f, 1f);
        // 결과 판 위쪽(ResultScreenView.panelTop). 두 줄 카드일 때 124+126=250으로 RESTART(258) 위에서 끝난다. 클리어는 86 그대로다.
        private const int GameOverPanelTop = 124;
        private const int GameOverPanelPadding = 10;
        private static readonly Color GameOverLabel = new Color(1f, 0.55f, 0.55f, 1f);
        private static readonly Color ClearLabel = new Color(1f, 0.85f, 0.45f, 1f);

        private enum ResultKind { GameOver, Clear }

        private static readonly (ResultStat stat, string label, string icon)[] Stats =
        {
            (ResultStat.SurvivalTime, "생존 시간", "SoulUI_ResultIcon_SurvivalTime_v1"),
            (ResultStat.Kills, "처치", "SoulUI_ResultIcon_Kills_v1"),
            (ResultStat.Coins, "코인", "SoulUI_ResultIcon_Coins_v1"),
            (ResultStat.Bosses, "처치 보스", "SoulUI_ResultIcon_Bosses_v1"),
            (ResultStat.LastBody, "마지막 육체", "SoulUI_ResultIcon_LastBody_v1"),
        };

        private static readonly (string bodyId, string file)[] Bodies =
        {
            ("knight", "SoulUI_ResultBody_Knight_v2"),
            ("mage", "SoulUI_ResultBody_Mage_v2"),
            ("assassin", "SoulUI_ResultBody_Assassin_v2"),
            ("golem", "SoulUI_ResultBody_Golem_v2"),
        };

        private static Font smallFont;
        private static Font nameFont;
        private static Font menuFont;

        // ---------------------------------------------------------------- 시작 화면

        /// <summary>새벽 숲 배경 + 로고 + START·SETTINGS·QUIT. 정렬 90(HUD 위, PAUSE·결과 아래). 타이틀 SHOP은 폐기(#413), CREDITS는 설정 화면으로 옮김(#518).</summary>
        public static GameObject BuildStartPanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("StartPanel", parent, Color.white, 90);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_TitleBackground_v1");

            var logo = CreateImage("Logo", root, ArtSprite("SoulShift_Logo_2D"));
            logo.GetComponent<Image>().preserveAspect = true;
            PlaceTop(logo, 0, 40, LogoSize);

            var start = CreateMenuButton("StartGameButton", root, "START", StartButtonY);
            var settings = CreateMenuButton("SettingsButton", root, "SETTINGS", SettingsButtonY);
            var quit = CreateMenuButton("QuitButton", root, "QUIT", QuitButtonY);
            AddMenuCursor(root, (start, MenuSound.Confirm), (settings, MenuSound.Confirm), (quit, MenuSound.Cancel));
            return root.gameObject;
        }

        // ---------------------------------------------------------------- 설정 화면(#518)

        /// <summary>설정 화면 정렬 순서. 시작 화면(90)·일시정지(100) 위에 그린다.</summary>
        public const int SettingsSortingOrder = 110;
        public const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        /// <summary>왼쪽 분류 이름(순서 = SettingsView.Tab).</summary>
        public static readonly string[] SettingsTabs = { "BGM", "조작/키 설정", "스토리" };

        // 배치(화면 가운데 기준 x, 위에서부터 y, px). 왼쪽 분류 판 44~188, 오른쪽 내용 판 196~588, 세로 52~284.
        private const int CategoryX = -204, CategoryWidth = 144;
        private const int ContentX = 72, ContentWidth = 392;
        private const int SettingsPanelY = 52, SettingsPanelHeight = 232;
        private const int LabelX = -48, LabelWidth = 112;   // 줄 이름(오른쪽 판 왼쪽 여백 약 18)
        private const int KeyCapX = 64, KeyCapWidth = 72;   // 키캡·켜기/끄기 버튼
        private static readonly Color SettingsBackgroundTint = new Color(0.32f, 0.36f, 0.44f, 1f);
        private static readonly Color SettingsText = new Color(0.92f, 0.97f, 1f, 1f);
        private static readonly Color SettingsMuted = new Color(0.62f, 0.72f, 0.78f, 1f);
        private static readonly Color SettingsDivider = new Color(0.145f, 0.2f, 0.247f, 1f);

        /// <summary>
        /// 타이틀 배경 + SETTINGS + 왼쪽 분류 3개 + 오른쪽 내용(BGM·키·스토리) + BACK. 정렬 110.
        /// SettingsView와 화면 안 연결은 여기서 끝내고, Scene 연결(GameFlow·여는 버튼)은 ConnectSettings가 한다.
        /// </summary>
        public static GameObject BuildSettingsPanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("SettingsPanel", parent, SettingsBackgroundTint, SettingsSortingOrder);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_TitleBackground_v1");

            var title = CreateShadowText("Title", root, "SETTINGS", menuFont, MenuFontSize, TextAnchor.MiddleCenter, Color.white);
            PlaceTop(title.rectTransform, 0, 22, new Vector2(240f, 18f));

            var category = CreateSliced("CategoryPanel", root, ArtSprite("SoulUI_ResultPanel_Neutral_9Slice_v1"));
            PlaceTop(category, CategoryX, SettingsPanelY, new Vector2(CategoryWidth, SettingsPanelHeight));
            var content = CreateSliced("ContentPanel", root, ArtSprite("SoulUI_ResultPanel_Neutral_9Slice_v1"));
            PlaceTop(content, ContentX, SettingsPanelY, new Vector2(ContentWidth, SettingsPanelHeight));

            var tabs = new Button[SettingsTabs.Length];
            for (var i = 0; i < tabs.Length; i++)
                tabs[i] = CreateTabButton($"Tab_{i}", root, SettingsTabs[i], CategoryX, SettingsPanelY + 14 + i * 36, 120);

            var bgmPage = CreatePage("BgmPage", root);
            var bgmLabel = PageLabel("BgmLabel", bgmPage, "배경음", 72);
            var bgmSlider = CreateVolumeSlider("BgmSlider", bgmPage, 72);
            var bgmValue = ValueText("BgmValue", bgmPage, 72);
            PageLabel("SfxLabel", bgmPage, "효과음", 100);
            var sfxSlider = CreateVolumeSlider("SfxSlider", bgmPage, 100);
            var sfxValue = ValueText("SfxValue", bgmPage, 100);
            var divider = CreateImage("Divider", bgmPage, null);
            divider.GetComponent<Image>().color = SettingsDivider;
            PlaceTop(divider, ContentX, 126, new Vector2(ContentWidth - 32, 1f));
            var creditsTitle = CreateShadowText("CreditsTitle", bgmPage, "BGM 출처", nameFont, NameFontSize, TextAnchor.MiddleLeft, SettingsMuted);
            PlaceTop(creditsTitle.rectTransform, ContentX, 136, new Vector2(ContentWidth - 36, 12f));
            var credits = CreateShadowText("Credits", bgmPage, SoulShift.UI.BgmCredits.BuildText(), smallFont, SmallFontSize, TextAnchor.UpperLeft, SettingsText);
            credits.horizontalOverflow = HorizontalWrapMode.Wrap;
            credits.lineSpacing = 1.2f;
            PlaceTop(credits.rectTransform, ContentX, 154, new Vector2(ContentWidth - 36, 100f));
            _ = bgmLabel;

            var keysPage = CreatePage("KeysPage", root);
            var keyButtons = new Button[SoulShift.Core.KeyBindingRules.Rebindable.Length];
            var keyTexts = new Text[keyButtons.Length];
            for (var i = 0; i < keyButtons.Length; i++)
            {
                var y = 66 + i * 20; // 줄이 6개(이동 4·빙의·상점, #619)라 간격을 20으로 줄였다.
                PageLabel($"KeyLabel_{i}", keysPage, SoulShift.Core.KeyBindingRules.Rebindable[i].Label, y + 2);
                keyButtons[i] = CreateKeyCap($"KeyButton_{i}", keysPage, "-", KeyCapX, y, KeyCapWidth, false, out keyTexts[i]);
            }

            var fixedHeader = CreateShadowText("FixedHeader", keysPage, "고정된 키 (바꿀 수 없음)", smallFont, SmallFontSize, TextAnchor.MiddleLeft, SettingsMuted);
            PlaceTop(fixedHeader.rectTransform, ContentX, 186, new Vector2(ContentWidth - 36, 10f));
            var fixedRows = SoulShift.Core.KeyBindingRules.Fixed;
            for (var i = 0; i < fixedRows.Length; i++)
            {
                var y = 200 + i * 17;
                var label = PageLabel($"FixedLabel_{i}", keysPage, fixedRows[i].label, y + 2);
                label.color = SettingsMuted;
                CreateKeyCap($"FixedKey_{i}", keysPage, fixedRows[i].keys, KeyCapX, y, KeyCapWidth, true, out _);
            }

            var reset = CreateKeyCap("ResetKeysButton", keysPage, "기본값", 214, 66, KeyCapWidth, false, out _);
            var keyHint = CreateShadowText("KeyHint", keysPage, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleLeft, SettingsMuted);
            keyHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceTop(keyHint.rectTransform, ContentX, 252, new Vector2(ContentWidth - 36, 24f));

            var storyPage = CreatePage("StoryPage", root);
            PageLabel("StoryLabel", storyPage, "도입·엔딩 스토리", 74);
            var storyToggle = CreateKeyCap("StoryToggleButton", storyPage, "켜짐", KeyCapX, 72, KeyCapWidth, false, out var storyText);
            var storyNote = CreateShadowText("StoryNote", storyPage,
                "도입·엔딩 스토리 연출은 추가될 예정입니다.\n끄면 스토리를 건너뛰고 바로 시작합니다.",
                smallFont, SmallFontSize, TextAnchor.UpperLeft, SettingsMuted);
            storyNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            storyNote.lineSpacing = 1.2f;
            PlaceTop(storyNote.rectTransform, ContentX, 100, new Vector2(ContentWidth - 36, 40f));

            keysPage.gameObject.SetActive(false);
            storyPage.gameObject.SetActive(false);

            var back = CreateMenuButton("SettingsBackButton", root, "BACK", 296);

            var view = root.gameObject.AddComponent<SoulShift.UI.SettingsView>();
            var so = new SerializedObject(view);
            so.FindProperty("panel").objectReferenceValue = root.GetComponent<UIPanel>();
            so.FindProperty("backButton").objectReferenceValue = back;
            SetArray(so.FindProperty("tabButtons"), tabs);
            SetArray(so.FindProperty("pages"), new Object[] { bgmPage.gameObject, keysPage.gameObject, storyPage.gameObject });
            so.FindProperty("tabNormal").objectReferenceValue = ArtSprite("SoulUI_MenuButton_Normal_9Slice_v1");
            so.FindProperty("tabActive").objectReferenceValue = ArtSprite("SoulUI_MenuButton_Selected_9Slice_v1");
            so.FindProperty("bgmSlider").objectReferenceValue = bgmSlider;
            so.FindProperty("bgmValueText").objectReferenceValue = bgmValue;
            so.FindProperty("sfxSlider").objectReferenceValue = sfxSlider;
            so.FindProperty("sfxValueText").objectReferenceValue = sfxValue;
            so.FindProperty("creditsText").objectReferenceValue = credits;
            so.FindProperty("inputActions").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(InputActionsPath);
            var rows = so.FindProperty("keyRows");
            rows.arraySize = keyButtons.Length;
            for (var i = 0; i < keyButtons.Length; i++)
            {
                rows.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue = keyButtons[i];
                rows.GetArrayElementAtIndex(i).FindPropertyRelative("keyText").objectReferenceValue = keyTexts[i];
            }

            so.FindProperty("resetKeysButton").objectReferenceValue = reset;
            so.FindProperty("keyHintText").objectReferenceValue = keyHint;
            so.FindProperty("keyCapListening").objectReferenceValue = ArtSprite("SoulUI_Settings_KeyCap_Pressed_9Slice_v1");
            so.FindProperty("storyToggleButton").objectReferenceValue = storyToggle;
            so.FindProperty("storyToggleText").objectReferenceValue = storyText;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root.gameObject;
        }

        /// <summary>설정 화면을 게임 흐름과 여는 버튼(시작 화면·일시정지의 SettingsButton)에 연결한다.</summary>
        public static void ConnectSettings(GameObject settings, GameObject startPanel, GameObject pausePanel, GameFlow flow)
        {
            var view = settings.GetComponent<SoulShift.UI.SettingsView>();
            if (view == null) throw new System.InvalidOperationException("SettingsPanel에 SettingsView가 없습니다.");
            var so = new SerializedObject(view);
            so.FindProperty("gameFlow").objectReferenceValue = flow;
            SetArray(so.FindProperty("openButtons"), new Object[]
            {
                FindChildButton(startPanel, "SettingsButton"), FindChildButton(pausePanel, "SettingsButton")
            });
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 이미 있는 StartPanel.prefab의 CREDITS 버튼을 그 자리에서 SETTINGS로 바꾼다(#518). 다시 만들지 않아
        /// 다른 버튼의 내부 ID와 메뉴 커서 연결이 유지된다. 여러 번 실행해도 같다.
        /// </summary>
        public static void ApplyTitleSettingsButton(string prefabPath)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                var root = scope.prefabContentsRoot.transform;
                var button = root.Find("SettingsButton") ?? root.Find("CreditsButton");
                if (button == null) throw new System.InvalidOperationException($"{prefabPath}에 CREDITS·SETTINGS 버튼이 없습니다.");
                button.name = "SettingsButton";
                var label = button.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "SETTINGS";
                MoveTop(root, "SettingsButton", SettingsButtonY);
            }
        }

        private static RectTransform CreatePage(string name, Transform root)
        {
            var page = CreateRect(name, root);
            Stretch(page);
            return page;
        }

        private static Text PageLabel(string name, Transform page, string text, int y)
        {
            var label = CreateShadowText(name, page, text, nameFont, NameFontSize, TextAnchor.MiddleLeft, SettingsText);
            PlaceTop(label.rectTransform, LabelX, y, new Vector2(LabelWidth, 12f));
            return label;
        }

        private static Text ValueText(string name, Transform page, int y)
        {
            var value = CreateShadowText(name, page, "100%", nameFont, NameFontSize, TextAnchor.MiddleRight, SettingsText);
            PlaceTop(value.rectTransform, 232, y, new Vector2(40f, 12f));
            return value;
        }

        /// <summary>왼쪽 분류 버튼(메뉴 버튼 그림, 폭 width·높이 26). 고른 분류는 SettingsView가 '선택' 그림으로 바꾼다.</summary>
        private static Button CreateTabButton(string name, Transform parent, string label, int x, int y, int width)
        {
            var rect = CreateSliced(name, parent, ArtSprite("SoulUI_MenuButton_Normal_9Slice_v1"));
            PlaceTop(rect, x, y, new Vector2(width, 26f));
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var selected = ArtSprite("SoulUI_MenuButton_Selected_9Slice_v1");
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = selected,
                selectedSprite = selected,
                pressedSprite = ArtSprite("SoulUI_MenuButton_Pressed_9Slice_v1"),
            };
            rect.gameObject.AddComponent<SelectOnHover>();
            var text = CreateShadowText("Label", rect, label, nameFont, NameFontSize, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        /// <summary>키캡(높이 16). fixedKey면 바꿀 수 없는 키라 회색 그림이고 버튼이 아니다(null을 돌려준다).</summary>
        private static Button CreateKeyCap(string name, Transform parent, string label, int x, int y, int width, bool fixedKey, out Text text)
        {
            var rect = CreateSliced(name, parent, ArtSprite(fixedKey ? "SoulUI_Settings_KeyCap_Fixed_9Slice_v1" : "SoulUI_Settings_KeyCap_Normal_9Slice_v1"));
            PlaceTop(rect, x, y, new Vector2(width, 16f));
            text = CreateShadowText("Key", rect, label, nameFont, NameFontSize, TextAnchor.MiddleCenter, fixedKey ? SettingsMuted : Color.white);
            Stretch(text.rectTransform);
            if (fixedKey) return null;

            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var selected = ArtSprite("SoulUI_Settings_KeyCap_Selected_9Slice_v1");
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = selected,
                selectedSprite = selected,
                pressedSprite = ArtSprite("SoulUI_Settings_KeyCap_Pressed_9Slice_v1"),
            };
            rect.gameObject.AddComponent<SelectOnHover>();
            return button;
        }

        /// <summary>소리 크기 슬라이더(폭 220·높이 12, 0~1). 바·채움·손잡이 그림은 #518 설정 에셋.</summary>
        private static Slider CreateVolumeSlider(string name, Transform page, int y)
        {
            var rect = CreateRect(name, page);
            PlaceTop(rect, 84, y, new Vector2(220f, 12f));

            var track = CreateSliced("Track", rect, ArtSprite("SoulUI_Settings_SliderTrack_9Slice_v1"));
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(0.5f, 0.5f);
            track.anchoredPosition = Vector2.zero;
            track.sizeDelta = new Vector2(0f, 8f);
            track.GetComponent<Image>().raycastTarget = true;

            var fillArea = CreateRect("FillArea", rect);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.anchoredPosition = Vector2.zero;
            fillArea.sizeDelta = new Vector2(-4f, 4f);
            var fill = CreateSliced("Fill", fillArea, ArtSprite("SoulUI_Settings_SliderFill_9Slice_v1"));
            fill.sizeDelta = Vector2.zero;

            var handleArea = CreateRect("HandleArea", rect);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.anchoredPosition = Vector2.zero;
            handleArea.sizeDelta = new Vector2(-8f, 0f);
            var handle = CreateImage("Handle", handleArea, ArtSprite("SoulUI_Settings_SliderHandle_v1"));
            handle.sizeDelta = new Vector2(8f, 12f);
            var handleImage = handle.GetComponent<Image>();
            handleImage.raycastTarget = true;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.value = 1f;
            rect.gameObject.AddComponent<SelectOnHover>();
            return slider;
        }

        private static Button FindChildButton(GameObject root, string name)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                if (button.name == name) return button;
            throw new System.InvalidOperationException($"{root.name}에서 {name} 버튼을 찾지 못했습니다.");
        }

        // ---------------------------------------------------------------- Pause·상점 화면(#160)

        /// <summary>반투명 덮개(뒤의 게임·HUD가 비침) + PAUSE + 중립 패널 + RESUME·SETTINGS·TITLE. 정렬 100.</summary>
        public static GameObject BuildPausePanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("PausePanel", parent, Color.white, 100);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_ScreenDim_Pause_v1");

            var titleSprite = ArtSprite(PauseTitleSprite);
            var title = CreateImage("Title", root, titleSprite);
            PlaceTop(title, 0, PauseTitleY, TitleV3Size(titleSprite));

            var panel = CreateSliced("MenuPanel", root, ArtSprite("SoulUI_ResultPanel_Neutral_9Slice_v1"));
            PlaceTop(panel, 0, PausePanelY, PausePanelSize);

            var resume = CreateMenuButton("ResumeButton", root, "RESUME", PauseButtonY[0]);
            var settings = CreateMenuButton("SettingsButton", root, "SETTINGS", PauseButtonY[1]);
            var titleButton = CreateMenuButton("TitleButton", root, "TITLE", PauseButtonY[2]);
            // 설정 사용 여부는 GameScreenController가 정한다(TBD-12). 비활성이면 Disabled 그림이 나온다.
            AddMenuCursor(root, (resume, MenuSound.Confirm), (settings, MenuSound.Confirm), (titleButton, MenuSound.Cancel));
            return root.gameObject;
        }

        /// <summary>
        /// 이미 있는 PausePanel Prefab을 #369 배치로 그 자리에서 고친다. 다시 만들지 않아
        /// Main·TitleShopTest·B의 Test_Boss·BossArrivalTest가 가리키는 버튼의 내부 ID가 유지된다. 여러 번 실행해도 같다.
        /// (크레딧 화면은 설정 화면으로 옮겨 없앴다, #518.)
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply Pause Layout (existing prefab)", priority = 6)]
        public static void ApplyPauseLayout()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(UiPrefabRoot + "/PausePanel.prefab"))
            {
                var root = scope.prefabContentsRoot.transform;
                PlaceTop(Child(root, "Title"), 0, PauseTitleY, TitleV3Size(ArtSprite(PauseTitleSprite)));
                PlaceTop(Child(root, "MenuPanel"), 0, PausePanelY, PausePanelSize);
                PlaceTop(Child(root, "ResumeButton"), 0, PauseButtonY[0], MenuButtonSize);
                PlaceTop(Child(root, "SettingsButton"), 0, PauseButtonY[1], MenuButtonSize);
                PlaceTop(Child(root, "TitleButton"), 0, PauseButtonY[2], MenuButtonSize);
            }

            AssetDatabase.SaveAssets();
        }

        private const string UiPrefabRoot = "Assets/_Project/Prefabs/UI";

        /// <summary>
        /// 이미 있는 PausePanel·GameOverPanel·ClearPanel Prefab의 제목만 v3 그림(#694)으로 바꾸고 크기·위치를 맞춘다.
        /// 다시 만들지 않아 Scene이 가리키는 내부 ID가 유지된다. 여러 번 실행해도 같다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply Title Art v3 + GameOver Line (existing prefabs)", priority = 7)]
        public static void ApplyTitleArtV3()
        {
            LoadFonts();
            // 가져오기 규칙(GameScreenAssetImporter)의 고해상도 설정(밉맵·Trilinear)이 확실히 적용되게 다시 가져온다.
            foreach (var sprite in new[] { PauseTitleSprite, ResultTitleSprite("GameOver"), ResultTitleSprite("Clear") })
                AssetDatabase.ImportAsset($"{Art}/{sprite}.png", ImportAssetOptions.ForceUpdate);
            ApplyTitle("PausePanel", PauseTitleSprite, PauseTitleY);
            ApplyTitle("GameOverPanel", ResultTitleSprite("GameOver"), GameOverTitleY);
            using (var scope = new PrefabUtility.EditPrefabContentsScope($"{UiPrefabRoot}/GameOverPanel.prefab"))
                EnsureGameOverLine(scope.prefabContentsRoot.transform);
            ApplyTitle("ClearPanel", ResultTitleSprite("Clear"), 12);
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScreen] PAUSE·GAME OVER·CLEAR 제목을 v3로 바꾸고 게임 오버 멘트를 넣었습니다.");
        }

        /// <summary>
        /// #765: 이미 있는 GameOverPanel Prefab의 제목·멘트·결과 판·RESTART·TITLE을 새 세로 배치로 옮긴다.
        /// 크기·그림·참조는 그대로 두고 위치만 바꾼다. 여러 번 실행해도 같다. Main은 Prefab 인스턴스라 함께 바뀐다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply GameOver Layout (#765)", priority = 7)]
        public static void ApplyGameOverLayout()
        {
            LoadFonts();
            ApplyTitle("GameOverPanel", ResultTitleSprite("GameOver"), GameOverTitleY);
            using (var scope = new PrefabUtility.EditPrefabContentsScope($"{UiPrefabRoot}/GameOverPanel.prefab"))
            {
                var root = scope.prefabContentsRoot.transform;
                EnsureGameOverLine(root);
                MoveTop(root, "RestartButton", GameOverRestartY);
                MoveTop(root, "TitleButton", GameOverTitleButtonY);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScreen] 게임 오버 화면 배치(#765)를 적용했습니다: 제목 24, 멘트 102, 판 124(안쪽 여백 10), RESTART 246, TITLE 284.");
        }

        /// <summary>
        /// 게임 오버 멘트(Line)를 제목 아래에 두고 결과 판을 그만큼 내린다. 이미 있으면 문구·위치만 맞춘다(여러 번 실행해도 같다).
        /// </summary>
        private static void EnsureGameOverLine(Transform root)
        {
            var line = root.Find("Line") as RectTransform;
            Text text;
            if (line == null)
            {
                text = CreateShadowText("Line", root, GameOverLineText, menuFont, MenuFontSize, TextAnchor.MiddleCenter, GameOverLineColor);
                line = text.rectTransform;
                // 제목 바로 뒤(결과 판·카드보다 앞) 순서에 둔다.
                line.SetSiblingIndex(Child(root, "Title").GetSiblingIndex() + 1);
            }
            else
            {
                text = line.GetComponent<Text>();
                text.text = GameOverLineText;
                text.color = GameOverLineColor;
            }

            PlaceTop(line, 0, GameOverLineY, GameOverLineSize);
            var view = root.GetComponent<ResultScreenView>();
            var so = new SerializedObject(view);
            so.FindProperty("panelTop").intValue = GameOverPanelTop;
            so.FindProperty("panelPadding").intValue = GameOverPanelPadding;
            so.ApplyModifiedPropertiesWithoutUndo();
            var statPanel = Child(root, "StatPanel");
            statPanel.anchoredPosition = new Vector2(0f, -GameOverPanelTop);
        }

        /// <summary>제목 v3의 화면 크기: 높이 72, 폭은 그림 비율대로(정수 픽셀로 반올림).</summary>
        private static Vector2 TitleV3Size(Sprite sprite) =>
            new Vector2(Mathf.Round(TitleV3Height * sprite.rect.width / sprite.rect.height), TitleV3Height);

        private static void ApplyTitle(string prefab, string sprite, int y)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope($"{UiPrefabRoot}/{prefab}.prefab"))
            {
                var title = Child(scope.prefabContentsRoot.transform, "Title");
                var image = title.GetComponent<Image>();
                if (image == null) throw new System.InvalidOperationException($"{prefab}/Title에 Image가 없습니다.");
                image.sprite = ArtSprite(sprite);
                PlaceTop(title, 0, y, TitleV3Size(image.sprite));
            }
        }

        private static RectTransform Child(Transform root, string name)
        {
            var child = root.Find(name) as RectTransform;
            if (child == null) throw new System.InvalidOperationException($"{root.name}에 {name}이 없습니다.");
            return child;
        }

        /// <summary>배경 + SHOP + 중립 패널 + 준비 중 자리 표시 + BACK. 상품·구매는 추가 범위(EX-01). 정렬 90.</summary>
        public static GameObject BuildShopPanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("ShopPanel", parent, Color.white, 90);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_ShopBackground_v1");

            var title = CreateImage("Title", root, ArtSprite("SoulUI_Title_Shop_v2"));
            PlaceTop(title, 0, 12, ResultTitleSize);

            var panel = CreateSliced("ShopContent", root, ArtSprite("SoulUI_ResultPanel_Neutral_9Slice_v1"));
            PlaceTop(panel, 0, 92, new Vector2(276f, 180f));

            var empty = CreateImage("EmptyIcon", root, ArtSprite("SoulUI_ShopEmpty_v1"));
            PlaceTop(empty, 0, 112, new Vector2(96f, 64f));
            var label = CreateShadowText("EmptyLabel", root, "준비 중", nameFont, NameFontSize, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.97f, 1f, 1f));
            PlaceTop(label.rectTransform, 0, 196, new Vector2(120f, 14f));

            var back = CreateMenuButton("ShopBackButton", root, "BACK", 292);
            AddMenuCursor(root, (back, MenuSound.Cancel));
            return root.gameObject;
        }

        // ---------------------------------------------------------------- 인게임 상점(#413)

        /// <summary>
        /// 하단 아이템창 위의 상품 줄·상세 카드. 전체 화면 덮개 없이 정렬 95(HUD 위, PAUSE 아래).
        /// #414 구매 데이터를 읽고 #488 빠른 구매 배치로 표시한다.
        /// </summary>
        public static GameObject BuildInGameShopPanel(Transform parent)
        {
            var root = CreateScreenPanel("InGameShopPanel", parent, Color.clear, 95);
            QuickBuyShopBuilder.ApplyLayout(root.gameObject);
            return root.gameObject;
        }

        /// <summary>
        /// 이미 있는 StartPanel.prefab에서 타이틀 SHOP 버튼을 지우고 가운데(SETTINGS, 예전 CREDITS)·QUIT를 한 칸씩 올린다(#413).
        /// 다시 만들지 않고 그 자리에서 고쳐, Main·테스트 Scene이 가리키는 다른 버튼의 내부 ID를 유지한다. 여러 번 실행해도 같다.
        /// </summary>
        public static void RemoveTitleShopFromStartPanel(string prefabPath)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                var root = scope.prefabContentsRoot.transform;
                var shop = root.Find("OpenShopButton");
                if (shop != null) Object.DestroyImmediate(shop.gameObject);
                MoveTop(root, "StartGameButton", StartButtonY);
                MoveTop(root, root.Find("SettingsButton") != null ? "SettingsButton" : "CreditsButton", SettingsButtonY);
                MoveTop(root, "QuitButton", QuitButtonY);

                // 메뉴 커서 목록에서 지운 버튼(빈 칸)을 뺀다.
                var cursor = root.GetComponent<MenuCursor>();
                if (cursor == null) return;
                var menu = new SerializedObject(cursor);
                var entries = menu.FindProperty("buttons");
                for (var index = entries.arraySize - 1; index >= 0; index--)
                    if (entries.GetArrayElementAtIndex(index).FindPropertyRelative("button").objectReferenceValue == null)
                        entries.DeleteArrayElementAtIndex(index);
                menu.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void MoveTop(Transform root, string name, int y)
        {
            var rect = root.Find(name) as RectTransform;
            if (rect == null) throw new System.InvalidOperationException($"{root.name}에 {name}이 없습니다.");
            PlaceTop(rect, 0, y, MenuButtonSize);
        }

        /// <summary>InGameShopPanel.prefab을 만든다. Scene에는 두지 않고 Prefab만 저장한다.</summary>
        public static void SaveInGameShopPrefab(string prefabPath)
        {
            var panel = BuildInGameShopPanel(null);
            try
            {
                // 패널 안 참조만 Prefab에 둔다. 게임 흐름·HUD 버튼·연출은 Scene에서 ConnectInGameShop이 연결한다.
                var controller = panel.GetComponent<InGameShopController>() ?? panel.AddComponent<InGameShopController>();
                SetSerialized(controller, "panel", panel.GetComponent<UIPanel>());
                SetSerialized(controller, "closeButton", FindChildButton(panel, "ShopCloseButton"));
                Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
                if (PrefabUtility.SaveAsPrefabAsset(panel, prefabPath) == null)
                    throw new System.InvalidOperationException($"Prefab 저장에 실패했습니다: {prefabPath}");
            }
            finally { Object.DestroyImmediate(panel); }
        }

        /// <summary>상점 패널이 HUD 상점 버튼·게임 흐름·열기 금지 연출을 읽도록 연결한다.</summary>
        public static void ConnectInGameShop(GameObject shop, Button openButton, GameFlow flow,
            SoulShift.Bosses.BossArrivalSequence bossArrival, PossessionEffect possessionEffect)
        {
            var controller = shop.GetComponent<InGameShopController>() ?? shop.AddComponent<InGameShopController>();
            SetSerialized(controller, "gameFlow", flow);
            SetSerialized(controller, "panel", shop.GetComponent<UIPanel>());
            SetSerialized(controller, "openButton", openButton);
            SetSerialized(controller, "closeButton", FindChildButton(shop, "ShopCloseButton"));
            SetSerialized(controller, "bossArrival", bossArrival);
            SetSerialized(controller, "possessionEffect", possessionEffect);
            ConnectShopKey(controller);
            QuickBuyShopBuilder.ConnectScene();
        }

        /// <summary>상점과 같은 오브젝트에 ShopKeyInput을 두고 Player/Shop 액션(기본 P)과 상점에 연결한다(#633). 여러 번 실행해도 하나만 남는다.</summary>
        public static void ConnectShopKey(InGameShopController controller)
        {
            var action = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath).OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && r.action.actionMap.name == "Player" && r.action.name == "Shop");
            if (action == null) throw new System.InvalidOperationException($"{InputActionsPath}에 Player/Shop 액션이 없습니다.");
            var input = controller.GetComponent<ShopKeyInput>() ?? controller.gameObject.AddComponent<ShopKeyInput>();
            SetSerialized(input, "shopAction", action);
            SetSerialized(controller, "shopKey", input);
        }

        // ---------------------------------------------------------------- 결과 화면

        /// <summary>붉은 덮개 + GAME OVER + 결과 카드 + RESTART·TITLE.</summary>
        public static GameObject BuildGameOverPanel(Transform parent) => BuildResultPanel(parent, ResultKind.GameOver);

        /// <summary>금빛 덮개 + CLEAR + 결과 카드 + TITLE + 반짝임.</summary>
        public static GameObject BuildClearPanel(Transform parent) => BuildResultPanel(parent, ResultKind.Clear);

        /// <summary>결과 카드가 읽을 Scene 데이터를 연결한다. 없는 항목은 비워 두면 카드가 숨겨진다.</summary>
        public static void ConnectResult(GameObject panel, GameFlow flow, RunClock clock,
            PlayerStateController player, CoinWallet wallet)
        {
            var view = panel.GetComponent<ResultScreenView>();
            SetSerialized(view, "gameFlow", flow);
            SetSerialized(view, "runClock", clock);
            SetSerialized(view, "player", player);
            SetSerialized(view, "wallet", wallet);
        }

        private static GameObject BuildResultPanel(Transform parent, ResultKind kind)
        {
            LoadFonts();
            var isClear = kind == ResultKind.Clear;
            var suffix = isClear ? "Clear" : "GameOver";
            var root = CreateScreenPanel(isClear ? "ClearPanel" : "GameOverPanel", parent, Color.white, 100);
            root.GetComponent<Image>().sprite = ArtSprite($"SoulUI_ScreenDim_{suffix}_v1");

            var titleSprite = ArtSprite(ResultTitleSprite(suffix));
            var title = CreateImage("Title", root, titleSprite);
            PlaceTop(title, 0, isClear ? 12 : GameOverTitleY, TitleV3Size(titleSprite));

            if (isClear)
            {
                // 제목 둘레 반짝임(선택 연출). 프레임을 어긋나게 시작해 동시에 깜빡이지 않게 한다.
                var frames = Frames("SoulUI_ClearSparkle_{0:00}_v1", 6);
                var spots = new[] { (-170, 10), (154, 6), (-136, 58), (172, 54) };
                for (var index = 0; index < spots.Length; index++)
                {
                    var sparkle = CreateImage($"Sparkle_{index + 1}", root, frames[0]);
                    PlaceTop(sparkle, spots[index].Item1, spots[index].Item2, new Vector2(16f, 16f));
                    var animator = new SerializedObject(sparkle.gameObject.AddComponent<SpriteFrameAnimator>());
                    SetArray(animator.FindProperty("frames"), frames);
                    animator.FindProperty("phaseSeconds").floatValue = index * 0.17f;
                    animator.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 결과 패널은 카드보다 먼저(뒤에) 그린다. 위치·크기는 표시할 카드 수에 맞춰 ResultScreenView가 정한다.
            var statPanel = CreateSliced("StatPanel", root, ArtSprite($"SoulUI_ResultPanel_{suffix}_9Slice_v1"));
            PlaceTop(statPanel, 0, 86, new Vector2(336f, 126f));

            var labelColor = isClear ? ClearLabel : GameOverLabel;
            var cards = new ResultStatCard[Stats.Length];
            for (var index = 0; index < Stats.Length; index++)
            {
                cards[index] = CreateStatCard(root, Stats[index], suffix, labelColor);
            }

            Button[] buttons;
            if (isClear)
            {
                buttons = new[] { CreateMenuButton("TitleButton", root, "TITLE", 248) };
                AddMenuCursor(root, (buttons[0], MenuSound.Cancel));
            }
            else
            {
                buttons = new[]
                {
                    CreateMenuButton("RestartButton", root, "RESTART", GameOverRestartY),
                    CreateMenuButton("TitleButton", root, "TITLE", GameOverTitleButtonY)
                };
                AddMenuCursor(root, (buttons[0], MenuSound.Confirm), (buttons[1], MenuSound.Cancel));
            }

            var view = root.gameObject.AddComponent<ResultScreenView>();
            var so = new SerializedObject(view);
            so.FindProperty("showOn").enumValueIndex = (int)(isClear ? GameState.Clear : GameState.GameOver);
            so.FindProperty("statPanel").objectReferenceValue = statPanel;
            so.FindProperty("lastBodyFallbackIcon").objectReferenceValue = ArtSprite("SoulUI_ResultIcon_LastBody_v1");
            so.FindProperty("audioSource").objectReferenceValue = root.GetComponent<AudioSource>();
            so.FindProperty("enterClip").objectReferenceValue = Clip(isClear ? "SoulSFX_Clear_v1" : "SoulSFX_GameOver_v1");

            var cardArray = so.FindProperty("cards");
            cardArray.arraySize = cards.Length;
            for (var index = 0; index < cards.Length; index++)
            {
                var element = cardArray.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("stat").enumValueIndex = (int)cards[index].stat;
                element.FindPropertyRelative("root").objectReferenceValue = cards[index].root;
                element.FindPropertyRelative("icon").objectReferenceValue = cards[index].icon;
                element.FindPropertyRelative("valueText").objectReferenceValue = cards[index].valueText;
            }

            var bodyArray = so.FindProperty("bodyIcons");
            bodyArray.arraySize = Bodies.Length;
            for (var index = 0; index < Bodies.Length; index++)
            {
                var element = bodyArray.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("bodyId").stringValue = Bodies[index].bodyId;
                element.FindPropertyRelative("sprite").objectReferenceValue = ArtSprite(Bodies[index].file);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            if (!isClear) EnsureGameOverLine(root);

            // 같은 Canvas 안에서도 다른 패널 위에 그려지게 마지막 자식으로 둔다.
            root.SetAsLastSibling();
            return root.gameObject;
        }

        /// <summary>결과 카드(88x42): 왼쪽 아이콘 16, 오른쪽 위 항목 이름(7px), 아래 값(9px).</summary>
        private static ResultStatCard CreateStatCard(Transform parent,
            (ResultStat stat, string label, string icon) data, string suffix, Color labelColor)
        {
            var card = CreateSliced($"Stat_{data.stat}", parent, ArtSprite($"SoulUI_ResultStatCard_{suffix}_9Slice_v2"));
            PlaceTop(card, 0, 102, new Vector2(88f, 42f));

            var icon = CreateImage("Icon", card, ArtSprite(data.icon));
            PlaceTopLeft(icon, 8, 13, 16, 16);
            var label = CreateShadowText("Label", card, data.label, smallFont, SmallFontSize, TextAnchor.MiddleLeft, labelColor);
            PlaceTopLeft(label.rectTransform, 30, 8, 54, 10);
            var value = CreateShadowText("Value", card, "-", nameFont, NameFontSize, TextAnchor.MiddleLeft, Color.white);
            PlaceTopLeft(value.rectTransform, 30, 20, 54, 12);

            return new ResultStatCard
            {
                stat = data.stat,
                root = card,
                icon = icon.GetComponent<Image>(),
                valueText = value
            };
        }

        // ---------------------------------------------------------------- 공통

        /// <summary>
        /// 메뉴 버튼(176x30): 기본·선택·누름·비활성 4상태 그림. 마우스를 올리면 선택되어 키보드 선택과 같은 그림·커서를 쓴다.
        /// </summary>
        private static Button CreateMenuButton(string name, Transform parent, string label, int y)
        {
            var rect = CreateSliced(name, parent, ArtSprite("SoulUI_MenuButton_Normal_9Slice_v1"));
            PlaceTop(rect, 0, y, MenuButtonSize);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;

            var selected = ArtSprite("SoulUI_MenuButton_Selected_9Slice_v1");
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = selected,
                selectedSprite = selected,
                pressedSprite = ArtSprite("SoulUI_MenuButton_Pressed_9Slice_v1"),
                disabledSprite = ArtSprite("SoulUI_MenuButton_Disabled_9Slice_v1")
            };
            rect.gameObject.AddComponent<SelectOnHover>();

            var text = CreateShadowText("Label", rect, label, menuFont, MenuFontSize, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        private static void AddMenuCursor(RectTransform root, params (Button button, MenuSound sound)[] buttons)
        {
            var source = root.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;

            var frames = Frames("SoulUI_SelectCursor_{0:00}_v1", 4);
            var cursor = CreateImage("Cursor", root, frames[0]);
            cursor.sizeDelta = new Vector2(8f, 8f);
            var animator = new SerializedObject(cursor.gameObject.AddComponent<SpriteFrameAnimator>());
            SetArray(animator.FindProperty("frames"), frames);
            animator.ApplyModifiedPropertiesWithoutUndo();
            cursor.gameObject.SetActive(false);

            var menu = new SerializedObject(root.gameObject.AddComponent<MenuCursor>());
            menu.FindProperty("panel").objectReferenceValue = root.GetComponent<UIPanel>();
            menu.FindProperty("cursor").objectReferenceValue = cursor;
            menu.FindProperty("audioSource").objectReferenceValue = source;
            menu.FindProperty("moveClip").objectReferenceValue = Clip("SoulSFX_UI_Move_v1");
            menu.FindProperty("confirmClip").objectReferenceValue = Clip("SoulSFX_UI_Confirm_v1");
            menu.FindProperty("cancelClip").objectReferenceValue = Clip("SoulSFX_UI_Cancel_v1");
            var entries = menu.FindProperty("buttons");
            entries.arraySize = buttons.Length;
            for (var index = 0; index < buttons.Length; index++)
            {
                var element = entries.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("button").objectReferenceValue = buttons[index].button;
                element.FindPropertyRelative("sound").enumValueIndex = (int)buttons[index].sound;
            }

            menu.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void LoadFonts()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);
            menuFont = LoadPixelFont(MenuFontPath);
        }

        private static RectTransform CreateImage(string name, Transform parent, Sprite sprite)
        {
            var rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform CreateSliced(string name, Transform parent, Sprite sprite)
        {
            var rect = CreateImage(name, parent, sprite);
            var image = rect.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = OneToOneSliceMultiplier;
            return rect;
        }

        // 화면 위 가운데 기준. x는 화면 중심에서의 오프셋, y는 위에서부터의 거리.
        private static void PlaceTop(RectTransform rect, int x, int y, Vector2 size)
        {
            Place(rect, new Vector2(0.5f, 1f), new Vector2(x, -y), size);
        }

        private static void PlaceTopLeft(RectTransform rect, int x, int y, int width, int height)
        {
            Place(rect, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, height));
        }

        private static Sprite[] Frames(string format, int count)
        {
            var frames = new Sprite[count];
            for (var index = 0; index < count; index++)
            {
                frames[index] = ArtSprite(string.Format(format, index + 1));
            }

            return frames;
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (var index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }
        }

        private static Sprite ArtSprite(string file)
        {
            var path = $"{Art}/{file}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidDataException($"[GameScreen] 스프라이트를 찾지 못했습니다: {path}");
            return sprite;
        }

        private static AudioClip Clip(string file)
        {
            var path = $"{Sfx}/{file}.wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) throw new InvalidDataException($"[GameScreen] 효과음을 찾지 못했습니다: {path}");
            return clip;
        }
    }
}
