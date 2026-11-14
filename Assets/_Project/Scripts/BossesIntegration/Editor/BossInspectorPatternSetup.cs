using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 영혼 감찰관(Boss_Mid2, 중간 보스 2)에 BossPatternController와 감찰관 모듈 패턴(추적 광선 #354, 감시안 소환 #355)을 붙인다(제안, 팀 합의 대기).
    /// BossPatternPrefabSetup(최종 보스)은 건드리지 않고, 보스별 설정을 받는 일반화는 이 파일의 EnsureController·EnsureModule·EnsureInOrder로 둔다.
    /// 여러 번 실행해도 컴포넌트는 하나씩만 유지하고, 이미 순서에 있는 패턴과 Inspector에서 바꾼 값은 건드리지 않는다.
    /// 감찰관은 Hunter 전용 몸체 모션이 없어 돌진·방사형·충격파는 쓰지 않는다(모듈 패턴만 순서에 넣는다).
    /// </summary>
    public static class BossInspectorPatternSetup
    {
        public const string InspectorBossPrefabPath = "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab";

        [MenuItem("Tools/SoulShift/Bosses/Setup Inspector (Mid2) Patterns")]
        public static void Setup()
        {
            var root = PrefabUtility.LoadPrefabContents(InspectorBossPrefabPath);
            try
            {
                var controller = EnsureController(root, out bool created);
                if (created)
                {
                    // 새로 붙인 컨트롤러의 기본 순서(돌진·방사형·충격파)는 감찰관에게 맞지 않으므로 비운다.
                    var order = new SerializedObject(controller).FindProperty("patternOrder");
                    order.arraySize = 0;
                    order.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                }

                EnsureModule<BossTrackingBeamPattern>(root, controller, BossPatternKind.TrackingBeam);
                EnsureLauncher(root);
                var eyes = EnsureModule<BossWatcherEyesPattern>(root, controller, BossPatternKind.WatcherEyes);
                var eyeData = new SerializedObject(eyes);
                var eyeTelegraph = eyeData.FindProperty("eyeTelegraphPrefab");
                if (eyeTelegraph.objectReferenceValue == null)
                {
                    // 비어 있을 때만 채운다(Inspector에서 바꾼 값은 유지).
                    eyeTelegraph.objectReferenceValue = LoadPrefab(BossPatternPrefabSetup.ShockwaveTelegraphPath);
                    eyeData.ApplyModifiedPropertiesWithoutUndo();
                }

                // 유도탄 살포(#357)·순간이동(#356). 순서: 추적 광선 → 감시안 → 유도탄 → 순간이동(번호는 303 → 302 순으로 더함).
                var homing = EnsureModule<BossHomingBarragePattern>(root, controller, BossPatternKind.HomingBarrage);
                FillIfEmpty(homing, "telegraphPrefab", LoadPrefab(BossPatternPrefabSetup.ShockwaveTelegraphPath));
                var teleport = EnsureModule<BossTeleportPattern>(root, controller, BossPatternKind.Teleport);
                FillIfEmpty(teleport, "telegraphPrefab", LoadPrefab(BossPatternPrefabSetup.ShockwaveTelegraphPath));
                SetBlockingLayersIfUnset(teleport);
                PrefabUtility.SaveAsPrefabAsset(root, InspectorBossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>컨트롤러를 하나만 붙이고 예고 프리팹(필수 리소스)을 연결한다. 투사체 프리팹은 EnemyProjectile.prefab을 쓴다.</summary>
        internal static BossPatternController EnsureController(GameObject root, out bool created)
        {
            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ProjectilePrefabPath);
            var projectileComponent = projectile != null ? projectile.GetComponent<EnemyProjectile2D>() : null;
            if (projectileComponent == null)
            {
                throw new System.InvalidOperationException($"{BossPatternPrefabSetup.ProjectilePrefabPath}에 EnemyProjectile2D가 없습니다.");
            }

            var controller = root.GetComponent<BossPatternController>();
            created = controller == null;
            if (created)
            {
                controller = root.AddComponent<BossPatternController>();
            }

            var data = new SerializedObject(controller);
            data.FindProperty("projectilePrefab").objectReferenceValue = projectileComponent;
            data.FindProperty("shockwaveTelegraphPrefab").objectReferenceValue = LoadPrefab(BossPatternPrefabSetup.ShockwaveTelegraphPath);
            data.FindProperty("chargeTelegraphPrefab").objectReferenceValue = LoadPrefab(BossPatternPrefabSetup.ChargeTelegraphPath);
            data.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        private static void FillIfEmpty(Component component, string field, Object value)
        {
            var data = new SerializedObject(component);
            var property = data.FindProperty(field);
            if (property.objectReferenceValue == null)
            {
                // 비어 있을 때만 채운다(Inspector에서 바꾼 값은 유지).
                property.objectReferenceValue = value;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 순간이동 도착 위치가 겹치면 안 되는 레이어: Obstacle 레이어가 있으면 그것(없으면 0). 이미 값이 있으면 건드리지 않는다.
        private static void SetBlockingLayersIfUnset(Component teleport)
        {
            var data = new SerializedObject(teleport);
            var property = data.FindProperty("blockingLayers");
            if (property.FindPropertyRelative("m_Bits").uintValue == 0u)
            {
                int layer = LayerMask.NameToLayer("Obstacle");
                property.FindPropertyRelative("m_Bits").uintValue = layer >= 0 ? 1u << layer : 0u;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>공용 탄 발사 컴포넌트(#355·#357 공유)를 하나만 붙이고 투사체 프리팹을 연결한다.</summary>
        internal static BossProjectileLauncher EnsureLauncher(GameObject root)
        {
            var launcher = root.GetComponent<BossProjectileLauncher>();
            if (launcher == null)
            {
                launcher = root.AddComponent<BossProjectileLauncher>();
            }

            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ProjectilePrefabPath);
            var data = new SerializedObject(launcher);
            data.FindProperty("projectilePrefab").objectReferenceValue = projectile != null ? projectile.GetComponent<EnemyProjectile2D>() : null;
            data.ApplyModifiedPropertiesWithoutUndo();
            return launcher;
        }

        /// <summary>모듈 컴포넌트를 하나만 붙이고, 패턴 순서에 kind가 없으면 맨 끝에 더한다.</summary>
        internal static T EnsureModule<T>(GameObject root, BossPatternController controller, BossPatternKind kind) where T : Component
        {
            var module = root.GetComponent<T>();
            if (module == null)
            {
                module = root.AddComponent<T>();
            }

            EnsureInOrder(controller, kind);
            return module;
        }

        internal static void EnsureInOrder(BossPatternController controller, BossPatternKind kind)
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

        internal static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new System.InvalidOperationException($"{path}에 예고 프리팹이 없습니다.");
            }

            return prefab;
        }
    }
}
