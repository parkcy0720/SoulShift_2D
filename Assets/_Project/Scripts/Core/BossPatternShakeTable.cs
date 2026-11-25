using SoulShift.Bosses;

namespace SoulShift.Core
{
    /// <summary>
    /// 보스 패턴별 화면 흔들림 강도 표(시험값, TBD-12). 모든 패턴을 같은 세기로 흔들면 오히려 밋밋해지므로
    /// 발동(PatternActivated) 순간의 충격 크기에 맞춰 단계를 나눈다. null이면 흔들지 않는다.
    /// 기준: 바닥을 치거나 몸으로 부딪치는 공격이 가장 강하고, 탄막·소환·이동기는 약하다.
    /// 새 패턴을 추가하면 이 표에도 한 줄을 추가한다(시험이 모든 패턴에 규칙이 있는지 검사한다).
    /// </summary>
    public static class BossPatternShakeTable
    {
        /// <summary>발동(판정 시작) 순간의 흔들림 단계.</summary>
        public static ShakeLevel? ForActivated(BossPatternKind kind)
        {
            switch (kind)
            {
                // 최종 보스 기본 3패턴
                case BossPatternKind.Shockwave: return ShakeLevel.Boss;     // 바닥 충격파: 가장 강하다
                case BossPatternKind.Charge: return ShakeLevel.Heavy;       // 돌진 출발
                case BossPatternKind.Radial: return ShakeLevel.Medium;      // 방사형 탄막 발사

                // 영혼 사냥꾼 모듈
                case BossPatternKind.ChainCharge: return ShakeLevel.Medium;
                case BossPatternKind.SoulAbsorb: return ShakeLevel.Light;
                case BossPatternKind.SpiralBarrage: return ShakeLevel.Light;
                case BossPatternKind.ShadowClone: return ShakeLevel.Light;
                case BossPatternKind.SoulBomb: return ShakeLevel.Light;     // 발동은 소환, 폭발 순간은 별도 연출
                case BossPatternKind.InputReversal: return ShakeLevel.Light; // #555 임시값(TBD): 피해 없는 상태 부여

                // 집행관 모듈
                case BossPatternKind.GroundSlam: return ShakeLevel.Boss;    // 내리찍기
                case BossPatternKind.ChainMarch: return ShakeLevel.Heavy;   // 걸음마다 쿵쿵
                case BossPatternKind.ChainPull: return ShakeLevel.Medium;
                case BossPatternKind.ChainSweep: return ShakeLevel.Medium;
                case BossPatternKind.ChainFence: return ShakeLevel.Medium;
                case BossPatternKind.LeapLanding: return ShakeLevel.Boss;   // #554 착지 내리찍기급(GroundSlam과 같은 단계, 임시값 TBD). 흔드는 시점은 실행 시작이 아니라 착지(PatternImpact)

                // 감찰관 모듈
                case BossPatternKind.TrackingBeam: return ShakeLevel.Medium;
                case BossPatternKind.PrismCross: return ShakeLevel.Medium;
                case BossPatternKind.WatcherEyes: return ShakeLevel.Light;
                case BossPatternKind.Teleport: return ShakeLevel.Light;
                case BossPatternKind.HomingBarrage: return ShakeLevel.Light;

                default: return null;
            }
        }

        /// <summary>
        /// 예고 시작 순간의 흔들림 단계. 큰 공격 4종만 약하게 한 번 떨어 "곧 온다"를 알린다. 나머지는 흔들지 않는다
        /// (모든 패턴이 예고마다 흔들면 정작 발동의 흔들림이 묻힌다).
        /// </summary>
        public static ShakeLevel? ForTelegraph(BossPatternKind kind)
        {
            switch (kind)
            {
                case BossPatternKind.Shockwave:
                case BossPatternKind.Charge:
                case BossPatternKind.GroundSlam:
                case BossPatternKind.ChainMarch:
                    return ShakeLevel.Light;
                default:
                    return null;
            }
        }
    }
}
