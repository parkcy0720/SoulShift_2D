using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 분신 소환(#361, 제안) 설치. Boss_Final 프리팹에 BossShadowClonePattern을 붙이고, patternOrder에 ShadowClone(103)이 없으면 맨 끝에 더한다.
    /// 이미 순서에 있으면 순서를 건드리지 않고, 여러 번 실행해도 컴포넌트는 하나만 유지한다(멱등).
    /// 프리팹을 손으로 열지 않고 이 메서드로만 고친다. 다른 PR(#359·#360·#332)과 Boss_Final.prefab이 겹치면 병합 뒤 이 메뉴를 다시 실행한다.
    /// 추천 순서: Charge, Radial, Shockwave, ChainCharge(100), SoulAbsorb(101), SpiralBarrage(102), ShadowClone(103).
    /// </summary>
    public static class BossShadowClonePrefabSetup
    {
        [MenuItem("Tools/SoulShift/Bosses/Setup Shadow Clone Pattern")]
        public static void Setup()
        {
            var root = PrefabUtility.LoadPrefabContents(BossPatternPrefabSetup.FinalBossPrefabPath);
            try
            {
                Apply(root);
                PrefabUtility.SaveAsPrefabAsset(root, BossPatternPrefabSetup.FinalBossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>프리팹 루트에 모듈을 붙이고 순서에 ShadowClone을 더한다(멱등). 컨트롤러가 없으면 예외.</summary>
        public static void Apply(GameObject root)
        {
            var controller = root.GetComponent<BossPatternController>();
            if (controller == null)
            {
                throw new System.InvalidOperationException("Boss_Final에 BossPatternController가 없습니다. 먼저 Setup Final Boss Patterns를 실행하세요.");
            }

            if (root.GetComponent<BossShadowClonePattern>() == null)
            {
                root.AddComponent<BossShadowClonePattern>();
            }

            var data = new SerializedObject(controller);
            var order = data.FindProperty("patternOrder");
            for (int i = 0; i < order.arraySize; i++)
            {
                if (order.GetArrayElementAtIndex(i).intValue == (int)BossPatternKind.ShadowClone)
                {
                    return;
                }
            }

            order.arraySize++;
            order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)BossPatternKind.ShadowClone;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
