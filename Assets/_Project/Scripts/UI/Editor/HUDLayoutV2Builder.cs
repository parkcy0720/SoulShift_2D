using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// 블랙·실버 HUD(#472). 좌상단 빙의 스택 4칸과 상단 중앙 플레이 타임,
    /// 우상단 처치 수·코인·상점 버튼, 하단 중앙 스킬 10칸·HP·붕괴·아이템 6칸, 상단 중앙 슬림 보스 통합판.
    /// 기존 HUD.prefab의 오브젝트(컨트롤러가 참조하는 Text·Image)를 옮겨 쓰고 새 칸만 더한다. 그래서 Prefab 내부 ID와
    /// Main의 Scene 연결이 유지된다. 여러 번 실행해도 결과가 같다.
    /// 좌표는 원본 아트에서 잰 칸 위치를 640x360 기준(1배)으로 바꾼 값이다. 텍스처는 2배라 절반 크기로 표시한다.
    /// </summary>
    public static class HUDLayoutV2Builder
    {
        public const string ArtRoot = "Assets/_Project/Art/UI/HUD_BlackSilver_v1";
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/HUD.prefab";
        private const string SoulPortraitPath = "Assets/_Project/Art/Characters/PlayerIdentity/SoulHead_Round_v2.png";

        // 각 판의 크기(1배)와 화면 기준 위치. 원점은 판의 왼쪽 위다.
        public static readonly Vector2 ProfileSize = new Vector2(184f, 30f);
        public static readonly Vector2 ProfileOffset = new Vector2(8f, -20f);       // 왼쪽 위 기준
        public static readonly Vector2 CountersSize = new Vector2(150f, 22f);
        public static readonly Vector2 CountersOffset = new Vector2(-8f, -8f);     // 오른쪽 위 기준
        public static readonly Vector2 BottomSize = new Vector2(320f, 70f);
        public const float BottomMargin = 4f;                                       // 아래 가운데 기준
        public static readonly Vector2 TimerSize = new Vector2(100f, 16f);
        public const float TimerTop = 3f;                                           // 위 가운데 기준
        public static readonly Vector2 BossSize = new Vector2(200f, 28f);
        public const float BossTop = 32f;                                           // 타이머 아래

        // 하단 판 안 칸(왼쪽 위 원점, 아래로 +). 승인된 2배 텍스처 좌표를 절반으로 변환했다.
        private static readonly Rect[] SkillRects =
        {
            R(13.5f,15.5f,20,21.5f), R(37.5f,15.5f,19.5f,21.5f), R(61,15.5f,19.5f,21.5f), R(84.5f,15.5f,19,21.5f), R(108,15.5f,18.5f,21.5f),
            R(131,15.5f,18,21.5f), R(153.5f,15.5f,18,21.5f), R(175.5f,15.5f,18,21.5f), R(197.5f,15.5f,17.5f,21.5f), R(219.5f,15.5f,18,21.5f),
        };
        private static readonly Rect HpRect = R(13,43.5f,224.5f,6);
        private static readonly Rect CollapseRect = R(13.5f,54,223.5f,3.5f);
        private static readonly Rect[] ItemRects =
        {
            R(248.5f,15.5f,16.5f,18), R(269.5f,15.5f,17,18), R(291,15.5f,17,18),
            R(248.5f,39,16.5f,18), R(269.5f,39,17,18), R(291,39,17,18),
        };

        // 프로필 안 칸(v3 원본: 오른쪽은 이름·플레이 타임 2줄, 보스 시간 줄 없음)
        private static readonly Rect PortraitRect = R(12, 16, 32, 32);   // 원 안쪽(약 37px)에 32x32 문장을 가운데
        private static readonly Rect NameRect = R(56, 17, 105, 14);
        private static readonly Rect[] StackRects =
        {
            R(23.5f,9,22.5f,12), R(66,9,22.5f,12), R(109,9,22.5f,12), R(152,9,22.5f,12),
        };
        private static readonly Rect KillsRect = R(25,4,45,14);
        private static readonly Rect CoinsRect = R(91.5f,4,32.5f,14);
        private static readonly Rect ShopRect = R(127,0,23,22);

        // 보스 체력판·타이머 안 칸
        private static readonly Rect TimerTextRect = R(8, 4, 84, 8);

        public static readonly Color NameColor = new Color(.9f, .92f, .95f, 1f);
        public static readonly Color DimTextColor = new Color(0.78f, 0.84f, 0.86f, 1f);
        public static readonly Color SoulColor = new Color(0.45f, 0.95f, 0.9f, 1f);
        public static readonly Color TimerColor = new Color(1f, 0.86f, 0.55f, 1f);

        private static Rect R(float x, float y, float w, float h) => new Rect(x, y, w, h);

        [MenuItem("Tools/SoulShift/UI/Apply HUD Layout v2 (existing prefab)", priority = 2)]
        public static void ApplyToPrefab()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[HUD v2] Play 중에는 적용할 수 없습니다.");
                return;
            }

            ImportArt();
            using (var scope = new PrefabUtility.EditPrefabContentsScope(HudPrefabPath))
                ApplyLayout(scope.prefabContentsRoot);
            BossHealthHUDBuilder.ApplyLayoutV2ToPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[HUD v2] HUD.prefab·BossHealthHUD.prefab에 v2 배치를 적용했습니다. Main은 'Main > Apply HUD Layout v2 To Main'으로 보스 체력바 위치를 맞춘다.");
        }

        /// <summary>HUD 루트(HUDController가 있는 오브젝트)에 v2 배치를 적용한다. HUDGenerator도 새로 만들 때 이것을 부른다.</summary>
        public static void ApplyLayout(GameObject hud)
        {
            ImportArt();
            var root = (RectTransform)hud.transform;
            var controller = hud.GetComponent<HUDController>();
            if (controller == null) throw new System.InvalidOperationException("[HUD v2] HUDController가 없습니다.");

            var small = LoadPixelFont(SmallFontPath);
            var name = LoadPixelFont(NameFontPath);

            // ---- 판(배경 그림). 기존 이름을 유지해 다른 도구·테스트의 경로가 깨지지 않게 한다.
            var profile = Need(root, "PlayerStatus");
            SetImage(profile, Sprite("SoulUI_BS_Stacks"));
            Place(profile, new Vector2(0f, 1f), ProfileOffset, ProfileSize);

            var counters = Need(root, "KillCounter");
            SetImage(counters, Sprite("SoulUI_BS_Counters"));
            Place(counters, new Vector2(1f, 1f), CountersOffset, CountersSize);

            var timer = Need(root, "RunTime");
            SetImage(timer, Sprite("SoulUI_BS_BossTimer"));
            Place(timer, new Vector2(0.5f, 1f), new Vector2(0f, -TimerTop), TimerSize);

            var bottom = FindOrCreate(root, "BottomPanel");
            SetImage(bottom, Sprite("SoulUI_BS_BottomPanel"));
            Place(bottom, new Vector2(0.5f, 0f), new Vector2(0f, BottomMargin), BottomSize);
            // 판들은 육체·영혼 그룹보다 먼저(뒤에) 그린다.
            profile.SetSiblingIndex(0);
            bottom.SetSiblingIndex(1);

            // ---- 육체·영혼 그룹은 HUD 전체를 덮게 옮기고, 안의 칸은 각 판 좌표로 둔다.
            var body = Need(profile, "BodyGroup", root);
            var soul = Need(profile, "SoulGroup", root);
            foreach (var group in new[] { body, soul })
            {
                group.SetParent(root, false);
                Stretch(group);
            }

            // 육체: 초상화·이름은 프로필, HP·붕괴는 하단 판
            var portrait = Need(body, "Portrait");
            PlaceIn(portrait, Frame.Profile, PortraitRect);
            var bodyName = Need(body, "BodyName");
            PlaceIn(bodyName, Frame.Profile, NameRect);
            StyleText(bodyName, name, NameFontSize, TextAnchor.MiddleLeft, NameColor);

            portrait.gameObject.SetActive(false);
            bodyName.gameObject.SetActive(false);

            var hpBar = Need(body, "HpBar");
            PlaceIn(hpBar, Frame.Bottom, HpRect);
            ClearImage(hpBar);
            StyleFill(Need(hpBar, "Fill"), Sprite("SoulUI_BS_Fill_Hp"), Color.white);
            var hpText = Need(body, "HpText");
            PlaceIn(hpText, Frame.Bottom, new Rect(HpRect.x, HpRect.y - 2f, HpRect.width, HpRect.height + 4f));
            StyleText(hpText, small, SmallFontSize, TextAnchor.MiddleCenter, Color.white);

            var collapseBar = Need(body, "CollapseBar");
            PlaceIn(collapseBar, Frame.Bottom, CollapseRect);
            ClearImage(collapseBar);
            StyleFill(Need(collapseBar, "Fill"), Sprite("SoulUI_BS_Fill_Collapse"), null);

            var collapseTime = FindOrCreateText(body, "CollapseTime", small);
            PlaceIn(collapseTime.rectTransform, Frame.Bottom, R(13.5f,59,223.5f,8));
            StyleText(collapseTime.rectTransform, small, SmallFontSize, TextAnchor.MiddleLeft, DimTextColor);
            SetSerialized(controller, "collapseTimeText", collapseTime);

            // 예전 붕괴 링은 쓰지 않는다(하단 붕괴 막대가 대신한다).
            var ring = body.Find("CollapseState");
            if (ring != null) Object.DestroyImmediate(ring.gameObject);
            SetSerialized(controller, "collapseStateImage", null);

            // 영혼: 이름 자리에 '영혼', 초상화 자리에 영혼 얼굴, HP 자리에 남은 시간
            var soulLabel = Need(soul, "SoulLabel");
            PlaceIn(soulLabel, Frame.Profile, NameRect);
            StyleText(soulLabel, name, NameFontSize, TextAnchor.MiddleLeft, SoulColor);
            var soulPortrait = FindOrCreate(soul, "SoulPortrait");
            SetImage(soulPortrait, AssetDatabase.LoadAssetAtPath<Sprite>(SoulPortraitPath));
            PlaceIn(soulPortrait, Frame.Profile, PortraitRect);
            soulLabel.gameObject.SetActive(false);
            soulPortrait.gameObject.SetActive(false);
            var soulBar = Need(soul, "SoulTimeBar");
            PlaceIn(soulBar, Frame.Bottom, HpRect);
            ClearImage(soulBar);
            StyleFill(Need(soulBar, "Fill"), Sprite("SoulUI_BS_Fill_Soul"), Color.white);
            var soulTime = Need(soul, "SoulTime");
            PlaceIn(soulTime, Frame.Bottom, new Rect(HpRect.x, HpRect.y - 2f, HpRect.width, HpRect.height + 4f));
            StyleText(soulTime, small, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
            // 글자는 막대 위에 그린다.
            hpText.SetAsLastSibling();
            soulTime.SetAsLastSibling();

            // ---- 플레이 타임은 상단 중앙의 독립 판으로 옮긴다.
            var clock = FindOrCreate(root, "PlayTimePanel");
            SetImage(clock, Sprite("SoulUI_BS_PlayTime"));
            Place(clock, new Vector2(.5f,1f), new Vector2(0,-8), new Vector2(110,20));
            var playTime = (RectTransform)(profile.Find("PlayTime") ?? timer.Find("PlayTime") ?? clock.Find("PlayTime"));
            if (playTime == null) throw new System.InvalidOperationException("플레이 타임 참조가 없습니다.");
            playTime.SetParent(clock, false);
            PlaceLocal(playTime, R(15,3.5f,80,13.5f));
            StyleText(playTime, name, NameFontSize, TextAnchor.MiddleCenter, Color.white);
            var timeIcon = profile.Find("PlayTimeIcon");
            if (timeIcon != null) timeIcon.gameObject.SetActive(false);
            var stackTitle = FindOrCreateText(root, "StackTitle", small);
            Place(stackTitle.rectTransform, new Vector2(0,1), new Vector2(11,-8), new Vector2(100,10));
            stackTitle.alignment = TextAnchor.MiddleLeft;
            stackTitle.text = "빙의 스택";

            // 프로필에는 보스 시간을 두지 않는다(2026-11-15 사용자 결정). 중간 보스 제한 시간은 체력판 위 카운트다운이 보여 준다.
            var bossInfo = timer.Find("NextBoss") ?? profile.Find("NextBoss");
            if (bossInfo != null) Object.DestroyImmediate(bossInfo.gameObject);
            SetSerialized(controller, "nextBossText", null);

            // 기사·마법사·암살자·골렘 순서. HUDController가 PossessionStacks(#424)의 실제 집계와 연결한다(#425).
            var stackTexts = new Text[StackRects.Length];
            for (var i = 0; i < StackRects.Length; i++)
            {
                var cell = StackRects[i];
                var text = FindOrCreateText(profile, $"Stack_{i}", small);
                PlaceLocal((RectTransform)text.transform, cell);
                StyleText((RectTransform)text.transform, small, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
                text.text = "0/50";
                stackTexts[i] = text;
            }
            SetObjectArray(controller, "possessionStackTexts", stackTexts);

            // ---- 상단 중앙: 예전 보스 진행 표시 3칸은 지운다(사용자 결정). 시계 틀은 중간 보스 카운트다운 판이 된다.
            for (var i = 1; i <= 3; i++)
            {
                var marker = timer.Find($"BossState_{i}");
                if (marker != null) Object.DestroyImmediate(marker.gameObject);
            }
            SetObjectArray(controller, "bossStateImages", new Object[0]);
            var timerText = FindOrCreateText(timer, "Countdown", small);
            PlaceLocal((RectTransform)timerText.transform, TimerTextRect);
            StyleText((RectTransform)timerText.transform, small, SmallFontSize, TextAnchor.MiddleCenter, TimerColor);
            timerText.text = "2:00";
            SetSerialized(controller, "bossTimerRoot", null);
            SetSerialized(controller, "bossTimerText", null);
            // 보스전 밖에서는 꺼 둔다. HUDController가 제한 시간이 있는 보스전에서만 켠다.
            timer.gameObject.SetActive(false);

            // ---- 우상단: 처치 수·코인 글자를 한 판으로 모으고 상점 버튼 자리를 둔다.
            var killValue = Need(counters, "Value");
            PlaceLocal(killValue, KillsRect);
            StyleText(killValue, name, NameFontSize, TextAnchor.MiddleRight, Color.white);
            var coinCounter = root.Find("CoinCounter");
            var coinValue = coinCounter != null ? coinCounter.Find("Value") : counters.Find("CoinValue");
            if (coinValue == null) throw new System.InvalidOperationException("[HUD v2] 코인 글자를 찾지 못했습니다.");
            coinValue.SetParent(counters, false);
            coinValue.name = "CoinValue";
            PlaceLocal((RectTransform)coinValue, CoinsRect);
            StyleText((RectTransform)coinValue, name, NameFontSize, TextAnchor.MiddleRight, Color.white);
            if (coinCounter != null) Object.DestroyImmediate(coinCounter.gameObject);
            BuildShopButton(counters);

            // ---- 하단: 스킬 10칸을 판의 칸에 맞추고, 아이템 6칸(숫자키 1~6)을 둔다.
            var passive = Need(root, "PassiveSlots", bottom);
            passive.SetParent(bottom, false);
            var layout = passive.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) Object.DestroyImmediate(layout);
            Stretch(passive);
            for (var i = 0; i < SkillRects.Length; i++)
            {
                var slot = Need(passive, $"Slot_{i:00}");
                PlaceLocal(slot, SkillRects[i]);
                ClearImage(slot);
                var icon = Need(slot, "Icon");
                Place(icon, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
                var level = Need(slot, "Level");
                Stretch(level, 1f);
                StyleText(level, small, SmallFontSize, TextAnchor.LowerRight, Color.white);
            }

            BuildItemSlots(bottom, small);

            // 판(아래)·그룹(위) 순서를 다시 맞춘다: 프로필·하단 판 → 육체 → 영혼 → 카운터·타이머
            profile.SetSiblingIndex(0);
            bottom.SetSiblingIndex(1);
            body.SetSiblingIndex(2);
            soul.SetSiblingIndex(3);

            EditorUtility.SetDirty(hud);
        }

        private enum Frame { Profile, Bottom }

        // 전체를 덮는 그룹 안에서 판 좌표(왼쪽 위 원점)로 놓는다.
        private static void PlaceIn(RectTransform rect, Frame frame, Rect local)
        {
            Vector2 anchor;
            Vector2 origin; // 판 왼쪽 위의 화면 좌표(앵커 기준, 위로 +)
            if (frame == Frame.Profile)
            {
                anchor = new Vector2(0f, 1f);
                origin = ProfileOffset;
            }
            else
            {
                anchor = new Vector2(0.5f, 0f);
                origin = new Vector2(-BottomSize.x / 2f, BottomMargin + BottomSize.y);
            }

            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(origin.x + local.x, origin.y - local.y);
            rect.sizeDelta = local.size;
        }

        // 부모 판 안에서 왼쪽 위 원점으로 놓는다.
        public static void PlaceLocal(RectTransform rect, Rect local)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(local.x, -local.y);
            rect.sizeDelta = local.size;
        }

        private static void BuildShopButton(RectTransform counters)
        {
            var shop = FindOrCreate(counters, "ShopButton");
            PlaceLocal(shop, ShopRect);
            var image = shop.GetComponent<Image>() ?? shop.gameObject.AddComponent<Image>();
            image.sprite = null;
            image.color = new Color(1f, 1f, 1f, 0f); // 가방은 판 그림에 있다. 버튼은 클릭 영역만 맡는다.
            image.raycastTarget = true;
            var button = shop.GetComponent<Button>() ?? shop.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            // 인게임 상점(#413) 전까지는 누를 수 없다.
            // 활성 상태는 인게임 상점 컨트롤러가 관리한다.
        }

        private static void BuildItemSlots(RectTransform bottom, Font small)
        {
            var items = FindOrCreate(bottom, "ItemSlots");
            Stretch(items);
            for (var i = 0; i < ItemRects.Length; i++)
            {
                var slot = FindOrCreate(items, $"Item_{i + 1}");
                PlaceLocal(slot, ItemRects[i]);
                ClearImage(slot);

                var icon = FindOrCreate(slot, "Icon");
                Place(icon, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f));
                var iconImage = icon.GetComponent<Image>() ?? icon.gameObject.AddComponent<Image>();
                iconImage.raycastTarget = false;
                iconImage.enabled = false; // 상점 상품·환경 공격 데이터(#414·#423) 연결 전에는 비운다.

                var key = FindOrCreateText(slot, "Key", small);
                PlaceLocal((RectTransform)key.transform, new Rect(1f, -1f, 8f, 8f));
                StyleText((RectTransform)key.transform, small, SmallFontSize, TextAnchor.UpperLeft, DimTextColor);
                key.text = (i + 1).ToString();

                var count = FindOrCreateText(slot, "Count", small);
                Stretch((RectTransform)count.transform, 1f);
                StyleText((RectTransform)count.transform, small, SmallFontSize, TextAnchor.LowerRight, Color.white);
                count.text = string.Empty;
            }
        }

        // ---------------------------------------------------------------- 도우미

        private static RectTransform Need(Transform parent, string name, Transform fallbackParent = null)
        {
            var found = parent.Find(name);
            if (found == null && fallbackParent != null) found = fallbackParent.Find(name);
            if (found == null) throw new System.InvalidOperationException($"[HUD v2] '{parent.name}/{name}'를 찾지 못했습니다. HUD.prefab 구조를 확인하세요.");
            return (RectTransform)found;
        }

        private static RectTransform FindOrCreate(Transform parent, string name)
        {
            var found = parent.Find(name);
            return found != null ? (RectTransform)found : CreateRect(name, parent);
        }

        private static Text FindOrCreateText(Transform parent, string name, Font font)
        {
            var found = parent.Find(name);
            if (found != null && found.TryGetComponent<Text>(out var existing)) return existing;
            if (found != null) Object.DestroyImmediate(found.gameObject);
            return CreateShadowText(name, parent, string.Empty, font, SmallFontSize, TextAnchor.MiddleCenter, Color.white);
        }

        private static void SetImage(RectTransform rect, Sprite sprite)
        {
            var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;
            image.enabled = sprite != null;
        }

        // 배경 그림의 칸이 막대 바탕을 대신하므로 예전 회색 바탕은 끈다.
        private static void ClearImage(RectTransform rect)
        {
            var image = rect.GetComponent<Image>();
            if (image != null) image.enabled = false;
        }

        private static void StyleFill(RectTransform rect, Sprite sprite, Color? color)
        {
            Stretch(rect);
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            if (color.HasValue) image.color = color.Value;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.raycastTarget = false;
            image.enabled = true;
        }

        private static void StyleText(RectTransform rect, Font font, int size, TextAnchor alignment, Color color)
        {
            var text = rect.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
        }

        private static void SetObjectArray(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property == null) throw new InvalidDataException($"[HUD v2] {target.GetType().Name}.{field}를 찾지 못했습니다.");
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static Sprite Sprite(string fileName)
        {
            var folder = fileName.StartsWith("SoulUI_BS_BossCompact") ? "Assets/_Project/Art/UI/HUD_BlackSilver_CompactBoss_v2" : ArtRoot;
            var path = $"{folder}/{fileName}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new FileNotFoundException($"[HUD v2] 스프라이트가 없습니다: {path}");
            return sprite;
        }

        /// <summary>HUD v2 폴더의 PNG를 UI 스프라이트(Point·무압축·밉맵 없음)로 맞춘다. 이미 맞으면 다시 가져오지 않는다.</summary>
        public static void ImportArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot, "Assets/_Project/Art/UI/HUD_BlackSilver_CompactBoss_v2" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                var ok = importer.textureType == TextureImporterType.Sprite
                         && importer.spriteImportMode == SpriteImportMode.Single
                         && importer.filterMode == FilterMode.Point
                         && importer.textureCompression == TextureImporterCompression.Uncompressed
                         && !importer.mipmapEnabled
                         && Mathf.Approximately(importer.spritePixelsPerUnit, 64f);
                if (ok) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 64f; // 2배 텍스처: 1유닛 = 32 화면 픽셀 기준의 절반 크기
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }
    }
}
