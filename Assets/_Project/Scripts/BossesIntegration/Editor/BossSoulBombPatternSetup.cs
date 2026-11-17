using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 영혼 폭탄(제안, 팀 합의 대기) 설치. Boss_Final 프리팹에 BossSoulBombPattern을 붙이고, patternOrder에 SoulBomb(104)이 없으면 맨 끝에 더한다.
    /// 이미 순서에 있으면 순서를 건드리지 않고, 여러 번 실행해도 컴포넌트는 하나만 유지한다(멱등).
    /// 프리팹을 손으로 열지 않고 이 메서드로만 고친다. 다른 PR과 Boss_Final.prefab이 겹치면 병합 뒤 이 메뉴를 다시 실행한다.
    /// </summary>
    public static class BossSoulBombPatternSetup
    {
        [MenuItem("Tools/SoulShift/Bosses/Setup Soul Bomb Pattern")]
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

        /// <summary>프리팹 루트에 모듈을 붙이고 순서에 SoulBomb을 더한다(멱등). 컨트롤러가 없으면 예외.</summary>
        public static void Apply(GameObject root)
        {
            var controller = root.GetComponent<BossPatternController>();
            if (controller == null)
            {
                throw new System.InvalidOperationException("Boss_Final에 BossPatternController가 없습니다. 먼저 Setup Final Boss Patterns를 실행하세요.");
            }

            if (root.GetComponent<BossSoulBombPattern>() == null)
            {
                root.AddComponent<BossSoulBombPattern>();
            }

            var data = new SerializedObject(controller);
            var order = data.FindProperty("patternOrder");
            for (int i = 0; i < order.arraySize; i++)
            {
                if (order.GetArrayElementAtIndex(i).intValue == (int)BossPatternKind.SoulBomb)
                {
                    return;
                }
            }

            order.arraySize++;
            order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)BossPatternKind.SoulBomb;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
