using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 적 스킬 레벨 제공 컴포넌트(EnemySkillLevel)를 Enemy_Warrior에 붙인다. 마법사·암살자·골렘·잡몹은 Warrior 변형이라 상속으로 받는다.
    /// 보스 3종도 Warrior 변형이라 상속을 받으므로 보스 프리팹에서는 제거 오버라이드를 둔다(보스 스킬은 대상이 아니다).
    /// 여러 번 실행해도 결과가 같다.
    /// </summary>
    public static class EnemySkillLevelPrefabSetup
    {
        private const string WarriorPath = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";

        private static readonly string[] BossPrefabs =
        {
            "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab",
            "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
            "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab"
        };

        [MenuItem("Tools/SoulShift/Enemies/Setup Skill Level")]
        public static void Setup()
        {
            var warrior = PrefabUtility.LoadPrefabContents(WarriorPath);
            try
            {
                if (warrior.GetComponent<EnemySkillLevel>() == null)
                {
                    warrior.AddComponent<EnemySkillLevel>();
                    PrefabUtility.SaveAsPrefabAsset(warrior, WarriorPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(warrior);
            }

            foreach (var path in BossPrefabs)
            {
                var boss = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var inherited = boss.GetComponent<EnemySkillLevel>();
                    if (inherited != null)
                    {
                        Object.DestroyImmediate(inherited);
                        PrefabUtility.SaveAsPrefabAsset(boss, path);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(boss);
                }
            }

            AssetDatabase.SaveAssets();
        }
    }
}
