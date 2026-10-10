using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 플레이어 쪽 정지 판정. 이동 입력·피해 처리가 같은 기준을 쓰도록 한 곳에 둔다.
    /// GameFlow가 있으면 PLAY가 아닐 때 정지로 보고, GameFlow가 없는 테스트 Scene에서는 timeScale 0을 정지로 본다.
    /// </summary>
    internal static class PlayerPauseRule
    {
        public static bool IsGamePaused()
        {
            var flow = GameFlow.Instance;
            if (flow != null && !flow.IsPlaying) return true;

            return Time.timeScale <= 0f;
        }
    }
}
