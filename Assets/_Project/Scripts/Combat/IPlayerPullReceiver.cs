using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>끌어당김의 종류. 영혼은 SoulAbsorb만 받고 육체는 모두 받는다(#362, 제안 · 팀 합의 대기).</summary>
    public enum PullKind
    {
        /// <summary>보스 사슬 당기기(#350). 육체만 받는다.</summary>
        Chain,
        /// <summary>보스 영혼 흡수(#359). 육체와 영혼 모두 받는다. 피해는 없다.</summary>
        SoulAbsorb,
    }

    /// <summary>끌어당김이 끝난 이유.</summary>
    public enum PullEndReason
    {
        Arrived,
        Expired,
        /// <summary>호출자의 EndPull, 기절·밀쳐내기·영혼 전환·재시작·비활성화 등으로 중단됐다.</summary>
        Cancelled,
        /// <summary>다른 호출자가 새 끌어당김을 걸어 바뀌었다.</summary>
        Replaced,
    }

    /// <summary>
    /// 보스 패턴이 플레이어를 한 지점 쪽으로 끌어당기는 수신 지점. 구현은 PlayerStatusEffects(Player 쪽)에 있다.
    /// 호출자는 목표 지점·속도·최대 시간만 넘기고, 이동·충돌은 플레이어의 Rigidbody2D가 처리하므로 벽·장애물은 통과하지 않는다.
    /// 호출하지 않으면 기존 이동은 바뀌지 않는다.
    /// </summary>
    public interface IPlayerPullReceiver
    {
        bool IsPulled { get; }

        /// <summary>
        /// source가 target 방향으로 speed(유닛/초)로 최대 maxSeconds 동안 끌어당긴다. 받을 수 없으면(영혼에게 Chain, 빙의 연출 중, 잘못된 인자) false.
        /// 같은 source가 다시 호출하면 값만 바꾸고, 다른 source면 새 호출이 이전 끌어당김을 대체한다.
        /// </summary>
        bool BeginPull(object source, Vector2 target, float speed, float maxSeconds, PullKind kind);

        /// <summary>source의 끌어당김을 끝낸다. 일반 이동으로 즉시 돌아간다. source가 다르면 무시한다.</summary>
        void EndPull(object source);
    }
}
