using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 최종 보스 프리팹(Boss_Final)에만 BossPatternController를 붙이고 적 투사체 프리팹을 연결한다.
    /// 중간 보스·일반 적 프리팹은 건드리지 않는다. 여러 번 실행해도 컴포넌트는 하나만 유지한다.
    /// </summary>
    public static class BossPatternPrefabSetup
    {
        public const string FinalBossPrefabPath = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        public const string ProjectilePrefabPath = "Assets/_Project/Prefabs/Enemies/EnemyProjectile.prefab";

        public const string ShockwaveTelegraphPath = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab";
        public const string ChargeTelegraphPath = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab";

        private static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new System.InvalidOperationException($"{path}에 예고 프리팹이 없습니다.");
            }

            return prefab;
        }

        [MenuItem("Tools/SoulShift/Bosses/Setup Final Boss Patterns")]
        public static void Setup()
        {
            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePrefabPath);
            var projectileComponent = projectile != null ? projectile.GetComponent<EnemyProjectile2D>() : null;
            if (projectileComponent == null)
            {
                throw new System.InvalidOperationException($"{ProjectilePrefabPath}에 EnemyProjectile2D가 없습니다.");
            }

            var root = PrefabUtility.LoadPrefabContents(FinalBossPrefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null)
                {
                    controller = root.AddComponent<BossPatternController>();
                }

                var data = new SerializedObject(controller);
                data.FindProperty("projectilePrefab").objectReferenceValue = projectileComponent;
                data.FindProperty("shockwaveTelegraphPrefab").objectReferenceValue = LoadPrefab(ShockwaveTelegraphPath);
                data.FindProperty("chargeTelegraphPrefab").objectReferenceValue = LoadPrefab(ChargeTelegraphPath);
                data.ApplyModifiedPropertiesWithoutUndo();
                EnsureChainCharge(root, controller);
                PrefabUtility.SaveAsPrefabAsset(root, FinalBossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// 연속 돌진 모듈(#358)을 붙이고, 패턴 순서에 ChainCharge가 없으면 맨 끝에 더한다(앞 3개 순서는 그대로).
        /// 이미 ChainCharge가 순서에 있으면 순서를 건드리지 않는다. 여러 번 실행해도 컴포넌트는 하나만 유지한다.
        /// </summary>
        private static void EnsureChainCharge(GameObject root, BossPatternController controller)
        {
            if (root.GetComponent<BossChainChargePattern>() == null)
            {
                root.AddComponent<BossChainChargePattern>();
            }

            var data = new SerializedObject(controller);
            var order = data.FindProperty("patternOrder");
            for (int i = 0; i < order.arraySize; i++)
            {
                if (order.GetArrayElementAtIndex(i).intValue == (int)BossPatternKind.ChainCharge)
                {
                    return;
                }
            }

            order.arraySize++;
            order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)BossPatternKind.ChainCharge;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
