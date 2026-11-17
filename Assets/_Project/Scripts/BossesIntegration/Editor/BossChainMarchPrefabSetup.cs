using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 철쇄 진군(제안, 팀 합의 대기) 모듈을 보스 프리팹에 붙이는 멱등 설치기. 메뉴 "Tools/SoulShift/Bosses/Add Chain March Pattern (Boss_Mid1)"을
    /// 한 번 실행하면 Boss_Mid1에 모듈이 붙고 patternOrder 끝에 ChainMarch가 더해진다. 프리팹은 손으로 열지 않는다.
    /// 여러 번 실행해도 모듈은 하나, patternOrder의 ChainMarch도 하나만 유지한다. 컨트롤러가 없으면 새로 붙인다.
    /// 원형 예고(Telegraph_Area)·띠 예고(Telegraph_Charge)는 컨트롤러 프리팹을 쓰므로 모듈에는 따로 연결하지 않는다.
    /// </summary>
    public static class BossChainMarchPrefabSetup
    {
        public const string Mid1PrefabPath = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";

        [MenuItem("Tools/SoulShift/Bosses/Add Chain March Pattern (Boss_Mid1)")]
        public static void Setup()
        {
            SetupPrefab(Mid1PrefabPath);
        }

        /// <summary>경로의 프리팹에 철쇄 진군 모듈을 붙이고 순서 끝에 ChainMarch를 더한다(테스트·배치 실행용).</summary>
        public static void SetupPrefab(string prefabPath)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null)
                {
                    controller = root.AddComponent<BossPatternController>();
                }

                var module = root.GetComponent<BossChainMarchPattern>();
                if (module == null)
                {
                    module = root.AddComponent<BossChainMarchPattern>();
                }

                var data = new SerializedObject(controller);
                var order = data.FindProperty("patternOrder");
                bool present = false;
                for (int i = 0; i < order.arraySize; i++)
                {
                    if (order.GetArrayElementAtIndex(i).intValue == (int)BossPatternKind.ChainMarch)
                    {
                        present = true;
                        break;
                    }
                }

                if (!present)
                {
                    order.arraySize++;
                    order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)BossPatternKind.ChainMarch;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
