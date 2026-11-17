using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossSoulBombStep
    {
        Idle,
        Chase,
        Warning,
        Done
    }

    /// <summary>
    /// 영혼 폭탄(제안, 팀 합의 대기)의 시간 흐름만 다룬다: Begin → 추격(fuse - warning초) → 폭발 예고(warning초) → 폭발(한 번) → 완료.
    /// 구체 이동·피해·제거는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 구체가 모두 파괴되면 EndEarly로 폭발 없이 끝낼 수 있다. 수치는 임시값(TBD)이다.
    /// </summary>
    public sealed class BossSoulBombSequence
    {
        private readonly float fuseSeconds;
        private readonly float warningSeconds;
        private float timer;

        public BossSoulBombSequence(float fuseSeconds, float warningSeconds)
        {
            this.fuseSeconds = Mathf.Max(0.02f, fuseSeconds);
            this.warningSeconds = Mathf.Clamp(warningSeconds, 0.01f, this.fuseSeconds);
        }

        public BossSoulBombStep Step { get; private set; }

        public float FuseSeconds => fuseSeconds;

        public float WarningSeconds => warningSeconds;

        /// <summary>시작 후 흐른 시간(초).</summary>
        public float Elapsed { get; private set; }

        /// <summary>폭발 예고(마지막 warningSeconds)가 시작될 때 한 번.</summary>
        public event Action WarningStarted;

        /// <summary>폭발할 때 한 번(구체 전부 파괴로 일찍 끝나면 나오지 않는다).</summary>
        public event Action Exploded;

        /// <summary>끝났을 때 한 번(폭발 뒤·EndEarly).</summary>
        public event Action Completed;

        /// <summary>시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            Elapsed = 0f;
            timer = fuseSeconds - warningSeconds;
            if (timer <= 0f)
            {
                Step = BossSoulBombStep.Warning;
                timer = warningSeconds;
                WarningStarted?.Invoke();
                return;
            }

            Step = BossSoulBombStep.Chase;
        }

        public void Tick(float deltaTime)
        {
            if ((Step != BossSoulBombStep.Chase && Step != BossSoulBombStep.Warning) || deltaTime <= 0f)
            {
                return;
            }

            Elapsed += deltaTime;
            timer -= deltaTime;
            if (timer > 0f)
            {
                return;
            }

            if (Step == BossSoulBombStep.Chase)
            {
                // 남은 시간이 넘치면 다음 단계로 이월한다(프레임이 길어도 폭발 시각이 밀리지 않는다).
                float carry = -timer;
                Step = BossSoulBombStep.Warning;
                timer = warningSeconds - carry;
                WarningStarted?.Invoke();
                if (timer > 0f)
                {
                    return;
                }
            }

            Step = BossSoulBombStep.Done;
            timer = 0f;
            Exploded?.Invoke();
            Completed?.Invoke();
        }

        /// <summary>폭발 없이 끝낸다(구체가 전부 파괴됨). 진행 중일 때만, Completed 한 번.</summary>
        public void EndEarly()
        {
            if (Step != BossSoulBombStep.Chase && Step != BossSoulBombStep.Warning)
            {
                return;
            }

            Step = BossSoulBombStep.Done;
            timer = 0f;
            Completed?.Invoke();
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossSoulBombStep.Idle;
            timer = 0f;
            Elapsed = 0f;
        }
    }
}
