using System;
using System.IO;
using SoulShift.MapEffects;
using SoulShift.Mobs;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 맵별 잡몹 외형(MobMapVariants_v1의 오버라이드 컨트롤러 4개)을 목록 에셋으로 묶고, 잡몹 프리팹(Mob_ShadowA)에 MobMapLook을 붙인다(#560).
    /// 여러 번 실행해도 안전하다(이미 있으면 값만 맞춘다). 잡몹 프리팹만 건드리며 Scene·다른 프리팹은 수정하지 않는다.
    /// </summary>
    public static class MobMapLookSetup
    {
        public const string SetPath = "Assets/_Project/Data/Enemies/MobMapLookSet_ShadowA.asset";
        private const string VariantRoot = "Assets/_Project/Art/Characters/Generated/MobMapVariants_v1";
        private const string PrefabPath = MobPrefabBuilder.PrefabPath;

        // 폴더 이름 → 맵 종류. 맵별 명칭은 작업용 구분이다.
        private static readonly (string folder, MapEffectMap map)[] Variants =
        {
            ("lava", MapEffectMap.Lava),
            ("platform", MapEffectMap.Platform),
            ("graveyard", MapEffectMap.FearGraveyard),
            ("ruins", MapEffectMap.ManaRuins),
        };

        [MenuItem("Tools/SoulShift/Mobs/Wire Map Looks (Mob_ShadowA)")]
        public static void Wire()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var set = EnsureSet();
            AttachToPrefab(set);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("MOB_MAP_LOOK_WIRED: set + Mob_ShadowA prefab.");
        }

        // batch 실행은 점검용 복사본에서만 한다.
        public static void BatchWire()
        {
            var project = Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
            if (!string.Equals(project, "SoulShift_check", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("BatchWire must run in SoulShift_check.");
            Wire();
        }

        private static MobMapLookSet EnsureSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<MobMapLookSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<MobMapLookSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var data = new SerializedObject(set);
            var entries = data.FindProperty("entries");
            entries.arraySize = Variants.Length;
            for (var i = 0; i < Variants.Length; i++)
            {
                var (folder, map) = Variants[i];
                var path = $"{VariantRoot}/{folder}/Mob_{folder}.overrideController";
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
                if (controller == null) throw new FileNotFoundException(path);
                var entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("map").enumValueIndex = EnumIndex(map);
                entry.FindPropertyRelative("controller").objectReferenceValue = controller;
            }

            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(set);
            return set;
        }

        private static int EnumIndex(MapEffectMap map)
        {
            return Array.IndexOf(Enum.GetValues(typeof(MapEffectMap)), map);
        }

        private static void AttachToPrefab(MobMapLookSet set)
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var look = root.GetComponent<MobMapLook>();
                if (look == null) look = root.AddComponent<MobMapLook>();
                var data = new SerializedObject(look);
                data.FindProperty("set").objectReferenceValue = set;
                var animator = root.GetComponentInChildren<Animator>(true);
                if (animator == null) throw new InvalidOperationException("Mob_ShadowA has no Animator.");
                data.FindProperty("animator").objectReferenceValue = animator;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
