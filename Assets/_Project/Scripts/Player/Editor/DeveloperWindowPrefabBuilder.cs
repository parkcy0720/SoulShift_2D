using System.IO;
using SoulShift.Player.DeveloperMode;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.Player.EditorTools
{
    /// <summary>
    /// 개발자 창(#393) 프리팹 생성기. 기존 화면(Pause·결과)과 같은 SoulUI 9-slice 패널·메뉴 버튼, Galmuri 픽셀 폰트,
    /// 640x360 기준 Canvas를 쓴다. 생성 결과는 Resources 폴더에 저장돼 DeveloperWindowBootstrap이 자동으로 띄운다.
    /// 메뉴: SoulShift/Player/Build Developer Window Prefab
    /// </summary>
    public static class DeveloperWindowPrefabBuilder
    {
        public const string PrefabFolder = "Assets/_Project/Prefabs/Player/Resources";
        public const string PrefabPath = PrefabFolder + "/" + DeveloperWindowBootstrap.ResourcePath + ".prefab";

        private const string ArtRoot = "Assets/_Project/Art/UI/GameScreens";
        private const string CorpsePrefabPath = "Assets/_Project/Prefabs/Player/PlayerTestCorpse.prefab";
        private const string CatalogPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/BodySkillCandidates_All.asset";
        private static readonly string[] BodyPaths =
        {
            "Assets/_Project/Data/Enemies/Body_Warrior.asset",
            "Assets/_Project/Data/Enemies/Body_Mage.asset",
            "Assets/_Project/Data/Enemies/Body_Assassin.asset",
            "Assets/_Project/Data/Enemies/Body_Golem.asset",
        };

        // 화면(GameScreenBuilder)과 같은 1:1 9-slice 배율. 스프라이트 1px = Canvas 1단위.
        private const float OneToOneSliceMultiplier = 100f / 32f;
        private const int CanvasSortingOrder = 900;
        private const float TabWidth = 102f; // 탭 4개가 424 폭 안에 들어가게(간격 5).

        private static readonly Color Dim = new Color(0.01f, 0.02f, 0.05f, 0.55f);
        private static readonly Color Label = new Color(0.92f, 0.97f, 1f, 1f);
        private static readonly Color Muted = new Color(0.6f, 0.68f, 0.78f, 1f);
        private static readonly Color Soul = new Color(0.45f, 0.95f, 0.9f, 1f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.45f, 1f);
        private static readonly Color RowBack = new Color(0.05f, 0.07f, 0.13f, 0.72f);
        private static readonly Color SectionLine = new Color(0.45f, 0.95f, 0.9f, 0.25f);

        private static Font small;
        private static Font name;
        private static Font menu;
        private static Sprite buttonNormal;
        private static Sprite buttonSelected;
        private static Sprite buttonPressed;
        private static Sprite buttonDisabled;
        private static Sprite panelSprite;
        private static Sprite whiteSprite;

        [MenuItem("SoulShift/Player/Build Developer Window Prefab")]
        public static void BuildFromMenu()
        {
            var path = Build();
            Debug.Log($"[DeveloperWindow] 프리팹을 만들었습니다: {path}");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>프리팹을 새로 만들어 저장하고 경로를 반환한다. batch 모드에서도 호출할 수 있다.</summary>
        public static string Build()
        {
            LoadAssets();
            var root = new GameObject("DeveloperWindow", typeof(RectTransform));
            try
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = true;
                canvas.sortingOrder = CanvasSortingOrder;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(640f, 360f);
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referencePixelsPerUnit = 100f;
                root.AddComponent<GraphicRaycaster>();

                var view = new DeveloperWindowView();
                BuildBadge(root.transform, view);
                BuildWindow(root.transform, view);

                var window = root.AddComponent<DeveloperWindow>();
                window.SetView(view);
                AssignData(window);

                EnsureFolder(PrefabFolder);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                return PrefabPath;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void LoadAssets()
        {
            small = LoadPixelFont(SmallFontPath);
            name = LoadPixelFont(NameFontPath);
            menu = LoadPixelFont(MenuFontPath);
            buttonNormal = Art("SoulUI_MenuButton_Normal_9Slice_v1");
            buttonSelected = Art("SoulUI_MenuButton_Selected_9Slice_v1");
            buttonPressed = Art("SoulUI_MenuButton_Pressed_9Slice_v1");
            buttonDisabled = Art("SoulUI_MenuButton_Disabled_9Slice_v1");
            panelSprite = Art("SoulUI_ResultPanel_Neutral_9Slice_v1");
            whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/UI_White.png");
        }

        private static void AssignData(DeveloperWindow window)
        {
            var so = new SerializedObject(window);
            so.FindProperty("corpsePrefab").objectReferenceValue =
                Require<GameObject>(CorpsePrefabPath).GetComponent<PlayerTestCorpse>();
            var bodies = so.FindProperty("corpseBodies");
            bodies.arraySize = BodyPaths.Length;
            for (var i = 0; i < BodyPaths.Length; i++)
                bodies.GetArrayElementAtIndex(i).objectReferenceValue = Require<BodyDefinition>(BodyPaths[i]);
            so.FindProperty("skillCatalog").objectReferenceValue = Require<BodySkillCandidateCatalog>(CatalogPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- 무적 표시

        // HUD 왼쪽 위 육체 상태 틀(6,-4, 160x80) 바로 아래에 붙여, 창을 닫아도 무적 상태가 보이게 한다.
        private static void BuildBadge(Transform root, DeveloperWindowView view)
        {
            var badge = Sliced("InvincibleBadge", root, panelSprite, Color.white);
            Place(badge, new Vector2(0f, 1f), new Vector2(8f, -86f), new Vector2(60f, 16f));
            var text = CreateShadowText("Label", badge, "무적 ON", small, SmallFontSize, TextAnchor.MiddleCenter, Gold);
            Stretch(text.rectTransform);
            badge.gameObject.SetActive(false);
            view.invincibleBadge = badge.gameObject;
        }

        // ---------------------------------------------------------------- 창

        private static void BuildWindow(Transform root, DeveloperWindowView view)
        {
            var window = CreateRect("Window", root);
            Stretch(window);
            var dim = window.gameObject.AddComponent<Image>();
            dim.color = Dim;
            dim.raycastTarget = true; // 뒤의 HUD·화면 버튼이 눌리지 않게 막는다.
            view.window = window.gameObject;

            var panel = Sliced("Panel", window, panelSprite, Color.white);
            Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(448f, 336f));
            panel.GetComponent<Image>().raycastTarget = true;

            var title = CreateShadowText("Title", panel, "개발자 모드", menu, MenuFontSize, TextAnchor.MiddleLeft, Soul);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(160f, 14f));
            var hint = CreateShadowText("Hint", panel, "Ctrl + Shift + D 로 닫기", small, SmallFontSize, TextAnchor.MiddleRight, Muted);
            Place(hint.rectTransform, new Vector2(1f, 1f), new Vector2(-36f, -10f), new Vector2(150f, 10f));
            view.closeButton = MenuButton("CloseButton", panel, "X", name, NameFontSize);
            Place((RectTransform)view.closeButton.transform, new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(20f, 18f));

            string[] tabs = { "보스 시점 이동", "스킬 관리", "플레이어 테스트", "붕괴 디버그" };
            view.tabButtons = new Button[tabs.Length];
            view.pages = new GameObject[tabs.Length];
            for (var i = 0; i < tabs.Length; i++)
            {
                var tab = MenuButton($"Tab_{i}", panel, tabs[i], name, NameFontSize);
                Place((RectTransform)tab.transform, new Vector2(0f, 1f), new Vector2(12f + i * (TabWidth + 5f), -28f), new Vector2(TabWidth, 18f));
                view.tabButtons[i] = tab;
            }
            view.tabNormalSprite = buttonNormal;
            view.tabSelectedSprite = buttonSelected;

            var line = Plain("TabLine", panel, SectionLine);
            Place(line, new Vector2(0f, 1f), new Vector2(12f, -49f), new Vector2(424f, 1f));

            view.pages[0] = BuildBossPage(Page("BossPage", panel), view);
            view.pages[1] = BuildSkillPage(Page("SkillPage", panel), view);
            view.pages[2] = BuildPlayerPage(Page("PlayerPage", panel), view);
            view.pages[3] = BuildCollapseDebugPage(Page("CollapseDebugPage", panel), view);
            for (var i = 1; i < view.pages.Length; i++) view.pages[i].SetActive(false);
            window.gameObject.SetActive(false);
        }

        private static RectTransform Page(string pageName, Transform panel)
        {
            var page = CreateRect(pageName, panel);
            Place(page, new Vector2(0f, 1f), new Vector2(12f, -56f), new Vector2(424f, 270f));
            return page;
        }

        // ---------------------------------------------------------------- 보스 시점 이동

        private static GameObject BuildBossPage(RectTransform page, DeveloperWindowView view)
        {
            view.runTimeText = Text("RunTime", page, "현재 런 시간  --:--", name, NameFontSize, TextAnchor.MiddleLeft, Label, 0, 0, 424, 12);

            string[] labels = { "중간 보스 1", "중간 보스 2", "최종 보스" };
            view.bossButtons = new Button[labels.Length];
            view.bossTimeTexts = new Text[labels.Length];
            view.bossStateTexts = new Text[labels.Length];
            for (var i = 0; i < labels.Length; i++)
            {
                var button = MenuButton($"Boss_{i}", page, string.Empty, menu, MenuFontSize);
                var rect = (RectTransform)button.transform;
                Place(rect, new Vector2(0f, 1f), new Vector2(0f, -20f - i * 38f), new Vector2(424f, 32f));
                var label = rect.Find("Label").GetComponent<Text>();
                label.text = labels[i];
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(14f, 0f);
                view.bossTimeTexts[i] = Text("Time", rect, "--:--", name, NameFontSize, TextAnchor.MiddleCenter, Gold, 230, -10, 80, 12);
                view.bossStateTexts[i] = Text("State", rect, "대기", small, SmallFontSize, TextAnchor.MiddleRight, Muted, 320, -11, 90, 10);
                view.bossButtons[i] = button;
            }

            view.bossReasonText = Text("Reason", page, string.Empty, small, SmallFontSize, TextAnchor.UpperLeft, Gold, 0, -140, 424, 40);
            view.bossReasonText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Text("Note", page, "중간 보스 제한 시간·등장 연출은 Scene의 보스 등장 규칙을 그대로 따라요.", small, SmallFontSize,
                TextAnchor.UpperLeft, Muted, 0, -214, 424, 12);
            return page.gameObject;
        }

        // ---------------------------------------------------------------- 스킬 관리

        private static GameObject BuildSkillPage(RectTransform page, DeveloperWindowView view)
        {
            // 왼쪽: 검색과 추가
            view.searchField = SearchField(page);
            view.levelDownButton = SmallButton("AddLevelDown", page, "-", 0, -20, 18, 16);
            view.addLevelText = Text("AddLevel", page, "시작 Lv 1", small, SmallFontSize, TextAnchor.MiddleCenter, Label, 20, -23, 60, 10);
            view.levelUpButton = SmallButton("AddLevelUp", page, "+", 82, -20, 18, 16);
            Text("AddHint", page, "검색 결과의 [추가]로 넣어요", small, SmallFontSize, TextAnchor.MiddleLeft, Muted, 106, -23, 104, 10);
            BuildResultList(page, view);

            // 오른쪽: 보유 슬롯 10칸
            view.ownedTitleText = Text("OwnedTitle", page, "보유 스킬 0/10", name, NameFontSize, TextAnchor.MiddleLeft, Label, 216, 0, 208, 12);
            view.ownedRows = new DeveloperSkillRow[SkillInventory.Capacity];
            for (var i = 0; i < view.ownedRows.Length; i++)
                view.ownedRows[i] = OwnedRow(page, i);

            var bar = CreateRect("ReplaceBar", page);
            Place(bar, new Vector2(0f, 1f), new Vector2(216f, -188f), new Vector2(208f, 24f));
            view.replaceText = Text("Text", bar, string.Empty, small, SmallFontSize, TextAnchor.UpperLeft, Gold, 0, 0, 166, 24);
            view.replaceText.horizontalOverflow = HorizontalWrapMode.Wrap;
            view.replaceCancelButton = SmallButton("Cancel", bar, "취소", 170, -4, 38, 16);
            bar.gameObject.SetActive(false);
            view.replaceBar = bar.gameObject;

            view.skillMessageText = Text("Message", page, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Soul, 0, -218, 424, 10);
            return page.gameObject;
        }

        private static InputField SearchField(RectTransform page)
        {
            // 입력칸은 비활성 버튼 그림(어두운 바탕, 얇은 테두리)을 써서 눌리는 버튼과 구분한다.
            var box = Sliced("Search", page, buttonDisabled, Color.white);
            Place(box, new Vector2(0f, 1f), Vector2.zero, new Vector2(208f, 17f));
            box.GetComponent<Image>().raycastTarget = true;

            var text = CreateText("Text", box, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Color.white);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(6f, 0f);
            text.rectTransform.offsetMax = new Vector2(-6f, 0f);
            text.supportRichText = false;
            var placeholder = CreateText("Placeholder", box, "스킬 이름 검색", small, SmallFontSize, TextAnchor.MiddleLeft, Muted);
            Stretch(placeholder.rectTransform);
            placeholder.rectTransform.offsetMin = new Vector2(6f, 0f);

            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = placeholder;
            field.targetGraphic = box.GetComponent<Image>();
            field.lineType = InputField.LineType.SingleLine;
            field.caretColor = Soul;
            field.selectionColor = new Color(0.45f, 0.95f, 0.9f, 0.35f);
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            return field;
        }

        private static void BuildResultList(RectTransform page, DeveloperWindowView view)
        {
            var scroll = CreateRect("Results", page);
            Place(scroll, new Vector2(0f, 1f), new Vector2(0f, -40f), new Vector2(208f, 172f));
            var back = scroll.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.25f);

            var viewport = CreateRect("Viewport", scroll);
            Stretch(viewport, 2f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f); // 휠 입력을 받기 위한 투명 영역

            var content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2f;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var rect = scroll.gameObject.AddComponent<ScrollRect>();
            rect.viewport = viewport;
            rect.content = content;
            rect.horizontal = false;
            rect.vertical = true;
            rect.movementType = ScrollRect.MovementType.Clamped;
            rect.scrollSensitivity = 12f;

            view.resultContent = content;
            view.resultRowTemplate = ResultRow(content);
        }

        private static DeveloperSkillRow ResultRow(RectTransform content)
        {
            var row = Plain("ResultRowTemplate", content, RowBack);
            row.sizeDelta = new Vector2(0f, 24f);
            var item = row.gameObject.AddComponent<DeveloperSkillRow>();
            item.icon = Icon(row, 3, -4, 16);
            item.nameText = Text("Name", row, "스킬", small, SmallFontSize, TextAnchor.MiddleLeft, Color.white, 23, -3, 120, 10);
            item.detailText = Text("Detail", row, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Muted, 23, -13, 120, 10);
            item.actionButton = MenuButton("Action", row, "추가", small, SmallFontSize);
            Place((RectTransform)item.actionButton.transform, new Vector2(1f, 0.5f), new Vector2(-3f, 0f), new Vector2(38f, 16f));
            item.actionText = item.actionButton.transform.Find("Label").GetComponent<Text>();
            row.gameObject.SetActive(false);
            return item;
        }

        private static DeveloperSkillRow OwnedRow(RectTransform page, int index)
        {
            var row = Plain($"Owned_{index}", page, RowBack);
            Place(row, new Vector2(0f, 1f), new Vector2(216f, -16f - index * 17f), new Vector2(208f, 16f));
            var item = row.gameObject.AddComponent<DeveloperSkillRow>();
            item.icon = Icon(row, 2, -2, 12);
            item.nameText = Text("Name", row, "빈 슬롯", small, SmallFontSize, TextAnchor.MiddleLeft, Color.white, 17, -3, 96, 10);
            item.levelText = Text("Level", row, string.Empty, small, SmallFontSize, TextAnchor.MiddleRight, Gold, 112, -3, 26, 10);
            item.levelDownButton = SmallButton("LevelDown", row, "-", 140, -1, 18, 14);
            item.levelUpButton = SmallButton("LevelUp", row, "+", 159, -1, 18, 14);
            item.actionButton = SmallButton("Action", row, "제거", 178, -1, 29, 14);
            item.actionText = item.actionButton.transform.Find("Label").GetComponent<Text>();
            return item;
        }

        // ---------------------------------------------------------------- 플레이어 테스트

        private static GameObject BuildPlayerPage(RectTransform page, DeveloperWindowView view)
        {
            Section(page, "빙의용 시체 생성", 0);
            string[] bodies = { "기사", "마법사", "암살자", "골렘" };
            view.corpseButtons = Row(page, "Corpse", bodies, -16);
            view.corpseStatusText = Text("CorpseStatus", page, "플레이어 옆에 빙의할 수 있는 시체를 만들어요.", small, SmallFontSize,
                TextAnchor.MiddleLeft, Muted, 0, -42, 424, 10);

            Section(page, "붕괴 수치 설정", -66);
            string[] values = { "100", "30", "10", "1" };
            view.collapseButtons = Row(page, "Collapse", values, -82);
            view.collapseStatusText = Text("CollapseStatus", page, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Muted, 0, -108, 424, 10);

            Section(page, "플레이어 무적", -132);
            view.invincibleButton = MenuButton("Invincible", page, "무적 OFF", name, NameFontSize);
            Place((RectTransform)view.invincibleButton.transform, new Vector2(0f, 1f), new Vector2(0f, -148f), new Vector2(100f, 20f));
            view.invincibleButtonText = view.invincibleButton.transform.Find("Label").GetComponent<Text>();
            view.invincibleStatusText = Text("InvincibleStatus", page, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Muted, 108, -153, 316, 10);

            Section(page, "빙의 스택 쌓기", -172);
            view.stackResetButton = SmallButton("StackReset", page, "전체 초기화", 340, -171, 84, 14);
            string[] stackLabels = { "기사 +5", "마법사 +5", "암살자 +5", "골렘 +5" };
            view.stackButtons = Row(page, "Stack", stackLabels, -188);
            view.stackStatusText = Text("StackStatus", page, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Muted, 0, -214, 424, 10);

            Section(page, "마우스 공격 (시험)", -236);
            view.mouseAimButton = MenuButton("MouseAim", page, "마우스 공격 OFF", name, NameFontSize);
            Place((RectTransform)view.mouseAimButton.transform, new Vector2(0f, 1f), new Vector2(0f, -252f), new Vector2(124f, 20f));
            view.mouseAimButtonText = view.mouseAimButton.transform.Find("Label").GetComponent<Text>();
            view.mouseAimStatusText = Text("MouseAimStatus", page, string.Empty, small, SmallFontSize, TextAnchor.MiddleLeft, Muted, 132, -257, 292, 10);
            return page.gameObject;
        }

        // ---------------------------------------------------------------- 붕괴 디버그(#688)

        private static GameObject BuildCollapseDebugPage(RectTransform page, DeveloperWindowView view)
        {
            Section(page, "붕괴 늘리기", 0);
            string[] labels = { "+10", "+30", "가득(+100)" };
            view.collapseAddButtons = Row(page, "CollapseAdd", labels, -16);
            Section(page, "붕괴 고정", -50);
            view.collapseFreezeButton = MenuButton("CollapseFreeze", page, "붕괴 고정 OFF", name, NameFontSize);
            Place((RectTransform)view.collapseFreezeButton.transform, new Vector2(0f, 1f), new Vector2(0f, -66f), new Vector2(124f, 20f));
            view.collapseFreezeButtonText = view.collapseFreezeButton.transform.Find("Label").GetComponent<Text>();
            view.collapseDebugStatusText = Text("CollapseDebugStatus", page, string.Empty, small, SmallFontSize,
                TextAnchor.MiddleLeft, Muted, 0, -96, 424, 10);
            return page.gameObject;
        }

        private static void Section(RectTransform page, string title, int y)
        {
            Text($"Section_{title}", page, title, name, NameFontSize, TextAnchor.MiddleLeft, Soul, 0, y, 200, 12);
            var line = Plain($"Line_{title}", page, SectionLine);
            Place(line, new Vector2(0f, 1f), new Vector2(0f, y - 13f), new Vector2(424f, 1f));
        }

        private static Button[] Row(RectTransform page, string prefix, string[] labels, int y)
        {
            var buttons = new Button[labels.Length];
            for (var i = 0; i < labels.Length; i++)
            {
                buttons[i] = MenuButton($"{prefix}_{i}", page, labels[i], name, NameFontSize);
                Place((RectTransform)buttons[i].transform, new Vector2(0f, 1f), new Vector2(i * 108f, y), new Vector2(100f, 20f));
            }
            return buttons;
        }

        // ---------------------------------------------------------------- 공통 요소

        /// <summary>메뉴 버튼과 같은 4상태 9-slice 그림을 쓰는 버튼. 키보드 이동(WASD)으로 선택이 움직이지 않게 탐색을 끈다.</summary>
        private static Button MenuButton(string objectName, Transform parent, string label, Font font, int size)
        {
            var rect = Sliced(objectName, parent, buttonNormal, Color.white);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = buttonSelected,
                selectedSprite = buttonNormal,
                pressedSprite = buttonPressed,
                disabledSprite = buttonDisabled,
            };
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var text = CreateShadowText("Label", rect, label, font, size, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        private static Button SmallButton(string objectName, Transform parent, string label, int x, int y, int width, int height)
        {
            var button = MenuButton(objectName, parent, label, small, SmallFontSize);
            Place((RectTransform)button.transform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
            return button;
        }

        private static Text Text(string objectName, Transform parent, string value, Font font, int size, TextAnchor anchor,
            Color color, int x, int y, int width, int height)
        {
            var text = CreateShadowText(objectName, parent, value, font, size, anchor, color);
            Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
            return text;
        }

        private static Image Icon(RectTransform parent, int x, int y, int size)
        {
            var rect = CreateRect("Icon", parent);
            Place(rect, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(size, size));
            var image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private static RectTransform Sliced(string objectName, Transform parent, Sprite sprite, Color color)
        {
            var rect = CreateRect(objectName, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = OneToOneSliceMultiplier;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Plain(string objectName, Transform parent, Color color)
        {
            var rect = CreateRect(objectName, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = whiteSprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Sprite Art(string file) => Require<Sprite>($"{ArtRoot}/{file}.png");

        private static T Require<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidDataException($"[DeveloperWindow] 에셋을 찾지 못했습니다: {path}");
            return asset;
        }
    }
}
