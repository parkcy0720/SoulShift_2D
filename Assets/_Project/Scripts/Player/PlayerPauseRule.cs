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
        /// <summary>슬로우 동안 플레이어 조작·게이지만 잠근다. 사망 모션·파편 등 시각 연출은 IsPresentationPaused를 쓴다.</summary>
        public static bool IsPlayerControlLocked() => IsPresentationPaused()
            || (GameFlow.Instance != null && GameFlow.Instance.IsSlowMotionActive);

        // 실제 정지(일시정지·결과 화면·timeScale 0)만 본다. 보스·적은 사망 슬로우 중에도 계속 움직이므로 슬로우는 포함하지 않는다.
        public static bool IsGamePaused() => IsPresentationPaused();

        public static bool IsPresentationPaused()
        {
            var flow = GameFlow.Instance;
            if (flow != null && !flow.IsPlaying) return true;

            return Time.timeScale <= 0f;
        }
    }
}
