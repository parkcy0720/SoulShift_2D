using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossLeapStep
    {
        Idle,
        Air,
        Recovery,
        Done
    }

    /// <summary>
    /// 철쇄 집행관 도약 착지(#554)의 실행 단계만 다룬다: 공중(Air) → 착지(Landed 이벤트) → 회복(Recovery) → 완료.
    /// 준비 단계(0.4초)는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 공중 단계(도약 시작)다.
    /// 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다). 수치는 모두 임시값(TBD, AD-Q24)이다.
    /// </summary>
    public sealed class BossLeapLandingSequence
    {
        private readonly float airSeconds;
        private readonly float recoverySeconds;
        private float timer;

        public BossLeapLandingSequence(float airSeconds, float recoverySeconds)
        {
            this.airSeconds = Mathf.Max(0.01f, airSeconds);
            this.recoverySeconds = Mathf.Max(0.01f, recoverySeconds);
        }

        public BossLeapStep Step { get; private set; }

        /// <summary>실행 구간 전체 길이(공중 + 회복).</summary>
        public float TotalSeconds => airSeconds + recoverySeconds;

        /// <summary>공중 진행도 0~1(공중 밖이면 착지 전 0, 착지 뒤 1).</summary>
        public float AirProgress
        {
            get
            {
                switch (Step)
                {
                    case BossLeapStep.Air: return Mathf.Clamp01(1f - timer / airSeconds);
                    case BossLeapStep.Recovery:
                    case BossLeapStep.Done: return 1f;
                    default: return 0f;
                }
            }
        }

        public event Action LeapStarted;
        public event Action Landed;
        public event Action Completed;

        /// <summary>도약을 시작한다(공중부터). 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            Step = BossLeapStep.Air;
            timer = airSeconds;
            LeapStarted?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            float remaining = deltaTime;
            while (remaining > 0f && (Step == BossLeapStep.Air || Step == BossLeapStep.Recovery))
            {
                if (timer > remaining)
                {
                    timer -= remaining;
                    return;
                }

                remaining -= timer;
                timer = 0f;
                if (Step == BossLeapStep.Air)
                {
                    Step = BossLeapStep.Recovery;
                    timer = recoverySeconds;
                    Landed?.Invoke();
                }
                else
                {
                    Step = BossLeapStep.Done;
                    Completed?.Invoke();
                }
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossLeapStep.Idle;
            timer = 0f;
        }
    }

    /// <summary>도약 계산(착지 위치 보정·궤적·피해 범위). 유니티 객체를 몰라 EditMode에서 그대로 시험한다.</summary>
    public static class BossLeapLandingMath
    {
        /// <summary>찾는 후보 고리 수와 고리당 방향 수, 고리 간격(유닛).</summary>
        public const int MaxRings = 16;
        public const int DirectionsPerRing = 16;
        public const float RingStep = 0.5f;

        /// <summary>중심에서 radius 안(경계 포함)이면 맞는다. 반경이 0 이하이면 맞지 않는다.</summary>
        public static bool IsInside(Vector2 center, float radius, Vector2 point)
        {
            return radius > 0f && (point - center).sqrMagnitude <= radius * radius;
        }

        /// <summary>
        /// 착지 위치 보정 규칙: ① 몸체(extents)가 PlayableArea 안에 들어가게 당긴다(hasArea일 때). ② 그 자리가 막혀 있으면(isBlocked)
        /// 반경 RingStep씩 넓히며 고리 위 16방향 후보를 보고(후보도 ①처럼 당긴다) 막히지 않은 가장 가까운 지점을 고른다.
        /// 같은 거리면 처음 만난 방향(각도 0부터 반시계)이 이긴다. MaxRings 안에 없으면 false(호출한 쪽이 제자리 착지로 처리).
        /// </summary>
        public static bool TryResolveLanding(Vector2 desired, bool hasArea, Rect area, Vector2 extents,
            Func<Vector2, bool> isBlocked, out Vector2 landing)
        {
            var first = Clamp(desired, hasArea, area, extents);
            if (isBlocked == null || !isBlocked(first))
            {
                landing = first;
                return true;
            }

            for (int ring = 1; ring <= MaxRings; ring++)
            {
                float radius = ring * RingStep;
                bool found = false;
                float best = float.MaxValue;
                Vector2 bestPoint = default;
                for (int i = 0; i < DirectionsPerRing; i++)
                {
                    float angle = i * (Mathf.PI * 2f / DirectionsPerRing);
                    var candidate = Clamp(first + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, hasArea, area, extents);
                    if (isBlocked(candidate))
                    {
                        continue;
                    }

                    float distance = (candidate - desired).sqrMagnitude;
                    if (distance < best - 0.0001f)
                    {
                        best = distance;
                        bestPoint = candidate;
                        found = true;
                    }
                }

                if (found)
                {
                    landing = bestPoint;
                    return true;
                }
            }

            landing = first;
            return false;
        }

        /// <summary>몸체 반폭(extents)이 PlayableArea 안에 들어가도록 점을 당긴다. 영역이 몸체보다 좁으면 영역 중심.</summary>
        public static Vector2 Clamp(Vector2 point, bool hasArea, Rect area, Vector2 extents)
        {
            if (!hasArea)
            {
                return point;
            }

            return new Vector2(ClampAxis(point.x, area.xMin, area.xMax, extents.x), ClampAxis(point.y, area.yMin, area.yMax, extents.y));
        }

        private static float ClampAxis(float value, float min, float max, float half)
        {
            if (max - min <= half * 2f)
            {
                return (min + max) * 0.5f;
            }

            return Mathf.Clamp(value, min + half, max - half);
        }

        /// <summary>공중 위치(직선 보간). progress는 0~1로 자른다.</summary>
        public static Vector2 AirPosition(Vector2 start, Vector2 target, float progress)
        {
            return Vector2.Lerp(start, target, Mathf.Clamp01(progress));
        }
    }
}
