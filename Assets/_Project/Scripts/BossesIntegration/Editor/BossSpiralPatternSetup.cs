using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 최종 보스 프리팹(Boss_Final)에 나선형 탄막(#360) 모듈과 발사 컴포넌트를 붙이고, patternOrder에 SpiralBarrage가 없으면 맨 끝에 더한다.
    /// 기존 돌진·방사형·충격파·연속 돌진의 순서와 값은 건드리지 않는다. 여러 번 실행해도 컴포넌트는 하나씩만 유지한다(멱등).
    /// 기존 설치 스크립트(BossPatternPrefabSetup)는 수정하지 않고 이 새 파일로 분리했다(다른 패턴 PR과 겹치지 않게).
    /// </summary>
    public static class BossSpiralPatternSetup
    {
        [MenuItem("Tools/SoulShift/Bosses/Setup Spiral Barrage Pattern (#360)")]
        public static void Setup()
        {
            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ProjectilePrefabPath);
            var projectileComponent = projectile != null ? projectile.GetComponent<EnemyProjectile2D>() : null;
            if (projectileComponent == null)
            {
                throw new System.InvalidOperationException($"{BossPatternPrefabSetup.ProjectilePrefabPath}에 EnemyProjectile2D가 없습니다.");
            }

            var root = PrefabUtility.LoadPrefabContents(BossPatternPrefabSetup.FinalBossPrefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null)
                {
                    throw new System.InvalidOperationException("Boss_Final에 BossPatternController가 없습니다. 먼저 Setup Final Boss Patterns를 실행하세요.");
                }

                if (root.GetComponent<BossSpiralBarragePattern>() == null)
                {
                    root.AddComponent<BossSpiralBarragePattern>();
                }

                var firer = root.GetComponent<BossSpiralProjectileFirer>();
                if (firer == null)
                {
                    firer = root.AddComponent<BossSpiralProjectileFirer>();
                }

                var firerData = new SerializedObject(firer);
                firerData.FindProperty("projectilePrefab").objectReferenceValue = projectileComponent;
                firerData.ApplyModifiedPropertiesWithoutUndo();

                EnsureInOrder(controller, BossPatternKind.SpiralBarrage);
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
