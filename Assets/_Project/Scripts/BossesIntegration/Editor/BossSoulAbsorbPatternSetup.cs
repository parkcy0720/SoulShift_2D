using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 최종 보스 프리팹(Boss_Final)에 영혼 흡수(#359) 모듈을 붙이고 구역 예고 프리팹(Telegraph_Area)을 연결한다.
    /// patternOrder에 SoulAbsorb가 없으면 맨 끝에 더한다. 기존 패턴의 순서와 값은 건드리지 않는다. 여러 번 실행해도 컴포넌트는 하나만 유지한다(멱등).
    /// 기존 설치 스크립트(BossPatternPrefabSetup)는 수정하지 않고 이 새 파일로 분리했다(다른 패턴 PR과 겹치지 않게).
    /// </summary>
    public static class BossSoulAbsorbPatternSetup
    {
        [MenuItem("Tools/SoulShift/Bosses/Setup Soul Absorb Pattern (#359)")]
        public static void Setup()
        {
            var telegraph = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ShockwaveTelegraphPath);
            if (telegraph == null)
            {
                throw new System.InvalidOperationException($"{BossPatternPrefabSetup.ShockwaveTelegraphPath}에 예고 프리팹이 없습니다.");
            }

            var root = PrefabUtility.LoadPrefabContents(BossPatternPrefabSetup.FinalBossPrefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null)
                {
                    throw new System.InvalidOperationException("Boss_Final에 BossPatternController가 없습니다. 먼저 Setup Final Boss Patterns를 실행하세요.");
                }

                var module = root.GetComponent<BossSoulAbsorbPattern>();
                if (module == null)
                {
                    module = root.AddComponent<BossSoulAbsorbPattern>();
                }

                var moduleData = new SerializedObject(module);
                moduleData.FindProperty("zoneTelegraphPrefab").objectReferenceValue = telegraph;
                moduleData.ApplyModifiedPropertiesWithoutUndo();

                EnsureInOrder(controller, BossPatternKind.SoulAbsorb);
                PrefabUtility.SaveAsPrefabAsset(root, BossPatternPrefabSetup.FinalBossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>순서에 kind가 없으면 맨 끝에 더한다. 이미 있으면 순서를 건드리지 않는다.</summary>
        private static void EnsureInOrder(BossPatternController controller, BossPatternKind kind)
        {
            var data = new SerializedObject(controller);
            var order = data.FindProperty("patternOrder");
            for (int i = 0; i < order.arraySize; i++)
            {
                if (order.GetArrayElementAtIndex(i).intValue == (int)kind)
                {
                    return;
                }
            }

            order.arraySize++;
            order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)kind;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
