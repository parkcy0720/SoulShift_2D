using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 창살 가두기(#353, 제안, 팀 합의 대기) 모듈을 보스 프리팹에 붙이는 멱등 설치기. 이 브랜치는 프리팹을 직접 고치지 않는다.
    /// 집행관 프리팹(Boss_Mid1)에는 컨트롤러 설치(BossExecutionerPatternPrefabSetup, #351·#352 브랜치)가 먼저 병합된 뒤
    /// 메뉴 "Tools/SoulShift/Bosses/Add Chain Fence Pattern (Boss_Mid1)"을 한 번 실행하면 된다. 프리팹은 손으로 열지 않는다.
    /// 여러 번 실행해도 모듈은 하나, patternOrder의 ChainFence도 하나만 유지한다. 컨트롤러가 없으면 새로 붙인다.
    /// </summary>
    public static class BossChainFencePrefabSetup
    {
        public const string Mid1PrefabPath = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";

        [MenuItem("Tools/SoulShift/Bosses/Add Chain Fence Pattern (Boss_Mid1)")]
        public static void Setup()
        {
            SetupPrefab(Mid1PrefabPath);
        }

        /// <summary>경로의 프리팹에 창살 가두기 모듈을 붙이고 예고 프리팹을 연결하고 순서 끝에 ChainFence를 더한다(테스트·배치 실행용).</summary>
        public static void SetupPrefab(string prefabPath)
        {
            var area = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ShockwaveTelegraphPath);
            if (area == null)
            {
                throw new System.InvalidOperationException($"{BossPatternPrefabSetup.ShockwaveTelegraphPath}에 예고 프리팹(Telegraph_Area)이 없습니다.");
            }

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null)
                {
                    controller = root.AddComponent<BossPatternController>();
                }

                var module = root.GetComponent<BossChainFencePattern>();
                if (module == null)
                {
                    module = root.AddComponent<BossChainFencePattern>();
                }

                var moduleData = new SerializedObject(module);
                moduleData.FindProperty("telegraphPrefab").objectReferenceValue = area;
                moduleData.ApplyModifiedPropertiesWithoutUndo();

                var data = new SerializedObject(controller);
                var order = data.FindProperty("patternOrder");
                bool present = false;
                for (int i = 0; i < order.arraySize; i++)
                {
                    if (order.GetArrayElementAtIndex(i).intValue == (int)BossPatternKind.ChainFence)
                    {
                        present = true;
                        break;
                    }
                }

                if (!present)
                {
                    order.arraySize++;
                    order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)BossPatternKind.ChainFence;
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
