using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>
    /// 플레이어가 육체 HP 피해를 받기 직전에 스킬이 끼어드는 지점(#363, 불굴의 의지·가시 갑주용).
    /// Player 오브젝트에 이 인터페이스를 구현한 컴포넌트를 붙이면 <c>PlayerStateController.TakeDamage</c>가
    /// 영혼·무적·정지·게임 오버 거부 조건을 통과한 뒤 HP를 깎기 전에 <see cref="Order"/> 순서로 호출한다.
    /// 계약: 돌려주는 값은 필터를 통과한 뒤 남은 피해량이다. 0이면 전부 방어, 입력보다 크게 돌려줘도
    /// 입력으로 제한된다(필터가 피해를 늘릴 수 없다). 0 이하는 전부 방어, NaN은 값을 모르는 것으로 보고 무시한다 —
    /// <see cref="PlayerDamageFilterRules.Sanitize"/> 참고. 순서가 같으면 호출 순서는 정해져 있지 않다.
    /// 필터는 같은 피해 한 건에 한 번만 호출되며 HP·이벤트를 직접 바꾸지 않는다.
    /// </summary>
    public interface IPlayerDamageFilter
    {
        /// <summary>작을수록 먼저 호출된다. 전부 방어(불굴)가 감소(가시 갑주)보다 먼저 오도록 방어 -100, 감소 0을 쓴다.</summary>
        int Order { get; }

        /// <summary>남은 피해량을 돌려준다. 호출 중 전부 방어했다면 0을 돌려준다.</summary>
        float Filter(in PlayerDamageContext context);
    }

    /// <summary>필터가 읽는 피해 한 건의 정보. 공격자가 없는 환경·바닥 피해는 <see cref="Source"/>가 null이다.</summary>
    public readonly struct PlayerDamageContext
    {
        public PlayerDamageContext(float originalAmount, float currentAmount, GameObject source)
        {
            OriginalAmount = originalAmount;
            CurrentAmount = currentAmount;
            Source = source;
        }

        /// <summary>어떤 필터도 거치기 전의 원래 피해(가시 갑주 반사 기준).</summary>
        public float OriginalAmount { get; }

        /// <summary>앞선 필터를 거친 뒤 지금까지 남은 피해.</summary>
        public float CurrentAmount { get; }

        /// <summary>공격한 적·보스. 환경·바닥 피해는 null. 파괴됐으면 Unity null일 수 있다.</summary>
        public GameObject Source { get; }
    }

    /// <summary>
    /// 피해 한 건의 최종 처리 결과. <c>PlayerStateController.Damaged</c>(Applied &gt; 0)와
    /// <c>DamageBlocked</c>(Applied == 0)로 전달된다.
    /// </summary>
    public readonly struct PlayerDamageResult
    {
        public PlayerDamageResult(float originalAmount, float appliedAmount, GameObject source)
        {
            OriginalAmount = originalAmount;
            AppliedAmount = appliedAmount;
            Source = source;
        }

        /// <summary>필터 전 원래 피해.</summary>
        public float OriginalAmount { get; }

        /// <summary>실제로 HP에 반영된(또는 막힌 경우 0인) 피해.</summary>
        public float AppliedAmount { get; }

        /// <summary>공격자. 환경·바닥 피해는 null.</summary>
        public GameObject Source { get; }

        /// <summary>필터가 피해를 전부 막았는지.</summary>
        public bool IsFullyBlocked => !(AppliedAmount > 0f);
    }
}
