using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossTeleportStep
    {
        Idle,
        /// <summary>사라지는 중(이미 무적).</summary>
        Vanish,
        /// <summary>보이지 않는 상태. 도착 위치를 정하고 예고를 띄운다.</summary>
        Hidden,
        /// <summary>도착해 다시 나타났고 예고가 남아 있다(타격 전 경고).</summary>
        Warn,
        /// <summary>타격 뒤 잠깐 멈춘다.</summary>
        Recover,
        Done
    }

    /// <summary>
    /// 순간이동(#356)의 단계만 다룬다: 사라짐 → 숨음 → 나타남(예고) → 타격 → 마무리 → 완료.
    /// 위치·무적·충돌체·피해는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossTeleportSequence
    {
        private readonly float vanishSeconds;
        private readonly float hiddenSeconds;
        private readonly float warnSeconds;
        private readonly float recoverSeconds;
        private float timer;

        public BossTeleportSequence(float vanishSeconds, float hiddenSeconds, float warnSeconds, float recoverSeconds)
        {
            this.vanishSeconds = Mathf.Max(0f, vanishSeconds);
            this.hiddenSeconds = Mathf.Max(0f, hiddenSeconds);
            this.warnSeconds = Mathf.Max(0.01f, warnSeconds);
            this.recoverSeconds = Mathf.Max(0f, recoverSeconds);
        }

        public BossTeleportStep Step { get; private set; }

        public float TotalSeconds => vanishSeconds + hiddenSeconds + warnSeconds + recoverSeconds;

        /// <summary>단계가 시작될 때(Done 포함).</summary>
        public event Action<BossTeleportStep> StepStarted;
        /// <summary>예고가 끝나 타격하는 순간(Warn 끝, Recover 시작 직전). 패턴마다 한 번.</summary>
        public event Action Struck;
        public event Action Completed;

        public void Begin() => Enter(BossTeleportStep.Vanish, vanishSeconds);

        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && Step != BossTeleportStep.Idle && Step != BossTeleportStep.Done)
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

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossTeleportStep.Idle;
            timer = 0f;
        }

        private bool Advance()
        {
            switch (Step)
            {
                case BossTeleportStep.Vanish:
                    Enter(BossTeleportStep.Hidden, hiddenSeconds);
                    return Step == BossTeleportStep.Hidden;
                case BossTeleportStep.Hidden:
                    Enter(BossTeleportStep.Warn, warnSeconds);
                    return Step == BossTeleportStep.Warn;
                case BossTeleportStep.Warn:
                    Struck?.Invoke();
                    if (Step != BossTeleportStep.Warn)
                    {
                        return false; // 핸들러가 Cancel했다.
                    }

                    Enter(BossTeleportStep.Recover, recoverSeconds);
                    return Step == BossTeleportStep.Recover;
                case BossTeleportStep.Recover:
                    Step = BossTeleportStep.Done;
                    timer = 0f;
                    StepStarted?.Invoke(BossTeleportStep.Done);
                    if (Step == BossTeleportStep.Done)
                    {
                        Completed?.Invoke();
                    }

                    return false;
                default:
                    return false;
            }
        }

        private void Enter(BossTeleportStep step, float seconds)
        {
            Step = step;
            timer = seconds;
            StepStarted?.Invoke(step);
        }
    }
}
