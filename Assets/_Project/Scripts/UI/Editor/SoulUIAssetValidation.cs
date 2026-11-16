using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI.EditorTools
{
    /// <summary>Issue #118 SoulUI 텍스처 설정과 시트 슬라이스를 재현 가능하게 검사한다.</summary>
    public static class SoulUIAssetValidation
    {
        public const string ArtRoot = "Assets/_Project/Art/UI/SoulUI";

        private readonly struct SheetSpec
        {
            public SheetSpec(string file, int textureWidth, int textureHeight, int cellWidth, int cellHeight,
                params string[] spriteNames)
            {
                File = file;
                TextureWidth = textureWidth;
                TextureHeight = textureHeight;
                CellWidth = cellWidth;
                CellHeight = cellHeight;
                SpriteNames = spriteNames;
            }

            public string File { get; }
            public int TextureWidth { get; }
            public int TextureHeight { get; }
            public int CellWidth { get; }
            public int CellHeight { get; }
            public IReadOnlyList<string> SpriteNames { get; }
            public string Path => $"{ArtRoot}/{File}";
        }

        private static readonly SheetSpec[] Specs =
        {
            new SheetSpec("SoulUI_BodyStatusFrame_v1.png", 320, 160, 320, 160,
                "SoulUI_BodyStatusFrame_v1"),
            new SheetSpec("SoulUI_BossTimerFrame_v1.png", 360, 120, 360, 120,
                "SoulUI_BossTimerFrame_v1"),
            new SheetSpec("SoulUI_CounterBadges_v1.png", 192, 128, 192, 64,
                "KillBadge", "CoinBadge"),
            new SheetSpec("SoulUI_SkillIcons10_v1.png", 320, 128, 64, 64,
                "Skill_00", "Skill_01", "Skill_02", "Skill_03", "Skill_04",
                "Skill_05", "Skill_06", "Skill_07", "Skill_08", "Skill_09"),
            new SheetSpec("SoulUI_CollapseGaugeStates_v1.png", 360, 120, 120, 120,
                "Collapse_Normal", "Collapse_Warning", "Collapse_Danger")
        };

        [MenuItem("Tools/SoulShift/UI/Validate SoulUI Assets", priority = 20)]
        public static void Validate()
        {
            foreach (var spec in Specs)
            {
                ValidateTexture(spec);
            }

            Debug.Log("[SoulUI] 에셋 검증 통과: 텍스처 5개, 시트 스프라이트 15개");
        }

        [MenuItem("Tools/SoulShift/UI/Validate Generated SoulUI HUD", priority = 21)]
        public static void ValidateGeneratedHud()
        {
            Require(HUDController.CollapseStateIndex(100f) == 0, "붕괴 100은 안정 상태여야 합니다.");
            Require(HUDController.CollapseStateIndex(50f) == 1, "붕괴 50은 경고 상태여야 합니다.");
            Require(HUDController.CollapseStateIndex(10f) == 2, "붕괴 10은 위험 상태여야 합니다.");
            Require(HUDController.CollapseStateIndex(0f) == -1, "붕괴 0은 숨김 상태여야 합니다.");

            const string prefabPath = "Assets/_Project/Prefabs/UI/HUD.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Require(prefab != null, $"HUD 프리팹이 없습니다: {prefabPath}");
            Require(prefab.GetComponent<HUDController>() != null, "HUDController가 없습니다.");

            // HUD v2(#368): 좌상단 프로필·우상단 카운터·하단 판·상단 중앙 보스 카운트다운.
            RequireSprite(prefab.transform.Find("PlayerStatus")?.GetComponent<Image>(), "SoulUI_HUD2_Profile");
            RequireSprite(prefab.transform.Find("BottomPanel")?.GetComponent<Image>(), "SoulUI_HUD2_BottomPanel");
            RequireSprite(prefab.transform.Find("RunTime")?.GetComponent<Image>(), "SoulUI_HUD2_BossTimer");
            RequireSprite(prefab.transform.Find("KillCounter")?.GetComponent<Image>(), "SoulUI_HUD2_Counters");
            Require(prefab.transform.Find("CoinCounter") == null, "코인은 KillCounter 판 안(CoinValue)으로 옮겨야 합니다.");
            Require(prefab.transform.Find("KillCounter/ShopButton")?.GetComponent<Button>() != null, "상점 버튼 자리가 없습니다.");
            Require(prefab.transform.Find("RunTime/BossState_1") == null, "보스 진행 표시 3칸은 지웠어야 합니다.");

            var slots = prefab.transform.Find("BottomPanel/PassiveSlots");
            Require(slots != null && slots.childCount == 10, "스킬 슬롯은 정확히 10개여야 합니다.");
            // 아이콘은 보유 스킬의 SkillDefinition.Icon을 쓰므로 비워 두고, Image가 있는지만 검사한다(#129).
            for (var index = 0; index < 10; index++)
                Require(slots.Find($"Slot_{index:00}/Icon")?.GetComponent<Image>() != null, $"Slot_{index:00} 아이콘 Image가 없습니다.");
            var items = prefab.transform.Find("BottomPanel/ItemSlots");
            Require(items != null && items.childCount == 6, "아이템 칸은 숫자키 1~6, 6개여야 합니다.");

            var controller = new SerializedObject(prefab.GetComponent<HUDController>());
            Require(controller.FindProperty("bossStateImages")?.arraySize == 0, "보스 진행 마커는 쓰지 않는다(v2).");
            Require(controller.FindProperty("bossTimerRoot")?.objectReferenceValue != null, "보스 카운트다운 판이 연결되지 않았습니다.");
            Require(controller.FindProperty("possessionStackTexts")?.arraySize == 4, "빙의 스택 칸은 4개여야 합니다.");
            Require(controller.FindProperty("skillIconImages")?.arraySize == 10, "스킬 아이콘 바인딩은 10개여야 합니다.");
            Require(controller.FindProperty("skillLevelTexts")?.arraySize == 10, "스킬 레벨 바인딩은 10개여야 합니다.");
            // 프레임 아래 칸: 육체는 붕괴 게이지(FR-U02), 영혼은 남은 시간 게이지.
            Require(controller.FindProperty("collapseFillImage")?.objectReferenceValue != null, "붕괴 게이지가 연결되지 않았습니다.");
            Require(controller.FindProperty("soulFillImage")?.objectReferenceValue != null, "영혼 시간 게이지가 연결되지 않았습니다.");

            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Test/HUDTest.unity") != null,
                "HUDTest Scene이 없습니다.");
            Debug.Log("[SoulUI] 생성 HUD 검증 통과: v2 프로필·카운터·하단 판·카운트다운·스킬 10칸·아이템 6칸");
        }

        private static void RequireSprite(Image image, string expectedName)
        {
            Require(image != null, $"{expectedName} Image가 없습니다.");
            Require(image.sprite != null && image.sprite.name == expectedName,
                $"{expectedName} 스프라이트 연결이 올바르지 않습니다.");
        }

        private static void ValidateTexture(SheetSpec spec)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.Path);
            Require(texture != null, $"SoulUI 텍스처가 없습니다: {spec.Path}");
            Require(texture.width == spec.TextureWidth && texture.height == spec.TextureHeight,
                $"{spec.File} 크기 오류: {texture.width}x{texture.height}");

            var importer = AssetImporter.GetAtPath(spec.Path) as TextureImporter;
            Require(importer != null, $"TextureImporter를 찾지 못했습니다: {spec.Path}");
            Require(importer.textureType == TextureImporterType.Sprite, $"{spec.File}: Sprite 타입이 아닙니다.");
            Require(Mathf.Approximately(importer.spritePixelsPerUnit, 32f), $"{spec.File}: PPU가 32가 아닙니다.");
            Require(importer.filterMode == FilterMode.Point, $"{spec.File}: Filter Mode가 Point가 아닙니다.");
            Require(importer.wrapMode == TextureWrapMode.Clamp, $"{spec.File}: Wrap Mode가 Clamp가 아닙니다.");
            Require(!importer.mipmapEnabled, $"{spec.File}: Mip Maps가 켜져 있습니다.");
            Require(importer.textureCompression == TextureImporterCompression.Uncompressed,
                $"{spec.File}: 압축이 None이 아닙니다.");

            var sprites = AssetDatabase.LoadAllAssetsAtPath(spec.Path).OfType<Sprite>().ToArray();
            Require(sprites.Length == spec.SpriteNames.Count,
                $"{spec.File}: 스프라이트 수 {sprites.Length}, 기대 {spec.SpriteNames.Count}");

            foreach (var expectedName in spec.SpriteNames)
            {
                var sprite = sprites.FirstOrDefault(candidate => candidate.name == expectedName);
                Require(sprite != null, $"{spec.File}: '{expectedName}' 스프라이트가 없습니다.");
                Require(Mathf.Approximately(sprite.rect.width, spec.CellWidth)
                        && Mathf.Approximately(sprite.rect.height, spec.CellHeight),
                    $"{spec.File}/{expectedName}: 셀 크기 오류 {sprite.rect.width}x{sprite.rect.height}");
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
