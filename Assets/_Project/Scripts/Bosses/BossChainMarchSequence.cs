using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossMarchStep
    {
        Idle,
        Marching,
        Recovery,
        Done
    }

    /// <summary>
    /// 철쇄 집행관 철쇄 진군(제안, 팀 합의 대기)의 실행 단계만 다룬다: 충격 0번 → (간격) → 충격 1번 → … → 마지막 충격 → 후딜 → 완료.
    /// 예고는 BossPatternScheduler의 예고 단계가 맡으므로 Begin()은 곧바로 0번 충격(Impact 이벤트)으로 시작한다.
    /// 충격 하나는 정확히 한 번만 발생한다(건너뛰지도 반복하지도 않는다). 프레임이 길면 한 Tick에 여러 충격이 순서대로 나온다.
    /// 이동·피해·예고 표시는 모른다. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// </summary>
    public sealed class BossChainMarchSequence
    {
        private readonly int impactCount;
        private readonly float intervalSeconds;
        private readonly float recoverySeconds;
        private float timer;
        private int next;

        public BossChainMarchSequence(int impactCount, float intervalSeconds, float recoverySeconds)
        {
            this.impactCount = Mathf.Max(0, impactCount);
            this.intervalSeconds = Mathf.Max(0.01f, intervalSeconds);
            this.recoverySeconds = Mathf.Max(0.01f, recoverySeconds);
        }

        public BossMarchStep Step { get; private set; }

        /// <summary>지금까지 터진 충격 수.</summary>
        public int ImpactsFired => next;

        public int ImpactCount => impactCount;

        /// <summary>실행 구간 전체 길이: 첫 충격 이후 (개수-1)번의 간격 + 후딜.</summary>
        public float TotalSeconds => Mathf.Max(0, impactCount - 1) * intervalSeconds + recoverySeconds;

        /// <summary>충격 판정 순간(인자는 0부터 시작하는 충격 번호).</summary>
        public event Action<int> Impact;
        public event Action Completed;

        /// <summary>진군을 시작한다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void Begin()
        {
            next = 0;
            if (impactCount <= 0)
            {
                Step = BossMarchStep.Recovery;
                timer = recoverySeconds;
                return;
            }

            Step = BossMarchStep.Marching;
            timer = intervalSeconds;
            Fire(0f);
        }

        public void Tick(float deltaTime)
        {
            if (Step == BossMarchStep.Marching)
            {
                timer -= deltaTime;
                while (Step == BossMarchStep.Marching && timer <= 0f)
                {
                    float carry = timer;
                    timer = intervalSeconds + carry;
                    Fire(carry);
                }
            }
            else if (Step == BossMarchStep.Recovery)
            {
                timer -= deltaTime;
            }

            if (Step == BossMarchStep.Recovery && timer <= 0f)
            {
                Step = BossMarchStep.Done;
                timer = 0f;
                Completed?.Invoke();
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossMarchStep.Idle;
            timer = 0f;
            next = 0;
        }

        private void Fire(float carry)
        {
            int index = next;
            next++;
            Impact?.Invoke(index);
            // 마지막 충격 뒤에는 간격을 더 기다리지 않고 곧바로 후딜로 넘어간다(남은 시간 carry는 후딜에 반영).
            if (next >= impactCount && Step == BossMarchStep.Marching)
            {
                Step = BossMarchStep.Recovery;
                timer = recoverySeconds + carry;
            }
        }
    }
    /// <summary>철쇄 진군의 충격 위치·판정 기하. 유니티 객체를 몰라 EditMode에서 그대로 시험한다.</summary>
    public static class BossChainMarchMath
    {
        /// <summary>
        /// 보스에서 direction 방향 일직선으로 충격 중심을 가까운 것부터 돌려준다.
        /// 충격 i의 중심 = origin + direction × (firstDistance + i × spacing). 경로는 maxPathLength(보스 기준 거리)를 넘지 않고,
        /// hasArea면 중심이 area(Rect, 경계 포함) 밖으로 나가는 첫 충격부터 그 뒤를 모두 자른다. direction이 0이면 +X.
        /// </summary>
        public static List<Vector2> ImpactCenters(Vector2 origin, Vector2 direction, int count, float firstDistance, float spacing,
            float maxPathLength, bool hasArea, Rect area)
        {
            var centers = new List<Vector2>();
            var dir = Direction(direction);
            for (int i = 0; i < count; i++)
            {
                float distance = firstDistance + i * spacing;
                if (distance > maxPathLength + 0.0001f)
                {
                    break;
                }

                var center = origin + dir * distance;
                if (hasArea && !area.Contains(center))
                {
                    break;
                }

                centers.Add(center);
            }

            return centers;
        }

        /// <summary>충격 간격. 충격이 둘 이상이면 첫 충격 거리에서 경로 끝까지 고르게 나눈다.</summary>
        public static float Spacing(int count, float firstDistance, float maxPathLength)
        {
            if (count <= 1)
            {
                return 0f;
            }

            return Mathf.Max(0f, (maxPathLength - firstDistance) / (count - 1));
        }

        /// <summary>정규화한 방향. 거의 0이면 +X(대상이 보스와 겹쳤을 때 헛 타격 방향).</summary>
        public static Vector2 Direction(Vector2 direction)
        {
            return direction.sqrMagnitude < 0.0001f ? Vector2.right : direction.normalized;
        }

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
