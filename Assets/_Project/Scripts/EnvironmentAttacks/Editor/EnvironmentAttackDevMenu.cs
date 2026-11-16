using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.EnvironmentAttacks.EditorTools
{
    /// <summary>
    /// 개발자용 환경 공격 확인 메뉴. 슬롯(C #414)이 붙기 전에 플레이 모드에서 실행기를 직접 부른다. Editor 전용.
    /// </summary>
    internal static class EnvironmentAttackDevMenu
    {
        private const string Root = "Tools/SoulShift/Dev/EnvironmentAttack/";
        private const string PrefabRoot = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/";

        [MenuItem(Root + "Use Brazier Flame (Play Mode)")]
        private static void UseBrazier() => Use(EnvironmentAttackKind.BrazierFlame);

        [MenuItem(Root + "Use Watcher Beam (Play Mode)")]
        private static void UseBeam() => Use(EnvironmentAttackKind.WatcherBeam);

        [MenuItem(Root + "Use Soul Rift (Play Mode)")]
        private static void UseRift() => Use(EnvironmentAttackKind.SoulRift);

        [MenuItem(Root + "Use Brazier Flame (Play Mode)", true)]
        [MenuItem(Root + "Use Watcher Beam (Play Mode)", true)]
        [MenuItem(Root + "Use Soul Rift (Play Mode)", true)]
        private static bool CanUse() => Application.isPlaying;

        // Integration(Assembly-CSharp)의 새 런 정리 바인딩. EnvironmentAttacks 어셈블리는 Core를 참조하지 않으므로 이름으로 찾는다.
        private const string RunResetBindingType = "SoulShift.Integration.PlayerEnvironmentAttackRunResetBinding, Assembly-CSharp";

        private static void EnsureRunResetBinding(GameObject target)
        {
            var type = Type.GetType(RunResetBindingType);
            if (type == null)
            {
                Debug.LogWarning("[EnvironmentAttack] PlayerEnvironmentAttackRunResetBinding을 찾지 못해 새 런 정리가 연결되지 않았습니다.");
                return;
            }

            if (target.GetComponent(type) == null) target.AddComponent(type);
        }

        private static void Use(EnvironmentAttackKind kind)
        {
            var attack = Object.FindFirstObjectByType<PlayerEnvironmentAttack>();
            if (attack == null)
            {
                attack = new GameObject("PlayerEnvironmentAttackDev").AddComponent<PlayerEnvironmentAttack>();
                attack.SetTelegraphPrefabs(
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "Telegraph_Area.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "Telegraph_Charge.prefab"));
            }

            EnsureRunResetBinding(attack.gameObject); // 개발 메뉴로 시작한 환경 공격도 새 판에 남지 않게 한다
            if (!attack.Use(kind))
            {
                Debug.LogWarning("[EnvironmentAttack] 사용하지 못했습니다. 정사영 Camera.main과 화면 안 적(아군 제외)이 있는지 확인하세요.");
            }
        }
    }
}
