using SoulShift.Bosses;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스 패턴 하나가 지켜야 할 계약(제안, 팀 합의 대기). 패턴 = 이 인터페이스를 구현한 MonoBehaviour 하나(새 파일)다.
    /// 보스 프리팹의 BossPatternController와 같은 GameObject에 붙이면 컨트롤러가 GetComponents로 찾아
    /// patternOrder에 있는 Kind와 이어 준다. 컨트롤러는 순서·시간(BossPatternScheduler)과 공통 정지·정리를 맡고, 모듈은 그 패턴만 맡는다.
    ///
    /// 호출 규칙(컨트롤러가 보장):
    /// - BeginTelegraph/BeginActive/Tick/FixedTick은 일시정지·기절·밀쳐내기·등장 연출·사망 중에는 호출되지 않는다(시간이 멈춘다).
    /// - BeginTelegraph 직전에 추적(EnemyBrain2D)이 꺼지고 진행 중인 일반 공격이 취소돼 있다. 예고가 0초면 BeginTelegraph 없이 BeginActive부터 온다.
    /// - Tick은 예고 단계가 아니라 실행(Active) 단계에서만 매 프레임 호출된다. FixedTick도 실행 단계에서만 호출된다.
    /// - Finished는 실행이 끝났을 때(시간 만료, host.EndPattern) 호출된다. 이미 추적이 다시 켜진 뒤다.
    /// - Cancel은 보스 사망·새 런·컴포넌트 비활성에서 호출된다. 예고·FX·소환물·속도를 정리하고 내부 상태를 처음으로 돌린다(이벤트는 없다).
    ///   예고(host.CreateTelegraph)와 몸체 FX는 컨트롤러도 정리하지만, 모듈이 만든 다른 객체(소환물·투사체 등)는 모듈이 직접 지운다.
    /// - 게임 오버·클리어·타이틀에서도 Cancel이 불린다(몸체 자세와 스케줄러는 새 런까지 유지). 예고가 2개 이상 필요하면 host.CreateExtraTelegraph를 쓴다(컨트롤러가 추적·정리).
    /// - 이벤트는 컨트롤러가 낸다: PatternStarted(예고 시작) → PatternActivated(실행 시작) → PatternFinished(종료). 모듈이 직접 내지 않는다.
    /// - 돌진 계열 이동은 host.StepCharge(BossChargeStepMath)를 쓴다.
    /// - 피해는 host.ScaledDamage(배율)로 계산하고 PlayerStateController.TakeDamage 경로로만 준다(영혼·무적 판정은 그쪽이 맡는다).
    /// </summary>
    public interface IBossPatternModule
    {
        /// <summary>이 모듈이 맡는 패턴 종류. BossPatternKind에 번호를 명시한 값이어야 한다.</summary>
        BossPatternKind Kind { get; }

        /// <summary>스케줄러에 넘길 예고·실행 시간. 실행 시간이 모듈 내부 단계 합보다 짧으면 안 된다(끝나는 시점은 host.EndPattern으로 정한다).</summary>
        BossPatternTiming Timing { get; }

        /// <summary>컨트롤러 Awake에서 한 번 호출된다.</summary>
        void Bind(BossPatternController host);

        void BeginTelegraph();
        void BeginActive();
        void Tick(float deltaTime);
        void FixedTick();
        void Finished();
        void Cancel();
    }
}
