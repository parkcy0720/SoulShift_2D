using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 막는 소품 정면에서 멈추는 큰 충돌체 보스를 위한 막힘 감지 + 최소 조향(#582, 제안, 팀 합의 대기).
    /// 순수 C#이다(Unity 물리·시간에 의존하지 않고 호출한 쪽이 dt·속도·이동량을 넣는다). 길찾기는 하지 않는다.
    /// 막힘: 의도한 속도가 있는데 의도 방향으로 실제 이동한 속도가 의도의 progressRatio 미만인 시간이 blockedSeconds 이상 이어지면 막힌 것으로 본다.
    /// 조향: 의도 방향의 접선 두 후보(좌·우) 중 목표에 가까운 쪽(비면 앞서 쓰던 쪽, 한쪽이 막혀 있으면 열린 쪽)으로 slideSeconds 동안 미끄러진다.
    /// 미끄러지는 동안은 방향을 바꾸지 않는다(떨림 방지). 끝나면 다시 의도대로 움직이며 또 막히면 같은 쪽을 우선한다(sideMemorySeconds 동안).
    /// </summary>
    public sealed class BossBlockedSteering
    {
        public const float DefaultBlockedSeconds = 0.25f;
        public const float DefaultProgressRatio = 0.3f;
        public const float DefaultSlideSeconds = 0.5f;
        public const float DefaultSideMemorySeconds = 2f;
        public const float MinIntendedSpeed = 0.05f;
        public const float MaxSlideSeconds = 3f;

        private readonly float blockedSeconds;
        private readonly float progressRatio;
        private readonly float slideSeconds;
        private readonly float sideMemorySeconds;

        private float blockedTime;
        private float slideRemaining;
        private float slideElapsed;
        private float sideMemoryRemaining;
        private Vector2 slideDirection;
        private int lastSide; // +1: 의도 방향의 왼쪽(반시계), -1: 오른쪽, 0: 아직 없음

        public BossBlockedSteering(float blockedSeconds = DefaultBlockedSeconds, float progressRatio = DefaultProgressRatio,
            float slideSeconds = DefaultSlideSeconds, float sideMemorySeconds = DefaultSideMemorySeconds)
        {
            this.blockedSeconds = Mathf.Max(0.01f, blockedSeconds);
            this.progressRatio = Mathf.Clamp01(progressRatio);
            this.slideSeconds = Mathf.Max(0.01f, slideSeconds);
            this.sideMemorySeconds = Mathf.Max(0f, sideMemorySeconds);
        }

        /// <summary>지금 막혀서 옆으로 미끄러지는 중인가.</summary>
        public bool IsSliding => slideRemaining > 0f;

        /// <summary>막힘이 이어진 시간(초). 정지 시간 상한 시험·표시용.</summary>
        public float BlockedTime => blockedTime;

        /// <summary>직전 미끄러짐 방향(없으면 0). 시험용.</summary>
        public Vector2 SlideDirection => slideDirection;

        /// <summary>감지·조향 상태를 모두 지운다(새 판·사망·일시정지·패턴·텔레포트 뒤).</summary>
        public void Reset()
        {
            blockedTime = 0f;
            slideRemaining = 0f;
            slideElapsed = 0f;
            sideMemoryRemaining = 0f;
            slideDirection = Vector2.zero;
            lastSide = 0;
        }

        /// <summary>이동을 관찰하는 쪽(조향 없이 감지만): 막힘이 blockedSeconds 이상 이어졌으면 true. 의도 속도가 없으면 시간이 쌓이지 않는다.</summary>
        public bool TickDetect(float dt, Vector2 intendedVelocity, Vector2 actualVelocity)
        {
            if (dt <= 0f)
            {
                return blockedTime >= blockedSeconds;
            }

            var speed = intendedVelocity.magnitude;
            if (speed < MinIntendedSpeed)
            {
                blockedTime = 0f;
                return false;
            }

            var progress = Vector2.Dot(actualVelocity, intendedVelocity / speed);
            if (progress < speed * progressRatio)
            {
                blockedTime += dt;
            }
            else
            {
                blockedTime = 0f;
            }

            return blockedTime >= blockedSeconds;
        }

        /// <summary>
        /// 추적 조향 한 걸음. 막혀서 미끄러져야 하면 true와 그때의 속도(slideVelocity)를 준다. 아니면 false(호출한 쪽은 원래 속도를 그대로 쓴다).
        /// toTarget은 목표까지의 벡터, leftFree·rightFree는 그 접선 쪽이 비어 있는지(모르면 true)다.
        /// </summary>
        public bool TickSteer(float dt, Vector2 intendedVelocity, Vector2 actualVelocity, Vector2 toTarget,
            bool leftFree, bool rightFree, out Vector2 slideVelocity)
            => TickSteer(dt, intendedVelocity, actualVelocity, toTarget, leftFree, rightFree, true, out slideVelocity);

        /// <summary>
        /// forwardFree: 의도 방향(목표 쪽)이 비어 있는지. 최소 slideSeconds가 지나도 앞이 아직 막혀 있으면(소품이 몸보다 넓을 때)
        /// 앞이 열리거나 MaxSlideSeconds가 될 때까지 같은 방향으로 계속 미끄러진다(막혔다 되돌아오는 왕복 방지).
        /// </summary>
        public bool TickSteer(float dt, Vector2 intendedVelocity, Vector2 actualVelocity, Vector2 toTarget,
            bool leftFree, bool rightFree, bool forwardFree, out Vector2 slideVelocity)
        {
            slideVelocity = Vector2.zero;
            if (dt > 0f && sideMemoryRemaining > 0f)
            {
                sideMemoryRemaining -= dt;
                if (sideMemoryRemaining <= 0f) lastSide = 0;
            }

            if (slideRemaining > 0f)
            {
                // 미끄러지는 동안은 방향을 유지한다. 의도 속도(보스 속도 × 배율)에 맞춰 크기만 갱신한다.
                slideElapsed += dt;
                if (slideElapsed < slideSeconds || (!forwardFree && slideElapsed < MaxSlideSeconds)) slideRemaining = 1f; else slideRemaining = 0f;
                if (slideRemaining > 0f && intendedVelocity.magnitude >= MinIntendedSpeed)
                {
                    slideVelocity = slideDirection * intendedVelocity.magnitude;
                    return true;
                }

                slideRemaining = 0f;
                blockedTime = 0f; // 끝난 뒤 다시 막힘을 처음부터 센다(미끄러진 시간은 정지 시간이 아니다).
                return false;
            }

            if (!TickDetect(dt, intendedVelocity, actualVelocity))
            {
                return false;
            }

            var speed = intendedVelocity.magnitude;
            var direction = intendedVelocity / speed;
            slideDirection = PickTangent(direction, toTarget, leftFree, rightFree, lastSide, out var side);
            lastSide = side;
            sideMemoryRemaining = sideMemorySeconds;
            slideRemaining = 1f;
            slideElapsed = 0f;
            blockedTime = 0f;
            slideVelocity = slideDirection * speed;
            return true;
        }

        /// <summary>
        /// 의도 방향의 접선 두 후보 중 하나를 고른다. 열린 쪽 우선 → 목표에 가까운 쪽 → (비기면) 앞서 쓰던 쪽 → 왼쪽.
        /// </summary>
        public static Vector2 PickTangent(Vector2 direction, Vector2 toTarget, bool leftFree, bool rightFree, int previousSide, out int side)
        {
            var left = new Vector2(-direction.y, direction.x);
            var right = -left;
            if (leftFree != rightFree)
            {
                side = leftFree ? 1 : -1;
            }
            else
            {
                var score = Vector2.Dot(left, toTarget) - Vector2.Dot(right, toTarget); // 왼쪽이 목표에 더 가까우면 양수
                var tie = Mathf.Abs(score) < 0.05f;
                side = !tie ? (score > 0f ? 1 : -1) : (previousSide != 0 ? previousSide : 1);
                if (!tie && previousSide != 0 && previousSide != side && Mathf.Abs(score) < 0.5f)
                {
                    side = previousSide; // 거의 정면이면 좌우를 번갈아 떨지 않고 앞서 쓰던 쪽을 유지한다.
                }
            }

            return side > 0 ? left : right;
        }
    }
}
