using System.IO;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Bosses.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > Bosses 메뉴로 보스 3종의 EnemyDefinition·BossDefinition 에셋을 만들거나 임시 수치로 되돌린다.
    /// 이미 있는 에셋은 같은 파일을 유지한 채 값만 덮어쓴다(GUID 보존). 프리팹 연결은 하지 않는다.
    /// 모든 수치는 임시값(TBD)이며 03_QA_AND_OPEN_ISSUES.md에 같은 값을 적는다.
    /// </summary>
    public static class BossAssetGenerator
    {
        private const string EnemyFolder = "Assets/_Project/Data/Enemies";
        private const string BossFolder = "Assets/_Project/Data/Bosses";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Bosses";
        private const string BasePrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";

        // 탐지 범위는 AlwaysChase가 켜져 있어 쓰이지 않지만 EnemyDefinition.IsValid(탐지 ≥ 공격 범위)를 만족해야 한다.
        private const float DetectionRange = 10f;

        // HP는 기획서 값에 육체와 같은 ×10 환산을 쓰고 공격력은 그대로 쓴다.
        private struct Spec
        {
            public string BossAsset;
            public string EnemyAsset;
            public string Id;
            public string DisplayName;
            public int Index;
            public bool IsFinal;
            public float Hp;
            public float Damage;
            public float MoveSpeed;
            public float AttackRange;
            public float AttackInterval;
            public int RewardCoin;
            public int RewardHp;
            public float SizeScale;
            public Color Tint;
        }

        private static readonly Spec[] Specs =
        {
            new Spec { BossAsset = "Boss_Mid1", EnemyAsset = "Enemy_BossMid1", Id = "boss.mid1", DisplayName = "Mid Boss 1", Index = 0, IsFinal = false, Hp = 1000f, Damage = 20f, MoveSpeed = 1.5f, AttackRange = 2.55f, AttackInterval = 1.5f, RewardCoin = 50, RewardHp = 30, SizeScale = 2f, Tint = new Color(1f, 0.6f, 0.6f) },
            new Spec { BossAsset = "Boss_Mid2", EnemyAsset = "Enemy_BossMid2", Id = "boss.mid2", DisplayName = "Mid Boss 2", Index = 1, IsFinal = false, Hp = 2000f, Damage = 35f, MoveSpeed = 1.8f, AttackRange = 2.65f, AttackInterval = 1.2f, RewardCoin = 100, RewardHp = 50, SizeScale = 2f, Tint = new Color(0.6f, 0.7f, 1f) },
            new Spec { BossAsset = "Boss_Final", EnemyAsset = "Enemy_BossFinal", Id = "boss.final", DisplayName = "Final Boss", Index = 2, IsFinal = true, Hp = 3000f, Damage = 60f, MoveSpeed = 2f, AttackRange = 3.55f, AttackInterval = 1f, RewardCoin = 0, RewardHp = 0, SizeScale = 3f, Tint = new Color(0.8f, 0.5f, 1f) },
        };

        [MenuItem("Tools/SoulShift/Bosses/Create Boss Assets (TBD values)")]
        public static void CreateAssets()
        {
            Directory.CreateDirectory(EnemyFolder);
            Directory.CreateDirectory(BossFolder);
            Directory.CreateDirectory(PrefabFolder);

            foreach (var spec in Specs)
            {
                var enemy = LoadOrCreate<EnemyDefinition>($"{EnemyFolder}/{spec.EnemyAsset}.asset");
                ApplyEnemy(enemy, spec);

                var boss = LoadOrCreate<BossDefinition>($"{BossFolder}/{spec.BossAsset}.asset");
                var prefab = CreatePrefab(spec, enemy);
                ApplyBoss(boss, enemy, prefab, spec);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BossAssets] 보스 3종 에셋을 임시 수치로 만들었습니다.");
        }

        // Enemy_Warrior의 Prefab Variant. 루트 Transform을 키워 충돌체도 같은 비율로 커지고, 자식 Visual의 색만 바꾼다.
        // EnemyCorpse 등 컴포넌트는 그대로 둔다(시체 여부는 EnemyDefinition 값으로만 막는다).
        private static GameObject CreatePrefab(Spec spec, EnemyDefinition enemy)
        {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
            if (basePrefab == null)
            {
                throw new FileNotFoundException($"기반 프리팹이 없습니다: {BasePrefabPath}");
            }

            var path = $"{PrefabFolder}/{spec.BossAsset}.prefab";
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            try
            {
                instance.name = spec.BossAsset;
                instance.transform.localScale = Vector3.one * spec.SizeScale;

                var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
                var lifecycleSo = new SerializedObject(lifecycle);
                lifecycleSo.FindProperty("definition").objectReferenceValue = enemy;
                lifecycleSo.ApplyModifiedPropertiesWithoutUndo();

                var renderer = instance.GetComponentInChildren<SpriteRenderer>(true);
                if (renderer != null)
                {
                    renderer.color = spec.Tint;
                }

                return PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void ApplyEnemy(EnemyDefinition enemy, Spec spec)
        {
            var so = new SerializedObject(enemy);
            so.FindProperty("id").stringValue = spec.Id;
            so.FindProperty("displayName").stringValue = spec.DisplayName;
            so.FindProperty("maxHealth").floatValue = spec.Hp;
            so.FindProperty("moveSpeed").floatValue = spec.MoveSpeed;
            so.FindProperty("detectionRange").floatValue = DetectionRange;
            so.FindProperty("alwaysChase").boolValue = true;
            so.FindProperty("attackRange").floatValue = spec.AttackRange;
            so.FindProperty("attackDamage").floatValue = spec.Damage;
            so.FindProperty("attackInterval").floatValue = spec.AttackInterval;
            // 보스는 빙의 불가·시체 없음. EnemyCorpse 컴포넌트는 프리팹에 남기고 이 값으로만 막는다.
            so.FindProperty("leavesPossessableCorpse").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(enemy);
        }

        private static void ApplyBoss(BossDefinition boss, EnemyDefinition enemy, GameObject prefab, Spec spec)
        {
            var so = new SerializedObject(boss);
            so.FindProperty("enemy").objectReferenceValue = enemy;
            so.FindProperty("spawnIndex").intValue = spec.Index;
            so.FindProperty("isFinal").boolValue = spec.IsFinal;
            so.FindProperty("rewardCoin").intValue = spec.RewardCoin;
            so.FindProperty("rewardHp").intValue = spec.RewardHp;
            so.FindProperty("prefab").objectReferenceValue = prefab;
            so.FindProperty("sizeScale").floatValue = spec.SizeScale;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(boss);
        }
    }
}
