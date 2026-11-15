using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossAbsorbStep
    {
        Idle,
        Absorb,
        Recover,
        Done
    }

    /// <summary>
    /// 영혼 흡수(#359)의 단계만 다룬다: 흡수(구역 유지 + tickInterval마다 피해 틱) → 마무리 → 완료.
    /// 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 흡수 단계로 시작한다.
    /// 끌림·피해·예고 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 첫 피해 틱은 흡수 시작 후 tickInterval 뒤이며, 흡수 시간 안에서 interval 간격으로 반복한다(흡수 단계가 끝나는 순간의 틱도 포함).
    /// 한 번에 큰 deltaTime이 와도 틱은 시간이 흐른 만큼만 순서대로 일어난다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossSoulAbsorbSequence
    {
        public const float MinSeconds = 0.01f;

        private readonly float absorbSeconds;
        private readonly float tickInterval;
        private readonly float recoverSeconds;
        private float stepElapsed;
        private float tickElapsed;

        public BossSoulAbsorbSequence(float absorbSeconds, float tickInterval, float recoverSeconds)
        {
            this.absorbSeconds = Mathf.Max(MinSeconds, absorbSeconds);
            this.tickInterval = Mathf.Max(MinSeconds, tickInterval);
            this.recoverSeconds = Mathf.Max(0f, recoverSeconds);
        }

        public BossAbsorbStep Step { get; private set; }

        /// <summary>이번 흡수에서 지금까지 일어난 피해 틱 수.</summary>
        public int TicksFired { get; private set; }

        /// <summary>실행 구간 전체 길이(흡수 + 마무리).</summary>
        public float TotalSeconds => absorbSeconds + recoverSeconds;

        /// <summary>흡수 구간에서 일어날 틱의 총 수(흡수 시간 ÷ 간격, 내림).</summary>
        public int PlannedTicks => Mathf.FloorToInt(absorbSeconds / tickInterval + 0.0001f);

        public event Action AbsorbStarted;
        /// <summary>피해 틱 하나. 인자는 이번 흡수에서 몇 번째 틱인지(1부터).</summary>
        public event Action<int> DamageTick;
        public event Action AbsorbEnded;
        public event Action Completed;

        /// <summary>흡수부터 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            Step = BossAbsorbStep.Absorb;
            stepElapsed = 0f;
            tickElapsed = 0f;
            TicksFired = 0;
            AbsorbStarted?.Invoke();
        }

        /// <summary>시간이 흐른다. 넘친 시간은 다음 단계로 이어진다.</summary>
        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && (Step == BossAbsorbStep.Absorb || Step == BossAbsorbStep.Recover))
            {
                if (Step == BossAbsorbStep.Absorb)
                {
                    float toTick = tickInterval - tickElapsed;
                    float toEnd = absorbSeconds - stepElapsed;
                    float advance = Mathf.Min(remaining, Mathf.Min(toTick, toEnd));
                    stepElapsed += advance;
                    tickElapsed += advance;
                    remaining -= advance;

                    if (tickElapsed >= tickInterval - 0.00001f)
                    {
                        tickElapsed = 0f;
                        TicksFired++;
                        DamageTick?.Invoke(TicksFired);
                        if (Step != BossAbsorbStep.Absorb)
                        {
                            return; // 핸들러가 Cancel 등으로 상태를 바꿨다.
                        }
                    }

                    if (stepElapsed >= absorbSeconds - 0.00001f)
                    {
                        EndAbsorb();
                    }
                    else if (advance <= 0f)
                    {
                        return;
                    }
                }
                else
                {
                    float toEnd = recoverSeconds - stepElapsed;
                    if (remaining < toEnd)
                    {
                        stepElapsed += remaining;
                        return;
                    }

                    remaining -= toEnd;
                    Finish();
                }
            }
        }

        /// <summary>흡수를 시간이 다 되기 전에 끝내고 마무리로 넘어간다. 흡수 중이 아니면 무시한다.</summary>
        public void EndAbsorb()
        {
            if (Step != BossAbsorbStep.Absorb)
            {
                return;
            }

            Step = BossAbsorbStep.Recover;
            stepElapsed = 0f;
            AbsorbEnded?.Invoke();
            if (Step == BossAbsorbStep.Recover && recoverSeconds <= 0f)
            {
                Finish();
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossAbsorbStep.Idle;
            stepElapsed = 0f;
            tickElapsed = 0f;
            TicksFired = 0;
        }

        private void Finish()
        {
            Step = BossAbsorbStep.Done;
            Completed?.Invoke();
        }
    }
}
