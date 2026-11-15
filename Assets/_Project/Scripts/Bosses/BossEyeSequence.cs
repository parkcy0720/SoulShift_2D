using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossEyeStep
    {
        Idle,
        /// <summary>눈알이 다음 발사를 준비한다(예고 표시).</summary>
        Charge,
        /// <summary>마지막 발사 뒤 눈알이 잠깐 남았다가 사라진다.</summary>
        Linger,
        Done
    }

    /// <summary>
    /// 감시안 소환(#355)의 시간만 다룬다: 충전 → 발사 → (충전 → 발사) × (횟수 - 1) → 잠깐 남음 → 완료.
    /// 첫 충전은 chargeSeconds, 이후 충전은 volleyInterval이다. 모든 눈알이 같은 박자로 움직이므로 시퀀스는 하나다.
    /// 위치·탄·예고 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다.
    /// 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossEyeSequence
    {
        public const int MinVolleys = 1;
        public const int MaxVolleys = 6;

        private readonly int volleyCount;
        private readonly float chargeSeconds;
        private readonly float volleyInterval;
        private readonly float lingerSeconds;
        private float timer;

        public BossEyeSequence(int volleyCount, float chargeSeconds, float volleyInterval, float lingerSeconds)
        {
            this.volleyCount = Mathf.Clamp(volleyCount, MinVolleys, MaxVolleys);
            this.chargeSeconds = Mathf.Max(0.01f, chargeSeconds);
            this.volleyInterval = Mathf.Max(0.01f, volleyInterval);
            this.lingerSeconds = Mathf.Max(0f, lingerSeconds);
        }

        public BossEyeStep Step { get; private set; }

        /// <summary>지금 충전 중인(또는 방금 쏜) 발사 번호. 0부터.</summary>
        public int VolleyIndex { get; private set; }

        public int VolleyCount => volleyCount;

        public float TotalSeconds => chargeSeconds + volleyInterval * (volleyCount - 1) + lingerSeconds;

        /// <summary>발사 번호(0부터)의 충전이 시작될 때.</summary>
        public event Action<int> ChargeStarted;
        /// <summary>발사 번호(0부터)를 쏠 때. 눈알마다 탄을 낸다.</summary>
        public event Action<int> VolleyFired;
        public event Action Completed;

        public void Begin()
        {
            VolleyIndex = 0;
            Step = BossEyeStep.Charge;
            timer = chargeSeconds;
            ChargeStarted?.Invoke(0);
        }

        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && (Step == BossEyeStep.Charge || Step == BossEyeStep.Linger))
            {
                if (timer > remaining)
                {
                    timer -= remaining;
                    return;
                }

                remaining -= timer;
                timer = 0f;
                if (Step == BossEyeStep.Charge)
                {
                    int fired = VolleyIndex;
                    VolleyFired?.Invoke(fired);
                    if (Step != BossEyeStep.Charge)
                    {
                        return; // 핸들러가 Cancel했다.
                    }

                    if (fired + 1 >= volleyCount)
                    {
                        Step = BossEyeStep.Linger;
                        timer = lingerSeconds;
                    }
                    else
                    {
                        VolleyIndex = fired + 1;
                        timer = volleyInterval;
                        ChargeStarted?.Invoke(VolleyIndex);
                        if (Step != BossEyeStep.Charge)
                        {
                            return;
                        }
                    }
                }
                else
                {
                    Step = BossEyeStep.Done;
                    Completed?.Invoke();
                    return;
                }
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossEyeStep.Idle;
            VolleyIndex = 0;
            timer = 0f;
        }
    }
}
