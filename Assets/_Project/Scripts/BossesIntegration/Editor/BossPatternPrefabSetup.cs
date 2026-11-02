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
                PrefabUtility.SaveAsPrefabAsset(root, FinalBossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
