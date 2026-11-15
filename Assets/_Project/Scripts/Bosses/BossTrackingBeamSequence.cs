using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossBeamStep
    {
        Idle,
        /// <summary>얇은 조준선이 목표를 천천히 따라간다.</summary>
        Track,
        /// <summary>조준선이 고정되고 판정 폭으로 넓어진다(판정 전 마지막 경고).</summary>
        Lock,
        /// <summary>빔이 나간다. 일정 간격(틱)마다 판정한다.</summary>
        Fire,
        Done
    }

    /// <summary>
    /// 추적 광선(#354)의 단계와 조준 각도만 다룬다: 추적 → 고정 → 발사(틱 판정) → 완료.
    /// 판정 위치·피해·예고 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 발사 틱: 발사가 시작되는 순간 0번 틱, 이후 tickInterval마다 한 번, fireSeconds를 넘기지 않는다(= ceil(fireSeconds / tickInterval)번).
    /// 수치(추적·고정·발사 시간, 틱 간격, 회전 속도)는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossTrackingBeamSequence
    {
        private const float Epsilon = 0.000001f;

        private readonly float trackSeconds;
        private readonly float lockSeconds;
        private readonly float fireSeconds;
        private readonly float tickInterval;
        private readonly float turnSpeed;
        private float timer;
        private float fireElapsed;
        private int ticksEmitted;

        public BossTrackingBeamSequence(float trackSeconds, float lockSeconds, float fireSeconds, float tickInterval, float turnSpeedDegreesPerSecond)
        {
            this.trackSeconds = Mathf.Max(0f, trackSeconds);
            this.lockSeconds = Mathf.Max(0f, lockSeconds);
            this.fireSeconds = Mathf.Max(0.01f, fireSeconds);
            this.tickInterval = Mathf.Max(0.01f, tickInterval);
            turnSpeed = Mathf.Max(0f, turnSpeedDegreesPerSecond);
        }

        public BossBeamStep Step { get; private set; }

        /// <summary>지금 조준 각도(도). Begin에서 정해지고 추적 중에만 바뀐다.</summary>
        public float AimDegrees { get; private set; }

        /// <summary>이번 발사에서 지금까지 낸 틱 수.</summary>
        public int TicksEmitted => ticksEmitted;

        /// <summary>발사 구간에서 나올 총 틱 수.</summary>
        public int TotalTicks => Mathf.CeilToInt(fireSeconds / tickInterval - Epsilon);

        public float TotalSeconds => trackSeconds + lockSeconds + fireSeconds;

        public event Action<BossBeamStep> StepStarted;
        /// <summary>발사 판정 틱(0부터). 이 이벤트에서 피해를 판정한다.</summary>
        public event Action<int> FireTick;
        public event Action Completed;

        /// <summary>startDegrees 방향으로 추적부터 시작한다. 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin(float startDegrees)
        {
            AimDegrees = startDegrees;
            ticksEmitted = 0;
            fireElapsed = 0f;
            Enter(BossBeamStep.Track);
        }

        /// <summary>시간이 흐른다. 추적 중에는 targetDegrees 쪽으로 돌고, 넘친 시간은 다음 단계로 이어진다.</summary>
        public void Tick(float deltaTime, float targetDegrees)
        {
            float remaining = deltaTime;
            while (remaining > 0f && Step != BossBeamStep.Idle && Step != BossBeamStep.Done)
            {
                float used = Mathf.Min(remaining, timer);
                if (Step == BossBeamStep.Track)
                {
                    AimDegrees = BossBeamMath.RotateToward(AimDegrees, targetDegrees, turnSpeed * used);
                }
                else if (Step == BossBeamStep.Fire)
                {
                    fireElapsed += used;
                    EmitDueTicks();
                    if (Step != BossBeamStep.Fire)
                    {
                        return; // 틱 핸들러가 Cancel했다.
                    }
                }

                timer -= used;
                remaining -= used;
                if (timer > Epsilon)
                {
                    return;
                }

                if (!Advance())
                {
                    return;
                }
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossBeamStep.Idle;
            timer = 0f;
            fireElapsed = 0f;
            ticksEmitted = 0;
        }

        // 다음 단계로 간다. 핸들러가 Cancel했거나 끝났으면 false.
        private bool Advance()
        {
            switch (Step)
            {
                case BossBeamStep.Track:
                    Enter(BossBeamStep.Lock);
                    return Step == BossBeamStep.Lock || Step == BossBeamStep.Fire || Step == BossBeamStep.Done;
                case BossBeamStep.Lock:
                    Enter(BossBeamStep.Fire);
                    return Step == BossBeamStep.Fire || Step == BossBeamStep.Done;
                case BossBeamStep.Fire:
                    Step = BossBeamStep.Done;
                    timer = 0f;
                    StepStarted?.Invoke(BossBeamStep.Done);
                    if (Step == BossBeamStep.Done)
                    {
                        Completed?.Invoke();
                    }

                    return false;
                default:
                    return false;
            }
        }

        private void Enter(BossBeamStep step)
        {
            Step = step;
            switch (step)
            {
                case BossBeamStep.Track:
                    timer = trackSeconds;
                    break;
                case BossBeamStep.Lock:
                    timer = lockSeconds;
                    break;
                case BossBeamStep.Fire:
                    timer = fireSeconds;
                    fireElapsed = 0f;
                    ticksEmitted = 0;
                    break;
            }

            StepStarted?.Invoke(step);
            if (step == BossBeamStep.Fire && Step == BossBeamStep.Fire)
            {
                EmitDueTicks(); // 발사가 시작되는 순간 0번 틱
            }

            // 시간이 0인 단계는 곧바로 다음으로 넘긴다(Tick이 다음 단계를 시작한다).
        }

        private void EmitDueTicks()
        {
            while (ticksEmitted * tickInterval <= fireElapsed + Epsilon && ticksEmitted * tickInterval < fireSeconds - Epsilon)
            {
                int index = ticksEmitted;
                ticksEmitted++;
                FireTick?.Invoke(index);
                if (Step != BossBeamStep.Fire)
                {
                    return;
                }
            }
        }
    }
}
