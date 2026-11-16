using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// Play 중 플레이어 옆에 테스트 상자를 소환한다(#422). 씬 파일은 수정하지 않는다.
    /// 메뉴: Tools/SoulShift/테스트 상자 소환. 단축키는 Ctrl+Alt+5. 위치를 옮겨 시체와 거리를 비교해 본다.
    /// </summary>
    public static class PlayerTestChestMenu
    {
        [MenuItem("Tools/SoulShift/테스트 상자 소환 %&5")]
        private static void Spawn()
        {
            var player = Object.FindFirstObjectByType<SoulShift.Player.PlayerStateController>();
            if (!Application.isPlaying || player == null)
            {
                Debug.LogWarning("테스트 상자는 Play 모드에서 플레이어가 있을 때만 소환할 수 있습니다.");
                return;
            }

            var chest = new GameObject("TestChest");
            chest.transform.position = player.transform.position + Vector3.left;
            chest.transform.localScale = Vector3.one * 0.6f;

            var spriteRenderer = chest.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            spriteRenderer.color = new Color(1f, 0.85f, 0.2f);
            spriteRenderer.sortingOrder = 5;

            var collider = chest.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            chest.AddComponent<SoulShift.Player.PlayerTestChest>();
        }
    }
}
