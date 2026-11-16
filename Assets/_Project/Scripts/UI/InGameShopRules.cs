using SoulShift.Core;

namespace SoulShift.UI
{
    /// <summary>
    /// 인게임 상점을 열 수 있는지 정하는 규칙(#413, 01 §18.1). 상태가 없는 순수 함수만 둔다.
    /// </summary>
    public static class InGameShopRules
    {
        /// <summary>
        /// 플레이 진행 중(육체·영혼 모두)에만 연다. Pause·선택·교체·결과 화면은 GameState가 PLAY가 아니라 막힌다.
        /// 보스 등장 연출(컷씬~필드 확장 종료)과 빙의 연출(히트스톱 포함) 중에도 막는다. 연출이 끝난 보스 전투 중에는 열 수 있다.
        /// </summary>
        public static bool CanOpen(GameState state, bool hitStopActive, bool bossCinematic, bool possessionPlaying)
        {
            return state == GameState.Play && !hitStopActive && !bossCinematic && !possessionPlaying;
        }
    }
}
