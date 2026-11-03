using SoulShift.Bosses;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 보스 3종의 충돌체를 보이는 몸에 맞추고(Variant의 BoxCollider2D 크기 override) 접촉 공격 사거리(Enemy_Boss*.asset의 attackRange)를 맞춘다.
    /// 보이는 몸통 지름은 Idle 프레임 불투명 영역(높이·폭 평균)을 측정한 값이고 충돌체는 그 70%다(임시, TBD).
    /// 보스 Visual 크기·A의 아트는 건드리지 않는다. 여러 번 실행해도 결과가 같다.
    /// </summary>
    public static class BossColliderPrefabSetup
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs/Bosses/";
        private const string EnemyRoot = "Assets/_Project/Data/Enemies/";

        // 측정한 보이는 몸통 지름(월드 유닛: Mid1 3.7, Mid2 3.8, Final 5.7)에서 정한 충돌체 한 변(월드 유닛, 반올림).
        public static readonly (string prefab, string enemy, float visibleBody, float colliderWorld)[] Bosses =
        {
            ("Boss_Mid1", "Enemy_BossMid1", 3.7f, 2.6f),
            ("Boss_Mid2", "Enemy_BossMid2", 3.8f, 2.7f),
            ("Boss_Final", "Enemy_BossFinal", 5.7f, 4.0f),
        };

        [MenuItem("Tools/SoulShift/Bosses/Fit Colliders To Body")]
        public static void Setup()
        {
            foreach (var (prefabName, enemyName, _, colliderWorld) in Bosses)
            {
                var path = PrefabRoot + prefabName + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var box = root.GetComponent<BoxCollider2D>();
                    if (box == null) throw new System.InvalidOperationException(prefabName + "에 BoxCollider2D가 없습니다.");
                    var scale = root.transform.localScale;
                    box.size = new Vector2(colliderWorld / Mathf.Abs(scale.x), colliderWorld / Mathf.Abs(scale.y));
                    box.offset = Vector2.zero;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }

                var enemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyRoot + enemyName + ".asset");
                if (enemy == null) throw new System.InvalidOperationException(enemyName + " 에셋을 찾을 수 없습니다.");
                var data = new SerializedObject(enemy);
                data.FindProperty("attackRange").floatValue = BossBodyFit.AttackRange(colliderWorld);
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(enemy);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
