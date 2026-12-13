using System;
using System.IO;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using SoulShift.SkillsIntegration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;
using Object = UnityEngine.Object;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > UI 메뉴로 스킬 선택·교체 패널(SkillSelectionPanel.prefab)과 확인용 SkillSelectionTest Scene을 만든다(#129).
    /// 패널은 공통 화면 패널(CreateScreenPanel)이고, GameFlow·선택 세션은 Scene 오브젝트라 배치한 Scene에서 연결한다.
    /// 확인용 Scene에는 UI 확인용 스킬 12종 데이터(테스트 전용, 효과 없음)를 만들어 쓴다. 실제 스킬 데이터는 C 담당이다.
    /// 다시 실행하면 같은 경로의 결과물을 덮어쓴다.
    /// </summary>
    public static class SkillSelectionPanelGenerator
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/SkillSelectionPanel.prefab";
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/HUD.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string TestScenePath = "Assets/Scenes/Test/SkillSelectionTest.unity";
        private const string TestDataFolder = "Assets/Scenes/Test/SkillSelection";
        private const string Art = SkillSelectionAssetImporter.ArtRoot;

        // 패널 크기와 배치(640x360 기준, 모두 정수). 원본 에셋은 2배라 9-slice도 절반으로 그린다.
        // #752: 후보가 3장(C PlayerSkillSelectionBinding.VisibleSkillCandidates)이라 패널을 3장에 맞게 줄였다.
        // 안쪽 테두리 선은 패널 가장자리에서 24px 안쪽이다. 카드·안내·버튼·조작 안내는 모두 그 안에 둔다.
        private static readonly Vector2 PanelSize = new Vector2(440f, 284f);
        private static readonly Vector2 CardSize = new Vector2(110f, 180f); // 보스 상자 선택창 카드(#461). 스킬 선택 카드와 따로 둔다.
        // 높이 168: 가장 긴 스킬 설명(골렘 바위 돌진 Lv1, 4줄+줄바꿈 1줄 = 64px)이 설명 칸(높이-104)에 들어간다. 시험(EveryRealSkillDescriptionFitsInsideCard)이 지킨다.
        private static readonly Vector2 ChooseCardSize = new Vector2(120f, 168f);
        private static readonly Vector2 ReplaceCardSize = ChooseCardSize;
        private static readonly Vector2 ReplaceGroupSize = new Vector2(420f, 284f);
        private static readonly Vector2 ButtonSize = new Vector2(70f, 18f);
        private const int ChooseCardCount = 3;
        private const int CardGap = 8;
        private const int ContentWidth = ChooseCardCount * 120 + (ChooseCardCount - 1) * CardGap; // 376
        private const int ContentX = (440 - ContentWidth) / 2; // 32
        private const int CardsY = 44; // 제목(24~40) 바로 아래
        private const int HintY = CardsY + 168 + 4; // 216
        private const int ButtonY = HintY + 12; // 228
        private const int KeyGuideY = ButtonY + 20; // 248. 아래 끝 258 ≤ 안쪽 테두리 260.
        private const int ChooseCancelX = (440 - 70) / 2; // 185. 선택 화면 아래 가운데. 리롤 버튼이 보이면 컨트롤러가 둘을 함께 가운데로 맞춘다.
        private const int ReplaceCardX = 23;
        private const int ReplaceButtonX = 130;
        private const int ReplaceCancelX = 220;
        private const int FullMessageX = 174; // 교체 화면 위쪽 "가득 찼습니다" 메시지(#634). 보유 스킬 라벨 바로 위.
        private const int FullMessageY = 44;
        private const float SlotSize = 32f;
        private const float SlotGap = 12f;
        private const int SortingOrder = 90; // PAUSE(100) 아래, HUD 위.

        // Image.pixelsPerUnit = 스프라이트 PPU(32) / Canvas 기준 PPU(100) × 배수. 테두리를 원본의 절반으로 그리려면 배수 = 2 × 100 / 32.
        private const float HalfScaleSliceMultiplier = 2f * 100f / 32f;

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color AccentColor = new Color(0.45f, 0.95f, 0.9f, 1f);
        private static readonly Color HintColor = new Color(0.7f, 0.8f, 0.85f, 1f);
        private static readonly Color KeyGuideColor = new Color(0.55f, 0.65f, 0.72f, 1f);

        private static readonly string[] BodyIds = { "knight", "mage", "assassin", "golem" };
        private static readonly string[] CrestFiles = { "Knight", "Mage", "Assassin", "Golem" };

        private static Font smallFont;
        private static Font nameFont;

        // ---------------------------------------------------------------- 메뉴

        [MenuItem("Tools/SoulShift/UI/Create Skill Selection Panel and Test Scene", priority = 3)]
        public static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // 새 Scene을 먼저 열고 에셋을 불러야 연결이 비지 않는다(MainSceneBuilder와 같은 이유).
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);

            var skills = CreateTestSkills();
            var catalog = CreateTestCatalog(skills);

            CreateCamera();
            var flow = CreateGameFlow();
            var player = CreateTestPlayer(flow, catalog);
            var canvas = CreateCanvas();

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath), canvas.transform);
            var hudController = hud.GetComponent<HUDController>();
            SetSerialized(hudController, "gameFlow", flow);
            SetSerialized(hudController, "player", player.GetComponent<PlayerStateController>());

            var panel = BuildPanel(canvas.transform);
            EnsureFolder(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAssetAndConnect(panel, PrefabPath, InteractionMode.AutomatedAction);

            // Scene 오브젝트 참조는 Prefab에 저장되지 않으므로 저장 후 Scene 인스턴스에만 연결한다.
            var controller = panel.GetComponent<SkillSelectionController>();
            SetSerialized(controller, "gameFlow", flow);
            SetSerialized(controller, "selection", player.GetComponent<PlayerSkillSelectionBinding>());

            var debug = new GameObject("SkillSelectionDebug").AddComponent<SkillSelectionDebugPanel>();
            SetSerialized(debug, "selection", player.GetComponent<PlayerSkillSelectionBinding>());
            SetSerialized(debug, "catalog", catalog);
            SetObjects(debug, "fillSkills", skills);

            EditorSceneManager.SaveScene(scene, TestScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SkillSelection] 생성 완료: {PrefabPath}, {TestScenePath}. " +
                      "Play → 오른쪽 StartGame → 왼쪽 '빙의' 버튼으로 선택 화면, '10칸 채우기' 뒤 기사 빙의로 교체 화면을 확인한다.");
        }

        /// <summary>기존 프리팹의 참조와 Scene 오버라이드를 보존하며 #289 UI만 갱신한다.</summary>
        [MenuItem("Tools/SoulShift/UI/Upgrade Skill Selection to Five Cards", priority = 4)]
        public static void UpgradeExistingAssets()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var controller = root.GetComponent<SkillSelectionController>();
                var so = new SerializedObject(controller);
                var frame = (RectTransform)root.transform.Find("Frame");
                frame.sizeDelta = PanelSize;
                var choose = frame.Find("ChooseGroup");
                var row = (RectTransform)choose.Find("Cards");
                PlaceTopLeft(row, 19, 44, 582, (int)CardSize.y);
                row.GetComponent<HorizontalLayoutGroup>().spacing = 8f;
                var cards = so.FindProperty("cards");
                cards.arraySize = 5;
                for (var index = 0; index < 5; index++)
                {
                    var card = row.Find($"Card_{index}");
                    if (card == null)
                        WriteCard(cards.GetArrayElementAtIndex(index), CreateCard($"Card_{index}", row, 0, 0, CardSize, true));
                    else
                        UpgradePips((RectTransform)card, cards.GetArrayElementAtIndex(index));
                }
                var replace = (RectTransform)frame.Find("ReplaceGroup");
                Place(replace, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 284f));
                var newCard = (RectTransform)replace.Find("NewSkillCard");
                PlaceTopLeft(newCard, 33, 44, (int)ReplaceCardSize.x, (int)ReplaceCardSize.y);
                UpgradePips(newCard, so.FindProperty("newSkillCard"));
                PlaceTopLeft((RectTransform)replace.Find("ReplaceButton"), 130, 246, (int)ButtonSize.x, (int)ButtonSize.y);
                PlaceTopLeft((RectTransform)replace.Find("CancelButton"), 220, 246, (int)ButtonSize.x, (int)ButtonSize.y);
                PlaceTopLeft((RectTransform)choose.Find("Hint"), 24, 230, 572, 10);
                var oldConfirm = choose.Find("ConfirmButton") as RectTransform; // #634에서 삭제된 버튼. 옛 프리팹에만 있다.
                if (oldConfirm != null) PlaceTopLeft(oldConfirm, 275, 246, (int)ButtonSize.x, (int)ButtonSize.y);
                var chooseCancel = choose.Find("CancelButton") as RectTransform;
                if (chooseCancel != null) PlaceTopLeft(chooseCancel, ChooseCancelX, 246, (int)ButtonSize.x, (int)ButtonSize.y);
                so.FindProperty("maxCandidates").intValue = 5;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            CreateTestSkills();
            AssetDatabase.SaveAssets();
            Debug.Log("[SkillSelection] Updated existing prefab: 5 cards, 10 pips, 10-level test descriptions.");
        }

        /// <summary>
        /// 기존 SkillSelectionPanel.prefab을 #634 흐름으로 바꾼다: 선택 확정 버튼 삭제, 취소 버튼을 가운데로,
        /// 교체 버튼 이름을 "버리기"로, 교체 화면 위쪽에 "가득 찼습니다" 메시지 추가. 여러 번 실행해도 같다.
        /// Main의 패널은 Prefab 인스턴스라 다시 배치하지 않아도 함께 바뀐다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply Skill Selection Instant Pick (#634)", priority = 5)]
        public static void ApplyInstantPick()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var so = new SerializedObject(root.GetComponent<SkillSelectionController>());

                var choose = (RectTransform)root.transform.Find("Frame/ChooseGroup");
                var oldConfirm = choose.Find("ConfirmButton");
                if (oldConfirm != null) Object.DestroyImmediate(oldConfirm.gameObject);
                PlaceTopLeft((RectTransform)choose.Find("CancelButton"), ChooseCancelX, 246, (int)ButtonSize.x, (int)ButtonSize.y);

                var replace = (RectTransform)root.transform.Find("Frame/ReplaceGroup");
                var replaceButton = replace.Find("ReplaceButton");
                var label = replaceButton.GetComponentsInChildren<Text>(true);
                foreach (var text in label) text.text = "버리기"; // 그림자는 컴포넌트라 글자는 하나
                var info = (RectTransform)replace.Find("Info");
                PlaceTopLeft(info, 160, 164, 236, 40);

                var fullTransform = replace.Find("FullMessage") as RectTransform;
                Text full;
                if (fullTransform == null)
                {
                    full = CreateShadowText("FullMessage", replace, "스킬 칸이 가득 찼습니다.", smallFont, SmallFontSize, TextAnchor.MiddleLeft, AccentColor);
                    fullTransform = full.rectTransform;
                }
                else
                {
                    full = fullTransform.GetComponent<Text>();
                }

                PlaceTopLeft(fullTransform, FullMessageX, FullMessageY, 208, 10);
                so.FindProperty("replaceFullText").objectReferenceValue = full;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[SkillSelection] Applied instant pick (#634): removed choose confirm button, '버리기' button, full message.");
        }

        /// <summary>기존 프리팹의 참조와 Scene 오버라이드를 보존하며 일반 선택창 취소 버튼(AD-SK02, #428)만 추가한다.</summary>
        [MenuItem("Tools/SoulShift/UI/Add Skill Selection Cancel Button", priority = 5)]
        public static void AddSelectionCancelButton()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var controller = root.GetComponent<SkillSelectionController>();
                var so = new SerializedObject(controller);
                var choose = (RectTransform)root.transform.Find("Frame/ChooseGroup");
                var cancel = choose.Find("CancelButton") as RectTransform;
                Button button;
                if (cancel == null)
                {
                    button = CreateButton("CancelButton", choose, "취소", ChooseCancelX, 246);
                }
                else
                {
                    button = cancel.GetComponent<Button>();
                    PlaceTopLeft(cancel, ChooseCancelX, 246, (int)ButtonSize.x, (int)ButtonSize.y);
                }

                so.FindProperty("chooseCancelButton").objectReferenceValue = button;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[SkillSelection] Added choose-screen cancel button (AD-SK02).");
        }

        /// <summary>
        /// 기존 SkillSelectionPanel.prefab에 조작 키 안내 한 줄(#367)만 더한다. 다른 오브젝트·참조는 그대로이고 여러 번 실행해도 같다.
        /// Main의 패널은 Prefab 인스턴스라 다시 배치하지 않아도 함께 바뀐다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply Skill Selection Key Guide (existing prefab)", priority = 5)]
        public static void ApplyKeyGuide()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var frame = (RectTransform)root.transform.Find("Frame");
                if (frame == null) throw new System.InvalidOperationException("[SkillSelection] Frame이 없습니다.");
                var so = new SerializedObject(root.GetComponent<SkillSelectionController>());
                EnsureKeyGuide(frame, so);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
        }

        // 패널 아래 버튼 줄 밑에 화면별 조작 키를 한 줄로 보여 준다. 문구는 컨트롤러 Inspector 값이다.
        private static void EnsureKeyGuide(RectTransform frame, SerializedObject so)
        {
            var guide = frame.Find("KeyGuide") is RectTransform existing ? existing.GetComponent<Text>()
                : CreateShadowText("KeyGuide", frame, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleCenter, KeyGuideColor);
            guide.color = KeyGuideColor;
            PlaceTopLeft(guide.rectTransform, ContentX, KeyGuideY, ContentWidth, 10);
            so.FindProperty("keyGuideText").objectReferenceValue = guide;
        }

        /// <summary>
        /// #752: 기존 SkillSelectionPanel.prefab을 카드 3장 배치로 바꾼다. 참조·오브젝트는 그대로 두고 크기와 위치만 바꾸며 여러 번 실행해도 같다.
        /// 패널 620×284 → 440×284, 카드 110×180 → 120×168, 안내·버튼·조작 안내를 안쪽 테두리 안으로 올린다.
        /// 4·5번째 카드 오브젝트는 지우지 않고 표시 최대 수(maxCandidates)를 3으로 둔다.
        /// Main의 패널은 Prefab 인스턴스라 다시 배치하지 않아도 함께 바뀐다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Apply Skill Selection Three-Card Layout (#752)", priority = 5)]
        public static void ApplyThreeCardLayout()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var so = new SerializedObject(root.GetComponent<SkillSelectionController>());
                var frame = (RectTransform)root.transform.Find("Frame");
                frame.sizeDelta = PanelSize;

                var choose = (RectTransform)frame.Find("ChooseGroup");
                var row = (RectTransform)choose.Find("Cards");
                PlaceTopLeft(row, ContentX, CardsY, ContentWidth, (int)ChooseCardSize.y);
                row.GetComponent<HorizontalLayoutGroup>().spacing = CardGap;
                foreach (RectTransform card in row) RelayoutCard(card, ChooseCardSize);
                PlaceTopLeft((RectTransform)choose.Find("Hint"), ContentX, HintY, ContentWidth, 10);
                PlaceTopLeft((RectTransform)choose.Find("CancelButton"), ChooseCancelX, ButtonY, (int)ButtonSize.x, (int)ButtonSize.y);

                var replace = (RectTransform)frame.Find("ReplaceGroup");
                Place(replace, new Vector2(0.5f, 0.5f), Vector2.zero, ReplaceGroupSize);
                var newCard = (RectTransform)replace.Find("NewSkillCard");
                PlaceTopLeft(newCard, ReplaceCardX, CardsY, (int)ReplaceCardSize.x, (int)ReplaceCardSize.y);
                RelayoutCard(newCard, ReplaceCardSize);
                PlaceTopLeft((RectTransform)replace.Find("ReplaceButton"), ReplaceButtonX, ButtonY, (int)ButtonSize.x, (int)ButtonSize.y);
                PlaceTopLeft((RectTransform)replace.Find("CancelButton"), ReplaceCancelX, ButtonY, (int)ButtonSize.x, (int)ButtonSize.y);

                EnsureKeyGuide(frame, so);
                so.FindProperty("maxCandidates").intValue = ChooseCardCount;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[SkillSelection] Applied three-card layout (#752): panel 440x284, cards 120x168.");
        }

        // CreateCard와 같은 규칙으로 카드 안 요소를 새 크기에 맞춘다(위쪽 왼쪽 기준이라 폭이 바뀌면 가운데 요소를 다시 놓는다).
        private static void RelayoutCard(RectTransform card, Vector2 size)
        {
            card.sizeDelta = size;
            var width = (int)size.x;
            if (card.Find("Icon") is RectTransform icon) PlaceTopLeft(icon, (width - 32) / 2, 18, 32, 32);
            if (card.Find("Name") is RectTransform name) PlaceTopLeft(name, 6, 54, width - 12, 12);
            if (card.Find("Level") is RectTransform level) PlaceTopLeft(level, 6, 68, width - 12, 10);
            var pipStart = (width - (SkillDefinition.MaxLevel * 7 - 2)) / 2;
            for (var index = 0; index < SkillDefinition.MaxLevel; index++)
            {
                if (card.Find($"Pip_{index + 1}") is RectTransform pip) PlaceTopLeft(pip, pipStart + index * 7, 82, 5, 5);
            }
            if (card.Find("Description") is RectTransform description)
                PlaceTopLeft(description, 16, 94, width - 32, (int)size.y - 104);
        }

        private static void UpgradePips(RectTransform card, SerializedProperty property)
        {
            card.sizeDelta = CardSize;
            PlaceTopLeft((RectTransform)card.Find("Description"), 16, 94, (int)CardSize.x - 32, (int)CardSize.y - 104);
            var pips = property.FindPropertyRelative("levelPips");
            pips.arraySize = SkillDefinition.MaxLevel;
            var start = ((int)card.sizeDelta.x - (SkillDefinition.MaxLevel * 7 - 2)) / 2;
            for (var index = 0; index < pips.arraySize; index++)
            {
                var pip = card.Find($"Pip_{index + 1}") as RectTransform;
                if (pip == null) pip = CreateImage($"Pip_{index + 1}", card, ArtSprite("SoulUI_LevelPip_Empty_v1"));
                PlaceTopLeft(pip, start + index * 7, 82, 5, 5);
                pips.GetArrayElementAtIndex(index).objectReferenceValue = pip.GetComponent<Image>();
            }
        }

        // ---------------------------------------------------------------- 보스 상자 선택창(#461)

        private const string ChestPrefabPath = "Assets/_Project/Prefabs/UI/ChestSelectionPanel.prefab";
        private const string HudArt = "Assets/_Project/Art/UI/HUD_v2";
        private static readonly Vector2 ChestPanelSize = new Vector2(400f, 284f);

        // 순서는 EnvironmentAttackKind(#456)와 같다. 설명은 01 §12·§18.2의 보스 환경 공격 규칙을 줄인 것이다(시험 문구).
        private static readonly (string name, string description, string icon)[] ChestOptions =
        {
            ("화로 불꽃", "화면 안 적 자리에 불꽃 장판 4개. 1초 뒤 터져 범위 안 적에게 피해.", "BrazierFlame"),
            ("감시 광선", "화면 안 적 높이에 가로 광선 5줄. 1.2초 뒤 범위 안 적에게 피해.", "SurveillanceBeams"),
            ("영혼 균열", "가장 가까운 적 방향으로 부채꼴 균열 3갈래. 1초 뒤 범위 안 적에게 피해.", "SoulRift"),
        };

        /// <summary>
        /// 보스 상자 일회용 환경 공격 선택창 Prefab을 만든다. 스킬 선택창과 같은 그림(판·카드·버튼)을 쓴다.
        /// Scene에는 두지 않는다. Main 배치와 상자·보유·슬롯 연결은 #448·#456·#453 병합 후 따로 한다.
        /// </summary>
        [MenuItem("Tools/SoulShift/UI/Create Chest Selection Panel Prefab", priority = 6)]
        public static void CreateChestSelectionPrefab()
        {
            smallFont = LoadPixelFont(SmallFontPath);
            nameFont = LoadPixelFont(NameFontPath);
            // 루트 Canvas는 overrideSorting 값을 무시하므로(저장되면 0), 임시 부모 Canvas 아래에서 만들어
            // 정렬 덮어쓰기(90)가 Prefab에 저장되게 한다. 스킬 선택창 Prefab과 같은 설정이다.
            var parent = new GameObject("ChestSelectionTempCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var root = BuildChestPanel(parent.transform);
                Directory.CreateDirectory(Path.GetDirectoryName(ChestPrefabPath));
                if (PrefabUtility.SaveAsPrefabAsset(root.gameObject, ChestPrefabPath) == null)
                    throw new InvalidOperationException($"Prefab 저장에 실패했습니다: {ChestPrefabPath}");
            }
            finally { Object.DestroyImmediate(parent); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ChestSelection] Prefab 생성: {ChestPrefabPath}");
        }

        private static RectTransform BuildChestPanel(Transform canvas)
        {
            var root = CreateScreenPanel("ChestSelectionPanel", canvas, DimColor, SortingOrder);
            var controller = root.gameObject.AddComponent<ChestSelectionController>();

            var frame = CreateSliced("Frame", root, ArtSprite("SoulUI_SkillPanel_9Slice_v1"));
            Place(frame, new Vector2(0.5f, 0.5f), Vector2.zero, ChestPanelSize);
            var title = CreateShadowText("Title", frame, "보스 상자", nameFont, NameFontSize, TextAnchor.MiddleLeft, Color.white);
            PlaceTopLeft(title.rectTransform, 30, 24, 200, 16);

            // 110px 카드 3장 + 8px 간격 2개(346px)를 판 가운데에.
            var cards = new SkillCardView[ChestOptions.Length];
            var startX = ((int)ChestPanelSize.x - (3 * (int)CardSize.x + 2 * 8)) / 2;
            for (var index = 0; index < cards.Length; index++)
            {
                cards[index] = CreateCard($"Card_{index}", frame, startX + index * ((int)CardSize.x + 8), 44, CardSize, true);
                cards[index].button.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            var width = (int)ChestPanelSize.x - 48;
            var hint = CreateShadowText("Hint", frame, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleCenter, HintColor);
            PlaceTopLeft(hint.rectTransform, 24, 230, width, 10);
            var center = (int)ChestPanelSize.x / 2;
            var confirm = CreateButton("ConfirmButton", frame, "선택", center - (int)ButtonSize.x - 5, 246);
            var close = CreateButton("CloseButton", frame, "닫기", center + 5, 246);
            confirm.navigation = new Navigation { mode = Navigation.Mode.None };
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            var guide = CreateShadowText("KeyGuide", frame, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleCenter, KeyGuideColor);
            PlaceTopLeft(guide.rectTransform, 24, 266, width, 10);

            var so = new SerializedObject(controller);
            so.FindProperty("panel").objectReferenceValue = root.GetComponent<UIPanel>();
            var cardsProperty = so.FindProperty("cards");
            cardsProperty.arraySize = cards.Length;
            for (var index = 0; index < cards.Length; index++) WriteCard(cardsProperty.GetArrayElementAtIndex(index), cards[index]);
            so.FindProperty("confirmButton").objectReferenceValue = confirm;
            so.FindProperty("closeButton").objectReferenceValue = close;
            so.FindProperty("hintText").objectReferenceValue = hint;
            so.FindProperty("keyGuideText").objectReferenceValue = guide;
            so.FindProperty("cardNormal").objectReferenceValue = ArtSprite("SoulUI_CandidateCard_Normal_9Slice_v1");
            so.FindProperty("cardChosen").objectReferenceValue = ArtSprite("SoulUI_CandidateCard_Hover_9Slice_v1");
            so.FindProperty("coinIcon").objectReferenceValue = ArtSprite("SoulUI_Coin100_v1");
            var options = so.FindProperty("options");
            options.arraySize = ChestOptions.Length;
            for (var index = 0; index < ChestOptions.Length; index++)
            {
                var option = options.GetArrayElementAtIndex(index);
                option.FindPropertyRelative("displayName").stringValue = ChestOptions[index].name;
                option.FindPropertyRelative("description").stringValue = ChestOptions[index].description;
                var iconPath = $"{HudArt}/SoulUI_ItemIcon_{ChestOptions[index].icon}_Large_v1.png";
                var icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
                if (icon == null) throw new InvalidDataException($"[ChestSelection] 아이콘을 찾지 못했습니다: {iconPath}");
                option.FindPropertyRelative("icon").objectReferenceValue = icon;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        // ---------------------------------------------------------------- 패널

        private static GameObject BuildPanel(Transform canvas)
        {
            var root = CreateScreenPanel("SkillSelectionPanel", canvas, DimColor, SortingOrder);
            var controller = root.gameObject.AddComponent<SkillSelectionController>();

            var frame = CreateSliced("Frame", root, ArtSprite("SoulUI_SkillPanel_9Slice_v1"));
            Place(frame, new Vector2(0.5f, 0.5f), Vector2.zero, PanelSize);

            var crest = CreateImage("Crest", frame, null);
            PlaceTopLeft(crest, 30, 24, 16, 16);
            var title = CreateShadowText("Title", frame, "스킬 선택", nameFont, NameFontSize, TextAnchor.MiddleLeft, Color.white);
            PlaceTopLeft(title.rectTransform, 50, 24, 200, 16);

            var crests = new BodyCrest[BodyIds.Length];
            for (var index = 0; index < BodyIds.Length; index++)
            {
                crests[index] = new BodyCrest
                {
                    bodyId = BodyIds[index],
                    sprite = ArtSprite($"SoulUI_BodyCrest_{CrestFiles[index]}_v1")
                };
            }

            // 선택 화면: 카드 3장 + 안내 + 취소(리롤) 버튼(#752)
            var choose = CreateRect("ChooseGroup", frame);
            Stretch(choose);
            // 120px 카드 3장 + 8px 간격 2개. 1~2장 및 코인 1장도 가운데 정렬한다.
            var cardRow = CreateRect("Cards", choose);
            PlaceTopLeft(cardRow, ContentX, CardsY, ContentWidth, (int)ChooseCardSize.y);
            var layout = cardRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = CardGap;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var cards = new SkillCardView[ChooseCardCount];
            for (var index = 0; index < cards.Length; index++)
            {
                cards[index] = CreateCard($"Card_{index}", cardRow, 0, 0, ChooseCardSize, true);
            }

            var hint = CreateShadowText("Hint", choose, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleCenter, HintColor);
            PlaceTopLeft(hint.rectTransform, ContentX, HintY, ContentWidth, 10);
            var chooseCancel = CreateButton("CancelButton", choose, "취소", ChooseCancelX, ButtonY); // AD-SK02(#428)

            // 교체 화면: 새 스킬 카드 + 보유 10칸 + 안내 + 교체·취소
            var replace = CreateRect("ReplaceGroup", frame);
            Place(replace, new Vector2(0.5f, 0.5f), Vector2.zero, ReplaceGroupSize);
            var newCard = CreateCard("NewSkillCard", replace, ReplaceCardX, CardsY, ReplaceCardSize, false);

            var owned = CreateShadowText("OwnedLabel", replace, "보유 스킬", smallFont, SmallFontSize, TextAnchor.MiddleLeft, HintColor);
            PlaceTopLeft(owned.rectTransform, 174, 58, 208, 10);
            var slots = new SkillSlotView[SkillInventory.Capacity];
            for (var index = 0; index < slots.Length; index++)
            {
                var column = index % 5;
                var row = index / 5;
                slots[index] = CreateSlot($"Slot_{index:00}", replace,
                    174 + column * (int)(SlotSize + SlotGap), 72 + row * (int)(SlotSize + SlotGap));
            }

            var full = CreateShadowText("FullMessage", replace, "스킬 칸이 가득 찼습니다.", smallFont, SmallFontSize, TextAnchor.MiddleLeft, AccentColor);
            PlaceTopLeft(full.rectTransform, FullMessageX, FullMessageY, 208, 10);
            var info = CreateShadowText("Info", replace, string.Empty, smallFont, SmallFontSize, TextAnchor.UpperCenter, HintColor);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceTopLeft(info.rectTransform, 160, 164, 236, 40);
            var replaceConfirm = CreateButton("ReplaceButton", replace, "버리기", ReplaceButtonX, ButtonY);
            var replaceCancel = CreateButton("CancelButton", replace, "취소", ReplaceCancelX, ButtonY);

            choose.gameObject.SetActive(false);
            replace.gameObject.SetActive(false);

            var so = new SerializedObject(controller);
            so.FindProperty("maxCandidates").intValue = ChooseCardCount;
            so.FindProperty("panel").objectReferenceValue = root.GetComponent<UIPanel>();
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("crestImage").objectReferenceValue = crest.GetComponent<Image>();
            so.FindProperty("chooseGroup").objectReferenceValue = choose.gameObject;
            so.FindProperty("chooseCancelButton").objectReferenceValue = chooseCancel;
            so.FindProperty("chooseHintText").objectReferenceValue = hint;
            so.FindProperty("replaceGroup").objectReferenceValue = replace.gameObject;
            so.FindProperty("replaceInfoText").objectReferenceValue = info;
            so.FindProperty("replaceFullText").objectReferenceValue = full;
            so.FindProperty("replaceConfirmButton").objectReferenceValue = replaceConfirm;
            so.FindProperty("replaceCancelButton").objectReferenceValue = replaceCancel;
            EnsureKeyGuide(frame, so);
            so.FindProperty("cardNormal").objectReferenceValue = ArtSprite("SoulUI_CandidateCard_Normal_9Slice_v1");
            so.FindProperty("cardChosen").objectReferenceValue = ArtSprite("SoulUI_CandidateCard_Hover_9Slice_v1");
            so.FindProperty("slotNormal").objectReferenceValue = ArtSprite("SoulUI_ReplaceSlot_Normal_v1");
            so.FindProperty("slotReplace").objectReferenceValue = ArtSprite("SoulUI_ReplaceSlot_Replace_v1");
            so.FindProperty("pipFilled").objectReferenceValue = ArtSprite("SoulUI_LevelPip_Filled_v1");
            so.FindProperty("pipEmpty").objectReferenceValue = ArtSprite("SoulUI_LevelPip_Empty_v1");
            so.FindProperty("coinIcon").objectReferenceValue = ArtSprite("SoulUI_Coin100_v1");

            var crestArray = so.FindProperty("bodyCrests");
            crestArray.arraySize = crests.Length;
            for (var index = 0; index < crests.Length; index++)
            {
                var element = crestArray.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("bodyId").stringValue = crests[index].bodyId;
                element.FindPropertyRelative("sprite").objectReferenceValue = crests[index].sprite;
            }

            WriteCards(so.FindProperty("cards"), cards);
            WriteCard(so.FindProperty("newSkillCard"), newCard);
            var slotArray = so.FindProperty("slots");
            slotArray.arraySize = slots.Length;
            for (var index = 0; index < slots.Length; index++)
            {
                var element = slotArray.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("button").objectReferenceValue = slots[index].button;
                element.FindPropertyRelative("frame").objectReferenceValue = slots[index].frame;
                element.FindPropertyRelative("icon").objectReferenceValue = slots[index].icon;
                element.FindPropertyRelative("levelText").objectReferenceValue = slots[index].levelText;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return root.gameObject;
        }

        /// <summary>
        /// 후보 카드. 위에서부터 NEW 배지, 아이콘(32), 이름, 레벨 변화, 레벨 점 10개, 효과 설명.
        /// clickable이면 카드 전체가 버튼이다(교체 화면의 새 스킬 카드는 보여 주기만 한다).
        /// </summary>
        private static SkillCardView CreateCard(string name, Transform parent, int x, int y, Vector2 size, bool clickable)
        {
            var frame = CreateSliced(name, parent, ArtSprite("SoulUI_CandidateCard_Normal_9Slice_v1"));
            PlaceTopLeft(frame, x, y, (int)size.x, (int)size.y);
            var view = new SkillCardView { frame = frame.GetComponent<Image>() };

            if (clickable)
            {
                view.frame.raycastTarget = true;
                // 선택(Selected) 상태 그림은 비워 둔다. 고른 카드는 컨트롤러가 sprite를 바꿔 표시하는데,
                // Selected 그림이 있으면 클릭 직후 그 그림이 덮어써 고른 표시가 안 보인다.
                view.button = AddSpriteSwapButton(frame.gameObject, view.frame,
                    ArtSprite("SoulUI_CandidateCard_Hover_9Slice_v1"), ArtSprite("SoulUI_CandidateCard_Hover_9Slice_v1"), null);
            }

            // NEW 배지 그림은 16px 폭발 모양이라 글자를 얹으면 읽히지 않는다. 그림만 두고 문구는 레벨 줄("새 스킬")이 맡는다.
            var badge = CreateImage("NewBadge", frame, ArtSprite("SoulUI_NewBadgeBlank_v1"));
            PlaceTopLeft(badge, 2, 6, 32, 16);
            view.newBadge = badge.gameObject;

            var icon = CreateImage("Icon", frame, null);
            PlaceTopLeft(icon, (int)(size.x - 32f) / 2, 18, 32, 32);
            view.icon = icon.GetComponent<Image>();

            view.nameText = CreateShadowText("Name", frame, string.Empty, nameFont, NameFontSize, TextAnchor.MiddleCenter, Color.white);
            PlaceTopLeft(view.nameText.rectTransform, 6, 54, (int)size.x - 12, 12);
            view.levelText = CreateShadowText("Level", frame, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleCenter, AccentColor);
            PlaceTopLeft(view.levelText.rectTransform, 6, 68, (int)size.x - 12, 10);

            // 최대 레벨 수만큼 5px 점과 2px 간격을 카드 중앙에 배치한다.
            view.levelPips = new Image[SkillDefinition.MaxLevel];
            var pipStart = ((int)size.x - (SkillDefinition.MaxLevel * 7 - 2)) / 2;
            for (var index = 0; index < view.levelPips.Length; index++)
            {
                var pip = CreateImage($"Pip_{index + 1}", frame, ArtSprite("SoulUI_LevelPip_Empty_v1"));
                PlaceTopLeft(pip, pipStart + index * 7, 82, 5, 5);
                view.levelPips[index] = pip.GetComponent<Image>();
            }

            view.descriptionText = CreateShadowText("Description", frame, string.Empty, smallFont, SmallFontSize, TextAnchor.UpperLeft, HintColor);
            view.descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceTopLeft(view.descriptionText.rectTransform, 16, 94, (int)size.x - 32, (int)size.y - 104); // 안쪽 테두리 선(약 12px)에서 띄운다.
            return view;
        }

        /// <summary>교체 화면의 보유 스킬 칸. 틀(32) 안쪽 24x24에 아이콘, 오른쪽 아래에 레벨.</summary>
        private static SkillSlotView CreateSlot(string name, Transform parent, int x, int y)
        {
            var normal = ArtSprite("SoulUI_ReplaceSlot_Normal_v1");
            var hover = ArtSprite("SoulUI_ReplaceSlot_Hover_v1");
            var frame = CreateImage(name, parent, normal);
            PlaceTopLeft(frame, x, y, (int)SlotSize, (int)SlotSize);
            var view = new SkillSlotView { frame = frame.GetComponent<Image>() };
            view.frame.raycastTarget = true;
            view.button = AddSpriteSwapButton(frame.gameObject, view.frame, hover, hover, null);

            var icon = CreateImage("Icon", frame, null);
            Stretch(icon, 4f);
            view.icon = icon.GetComponent<Image>();
            view.levelText = CreateShadowText("Level", frame, string.Empty, smallFont, SmallFontSize, TextAnchor.LowerRight, Color.white);
            Stretch(view.levelText.rectTransform, 3f);
            return view;
        }

        private static Button CreateButton(string name, Transform parent, string label, int x, int y)
        {
            var image = CreateSliced(name, parent, ArtSprite("SoulUI_Button_Normal_9Slice_v1"));
            PlaceTopLeft(image, x, y, (int)ButtonSize.x, (int)ButtonSize.y);
            var graphic = image.GetComponent<Image>();
            graphic.raycastTarget = true;
            var hover = ArtSprite("SoulUI_Button_Hover_9Slice_v1");
            var button = AddSpriteSwapButton(image.gameObject, graphic, hover, ArtSprite("SoulUI_Button_Pressed_9Slice_v1"), hover);
            var text = CreateShadowText("Label", image, label, nameFont, NameFontSize, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        private static Button AddSpriteSwapButton(GameObject go, Image target, Sprite highlighted, Sprite pressed, Sprite selected)
        {
            var button = go.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = highlighted,
                pressedSprite = pressed,
                selectedSprite = selected,
                disabledSprite = null
            };
            return button;
        }

        private static RectTransform CreateImage(string name, Transform parent, Sprite sprite)
        {
            var rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.enabled = sprite != null;
            return rect;
        }

        // 원본 2배 에셋의 9-slice를 화면에서 절반 두께로 그린다.
        private static RectTransform CreateSliced(string name, Transform parent, Sprite sprite)
        {
            var rect = CreateImage(name, parent, sprite);
            var image = rect.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = HalfScaleSliceMultiplier;
            image.fillCenter = true;
            return rect;
        }

        private static void PlaceTopLeft(RectTransform rect, int x, int y, int width, int height)
        {
            Place(rect, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, height));
        }

        private static void WriteCards(SerializedProperty array, SkillCardView[] cards)
        {
            array.arraySize = cards.Length;
            for (var index = 0; index < cards.Length; index++)
            {
                WriteCard(array.GetArrayElementAtIndex(index), cards[index]);
            }
        }

        private static void WriteCard(SerializedProperty property, SkillCardView card)
        {
            property.FindPropertyRelative("button").objectReferenceValue = card.button;
            property.FindPropertyRelative("frame").objectReferenceValue = card.frame;
            property.FindPropertyRelative("icon").objectReferenceValue = card.icon;
            property.FindPropertyRelative("nameText").objectReferenceValue = card.nameText;
            property.FindPropertyRelative("levelText").objectReferenceValue = card.levelText;
            property.FindPropertyRelative("descriptionText").objectReferenceValue = card.descriptionText;
            property.FindPropertyRelative("newBadge").objectReferenceValue = card.newBadge;
            var pips = property.FindPropertyRelative("levelPips");
            pips.arraySize = card.levelPips.Length;
            for (var index = 0; index < card.levelPips.Length; index++)
            {
                pips.GetArrayElementAtIndex(index).objectReferenceValue = card.levelPips[index];
            }
        }

        private static Sprite ArtSprite(string file)
        {
            var path = $"{Art}/{file}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidDataException($"[SkillSelection] 스프라이트를 찾지 못했습니다: {path}");
            }

            return sprite;
        }

        // ---------------------------------------------------------------- UI 확인용 데이터

        private readonly struct TestSkill
        {
            public TestSkill(string id, string name, string icon)
            {
                Id = id;
                Name = name;
                Icon = icon;
            }

            public string Id { get; }
            public string Name { get; }
            public string Icon { get; }
        }

        // UI 전용 정의는 효과 없이 실제 승인된 10레벨 설명을 복사한다.
        private static readonly TestSkill[] TestSkills =
        {
            new TestSkill("knight_ghost_sword", "유령 검진", "Knight_GhostSword"),
            new TestSkill("knight_sword_wave", "검기 파동", "Knight_SwordWave"),
            new TestSkill("knight_sword_rain", "낙검의 비", "Knight_SwordRain"),
            new TestSkill("mage_chain_lightning", "연쇄 번개", "Mage_ChainLightning"),
            new TestSkill("mage_wandering_ember", "떠도는 불씨", "Mage_WanderingEmber"),
            new TestSkill("mage_frost_field", "서리 지대", "Mage_FrostField"),
            new TestSkill("assassin_four_way_daggers", "사방 비수", "Assassin_FourWayDaggers"),
            new TestSkill("assassin_shadow_pursuit", "그림자 추격", "Assassin_ShadowPursuit"),
            new TestSkill("assassin_death_mark", "죽음의 표식", "Assassin_DeathMark"),
            new TestSkill("golem_earth_pulse", "대지의 맥동", "Golem_EarthPulse"),
            new TestSkill("golem_seismic_drop", "진동 강하", "Golem_SeismicDrop"),
            new TestSkill("golem_boulder_throw", "거석 투척", "Golem_BoulderThrow"),
        };

        private static SkillDefinition FindProductionSkill(string icon)
        {
            string relative;
            switch (icon)
            {
                case "Knight_GhostSword": relative = "Knight/Skill_Knight_OrbitingSwords"; break;
                case "Knight_SwordWave": relative = "Knight/Skill_Knight_SwordWave"; break;
                case "Knight_SwordRain": relative = "Knight/Skill_Knight_FallingSwords"; break;
                case "Mage_ChainLightning": relative = "Mage/Skill_MageChainLightning"; break;
                case "Mage_WanderingEmber": relative = "Mage/Skill_MageWanderingEmbers"; break;
                case "Mage_FrostField": relative = "Mage/Skill_MageFrostField"; break;
                case "Assassin_FourWayDaggers": relative = "Assassin/Skill_Assassin_FanDaggers"; break;
                case "Assassin_ShadowPursuit": relative = "Assassin/Skill_Assassin_ShadowPursuit"; break;
                case "Assassin_DeathMark": relative = "Assassin/Skill_Assassin_DeathMark"; break;
                case "Golem_EarthPulse": relative = "Golem/Skill_GolemEarthPulse"; break;
                case "Golem_SeismicDrop": relative = "Golem/Skill_GolemSeismicDive"; break;
                case "Golem_BoulderThrow": relative = "Golem/Skill_GolemBoulderThrow"; break;
                default: throw new InvalidDataException($"Unknown UI skill: {icon}");
            }
            var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(
                $"Assets/_Project/Scripts/Skills/Automatic/Characters/{relative}.asset");
            if (skill == null || !skill.IsValid) throw new InvalidDataException($"Invalid skill: {relative}");
            return skill;
        }

        private static SkillDefinition[] CreateTestSkills()
        {
            EnsureFolder(TestDataFolder);
            var result = new SkillDefinition[TestSkills.Length];
            for (var index = 0; index < TestSkills.Length; index++)
            {
                var data = TestSkills[index];
                var path = $"{TestDataFolder}/UITest_Skill_{data.Icon}.asset";
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
                if (skill == null)
                {
                    skill = ScriptableObject.CreateInstance<SkillDefinition>();
                    AssetDatabase.CreateAsset(skill, path);
                }

                var so = new SerializedObject(skill);
                so.FindProperty("id").stringValue = data.Id;
                so.FindProperty("displayName").stringValue = data.Name;
                so.FindProperty("icon").objectReferenceValue = ArtSprite($"SoulUI_SkillIcon_{data.Icon}_v1");
                var source = FindProductionSkill(data.Icon);
                var levels = so.FindProperty("levels");
                levels.arraySize = SkillDefinition.MaxLevel;
                for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
                {
                    var element = levels.GetArrayElementAtIndex(level - 1);
                    if (!source.TryGetLevelData(level, out var sourceLevel))
                        throw new InvalidDataException($"Missing production level: {data.Icon} Lv.{level}");
                    element.FindPropertyRelative("description").stringValue = sourceLevel.Description;
                    element.FindPropertyRelative("effects").arraySize = 0;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(skill);
                result[index] = skill;
            }

            return result;
        }

        /// <summary>육체 4종 × 3개. 순서는 TestSkills와 같다(기사·마법사·암살자·골렘).</summary>
        private static BodySkillCandidateCatalog CreateTestCatalog(SkillDefinition[] skills)
        {
            var path = $"{TestDataFolder}/UITest_BodySkillCandidates.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<BodySkillCandidateCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }

            var so = new SerializedObject(catalog);
            var bodies = so.FindProperty("bodies");
            bodies.arraySize = BodyIds.Length;
            for (var body = 0; body < BodyIds.Length; body++)
            {
                var element = bodies.GetArrayElementAtIndex(body);
                element.FindPropertyRelative("bodyId").stringValue = BodyIds[body];
                var candidates = element.FindPropertyRelative("candidates");
                candidates.arraySize = 3;
                for (var index = 0; index < 3; index++)
                {
                    candidates.GetArrayElementAtIndex(index).objectReferenceValue = skills[body * 3 + index];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return catalog;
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
            var panel = go.AddComponent<GameFlowDebugPanel>();
            var so = new SerializedObject(panel);
            so.FindProperty("gameFlow").objectReferenceValue = flow;
            so.FindProperty("area").rectValue = new Rect(10, 80, 240, 400);
            so.FindProperty("alignRight").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return flow;
        }

        /// <summary>A의 Player.prefab 인스턴스에 C의 선택 연결과 D의 새 런 초기화를 Scene에서만 붙인다(Prefab 원본은 그대로).</summary>
        private static GameObject CreateTestPlayer(GameFlow flow, BodySkillCandidateCatalog catalog)
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
            var binding = player.AddComponent<PlayerSkillSelectionBinding>();
            SetSerialized(binding, "catalog", catalog);
            var wallet = player.GetComponent<CoinWallet>();
            if (wallet == null) wallet = player.AddComponent<CoinWallet>();

            var reset = player.AddComponent<RunInventoryReset>();
            SetSerialized(reset, "gameFlow", flow);
            SetSerialized(reset, "inventory", player.GetComponent<SkillInventory>());
            SetSerialized(reset, "selection", binding);
            SetSerialized(reset, "wallet", wallet);
            return player;
        }

        private static Canvas CreateCanvas()
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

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

        private static void SetObjects(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            property.arraySize = values.Length;
            for (var index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
