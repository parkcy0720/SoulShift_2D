using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossPatternKind
    {
        Charge,
        Radial,
        Shockwave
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
