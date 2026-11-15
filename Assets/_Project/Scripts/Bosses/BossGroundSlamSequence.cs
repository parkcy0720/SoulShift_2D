using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossSlamStep
    {
        Idle,
        Recovery,
        Done
    }

    /// <summary>
    /// 철쇄 집행관 내리찍기(#352, 제안)의 실행 단계만 다룬다: 내리찍기 순간(Impact) → 후딜(Recovery) → 완료.
    /// 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 내리찍기 판정(Impact 이벤트)으로 시작한다.
    /// 판정은 Begin에서 정확히 한 번만 일어난다(놓치면 다시 시도하지 않는다). 이동·피해·예고 표시는 모른다.
    /// 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다). 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossGroundSlamSequence
    {
        private readonly float recoverySeconds;
        private float timer;

        public BossGroundSlamSequence(float recoverySeconds)
        {
            this.recoverySeconds = Mathf.Max(0.01f, recoverySeconds);
        }

        public BossSlamStep Step { get; private set; }

        /// <summary>실행 구간 전체 길이(후딜). 판정은 시작 순간이라 시간이 없다.</summary>
        public float TotalSeconds => recoverySeconds;

        /// <summary>내리찍기 판정 순간. Begin 한 번에 한 번 발생한다.</summary>
        public event Action Impact;
        public event Action Completed;

        /// <summary>내리찍기를 시작한다(Impact → 후딜). 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            Step = BossSlamStep.Recovery;
            timer = recoverySeconds;
            Impact?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            if (Step != BossSlamStep.Recovery)
            {
                return;
            }

            timer -= deltaTime;
            if (timer > 0f)
            {
                return;
            }

            Step = BossSlamStep.Done;
            timer = 0f;
            Completed?.Invoke();
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossSlamStep.Idle;
            timer = 0f;
        }
    }

    /// <summary>내리찍기 범위 판정. 유니티 객체를 몰라 EditMode에서 그대로 시험한다.</summary>
    public static class BossGroundSlamMath
    {
        /// <summary>중심에서 radius 안(경계 포함)이면 맞는다. 반경이 0 이하이면 맞지 않는다.</summary>
        public static bool IsInside(Vector2 center, float radius, Vector2 point)
        {
            if (radius <= 0f)
            {
                return false;
            }

            return (point - center).sqrMagnitude <= radius * radius;
        }
    }
}
