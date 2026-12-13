using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 중간 보스 1(철쇄 집행관, Boss_Mid1)에 BossPatternController와 내리찍기(#352)·사슬 회전(#351)·사슬 당기기(#350) 모듈을 붙이고 순서를 정한다(제안, 팀 합의 대기).
    /// Boss_Final 설치(BossPatternPrefabSetup)는 건드리지 않고, 보스별 설정은 이 파일처럼 보스마다 새 파일·새 메서드로 둔다.
    /// 여러 번 실행해도 컴포넌트는 하나씩만 유지하고 같은 값으로 수렴한다(멱등). 프리팹은 손으로 열지 않고 이 메뉴로만 고친다.
    /// 감찰관(Mid2)이 같은 일반화를 하면 EnsureController 같은 줄이 겹칠 수 있다. 병합 때 합친다.
    /// </summary>
    public static class BossExecutionerPatternPrefabSetup
    {
        public const string Mid1PrefabPath = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";

        /// <summary>
        /// 집행관 기본 순서(임시, TBD): 내리찍기 → 사슬 회전 → 사슬 당기기. 창살 가두기(#353)는 자기 설치 메뉴(BossChainFencePrefabSetup)가 순서 끝에 더하고,
        /// 이 설치를 다시 실행해도 프리팹에 창살 가두기 모듈이 있으면 순서 끝에 ChainFence를 유지한다.
        /// </summary>
        public static readonly BossPatternKind[] ExecutionerOrder =
            { BossPatternKind.GroundSlam, BossPatternKind.ChainSweep, BossPatternKind.ChainPull };

        [MenuItem("Tools/SoulShift/Bosses/Setup Executioner Patterns (Boss_Mid1)")]
        public static void Setup()
        {
            SetupPrefab(Mid1PrefabPath);
        }

        /// <summary>경로의 프리팹에 컨트롤러·집행관 모듈을 붙인다(테스트·배치 실행용).</summary>
        public static void SetupPrefab(string prefabPath)
        {
            var area = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ShockwaveTelegraphPath);
            var charge = AssetDatabase.LoadAssetAtPath<GameObject>(BossPatternPrefabSetup.ChargeTelegraphPath);
            if (area == null || charge == null)
            {
                throw new System.InvalidOperationException("예고 프리팹(Telegraph_Area·Telegraph_Charge)을 찾을 수 없습니다.");
            }

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var controller = EnsureController(root);
                var data = new SerializedObject(controller);
                data.FindProperty("shockwaveTelegraphPrefab").objectReferenceValue = area;
                data.FindProperty("chargeTelegraphPrefab").objectReferenceValue = charge;
                var order = data.FindProperty("patternOrder");
                bool keepFence = root.GetComponent<BossChainFencePattern>() != null;
                bool keepMarch = root.GetComponent<BossChainMarchPattern>() != null;
                bool keepLeap = root.GetComponent<BossLeapLandingPattern>() != null;
                order.arraySize = ExecutionerOrder.Length + (keepFence ? 1 : 0) + (keepMarch ? 1 : 0) + (keepLeap ? 1 : 0);
                for (int i = 0; i < ExecutionerOrder.Length; i++)
                {
                    order.GetArrayElementAtIndex(i).intValue = (int)ExecutionerOrder[i];
                }

                if (keepFence)
                {
                    order.GetArrayElementAtIndex(ExecutionerOrder.Length).intValue = (int)BossPatternKind.ChainFence;
                }

                // 철쇄 진군은 자기 설치 메뉴(BossChainMarchPrefabSetup)가 순서 끝에 더한다. 이 설치를 다시 실행해도 모듈이 있으면 끝에 유지한다.
                if (keepMarch)
                {
                    order.GetArrayElementAtIndex(ExecutionerOrder.Length + (keepFence ? 1 : 0)).intValue = (int)BossPatternKind.ChainMarch;
                }

                // 도약 착지(#554)도 자기 설치 메뉴(BossLeapLandingPrefabSetup)가 순서 끝에 더하며, 모듈이 있으면 맨 끝에 유지한다.
                if (keepLeap)
                {
                    order.GetArrayElementAtIndex(order.arraySize - 1).intValue = (int)BossPatternKind.LeapLanding;
                }

                data.ApplyModifiedPropertiesWithoutUndo();
                EnsureModule<BossGroundSlamPattern>(root);
                EnsureModule<BossChainSweepPattern>(root);
                EnsureModule<BossChainPullPattern>(root);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        private static BossPatternController EnsureController(GameObject root)
        {
            var controller = root.GetComponent<BossPatternController>();
            return controller != null ? controller : root.AddComponent<BossPatternController>();
        }

        private static void EnsureModule<T>(GameObject root) where T : Component
        {
            if (root.GetComponent<T>() == null)
            {
                root.AddComponent<T>();
            }
        }
    }
}
