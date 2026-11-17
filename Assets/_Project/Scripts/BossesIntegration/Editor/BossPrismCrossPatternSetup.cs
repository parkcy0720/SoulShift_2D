using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 영혼 감찰관(Boss_Mid2)에 교차 광선(PrismCross, 제안, 팀 합의 대기) 모듈을 붙이고 패턴 순서 끝에 더한다.
    /// 여러 번 실행해도 컴포넌트는 하나만 유지하고, 이미 순서에 있으면 다시 더하지 않으며 Inspector에서 바꾼 값은 건드리지 않는다.
    /// 다른 보스 프리팹과 기존 패턴 모듈·순서는 건드리지 않는다. 컨트롤러가 없으면(= 감찰관 기본 설치가 먼저 필요) 예외를 던진다.
    /// </summary>
    public static class BossPrismCrossPatternSetup
    {
        [MenuItem("Tools/SoulShift/Bosses/Setup Prism Cross (Mid2) Pattern")]
        public static void Setup()
        {
            var root = PrefabUtility.LoadPrefabContents(BossInspectorPatternSetup.InspectorBossPrefabPath);
            try
            {
                var controller = root.GetComponent<BossPatternController>();
                if (controller == null)
                {
                    throw new System.InvalidOperationException("Boss_Mid2에 BossPatternController가 없습니다. 먼저 'Setup Inspector (Mid2) Patterns'를 실행하세요.");
                }

                BossInspectorPatternSetup.EnsureModule<BossPrismCrossPattern>(root, controller, BossPatternKind.PrismCross);
                PrefabUtility.SaveAsPrefabAsset(root, BossInspectorPatternSetup.InspectorBossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
