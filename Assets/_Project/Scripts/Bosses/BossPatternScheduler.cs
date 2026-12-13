using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 패턴 종류. 번호는 직렬화(Inspector의 patternOrder)에 저장되므로 한 번 정한 번호는 바꾸지 않는다.
    /// 새 패턴은 아래 보스별 구역에 번호를 명시해 한 줄씩 추가한다. 구역 사이를 주석 줄로 띄워 병렬 PR이 같은 줄을 건드리지 않게 한다.
    /// 번호만 있고 IBossPatternModule이 없는 종류는 BossPatternController가 건너뛴다(경고).
    /// </summary>
    public enum BossPatternKind
    {
        // 기본 패턴 3개(컨트롤러 내장, 최종 보스)
        Charge = 0,
        Radial = 1,
        Shockwave = 2,

        // 영혼 사냥꾼 모듈 패턴 (1xx): #358 연속 돌진, #359 영혼 흡수, #360 나선형 탄막, #361 분신 소환
        ChainCharge = 100,
        SoulAbsorb = 101,
        SpiralBarrage = 102,
        ShadowClone = 103,
        SoulBomb = 104,
        InputReversal = 105, // #555 이동 입력 반전 (효과음은 #566에서 연결 전까지 없음)

        // 집행관 모듈 패턴 (2xx): #350 사슬 당기기, #351 사슬 회전, #352 내리찍기, #353 창살 가두기
        ChainPull = 200,
        ChainSweep = 201,
        GroundSlam = 202,
        ChainFence = 203,
        ChainMarch = 204,
        LeapLanding = 205, // #554 도약 착지

        // 감찰관 모듈 패턴 (3xx): #354 추적 광선, #355 감시안 소환, #356 순간이동, #357 유도탄 살포
        TrackingBeam = 300,
        WatcherEyes = 301,
        Teleport = 302,
        HomingBarrage = 303,
        PrismCross = 304,
    }

    public enum BossPatternPhase
    {
        Cooldown,
        Telegraph,
        Active
    }

    /// <summary>패턴 하나의 예고(Telegraph)와 실행(Active) 시간. Active가 0이면 실행 순간에 한 번만 일어나는 패턴이다.</summary>
    public readonly struct BossPatternTiming
    {
        public BossPatternTiming(BossPatternKind kind, float telegraphSeconds, float activeSeconds)
        {
            Kind = kind;
            TelegraphSeconds = Mathf.Max(0f, telegraphSeconds);
            ActiveSeconds = Mathf.Max(0f, activeSeconds);
        }

        public BossPatternKind Kind { get; }
        public float TelegraphSeconds { get; }
        public float ActiveSeconds { get; }
    }

    /// <summary>
    /// 최종 보스 패턴의 순서와 시간만 다룬다(쿨다운 → 예고 → 실행 → 쿨다운). 이동·피해·투사체는 모른다.
    /// 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐르므로, 일시정지 중에는 호출하지 않으면 멈춘다.
    /// 패턴은 정해진 순서로 돌아가며, 쿨다운은 패턴이 끝난 뒤부터 센다. 수치는 모두 임시값(TBD-11)이다.
    /// </summary>
    public sealed class BossPatternScheduler
    {
        private readonly BossPatternTiming[] patterns;
        private readonly float cooldownSeconds;
        private BossPatternTiming currentTiming;
        private int nextIndex;
        private float timer;

        public BossPatternScheduler(float cooldownSeconds, BossPatternTiming[] patterns)
        {
            if (patterns == null || patterns.Length == 0)
            {
                throw new ArgumentException("패턴이 하나 이상 필요합니다.", nameof(patterns));
            }

            this.cooldownSeconds = Mathf.Max(0.01f, cooldownSeconds);
            this.patterns = (BossPatternTiming[])patterns.Clone();
            Reset();
        }

        public BossPatternPhase Phase { get; private set; }
        public BossPatternKind Current { get; private set; }

        /// <summary>현재 단계가 끝날 때까지 남은 시간.</summary>
        public float Remaining => timer;

        public event Action<BossPatternKind> TelegraphStarted;
        public event Action<BossPatternKind> ActiveStarted;
        public event Action<BossPatternKind> Finished;

        /// <summary>처음 상태(쿨다운 가득, 첫 패턴부터)로 돌린다. 이벤트는 발생시키지 않는다.</summary>
        public void Reset()
        {
            Phase = BossPatternPhase.Cooldown;
            timer = cooldownSeconds;
            nextIndex = 0;
        }

        /// <summary>deltaTime만큼 진행한다. 넘친 시간은 다음 단계로 이어진다.</summary>
        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f)
            {
                if (timer > remaining)
                {
                    timer -= remaining;
                    return;
                }

                remaining -= timer;
                timer = 0f;
                Advance();
            }
        }

        /// <summary>실행 단계를 시간이 다 되기 전에 끝낸다(돌진이 경계에 닿았을 때 등). 실행 중이 아니면 무시한다.</summary>
        public void EndActive()
        {
            if (Phase == BossPatternPhase.Active)
            {
                Finish();
            }
        }

        private void Advance()
        {
            switch (Phase)
            {
                case BossPatternPhase.Cooldown:
                    StartPattern();
                    break;
                case BossPatternPhase.Telegraph:
                    BeginActive();
                    break;
                default:
                    Finish();
                    break;
            }
        }

        private void StartPattern()
        {
            var timing = currentTiming = patterns[nextIndex];
            nextIndex = (nextIndex + 1) % patterns.Length;
            Current = timing.Kind;
            if (timing.TelegraphSeconds > 0f)
            {
                Phase = BossPatternPhase.Telegraph;
                timer = timing.TelegraphSeconds;
                TelegraphStarted?.Invoke(Current);
                return;
            }

            BeginActive();
        }

        private void BeginActive()
        {
            var timing = currentTiming;
            Phase = BossPatternPhase.Active;
            timer = timing.ActiveSeconds;
            ActiveStarted?.Invoke(Current);

            // 핸들러가 Reset 등으로 상태를 바꿨다면 건드리지 않는다.
            if (Phase == BossPatternPhase.Active && timing.ActiveSeconds <= 0f)
            {
                Finish();
            }
        }

        private void Finish()
        {
            var finished = Current;
            Phase = BossPatternPhase.Cooldown;
            timer = cooldownSeconds;
            Finished?.Invoke(finished);
        }
    }
}
