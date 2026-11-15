using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossSweepStep
    {
        Idle,
        Sweeping,
        Done
    }

    /// <summary>
    /// 철쇄 집행관 사슬 회전(#351, 제안)의 회전 각도만 다룬다. 시작 각도에서 totalDegrees만큼 degreesPerSecond로 돌고 끝난다.
    /// 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 회전을 시작한다.
    /// Tick마다 이전 각도(PreviousAngle)와 현재 각도(Angle)를 남겨 호출한 쪽이 그 사이 구간(스윕)으로 판정하게 한다(프레임이 길어도 건너뛰지 않는다).
    /// 이동·피해·사슬 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class BossChainSweepSequence
    {
        private readonly float totalDegrees;
        private readonly float degreesPerSecond;
        private readonly float startAngle;
        private float swept;

        /// <param name="degreesPerSecond">부호가 방향이다. 양수 = 반시계(각도 증가), 음수 = 시계. 절댓값이 1 미만이면 1로 바꾼다(끝나지 않는 회전 방지).</param>
        public BossChainSweepSequence(float startAngleDegrees, float totalDegrees, float degreesPerSecond)
        {
            startAngle = startAngleDegrees;
            this.totalDegrees = Mathf.Max(1f, totalDegrees);
            this.degreesPerSecond = Mathf.Abs(degreesPerSecond) < 1f ? (degreesPerSecond < 0f ? -1f : 1f) : degreesPerSecond;
            Angle = PreviousAngle = startAngleDegrees;
        }

        public BossSweepStep Step { get; private set; }

        /// <summary>회전이 끝날 때까지 걸리는 시간(초).</summary>
        public float TotalSeconds => totalDegrees / Mathf.Abs(degreesPerSecond);

        /// <summary>지금까지 돈 각도(항상 0 이상, totalDegrees 이하).</summary>
        public float SweptDegrees => swept;

        /// <summary>마지막 Tick 직전의 사슬 각도(도). 판정 구간의 시작.</summary>
        public float PreviousAngle { get; private set; }

        /// <summary>지금 사슬 각도(도). 판정 구간의 끝.</summary>
        public float Angle { get; private set; }

        public event Action Completed;

        /// <summary>시작 각도에서 회전을 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            swept = 0f;
            Angle = PreviousAngle = startAngle;
            Step = BossSweepStep.Sweeping;
        }

        public void Tick(float deltaTime)
        {
            if (Step != BossSweepStep.Sweeping)
            {
                // 회전 중이 아니면 구간을 비워 둔다(이전 구간으로 다시 판정하지 않게).
                PreviousAngle = Angle;
                return;
            }

            float delta = Mathf.Max(0f, deltaTime) * Mathf.Abs(degreesPerSecond);
            delta = Mathf.Min(delta, totalDegrees - swept);
            PreviousAngle = Angle;
            swept += delta;
            Angle = startAngle + Mathf.Sign(degreesPerSecond) * swept;
            if (swept >= totalDegrees)
            {
                Step = BossSweepStep.Done;
                Completed?.Invoke();
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossSweepStep.Idle;
            swept = 0f;
            Angle = PreviousAngle = startAngle;
        }
    }

    /// <summary>사슬 회전 판정 계산. 유니티 객체를 몰라 EditMode에서 그대로 시험한다.</summary>
    public static class BossChainSweepMath
    {
        /// <summary>origin에서 point를 향한 각도(도). +X가 0도, 반시계가 +.</summary>
        public static float AngleOf(Vector2 origin, Vector2 point)
        {
            return AngleOf(point - origin);
        }

        /// <summary>direction을 향한 각도(도). 영벡터면 0.</summary>
        public static float AngleOf(Vector2 direction)
        {
            return direction.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        public static Vector2 Direction(float angleDegrees)
        {
            float rad = angleDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        }

        /// <summary>
        /// 사슬(origin에서 length만큼 뻗은 폭 2×halfWidth의 선)이 previousAngle에서 angle까지 돌며 훑은 부채꼴에 point가 들었는가.
        /// 거리가 length(+halfWidth)보다 멀면 맞지 않고, 보스 중심 바로 위(halfWidth 이내)면 각도와 상관없이 맞는다.
        /// 선 폭은 점 거리에 따른 각도 여유(atan(halfWidth/거리), 최대 90도)로 반영해 구간의 양 끝을 넓힌다. 구간이 360도 이상이면 반경 안 전부 맞는다.
        /// </summary>
        public static bool IsSwept(Vector2 origin, float previousAngle, float angle, float length, float halfWidth, Vector2 point)
        {
            if (length <= 0f)
            {
                return false;
            }

            halfWidth = Mathf.Max(0f, halfWidth);
            float distance = Vector2.Distance(origin, point);
            if (distance > length + halfWidth)
            {
                return false;
            }

            if (distance <= halfWidth)
            {
                return true;
            }

            float pad = Mathf.Min(90f, Mathf.Atan(halfWidth / distance) * Mathf.Rad2Deg);
            float span = Mathf.Abs(angle - previousAngle);
            if (span + 2f * pad >= 360f)
            {
                return true;
            }

            float from = Mathf.Min(previousAngle, angle);
            float offset = Mathf.Repeat(AngleOf(origin, point) - from + pad, 360f);
            return offset <= span + 2f * pad;
        }
    }
}
