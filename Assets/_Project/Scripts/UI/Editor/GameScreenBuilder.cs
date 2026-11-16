using System.IO;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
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
        private const int PauseTitleY = 92;
        private const int PausePanelY = 160;
        private static readonly Vector2 PausePanelSize = new Vector2(240f, 120f);
        private static readonly int[] PauseButtonY = { 170, 205, 240 };

        // 크레딧 배경(#369): 단색 대신 타이틀 배경을 어둡게 깔아 시작 화면과 이어 보이게 한다.
        private static readonly Color CreditsBackgroundTint = new Color(0.32f, 0.36f, 0.44f, 1f);

        // 시작 화면 버튼 세로 위치(위에서부터). SHOP을 뺀 뒤 CREDITS·QUIT를 한 칸씩 올렸다(#413).
        public const int StartButtonY = 184;
        public const int CreditsButtonY = 224;
        public const int QuitButtonY = 264;
        private static readonly Vector2 LogoSize = new Vector2(336f, 112f); // 원본 2172x724와 같은 3:1
        private static readonly Vector2 ResultTitleSize = new Vector2(320f, 64f); // v2 원본 1배(정수 배율 유지)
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

        /// <summary>새벽 숲 배경 + 로고 + START·CREDITS·QUIT. 정렬 90(HUD 위, PAUSE·결과 아래). 타이틀 SHOP은 2026-11-15 폐기(#413).</summary>
        public static GameObject BuildStartPanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("StartPanel", parent, Color.white, 90);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_TitleBackground_v1");

            var logo = CreateImage("Logo", root, ArtSprite("SoulShift_Logo_2D"));
            logo.GetComponent<Image>().preserveAspect = true;
            PlaceTop(logo, 0, 40, LogoSize);

            var start = CreateMenuButton("StartGameButton", root, "START", StartButtonY);
            var credits = CreateMenuButton("CreditsButton", root, "CREDITS", CreditsButtonY);
            var quit = CreateMenuButton("QuitButton", root, "QUIT", QuitButtonY);
            AddMenuCursor(root, (start, MenuSound.Confirm), (credits, MenuSound.Confirm), (quit, MenuSound.Cancel));
            return root.gameObject;
        }

        // ---------------------------------------------------------------- 크레딧 화면(#322)

        /// <summary>어두운 덮개 + CREDITS + 중립 패널 + BGM 곡·작곡가·라이선스 글자 + BACK. 정렬 95(시작 화면 위).</summary>
        public static GameObject BuildCreditsPanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("CreditsPanel", parent, CreditsBackgroundTint, 95);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_TitleBackground_v1");

            var title = CreateShadowText("Title", root, "CREDITS", menuFont, MenuFontSize, TextAnchor.MiddleCenter, Color.white);
            PlaceTop(title.rectTransform, 0, 20, new Vector2(240f, 18f));

            var panel = CreateSliced("MenuPanel", root, ArtSprite("SoulUI_ResultPanel_Neutral_9Slice_v1"));
            PlaceTop(panel, 0, 48, new Vector2(300f, 148f));

            var body = CreateShadowText("Body", root, SoulShift.UI.CreditsView.BuildText(), nameFont, SmallFontSize,
                TextAnchor.UpperCenter, new Color(0.92f, 0.97f, 1f, 1f));
            body.horizontalOverflow = HorizontalWrapMode.Overflow;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            PlaceTop(body.rectTransform, 0, 60, new Vector2(280f, 130f));

            var back = CreateMenuButton("CreditsBackButton", root, "BACK", 216);
            back.navigation = new Navigation { mode = Navigation.Mode.None };
            AddMenuCursor(root, (back, MenuSound.Cancel));
            return root.gameObject;
        }

        /// <summary>크레딧 화면이 시작 화면의 CREDITS 버튼과 게임 흐름을 읽도록 연결한다.</summary>
        public static void ConnectCredits(GameObject credits, GameObject startPanel, GameFlow flow)
        {
            var view = credits.GetComponent<SoulShift.UI.CreditsView>() ?? credits.AddComponent<SoulShift.UI.CreditsView>();
            SetSerialized(view, "gameFlow", flow);
            SetSerialized(view, "panel", credits.GetComponent<UIPanel>());
            SetSerialized(view, "openButton", FindChildButton(startPanel, "CreditsButton"));
            SetSerialized(view, "backButton", FindChildButton(credits, "CreditsBackButton"));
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

            var title = CreateImage("Title", root, ArtSprite("SoulUI_Title_Pause_v2"));
            PlaceTop(title, 0, PauseTitleY, ResultTitleSize);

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
        /// 이미 있는 PausePanel·CreditsPanel Prefab을 #369 배치로 그 자리에서 고친다. 다시 만들지 않아
        /// Main·TitleShopTest·B의 Test_Boss·BossArrivalTest가 가리키는 버튼의 내부 ID가 유지된다. 여러 번 실행해도 같다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply Pause and Credits Layout (existing prefabs)", priority = 6)]
        public static void ApplyPauseAndCreditsLayout()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(UiPrefabRoot + "/PausePanel.prefab"))
            {
                var root = scope.prefabContentsRoot.transform;
                PlaceTop(Child(root, "Title"), 0, PauseTitleY, ResultTitleSize);
                PlaceTop(Child(root, "MenuPanel"), 0, PausePanelY, PausePanelSize);
                PlaceTop(Child(root, "ResumeButton"), 0, PauseButtonY[0], MenuButtonSize);
                PlaceTop(Child(root, "SettingsButton"), 0, PauseButtonY[1], MenuButtonSize);
                PlaceTop(Child(root, "TitleButton"), 0, PauseButtonY[2], MenuButtonSize);
            }

            using (var scope = new PrefabUtility.EditPrefabContentsScope(UiPrefabRoot + "/CreditsPanel.prefab"))
            {
                var background = scope.prefabContentsRoot.GetComponent<Image>();
                background.sprite = ArtSprite("SoulUI_TitleBackground_v1");
                background.color = CreditsBackgroundTint;
            }

            AssetDatabase.SaveAssets();
        }

        private const string UiPrefabRoot = "Assets/_Project/Prefabs/UI";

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
        /// 반투명 덮개(뒤의 게임·HUD가 비침) + 중립 패널 안에 SHOP 글자·상품 자리(ProductList)·CLOSE. 정렬 95(HUD·선택 위, PAUSE 아래).
        /// 상품 목록·구매는 #414(C)가 ProductList에 채운다. 그 전에는 '상품 준비 중'을 보여 준다.
        /// </summary>
        public static GameObject BuildInGameShopPanel(Transform parent)
        {
            LoadFonts();
            var root = CreateScreenPanel("InGameShopPanel", parent, Color.white, 95);
            root.GetComponent<Image>().sprite = ArtSprite("SoulUI_ScreenDim_Pause_v1");

            // 위(프로필·코인, y 85까지)와 아래(하단 판, y 286부터) HUD 사이에 패널 하나로 둔다. 코인 표시는 가리지 않는다.
            var panel = CreateSliced("ShopContent", root, ArtSprite("SoulUI_ResultPanel_Neutral_9Slice_v1"));
            PlaceTop(panel, 0, 90, new Vector2(320f, 190f));

            var title = CreateShadowText("Title", root, "SHOP", menuFont, MenuFontSize, TextAnchor.MiddleCenter, Color.white);
            PlaceTop(title.rectTransform, 0, 98, new Vector2(240f, 18f));

            var products = CreateRect("ProductList", root);
            PlaceTop(products, 0, 120, new Vector2(296f, 114f));

            var empty = CreateImage("EmptyIcon", root, ArtSprite("SoulUI_ShopEmpty_v1"));
            PlaceTop(empty, 0, 136, new Vector2(96f, 64f));
            var label = CreateShadowText("EmptyLabel", root, "상품 준비 중", nameFont, NameFontSize, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.97f, 1f, 1f));
            PlaceTop(label.rectTransform, 0, 206, new Vector2(160f, 14f));

            var close = CreateMenuButton("ShopCloseButton", root, "CLOSE", 242);
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            AddMenuCursor(root, (close, MenuSound.Cancel));
            return root.gameObject;
        }

        /// <summary>
        /// 이미 있는 StartPanel.prefab에서 타이틀 SHOP 버튼을 지우고 CREDITS·QUIT를 한 칸씩 올린다(#413).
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
                MoveTop(root, "CreditsButton", CreditsButtonY);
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
                var controller = panel.AddComponent<InGameShopController>();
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

            var title = CreateImage("Title", root, ArtSprite($"SoulUI_Title_{suffix}_v2"));
            PlaceTop(title, 0, 12, ResultTitleSize);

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
                    CreateMenuButton("RestartButton", root, "RESTART", 248),
                    CreateMenuButton("TitleButton", root, "TITLE", 288)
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
