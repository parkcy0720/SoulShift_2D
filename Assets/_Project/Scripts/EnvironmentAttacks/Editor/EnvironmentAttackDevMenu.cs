using UnityEditor;
using UnityEngine;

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

            if (!attack.Use(kind))
            {
                Debug.LogWarning("[EnvironmentAttack] 사용하지 못했습니다. 정사영 Camera.main과 화면 안 적(아군 제외)이 있는지 확인하세요.");
            }
        }
    }
}
