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
        private static readonly Vector2 PanelSize = new Vector2(420f, 252f);
        private static readonly Vector2 CardSize = new Vector2(110f, 150f);
        private static readonly Vector2 ReplaceCardSize = new Vector2(110f, 146f);
        private static readonly Vector2 ButtonSize = new Vector2(70f, 18f);
        private const float SlotSize = 32f;
        private const float SlotGap = 12f;
        private const int SortingOrder = 90; // PAUSE(100) 아래, HUD 위.

        // Image.pixelsPerUnit = 스프라이트 PPU(32) / Canvas 기준 PPU(100) × 배수. 테두리를 원본의 절반으로 그리려면 배수 = 2 × 100 / 32.
        private const float HalfScaleSliceMultiplier = 2f * 100f / 32f;

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color AccentColor = new Color(0.45f, 0.95f, 0.9f, 1f);
        private static readonly Color HintColor = new Color(0.7f, 0.8f, 0.85f, 1f);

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

            // 선택 화면: 카드 3장 + 안내 + 선택 버튼
            var choose = CreateRect("ChooseGroup", frame);
            Stretch(choose);
            // 5레벨 제외로 카드가 1~2장이 되거나 코인 선택지 1장만 남아도 가운데에 오도록 가로 정렬을 쓴다.
            // 폭 354 = 카드 3장(110) + 간격 2개(12). 1·2장일 때 왼쪽 여백 122·61로 정수 좌표가 유지된다.
            var cardRow = CreateRect("Cards", choose);
            PlaceTopLeft(cardRow, 33, 44, 354, (int)CardSize.y);
            var layout = cardRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var cards = new SkillCardView[3];
            for (var index = 0; index < cards.Length; index++)
            {
                cards[index] = CreateCard($"Card_{index}", cardRow, 0, 0, CardSize, true);
            }

            var hint = CreateShadowText("Hint", choose, string.Empty, smallFont, SmallFontSize, TextAnchor.MiddleCenter, HintColor);
            PlaceTopLeft(hint.rectTransform, 24, 197, 372, 10);
            var confirm = CreateButton("ConfirmButton", choose, "선택", 175, 208);

            // 교체 화면: 새 스킬 카드 + 보유 10칸 + 안내 + 교체·취소
            var replace = CreateRect("ReplaceGroup", frame);
            Stretch(replace);
            var newCard = CreateCard("NewSkillCard", replace, 33, 56, ReplaceCardSize, false);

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

            var info = CreateShadowText("Info", replace, string.Empty, smallFont, SmallFontSize, TextAnchor.UpperCenter, HintColor);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceTopLeft(info.rectTransform, 160, 164, 236, 20);
            var replaceConfirm = CreateButton("ReplaceButton", replace, "교체", 130, 208);
            var replaceCancel = CreateButton("CancelButton", replace, "취소", 220, 208);

            choose.gameObject.SetActive(false);
            replace.gameObject.SetActive(false);

            var so = new SerializedObject(controller);
            so.FindProperty("panel").objectReferenceValue = root.GetComponent<UIPanel>();
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("crestImage").objectReferenceValue = crest.GetComponent<Image>();
            so.FindProperty("chooseGroup").objectReferenceValue = choose.gameObject;
            so.FindProperty("chooseConfirmButton").objectReferenceValue = confirm;
            so.FindProperty("chooseHintText").objectReferenceValue = hint;
            so.FindProperty("replaceGroup").objectReferenceValue = replace.gameObject;
            so.FindProperty("replaceInfoText").objectReferenceValue = info;
            so.FindProperty("replaceConfirmButton").objectReferenceValue = replaceConfirm;
            so.FindProperty("replaceCancelButton").objectReferenceValue = replaceCancel;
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
        /// 후보 카드. 위에서부터 NEW 배지, 아이콘(32), 이름, 레벨 변화, 레벨 점 5개, 효과 설명.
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

            // 점 5개(5px, 간격 2px) = 33px. 카드 폭이 짝수라 정수 좌표를 지키려고 왼쪽으로 0.5px 치우친다.
            view.levelPips = new Image[SkillDefinition.MaxLevel];
            var pipStart = ((int)size.x - 33) / 2;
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
            public TestSkill(string id, string name, string icon, Func<int, string> describe)
            {
                Id = id;
                Name = name;
                Icon = icon;
                Describe = describe;
            }

            public string Id { get; }
            public string Name { get; }
            public string Icon { get; }
            public Func<int, string> Describe { get; }
        }

        // 1·1·2·2·3처럼 3·5레벨에서 늘어나는 개수(01 §9.1 표).
        private static int Step3(int level) => 1 + (level - 1) / 2;

        // 이름·아이콘·설명은 01 §9 표를 줄인 것이다. 효과 수치(effects)는 비워 둔다(실제 데이터는 C).
        private static readonly TestSkill[] TestSkills =
        {
            new TestSkill("knight_ghost_sword", "유령 검진", "Knight_GhostSword", l => $"검 {l}개가 몸 주위를 돌며 벤다."),
            new TestSkill("knight_sword_wave", "검기 파동", "Knight_SwordWave", l => $"검기 {Step3(l)}발을 날린다. 관통 제한 없음."),
            new TestSkill("knight_sword_rain", "낙검의 비", "Knight_SwordRain", l => $"적 위로 낙검 {Step3(l) + 1}개를 떨어뜨린다."),
            new TestSkill("mage_chain_lightning", "연쇄 번개", "Mage_ChainLightning", l => $"번개가 적 사이를 {l + 1}번 튄다."),
            new TestSkill("mage_wandering_ember", "떠도는 불씨", "Mage_WanderingEmber", l => $"불씨 {Step3(l)}개가 떠돌다 닿으면 폭발한다."),
            new TestSkill("mage_frost_field", "서리 지대", "Mage_FrostField", l => $"서리 지대 {Step3(l)}개. 적을 {25 + l * 5}% 둔화."),
            new TestSkill("assassin_four_way_daggers", "사방 비수", "Assassin_FourWayDaggers", l => $"비수 {l + 3}개를 사방으로 던진다."),
            new TestSkill("assassin_shadow_pursuit", "그림자 추격", "Assassin_ShadowPursuit", l => $"분신이 적 {l + 2}명을 차례로 찌른다."),
            new TestSkill("assassin_death_mark", "죽음의 표식", "Assassin_DeathMark", l => $"적 {Step3(l) + 1}명에게 표식. 처치하면 파편이 퍼진다."),
            new TestSkill("golem_earth_pulse", "대지의 맥동", "Golem_EarthPulse", l => $"충격파 {Step3(l)}회로 주변 적을 밀쳐낸다."),
            new TestSkill("golem_seismic_drop", "진동 강하", "Golem_SeismicDrop", l => $"도약 후 착지 진동으로 {0.75f + l * 0.25f:0.##}초 기절."),
            new TestSkill("golem_boulder_throw", "거석 투척", "Golem_BoulderThrow", l => $"바위 {Step3(l)}개를 던져 범위 피해."),
        };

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
                var levels = so.FindProperty("levels");
                levels.arraySize = SkillDefinition.MaxLevel;
                for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
                {
                    var element = levels.GetArrayElementAtIndex(level - 1);
                    element.FindPropertyRelative("description").stringValue = data.Describe(level);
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
