using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 적 프리팹(기사·마법사·암살자·골렘·잡몹)과 보스 프리팹 3종에 EnemyStatusEffects와 새 런 정리 바인딩을 붙인다.
    /// 보스는 기절·밀쳐내기 면역(임시, TBD)이고 둔화만 받는다. 여러 번 실행해도 컴포넌트는 하나만 유지한다.
    /// </summary>
    public static class EnemyStatusEffectsPrefabSetup
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";

        // 정신 지배(AD-S06, §9.2) 대상은 잡몹뿐이라 일반 적 4종과 보스는 면역이고 잡몹만 면역이 아니다.
        private const string MobPrefab = EnemyRoot + "Mob_ShadowA.prefab";

        private static readonly string[] EnemyPrefabs =
        {
            EnemyRoot + "Enemy_Warrior.prefab", EnemyRoot + "Enemy_Mage.prefab", EnemyRoot + "Enemy_Assassin.prefab",
            EnemyRoot + "Enemy_Golem.prefab", EnemyRoot + "Mob_ShadowA.prefab"
        };

        private static readonly string[] BossPrefabs =
        {
            BossRoot + "Boss_Mid1.prefab", BossRoot + "Boss_Mid2.prefab", BossRoot + "Boss_Final.prefab"
        };

        [MenuItem("Tools/SoulShift/Enemies/Setup Status Effects")]
        public static void Setup()
        {
            foreach (var path in EnemyPrefabs) Apply(path, false, path != MobPrefab);
            foreach (var path in BossPrefabs) Apply(path, true, true);
            AssetDatabase.SaveAssets();
        }

        private static void Apply(string path, bool boss, bool immuneToAlly)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var effects = root.GetComponent<EnemyStatusEffects>();
                if (effects == null) effects = root.AddComponent<EnemyStatusEffects>();
                if (root.GetComponent<EnemyStatusEffectsRunResetBinding>() == null)
                {
                    root.AddComponent<EnemyStatusEffectsRunResetBinding>();
                }

                var data = new SerializedObject(effects);
                data.FindProperty("immuneToStun").boolValue = boss;
                data.FindProperty("immuneToKnockback").boolValue = boss;
                data.FindProperty("immuneToChaseBlock").boolValue = boss;
                data.FindProperty("immuneToAllyConversion").boolValue = immuneToAlly;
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
