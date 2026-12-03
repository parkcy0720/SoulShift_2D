using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum TimeUpStrikeStep
    {
        Idle,
        /// <summary>워프 예고. 보스가 사라지고 도착 위치에 예고가 뜬다.</summary>
        Telegraph,
        /// <summary>워프해 플레이어 옆에 나타났고 일격 직전이다.</summary>
        Windup,
        /// <summary>일격 뒤 마무리. 사망 처리는 이미 요청된 뒤다.</summary>
        Recover,
        Done
    }

    /// <summary>
    /// 시간 종료 연출(#686)의 단계만 다룬다: 예고 → 워프(Warped) → 일격 대기 → 일격(Struck) → 마무리 → 완료(Completed).
    /// 위치·무적·피해는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class TimeUpStrikeTimeline
    {
        private readonly float telegraphSeconds;
        private readonly float windupSeconds;
        private readonly float recoverSeconds;
        private float timer;

        public TimeUpStrikeTimeline(float telegraphSeconds, float windupSeconds, float recoverSeconds)
        {
            this.telegraphSeconds = Sanitize(telegraphSeconds);
            this.windupSeconds = Sanitize(windupSeconds);
            this.recoverSeconds = Sanitize(recoverSeconds);
        }

        public TimeUpStrikeStep Step { get; private set; }

        public float TotalSeconds => telegraphSeconds + windupSeconds + recoverSeconds;

        /// <summary>단계가 시작될 때(Done 포함).</summary>
        public event Action<TimeUpStrikeStep> StepStarted;
        /// <summary>예고가 끝나 워프하는 순간(Telegraph 끝). 진행마다 한 번.</summary>
        public event Action Warped;
        /// <summary>일격 순간(Windup 끝). 진행마다 한 번.</summary>
        public event Action Struck;
        public event Action Completed;

        public void Begin() => Enter(TimeUpStrikeStep.Telegraph, telegraphSeconds);

        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && Step != TimeUpStrikeStep.Idle && Step != TimeUpStrikeStep.Done)
            {
                if (timer > remaining)
                {
                    timer -= remaining;
                    return;
                }

                remaining -= timer;
                timer = 0f;
                if (!Advance())
                {
                    return;
                }
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(새 런·취소·비활성).</summary>
        public void Cancel()
        {
            Step = TimeUpStrikeStep.Idle;
            timer = 0f;
        }

        private bool Advance()
        {
            switch (Step)
            {
                case TimeUpStrikeStep.Telegraph:
                    Warped?.Invoke();
                    if (Step != TimeUpStrikeStep.Telegraph)
                    {
                        return false; // 핸들러가 Cancel했다.
                    }

                    Enter(TimeUpStrikeStep.Windup, windupSeconds);
                    return Step == TimeUpStrikeStep.Windup;
                case TimeUpStrikeStep.Windup:
                    Struck?.Invoke();
                    if (Step != TimeUpStrikeStep.Windup)
                    {
                        return false;
                    }

                    Enter(TimeUpStrikeStep.Recover, recoverSeconds);
                    return Step == TimeUpStrikeStep.Recover;
                case TimeUpStrikeStep.Recover:
                    Step = TimeUpStrikeStep.Done;
                    timer = 0f;
                    StepStarted?.Invoke(TimeUpStrikeStep.Done);
                    if (Step == TimeUpStrikeStep.Done)
                    {
                        Completed?.Invoke();
                    }

                    return false;
                default:
                    return false;
            }
        }

        private void Enter(TimeUpStrikeStep step, float seconds)
        {
            Step = step;
            timer = seconds;
            StepStarted?.Invoke(step);
        }

        private static float Sanitize(float seconds) => float.IsNaN(seconds) || float.IsInfinity(seconds) ? 0f : Mathf.Max(0f, seconds);
    }
}
