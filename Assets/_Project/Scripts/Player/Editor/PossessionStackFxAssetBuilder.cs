using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Player.EditorTools
{
    /// <summary>
    /// 빙의 스택 이펙트 데이터(Resources/PossessionStackFx.asset, #426)를 Art/Effects/PossessionShop_v1 시트에서 만든다.
    /// 이미 있으면 프레임만 다시 채우고 fps·offset(사람이 조정한 값)은 건드리지 않는다. 여러 번 실행해도 같다.
    /// batch: -executeMethod SoulShift.Player.EditorTools.PossessionStackFxAssetBuilder.Build
    /// </summary>
    public static class PossessionStackFxAssetBuilder
    {
        private const string SheetFolder = "Assets/_Project/Art/Effects/PossessionShop_v1";
        private const string AssetFolder = "Assets/_Project/Scripts/Player/Resources";
        public const string AssetPath = AssetFolder + "/" + PossessionStackFxAsset.ResourceName + ".asset";

        [MenuItem("Tools/SoulShift/Player/Build Possession Stack Fx Asset")]
        public static void Build()
        {
            var asset = AssetDatabase.LoadAssetAtPath<PossessionStackFxAsset>(AssetPath);
            if (asset == null)
            {
                Directory.CreateDirectory(AssetFolder);
                asset = ScriptableObject.CreateInstance<PossessionStackFxAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            asset.levelUpFrames = LoadFrames("possession_stack_levelup");
            asset.unlockFrames = LoadFrames("possession_stack_unlock");
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PossessionStackFx] 레벨업 {asset.levelUpFrames.Length}프레임, 뾰로롱 {asset.unlockFrames.Length}프레임 → {AssetPath}");
        }

        // 시트를 자른 스프라이트를 이름 순(_00, _01, …)으로 읽는다.
        private static Sprite[] LoadFrames(string sheetName)
        {
            var path = $"{SheetFolder}/{sheetName}.png";
            var frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            if (frames.Length == 0) throw new InvalidOperationException($"스프라이트를 찾지 못했습니다: {path}");
            return frames;
        }
    }
}
