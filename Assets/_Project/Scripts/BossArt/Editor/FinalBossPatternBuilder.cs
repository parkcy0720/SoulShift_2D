using System;
using System.IO;
using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 최종 보스(사냥꾼, Boss_Final)의 패턴 몸체 클립(돌진 예고·돌진 중·회복, 방사형 시전, 충격파 예고·타격)을 FinalBossMotion 표대로 만들어
    /// 컨트롤러에 상태로 더하고, BossPatternController의 FX 프레임 배열(cast·충격파)을 연결한다(#231).
    /// 재실행해도 같은 클립·상태를 갱신만 하며 프리팹을 새로 만들지 않는다. 일반 공격은 BossAttackBuilder가 맡는다.
    /// A의 아트 에셋은 읽기만 한다. 투사체·명중·예고·잔상 시트는 이번에 쓰지 않는다.
    /// </summary>
    public static class FinalBossPatternBuilder
    {
        public const string SheetRoot = "Assets/_Project/Art/Characters/Generated/FinalBossPatterns_v1/Sheets";
        public const string AnimationFolder = "Assets/_Project/Animations/Bosses/hunter";
        public const string PrefabPath = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string Character = "hunter";

        [MenuItem("Tools/SoulShift/Bosses/Build Final Boss Patterns (Charge, Radial, Shockwave)")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");

            var controller = BossAnimationAssetUtil.LoadController($"{AnimationFolder}/Boss_{Character}.controller");
            var machine = controller.layers[0].stateMachine;
            foreach (var clip in FinalBossMotion.All)
            {
                var sprites = BossAnimationAssetUtil.LoadSprites($"{SheetRoot}/{Character}_{clip.Sheet}_8dir.png");
                foreach (var dir in BossAnimationAssetUtil.Directions)
                {
                    var asset = BossAnimationAssetUtil.LoadOrCreate($"{AnimationFolder}/{clip.StatePrefix}{dir}.anim");
                    var frames = BossAnimationAssetUtil.Frames(sprites, $"{Character}_{clip.Sheet}_8dir", dir, clip.FrameCount, clip.StartFrame);
                    BossAnimationAssetUtil.ConfigureClip(asset, frames, null, null, clip.Fps, clip.Loop);
                    BossAnimationAssetUtil.SetState(machine, clip.StatePrefix + dir, asset);
                }
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            LinkPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Final boss patterns built: {FinalBossMotion.All.Length * 8} clips, controller updated, Boss_Final FX linked.");
        }

        private static void LinkPrefab()
        {
            if (!File.Exists(PrefabPath)) throw new FileNotFoundException(PrefabPath);

            var radial = BossAnimationAssetUtil.LoadSprites($"{SheetRoot}/{Character}_radial_cast_fx.png");
            var shockwave = BossAnimationAssetUtil.LoadSprites($"{SheetRoot}/{Character}_shockwave_fx.png");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null) throw new InvalidOperationException("Boss_Final에 BossPatternController가 없습니다.");

                var data = new SerializedObject(controller);
                SetSprites(data.FindProperty("radialCastFxFrames"),
                    BossAnimationAssetUtil.Frames(radial, $"{Character}_radial_cast_fx", "ALL", 8 - FinalBossMotion.RadialCastFxStartFrame, FinalBossMotion.RadialCastFxStartFrame));
                SetSprites(data.FindProperty("shockwaveFxFrames"),
                    BossAnimationAssetUtil.Frames(shockwave, $"{Character}_shockwave_fx", "ALL", 8 - FinalBossMotion.ShockwaveFxStartFrame, FinalBossMotion.ShockwaveFxStartFrame));
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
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
