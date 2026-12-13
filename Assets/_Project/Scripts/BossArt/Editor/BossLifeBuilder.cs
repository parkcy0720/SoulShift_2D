using System;
using System.IO;
using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 보스 3종의 피격(Hit_)·사망(Death_)·처치 자세(Corpse_)·등장(Entrance_) 클립 32개씩을 만들어 컨트롤러에 상태로 더하고,
    /// 프리팹에 BossHitReaction·BossDeathSequence·BossEntrance(등장 FX 프레임 포함)를 연결한다(#237).
    /// 재실행해도 클립·상태·컴포넌트를 다시 만들지 않고 값만 맞춘다. 프리팹을 새로 만드는 Create Boss Assets는 호출하지 않는다.
    /// A의 아트(BossHitDeath_v2, BossCompletion_v1)는 읽기만 한다. 최종 보스 사망은 v2만 쓴다(v1은 없다).
    /// </summary>
    public static class BossLifeBuilder
    {
        public const string HitDeathRoot = "Assets/_Project/Art/Characters/Generated/BossHitDeath_v2/Sheets";
        public const string CompletionRoot = "Assets/_Project/Art/Characters/Generated/BossCompletion_v1/Sheets";
        public const string AnimationRoot = "Assets/_Project/Animations/Bosses";
        public const string PrefabFolder = "Assets/_Project/Prefabs/Bosses";

        private sealed class Spec
        {
            public string Character;
            public string Prefab;
        }

        private static readonly Spec[] Specs =
        {
            new Spec { Character = "warden", Prefab = "Boss_Mid1" },
            new Spec { Character = "inspector", Prefab = "Boss_Mid2" },
            new Spec { Character = "hunter", Prefab = "Boss_Final" },
        };

        [MenuItem("Tools/SoulShift/Bosses/Build Boss Hit, Death, Entrance")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");

            foreach (var spec in Specs) Build(spec);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Boss life motions built: 3 controllers updated, 96 clips, 3 prefabs linked.");
        }

        private static void Build(Spec spec)
        {
            var folder = $"{AnimationRoot}/{spec.Character}";
            var c = spec.Character;
            var hit = BossAnimationAssetUtil.LoadSprites($"{HitDeathRoot}/{c}_hit_8dir.png");
            var death = BossAnimationAssetUtil.LoadSprites($"{HitDeathRoot}/{c}_death_8dir.png");
            var defeated = BossAnimationAssetUtil.LoadSprites($"{HitDeathRoot}/{c}_defeated_8dir.png");
            var entrance = BossAnimationAssetUtil.LoadSprites($"{CompletionRoot}/{c}_entrance_8dir.png");
            var controller = BossAnimationAssetUtil.LoadController($"{folder}/Boss_{c}.controller");
            var machine = controller.layers[0].stateMachine;

            foreach (var dir in BossAnimationAssetUtil.Directions)
            {
                Make(machine, folder, BossLifeMotion.HitPrefix, dir,
                    BossAnimationAssetUtil.Frames(hit, $"{c}_hit_8dir", dir, BossLifeMotion.HitFrames), BossLifeMotion.HitFps, false);
                // 사망은 1회 재생 후 마지막 칸(13번)을 유지한다. 반복하지 않는다.
                Make(machine, folder, BossLifeMotion.DeathPrefix, dir,
                    BossAnimationAssetUtil.Frames(death, $"{c}_death_8dir", dir, BossLifeMotion.DeathFrames), BossLifeMotion.DeathFps, false);
                // 사망 클립이 끝나면 EnemyAnimator2D가 이 상태로 넘어간다(같은 마지막 자세 1칸).
                Make(machine, folder, BossLifeMotion.CorpsePrefix, dir,
                    BossAnimationAssetUtil.Frames(defeated, $"{c}_defeated_8dir", dir, 1), BossLifeMotion.DeathFps, true);
                Make(machine, folder, BossLifeMotion.EntrancePrefix, dir,
                    BossAnimationAssetUtil.Frames(entrance, $"{c}_entrance_8dir", dir, BossLifeMotion.EntranceFrames), BossLifeMotion.EntranceFps, false);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            LinkPrefab(spec);
        }

        private static void Make(UnityEditor.Animations.AnimatorStateMachine machine, string folder, string prefix, string dir, Sprite[] frames, float fps, bool loop)
        {
            var clip = BossAnimationAssetUtil.LoadOrCreate($"{folder}/{prefix}{dir}.anim");
            BossAnimationAssetUtil.ConfigureClip(clip, frames, null, null, fps, loop);
            BossAnimationAssetUtil.SetState(machine, prefix + dir, clip);
        }

        private static void LinkPrefab(Spec spec)
        {
            var path = $"{PrefabFolder}/{spec.Prefab}.prefab";
            if (!File.Exists(path)) throw new FileNotFoundException(path);

            var fx = BossAnimationAssetUtil.LoadSprites($"{CompletionRoot}/{spec.Character}_entrance_fx.png");
            var fxFrames = BossAnimationAssetUtil.Frames(fx, $"{spec.Character}_entrance_fx", "ALL", BossLifeMotion.EntranceFrames);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<BossHitReaction>() == null) root.AddComponent<BossHitReaction>();

                var deathSequence = root.GetComponent<BossDeathSequence>() ?? root.AddComponent<BossDeathSequence>();
                deathSequence.Configure(BossLifeMotion.DeathClipDuration, BossLifeMotion.DeathHoldSeconds);
                EditorUtility.SetDirty(deathSequence);

                var entrance = root.GetComponent<BossEntrance>() ?? root.AddComponent<BossEntrance>();
                var data = new SerializedObject(entrance);
                var property = data.FindProperty("fxFrames");
                property.arraySize = fxFrames.Length;
                for (var i = 0; i < fxFrames.Length; i++)
                {
                    property.GetArrayElementAtIndex(i).objectReferenceValue = fxFrames[i];
                }

                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
