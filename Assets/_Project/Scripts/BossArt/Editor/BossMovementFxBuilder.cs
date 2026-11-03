using System;
using System.IO;
using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 돌진 FX(dash_launch·dash_brake 8방향 48프레임)를 Boss_Final에, 무거운 걸음 먼지(heavy_footstep_dust 6프레임)를 Boss_Mid1(집행관)에
    /// BossMovementFx로 연결한다(#248). 재실행해도 컴포넌트를 다시 만들지 않고 프레임 배열만 맞춘다. A의 아트는 읽기만 한다.
    /// 상태 표시 에셋(status_*)과 landing_dust·footstep_dust는 쓰지 않는다(#225와 중복, 해당 이벤트 없음).
    /// </summary>
    public static class BossMovementFxBuilder
    {
        public const string SheetRoot = "Assets/_Project/Art/Characters/Generated/BossCompletion_v1/Sheets";
        public const string PrefabFolder = "Assets/_Project/Prefabs/Bosses";

        [MenuItem("Tools/SoulShift/Bosses/Build Boss Dust and Dash FX")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");

            var launch = Flatten("dash_launch_8dir");
            var brake = Flatten("dash_brake_8dir");
            var step = Row("heavy_footstep_dust");
            Link("Boss_Final", launch, brake, null);
            Link("Boss_Mid1", null, null, step);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Boss movement FX linked: Boss_Final dash 2x48 frames, Boss_Mid1 step dust 6 frames.");
        }

        private static Sprite[] Flatten(string sheet)
        {
            var sprites = BossAnimationAssetUtil.LoadSprites($"{SheetRoot}/{sheet}.png");
            var all = new Sprite[BossDustFxMath.Rows * BossDustFxMath.Columns];
            for (var d = 0; d < BossDustFxMath.Rows; d++)
            {
                var row = BossAnimationAssetUtil.Frames(sprites, sheet, BossAnimationAssetUtil.Directions[d], BossDustFxMath.Columns);
                Array.Copy(row, 0, all, BossDustFxMath.RowStart(d), BossDustFxMath.Columns);
            }

            return all;
        }

        private static Sprite[] Row(string sheet)
        {
            var sprites = BossAnimationAssetUtil.LoadSprites($"{SheetRoot}/{sheet}.png");
            return BossAnimationAssetUtil.Frames(sprites, sheet, "ALL", BossDustFxMath.Columns);
        }

        private static void Link(string prefabName, Sprite[] launch, Sprite[] brake, Sprite[] stepDust)
        {
            var path = $"{PrefabFolder}/{prefabName}.prefab";
            if (!File.Exists(path)) throw new FileNotFoundException(path);

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var fx = root.GetComponent<BossMovementFx>() ?? root.AddComponent<BossMovementFx>();
                var data = new SerializedObject(fx);
                if (launch != null) SetSprites(data.FindProperty("dashLaunchFrames"), launch);
                if (brake != null) SetSprites(data.FindProperty("dashBrakeFrames"), brake);
                if (stepDust != null) SetSprites(data.FindProperty("stepDustFrames"), stepDust);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetSprites(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (var i = 0; i < sprites.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }
    }
}
