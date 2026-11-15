using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossShadowCloneStep
    {
        Idle,
        Dash,
        Done
    }

    /// <summary>
    /// 분신 소환(#361)의 단계만 다룬다: Begin → 돌진(dashSeconds) → 완료. 예고는 BossPatternScheduler의 예고 단계가 맡는다.
    /// 분신 이동·피해·제거는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 분신이 모두 사라지거나 막히면 EndDash로 일찍 끝낼 수 있다. 수치는 임시값(TBD)이다.
    /// </summary>
    public sealed class BossShadowCloneSequence
    {
        private readonly float dashSeconds;
        private float timer;

        public BossShadowCloneSequence(float dashSeconds)
        {
            this.dashSeconds = Mathf.Max(0.01f, dashSeconds);
        }

        public BossShadowCloneStep Step { get; private set; }

        public float DashSeconds => dashSeconds;

        public event Action DashStarted;

        /// <summary>돌진이 끝났을 때 한 번(시간 만료·EndDash). 이 시점에 분신을 지운다.</summary>
        public event Action Completed;

        /// <summary>돌진을 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            Step = BossShadowCloneStep.Dash;
            timer = dashSeconds;
            DashStarted?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            if (Step != BossShadowCloneStep.Dash || deltaTime <= 0f)
            {
                return;
            }

            timer -= deltaTime;
            if (timer <= 0f)
            {
                EndDash();
            }
        }

        /// <summary>돌진 중일 때만 끝낸다(Completed 한 번).</summary>
        public void EndDash()
        {
            if (Step != BossShadowCloneStep.Dash)
            {
                return;
            }

            Step = BossShadowCloneStep.Done;
            timer = 0f;
            Completed?.Invoke();
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossShadowCloneStep.Idle;
            timer = 0f;
        }
    }
}
