using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossChainPullStep
    {
        Idle,
        /// <summary>사슬이 겨눈 방향으로 날아간다.</summary>
        Throw,
        /// <summary>사슬이 플레이어에 맞았다. 플레이어가 끌려오는 동안 기다린다.</summary>
        Pulling,
        /// <summary>사슬을 거둔다(놓쳤거나 끌어당김이 끝난 뒤).</summary>
        Retract,
        Done
    }

    /// <summary>
    /// 철쇄 집행관 사슬 당기기(#350)의 단계만 다룬다: 던지기 → (맞으면 당김) → 회수 → 완료.
    /// 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 던지기로 시작한다.
    /// 이동·피해·판정·표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 수치(사거리·속도·회수 시간)는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossChainPullSequence
    {
        private readonly float range;
        private readonly float throwSpeed;
        private readonly float retractSeconds;
        private readonly float pullGuardSeconds;
        private float timer;

        /// <param name="range">사슬이 닿는 최대 거리(유닛).</param>
        /// <param name="throwSpeed">사슬 끝이 날아가는 속도(유닛/초).</param>
        /// <param name="retractSeconds">사슬을 거두는 시간(초).</param>
        /// <param name="pullGuardSeconds">맞은 뒤 끌어당김이 끝났다는 알림이 오지 않아도 이 시간이 지나면 회수로 넘어가는 안전 시간(초).</param>
        public BossChainPullSequence(float range, float throwSpeed, float retractSeconds, float pullGuardSeconds)
        {
            this.range = Mathf.Max(0.1f, range);
            this.throwSpeed = Mathf.Max(0.1f, throwSpeed);
            this.retractSeconds = Mathf.Max(0.01f, retractSeconds);
            this.pullGuardSeconds = Mathf.Max(0.01f, pullGuardSeconds);
        }

        public BossChainPullStep Step { get; private set; }

        /// <summary>보스에서 사슬 끝까지의 거리(0 ~ 사거리). 던질 때 늘고 회수할 때 준다. 맞아서 끌어당기는 동안은 그대로다.</summary>
        public float TipDistance { get; private set; }

        public float Range => range;

        /// <summary>실행 구간의 최대 길이(던지기 전체 + 끌어당김 안전 시간 + 회수). 스케줄러 실행 시간을 정할 때 쓴다.</summary>
        public float MaxSeconds => range / throwSpeed + pullGuardSeconds + retractSeconds;

        /// <summary>사슬이 맞아서 끌어당기기 시작했다(던지기 중에 Hit을 부른 경우만).</summary>
        public event Action PullStarted;

        /// <summary>사슬을 거두기 시작했다. 놓쳤든(사거리 끝) 끌어당김이 끝났든 같다.</summary>
        public event Action RetractStarted;

        public event Action Completed;

        /// <summary>이번 패턴에서 사슬이 플레이어에 맞았는지.</summary>
        public bool DidHit { get; private set; }

        /// <summary>던지기부터 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            Step = BossChainPullStep.Throw;
            TipDistance = 0f;
            DidHit = false;
            timer = 0f;
        }

        /// <summary>시간이 흐른다. 넘친 시간은 다음 단계로 이어진다.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float remaining = deltaTime;
            while (remaining > 0f)
            {
                switch (Step)
                {
                    case BossChainPullStep.Throw:
                    {
                        float room = range - TipDistance;
                        float step = throwSpeed * remaining;
                        if (step < room)
                        {
                            TipDistance += step;
                            return;
                        }

                        remaining -= room / throwSpeed;
                        TipDistance = range;
                        StartRetract();
                        break;
                    }
                    case BossChainPullStep.Pulling:
                    {
                        if (timer > remaining)
                        {
                            timer -= remaining;
                            return;
                        }

                        remaining -= timer;
                        StartRetract();
                        break;
                    }
                    case BossChainPullStep.Retract:
                    {
                        if (timer > remaining)
                        {
                            timer -= remaining;
                            return;
                        }

                        remaining -= timer;
                        Finish();
                        return;
                    }
                    default:
                        return;
                }
            }
        }

        /// <summary>사슬이 지금 위치(TipDistance)에서 플레이어에 맞았다. 던지기 중이 아니면 무시한다.</summary>
        public void Hit()
        {
            if (Step != BossChainPullStep.Throw)
            {
                return;
            }

            DidHit = true;
            Step = BossChainPullStep.Pulling;
            timer = pullGuardSeconds;
            PullStarted?.Invoke();
        }

        /// <summary>끌어당김이 끝났다(도착·만료·기절·영혼 전환 등). 끌어당기는 중이 아니면 무시한다.</summary>
        public void PullEnded()
        {
            if (Step != BossChainPullStep.Pulling)
            {
                return;
            }

            StartRetract();
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossChainPullStep.Idle;
            TipDistance = 0f;
            DidHit = false;
            timer = 0f;
        }

        private float retractFrom;

        /// <summary>회수 중 사슬 끝의 거리. 회수 시작 거리에서 0까지 직선으로 줄어든다.</summary>
        public float RetractTipDistance =>
            Step == BossChainPullStep.Retract ? retractFrom * Mathf.Clamp01(timer / retractSeconds) : TipDistance;

        private void StartRetract()
        {
            retractFrom = TipDistance;
            Step = BossChainPullStep.Retract;
            timer = retractSeconds;
            RetractStarted?.Invoke();
        }

        private void Finish()
        {
            Step = BossChainPullStep.Done;
            TipDistance = 0f;
            timer = 0f;
            Completed?.Invoke();
        }
    }

    /// <summary>사슬 당기기의 순수 계산(판정·끌어당김 목표).</summary>
    public static class BossChainPullMath
    {
        /// <summary>
        /// 보스 위치 origin에서 direction(정규화)으로 length만큼 뻗은 사슬 선분과 점 point의 거리가 halfWidth + radius 이하이면 맞은 것이다.
        /// 사슬 길이·반폭·반지름이 0 이하이거나 방향이 0이면 맞지 않는다.
        /// </summary>
        public static bool SegmentHits(Vector2 origin, Vector2 direction, float length, float halfWidth, Vector2 point, float radius)
        {
            if (length <= 0f || halfWidth < 0f || radius < 0f || direction.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            var unit = direction.normalized;
            float along = Mathf.Clamp(Vector2.Dot(point - origin, unit), 0f, length);
            var closest = origin + unit * along;
            return (point - closest).sqrMagnitude <= (halfWidth + radius) * (halfWidth + radius);
        }

        /// <summary>
        /// 끌려온 플레이어가 멈출 지점: 보스에서 플레이어 쪽으로 stopDistance만큼 떨어진 곳.
        /// 플레이어가 이미 stopDistance보다 가까우면 지금 위치 그대로다(보스 쪽으로 더 끌지 않고, 보스 몸 안으로 밀어 넣지도 않는다).
        /// </summary>
        public static Vector2 PullTarget(Vector2 boss, Vector2 player, float stopDistance)
        {
            var offset = player - boss;
            float distance = offset.magnitude;
            if (distance <= Mathf.Max(0f, stopDistance) || distance < 0.0001f)
            {
                return player;
            }

            return boss + offset / distance * Mathf.Max(0f, stopDistance);
        }
    }
}
