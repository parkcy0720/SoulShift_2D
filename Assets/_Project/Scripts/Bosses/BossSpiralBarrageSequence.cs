using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossSpiralStep
    {
        Idle,
        Firing,
        Ending,
        Done
    }

    /// <summary>
    /// 나선형 탄막(#360)의 단계만 다룬다: 발사 0(즉시) → 간격 → 발사 1 → … → 마지막 발사 → 마무리 → 완료.
    /// 첫 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 첫 발사를 한다.
    /// 탄·피해·예고 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 수치(횟수·간격·마무리 시간)는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossSpiralBarrageSequence
    {
        public const int MinVolleys = 1;
        public const int MaxVolleys = 200;

        private readonly int volleyCount;
        private readonly float intervalSeconds;
        private readonly float endSeconds;
        private float timer;

        public BossSpiralBarrageSequence(int volleyCount, float intervalSeconds, float endSeconds)
        {
            this.volleyCount = Mathf.Clamp(volleyCount, MinVolleys, MaxVolleys);
            this.intervalSeconds = Mathf.Max(0.01f, intervalSeconds);
            this.endSeconds = Mathf.Max(0.01f, endSeconds);
        }

        public BossSpiralStep Step { get; private set; }

        public int VolleyCount => volleyCount;

        /// <summary>지금까지 쏜 발사 수(0부터, Begin 직후 1).</summary>
        public int VolleysFired { get; private set; }

        /// <summary>첫 예고를 뺀 실행 구간 전체 길이(간격 × (횟수 - 1) + 마무리).</summary>
        public float TotalSeconds => intervalSeconds * (volleyCount - 1) + endSeconds;

        /// <summary>발사 번호(0부터)와 함께 발사할 때마다 호출된다.</summary>
        public event Action<int> VolleyFired;
        public event Action Completed;

        /// <summary>첫 발사부터 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            VolleysFired = 0;
            Step = BossSpiralStep.Firing;
            Fire();
        }

        /// <summary>시간이 흐른다. 넘친 시간은 다음 발사·마무리로 이어진다.</summary>
        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && (Step == BossSpiralStep.Firing || Step == BossSpiralStep.Ending))
            {
                if (timer > remaining)
                {
                    timer -= remaining;
                    return;
                }

                remaining -= timer;
                timer = 0f;
                if (Step == BossSpiralStep.Firing)
                {
                    Fire();
                }
                else
                {
                    Step = BossSpiralStep.Done;
                    Completed?.Invoke();
                }
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossSpiralStep.Idle;
            VolleysFired = 0;
            timer = 0f;
        }

        private void Fire()
        {
            int index = VolleysFired;
            VolleysFired++;
            timer = intervalSeconds;
            VolleyFired?.Invoke(index);
            // 핸들러가 Cancel 등으로 상태를 바꿨다면 건드리지 않는다. 마지막 발사 뒤에는 간격 없이 바로 마무리로 넘어간다.
            if (Step == BossSpiralStep.Firing && VolleysFired >= volleyCount)
            {
                Step = BossSpiralStep.Ending;
                timer = endSeconds;
            }
        }
    }
}
