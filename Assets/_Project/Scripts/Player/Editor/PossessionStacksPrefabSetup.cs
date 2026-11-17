using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// Player.prefab에 PossessionStacks를 미리 붙인다(#432). 지금은 PossessionSystem이 실행 중에 코드로 붙여서
    /// 스택 수치(단계 크기·상한·단계당 비율)를 Inspector에서 조정할 수 없다. 붙이면 첫 플레이테스트에서 Inspector로 조정할 수 있다.
    /// PossessionSystem은 이미 붙어 있으면 그 컴포넌트를 쓰므로 동작은 같다. 다시 실행해도 안전하다(이미 있으면 건너뜀).
    /// </summary>
    public static class PossessionStacksPrefabSetup
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        [MenuItem("Tools/SoulShift/Player/Add PossessionStacks To Player Prefab")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode before applying.");

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                if (root.GetComponent<PossessionStacks>() != null)
                {
                    Debug.Log("PossessionStacksPrefabSetup: Player.prefab에 이미 PossessionStacks가 있습니다.");
                    return;
                }

                root.AddComponent<PossessionStacks>();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("PossessionStacksPrefabSetup: Player.prefab에 PossessionStacks를 추가했습니다.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
