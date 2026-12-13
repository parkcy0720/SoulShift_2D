using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// Play 중 플레이어 옆에 몸 종류별 테스트 시체를 소환한다(#80). 씬 파일은 수정하지 않는다.
    /// 메뉴: Tools/SoulShift/테스트 시체 소환. 단축키는 Ctrl+Alt+1~4.
    /// </summary>
    public static class PlayerTestCorpseMenu
    {
        private const string CorpsePrefab = "Assets/_Project/Prefabs/Player/PlayerTestCorpse.prefab";
        private const string BodyDir = "Assets/_Project/Data/Enemies/Body_";

        [MenuItem("Tools/SoulShift/테스트 시체 소환/기사 %&1")] private static void Knight() => Spawn("Warrior");
        [MenuItem("Tools/SoulShift/테스트 시체 소환/마법사 %&2")] private static void Mage() => Spawn("Mage");
        [MenuItem("Tools/SoulShift/테스트 시체 소환/암살자 %&3")] private static void Assassin() => Spawn("Assassin");
        [MenuItem("Tools/SoulShift/테스트 시체 소환/골렘 %&4")] private static void Golem() => Spawn("Golem");

        private static void Spawn(string bodyName)
        {
            var player = Object.FindFirstObjectByType<SoulShift.Player.PlayerStateController>();
            if (!Application.isPlaying || player == null)
            {
                Debug.LogWarning("테스트 시체는 Play 모드에서 플레이어가 있을 때만 소환할 수 있습니다.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorpsePrefab);
            var body = AssetDatabase.LoadAssetAtPath<SoulShift.Player.BodyDefinition>(BodyDir + bodyName + ".asset");
            if (prefab == null || body == null)
            {
                Debug.LogError($"테스트 시체를 만들 수 없습니다. 프리팹({CorpsePrefab}) 또는 몸 데이터({BodyDir}{bodyName}.asset)를 찾지 못했습니다.");
                return;
            }

            var corpse = Object.Instantiate(prefab, player.transform.position + Vector3.right, Quaternion.identity);
            corpse.GetComponent<SoulShift.Player.PlayerTestCorpse>().SetBody(body);
        }
    }
}
