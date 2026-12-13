using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossChainStep
    {
        Idle,
        Dash,
        Telegraph,
        Done
    }

    /// <summary>
    /// 연속 돌진(#358)의 단계만 다룬다: 돌진 1 → (예고 → 돌진) × (횟수 - 1) → 완료.
    /// 첫 돌진의 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 첫 돌진으로 시작한다.
    /// 이동·피해·예고 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 수치(횟수·예고·돌진 시간)는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossChainChargeSequence
    {
        public const int MinCount = 1;
        public const int MaxCount = 5;

        private readonly int count;
        private readonly float retelegraphSeconds;
        private readonly float dashSeconds;
        private float timer;

        public BossChainChargeSequence(int count, float retelegraphSeconds, float dashSeconds)
        {
            this.count = Mathf.Clamp(count, MinCount, MaxCount);
            this.retelegraphSeconds = Mathf.Max(0.01f, retelegraphSeconds);
            this.dashSeconds = Mathf.Max(0.01f, dashSeconds);
        }

        public BossChainStep Step { get; private set; }

        /// <summary>지금 돌진(또는 곧 시작할 돌진)의 번호. 0부터.</summary>
        public int DashIndex { get; private set; }

        public int Count => count;

        /// <summary>첫 예고를 뺀 실행 구간 전체 길이(돌진 시간 × 횟수 + 재예고 × (횟수 - 1)). 중간에 경계에 닿으면 이보다 짧아진다.</summary>
        public float TotalSeconds => dashSeconds * count + retelegraphSeconds * (count - 1);

        /// <summary>돌진 번호(0부터)가 바뀌어 새 예고가 시작될 때. 첫 돌진 전에는 발생하지 않는다.</summary>
        public event Action<int> TelegraphStarted;
        public event Action<int> DashStarted;
        public event Action<int> DashEnded;
        public event Action Completed;

        /// <summary>첫 돌진부터 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            DashIndex = 0;
            StartDash();
        }

        /// <summary>시간이 흐른다. 넘친 시간은 다음 단계로 이어진다.</summary>
        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && (Step == BossChainStep.Dash || Step == BossChainStep.Telegraph))
            {
                if (timer > remaining)
                {
                    timer -= remaining;
                    return;
                }

                remaining -= timer;
                timer = 0f;
                if (Step == BossChainStep.Dash)
                {
                    EndDash();
                }
                else
                {
                    StartDash();
                }
            }
        }

        /// <summary>진행 중인 돌진을 시간이 다 되기 전에 끝낸다(경계에 닿았을 때). 돌진 중이 아니면 무시한다.</summary>
        public void EndDash()
        {
            if (Step != BossChainStep.Dash)
            {
                return;
            }

            int finished = DashIndex;
            if (finished + 1 >= count)
            {
                Step = BossChainStep.Done;
                timer = 0f;
                DashEnded?.Invoke(finished);
                if (Step == BossChainStep.Done)
                {
                    Completed?.Invoke();
                }

                return;
            }

            DashIndex = finished + 1;
            Step = BossChainStep.Telegraph;
            timer = retelegraphSeconds;
            DashEnded?.Invoke(finished);
            // 핸들러가 Cancel 등으로 상태를 바꿨다면 예고를 시작하지 않는다.
            if (Step == BossChainStep.Telegraph)
            {
                TelegraphStarted?.Invoke(DashIndex);
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossChainStep.Idle;
            DashIndex = 0;
            timer = 0f;
        }

        private void StartDash()
        {
            Step = BossChainStep.Dash;
            timer = dashSeconds;
            DashStarted?.Invoke(DashIndex);
        }
    }
}
