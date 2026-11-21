namespace SoulShift.MapEffects
{
    /// <summary>
    /// 맵 환경 효과 하나(용암·발판·공포 묘지·마력 유적)가 구현하는 인터페이스. 관리자가 호출 순서를 보장한다:
    /// Apply → (Tick / Pause / Resume)* → Remove. Remove 뒤에는 효과가 만든 오브젝트·둔화·예고·피해 판정이 하나도 남으면 안 된다.
    /// 면역은 효과가 스스로 계산하지 말고 <see cref="IMapEffectContext.IsImmune"/>만 쓴다.
    /// </summary>
    public interface IMapEffect
    {
        /// <summary>맵이 켜질 때 한 번. 오브젝트 생성·타이머 시작.</summary>
        void Apply(IMapEffectContext context);

        /// <summary>맵이 꺼질 때(맵 전환·새 판·사망·종료) 한 번. 모든 효과를 제거한다. 여러 번 불려도 안전해야 한다.</summary>
        void Remove();

        /// <summary>일시정지·맵 전환 연출 시작. 타이머·피해 틱을 멈춘다.</summary>
        void Pause();

        /// <summary>정지 사유가 모두 풀렸을 때. 멈춘 지점부터 재개한다.</summary>
        void Resume();

        /// <summary>정지 중이 아닐 때만 매 프레임 부른다(dt는 scaled 시간).</summary>
        void Tick(float deltaTime);
    }

    /// <summary>효과가 플레이어 몸 상태를 읽는 창구. 면역 판정은 여기로만 한다.</summary>
    public interface IMapEffectContext
    {
        MapEffectMap Map { get; }

        /// <summary>현재 플레이어 몸(영혼 포함).</summary>
        MapEffectBody CurrentBody { get; }

        /// <summary>현재 몸이 현재 맵 효과에 면역이면 true. 판정할 때마다 읽는다(몸이 바뀔 수 있다).</summary>
        bool IsImmune { get; }

        /// <summary>임의 몸 기준 판정. <see cref="MapImmunity.IsImmune"/>과 같다.</summary>
        bool IsImmuneTo(MapEffectBody body);
    }
}
