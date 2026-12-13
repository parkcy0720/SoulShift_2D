using SoulShift.Core;

namespace SoulShift.Player
{
    /// <summary>
    /// 보스 처치 슬로우(#705, AD4-21)의 호출 지점. "죽일 때" 슬로우는 보스 처치에만 쓰므로 일반 적·엘리트는 부르지 않는다.
    /// B는 보스가 죽을 때 <c>BossKillSlow.Play()</c> 한 줄만 부르면 된다. BossDirector.BossDefeated는 BossDefeatSlowMotion이 이미 구독해
    /// 같은 함수를 부르므로, 직접 부르지 않아도 되고 둘이 겹쳐도 슬로우는 한 번만 걸린다(더 늦게 끝나는 쪽을 따른다).
    /// timeScale은 GameFlow만 바꾼다. 일시정지·결과 화면이 오면 GameFlow가 슬로우를 끝낸다.
    /// </summary>
    public static class BossKillSlow
    {
        public const float DefaultScale = GameFlow.DefaultSlowMotionScale;
        public const float DefaultSeconds = 2f;

        /// <summary>기본값(0.15배·2초)으로 슬로우와 화면 효과를 시작한다. PLAY가 아니거나 GameFlow가 없으면 false.</summary>
        public static bool Play() => Play(DefaultScale, DefaultSeconds);

        public static bool Play(float scale, float seconds)
        {
            var flow = GameFlow.Instance;
            if (flow == null || !flow.RequestBossKillSlowMotion(scale, seconds)) return false;
            var fx = SlowMotionFx.Current;
            if (fx != null) fx.Begin(SlowMotionFx.Kind.Kill);
            return true;
        }
    }
}
