using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// Enemy_Warrior에 EnemyStatusIndicator를 붙이고 #190의 Status_Stun/Slow/Knockback/Snowflake 프리팹을 연결한다.
    /// 마법사·암살자·골렘·보스 3종(·잡몹)은 Warrior 변형이라 상속받는다. 잡몹(A 소유)·보스 프리팹 파일은 수정하지 않는다.
    /// 표시 크기는 몸(Collider2D) 크기에 비례해 런타임에 정해지므로 변형마다 값을 따로 두지 않는다. 여러 번 실행해도 결과가 같다.
    /// </summary>
    public static class EnemyStatusIndicatorPrefabSetup
    {
        private const string WarriorPath = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";
        private const string ArtRoot = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/";

        [MenuItem("Tools/SoulShift/Enemies/Setup Status Indicator")]
        public static void Setup()
        {
            var stun = Load("Status_Stun");
            var slow = Load("Status_Slow");
            var knockback = Load("Status_Knockback");
            var snowflake = Load("Status_Snowflake");

            var root = PrefabUtility.LoadPrefabContents(WarriorPath);
            try
            {
                var indicator = root.GetComponent<EnemyStatusIndicator>();
                if (indicator == null) indicator = root.AddComponent<EnemyStatusIndicator>();
                indicator.SetPrefabs(stun, slow, knockback);
                indicator.SetSnowflakePrefab(snowflake);
                EditorUtility.SetDirty(indicator);
                PrefabUtility.SaveAsPrefabAsset(root, WarriorPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        private static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArtRoot + name + ".prefab");
            if (prefab == null) throw new System.InvalidOperationException(name + " 프리팹을 찾을 수 없습니다.");
            return prefab;
        }
    }
}
