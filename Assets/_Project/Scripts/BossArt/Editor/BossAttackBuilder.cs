using System;
using System.IO;
using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 보스 3종(집행관 = Boss_Mid1, 감찰관 = Boss_Mid2, 사냥꾼 = Boss_Final)의 기본 공격 시트(BossBasicAttack_v1, 최종 보스는 BossCompletion_v1)로 Attack_{방향} 클립 8개를 만들어
    /// 기존 컨트롤러에 상태를 더하고, 프리팹에 FX 자식·BossAttackSequence·BossMeleeDamageAdapter를 연결한다(#222).
    /// 재실행해도 클립·상태·자식·컴포넌트를 다시 만들지 않고 값만 맞춘다. 컨트롤러와 프리팹은 BossLocomotionBuilder가 만든 것을 쓰며,
    /// 프리팹을 새로 만드는 Create Boss Assets 메뉴는 호출하지 않는다. A의 아트 에셋은 읽기만 한다.
    /// </summary>
    public static class BossAttackBuilder
    {
        public const string MidSheetRoot = "Assets/_Project/Art/Characters/Generated/BossBasicAttack_v1/Sheets";
        public const string FinalSheetRoot = "Assets/_Project/Art/Characters/Generated/BossCompletion_v1/Sheets";
        public const string AnimationRoot = "Assets/_Project/Animations/Bosses";
        public const string PrefabFolder = "Assets/_Project/Prefabs/Bosses";
        public const string FxChildName = "AttackFx";
        private const int Frames = 8;
        private const int ContactFrame = 4;

        private sealed class Spec
        {
            public string Character;
            public string Prefab;
            public float Fps;
            public string SheetRoot;
        }

        // README: 집행관 12FPS(약 0.67초), 감찰관·최종 보스 16FPS(0.5초). 타격은 모두 4번. 최종 보스 일반 공격 시트는 BossCompletion_v1(#218)에 있다.
        private static readonly Spec[] Specs =
        {
            new Spec { Character = "warden", Prefab = "Boss_Mid1", Fps = 12f, SheetRoot = MidSheetRoot },
            new Spec { Character = "inspector", Prefab = "Boss_Mid2", Fps = 16f, SheetRoot = MidSheetRoot },
            new Spec { Character = "hunter", Prefab = "Boss_Final", Fps = 16f, SheetRoot = FinalSheetRoot },
        };

        [MenuItem("Tools/SoulShift/Bosses/Build Boss Basic Attack (Mid1, Mid2, Final)")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");

            foreach (var spec in Specs) Build(spec);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Boss basic attack built: 3 controllers updated, 24 clips, 3 prefabs linked.");
        }

        private static void Build(Spec spec)
        {
            var folder = $"{AnimationRoot}/{spec.Character}";
            var body = BossAnimationAssetUtil.LoadSprites($"{spec.SheetRoot}/{spec.Character}_attack_8dir.png");
            var fx = BossAnimationAssetUtil.LoadSprites($"{spec.SheetRoot}/{spec.Character}_attack_fx_8dir.png");
            var controller = BossAnimationAssetUtil.LoadController($"{folder}/Boss_{spec.Character}.controller");
            var machine = controller.layers[0].stateMachine;

            foreach (var dir in BossAnimationAssetUtil.Directions)
            {
                var clip = BossAnimationAssetUtil.LoadOrCreate($"{folder}/Attack_{dir}.anim");
                BossAnimationAssetUtil.ConfigureClip(
                    clip,
                    BossAnimationAssetUtil.Frames(body, $"{spec.Character}_attack_8dir", dir, Frames),
                    BossAnimationAssetUtil.Frames(fx, $"{spec.Character}_attack_fx_8dir", dir, Frames),
                    FxChildName,
                    spec.Fps,
                    false);
                BossAnimationAssetUtil.SetState(machine, BossAttackSequence.StatePrefix + dir, clip);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            LinkPrefab(spec);
        }

        private static void LinkPrefab(Spec spec)
        {
            var path = $"{PrefabFolder}/{spec.Prefab}.prefab";
            if (!File.Exists(path)) throw new FileNotFoundException(path);

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.transform.Find("Visual");
                if (visual == null) throw new InvalidOperationException($"{spec.Prefab}에 Visual 자식이 없습니다.");

                BossAnimationAssetUtil.EnsureFxChild(visual, FxChildName);

                // 요청 즉시 피해를 주는 일반 어댑터는 빼고 타격 프레임에 피해를 주는 어댑터로 바꾼다(둘이 있으면 두 번 맞는다).
                var oldAdapter = root.GetComponent<EnemyMeleeDamageAdapter>();
                if (oldAdapter != null) UnityEngine.Object.DestroyImmediate(oldAdapter, true);

                var sequence = root.GetComponent<BossAttackSequence>() ?? root.AddComponent<BossAttackSequence>();
                sequence.Configure(Frames, spec.Fps, ContactFrame);
                EditorUtility.SetDirty(sequence);
                if (root.GetComponent<BossMeleeDamageAdapter>() == null) root.AddComponent<BossMeleeDamageAdapter>();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
