using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 환경 공격 한 개의 범위. 예고 표시와 피해 판정이 같은 값을 쓰므로 둘이 어긋나지 않는다.
    /// Circle은 Center·Radius, Band·Rift는 Center·Direction(단위벡터)·Length·Width인 회전 사각형이다.
    /// </summary>
    public readonly struct BossHazardShape
    {
        public BossHazardShape(BossHazardKind kind, Vector2 center, Vector2 direction, float radius, float length, float width)
        {
            Kind = kind;
            Center = center;
            Direction = direction;
            Radius = radius;
            Length = length;
            Width = width;
        }

        public BossHazardKind Kind { get; }
        public Vector2 Center { get; }
        public Vector2 Direction { get; }
        public float Radius { get; }
        public float Length { get; }
        public float Width { get; }

        /// <summary>점이 범위 안(경계 포함)에 있는지.</summary>
        public bool Contains(Vector2 point)
        {
            if (Kind == BossHazardKind.Circle)
            {
                return (point - Center).sqrMagnitude <= Radius * Radius;
            }

            var offset = point - Center;
            float along = Vector2.Dot(offset, Direction);
            float across = Vector2.Dot(offset, new Vector2(-Direction.y, Direction.x));
            return Mathf.Abs(along) <= Length * 0.5f && Mathf.Abs(across) <= Width * 0.5f;
        }
    }

    /// <summary>환경 공격의 위치 선택·피해 계산. 무작위 값은 호출하는 쪽이 넘기므로 테스트에서 고정할 수 있다.</summary>
    public static class BossHazardMath
    {
        /// <summary>
        /// 설정에 맞는 범위를 만든다. 모든 범위는 playable 안쪽에 놓인다(원은 반경, 띠는 폭의 절반만큼 안쪽).
        /// scatter는 크기 1 이하로 정규화된 무작위 값(예: Random.insideUnitCircle)이다.
        /// </summary>
        public static BossHazardShape Build(BossHazardSettings settings, Rect playable, Vector2 playerPosition, Vector2 bossPosition, Vector2 scatter)
        {
            switch (settings.Kind)
            {
                case BossHazardKind.Band:
                    return BuildBand(playable, playerPosition, scatter, settings.ScatterRadius, settings.Width, settings.Length);
                case BossHazardKind.Rift:
                    return BuildRift(playable, bossPosition, playerPosition, settings.Width, settings.Length);
                default:
                    return BuildCircle(playable, playerPosition, scatter, settings.ScatterRadius, settings.Radius);
            }
        }

        /// <summary>플레이어 주변 scatterRadius 안의 한 점을 중심으로 하되, 원 전체가 playable 안에 들어오게 당긴다.</summary>
        public static BossHazardShape BuildCircle(Rect playable, Vector2 playerPosition, Vector2 scatter, float scatterRadius, float radius)
        {
            var center = ClampInside(playable, playerPosition + scatter * scatterRadius, radius, radius);
            return new BossHazardShape(BossHazardKind.Circle, center, Vector2.right, radius, 0f, 0f);
        }

        /// <summary>플레이어 높이(±scatterRadius)의 가로 띠. 띠 전체가 playable 안에 들어오게 당긴다.</summary>
        public static BossHazardShape BuildBand(Rect playable, Vector2 playerPosition, Vector2 scatter, float scatterRadius, float width, float length)
        {
            float usedLength = Mathf.Min(length, playable.width);
            var wanted = new Vector2(playerPosition.x, playerPosition.y + scatter.y * scatterRadius);
            var center = ClampInside(playable, wanted, usedLength * 0.5f, width * 0.5f);
            return new BossHazardShape(BossHazardKind.Band, center, Vector2.right, 0f, usedLength, width);
        }

        /// <summary>보스에서 플레이어 쪽으로 뻗는 균열선. 끝점이 playable 밖이면 경계까지만 줄인다.</summary>
        public static BossHazardShape BuildRift(Rect playable, Vector2 bossPosition, Vector2 playerPosition, float width, float length)
        {
            var direction = playerPosition - bossPosition;
            direction = direction.sqrMagnitude < 0.0001f ? Vector2.right : direction.normalized;
            return BuildRiftFrom(playable, bossPosition, direction, width, length);
        }

        /// <summary>
        /// 방향(단위벡터)이 이미 정해진 균열선. 보스 부착 경고(#563)는 방향을 예고 시작 때 정하고, 보스가 움직이면
        /// 같은 방향으로 보스 위치에서 다시 만든다. 발동 순간의 이 값이 판정과 예고에 같이 쓰인다.
        /// </summary>
        public static BossHazardShape BuildRiftFrom(Rect playable, Vector2 bossPosition, Vector2 direction, float width, float length)
        {
            var start = ClampInside(playable, bossPosition, 0f, 0f);
            float usedLength = Mathf.Max(0.1f, length);
            var end = start + direction * usedLength;
            var clampedEnd = ClampInside(playable, end, 0f, 0f);
            if ((clampedEnd - end).sqrMagnitude > 0.000001f)
            {
                // 경계에 닿는 지점까지 같은 방향으로 줄인다(끝점만 당기면 방향이 틀어진다).
                usedLength = Mathf.Max(0.1f, MaxLengthInside(playable, start, direction, usedLength));
            }

            var center = start + direction * (usedLength * 0.5f);
            return new BossHazardShape(BossHazardKind.Rift, center, direction, 0f, usedLength, width);
        }

        /// <summary>start에서 direction으로 최대 limit까지 갈 때 playable 안에 머무는 길이.</summary>
        public static float MaxLengthInside(Rect playable, Vector2 start, Vector2 direction, float limit)
        {
            float best = limit;
            if (direction.x > 0.0001f) best = Mathf.Min(best, (playable.xMax - start.x) / direction.x);
            else if (direction.x < -0.0001f) best = Mathf.Min(best, (playable.xMin - start.x) / direction.x);
            if (direction.y > 0.0001f) best = Mathf.Min(best, (playable.yMax - start.y) / direction.y);
            else if (direction.y < -0.0001f) best = Mathf.Min(best, (playable.yMin - start.y) / direction.y);
            return Mathf.Max(0f, best);
        }

        /// <summary>점을 playable 안으로 당긴다. marginX·marginY는 영역이 좁으면 영역 중앙으로 맞춘다.</summary>
        public static Vector2 ClampInside(Rect playable, Vector2 point, float marginX, float marginY)
        {
            return new Vector2(ClampAxis(point.x, playable.xMin, playable.xMax, marginX), ClampAxis(point.y, playable.yMin, playable.yMax, marginY));
        }

        private static float ClampAxis(float value, float min, float max, float margin)
        {
            float lo = min + margin;
            float hi = max - margin;
            return lo > hi ? (min + max) * 0.5f : Mathf.Clamp(value, lo, hi);
        }

        /// <summary>환경 공격 피해 = 보스 공격력 × 설정 배율 × 난이도 배율. 음수·NaN은 0으로 본다.</summary>
        public static float Damage(float attackDamage, float hazardMultiplier, float difficultyMultiplier)
        {
            float value = attackDamage * hazardMultiplier * difficultyMultiplier;
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value) ? value : 0f;
        }
    }

    /// <summary>
    /// 환경 공격을 시작할 시점을 정하는 타이머. 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐르므로
    /// 일시정지 중에는 호출하지 않으면 멈춘다. 동시 수가 가득 차면 시작하지 않고 빈자리를 기다리며,
    /// 시작하면 주기를 처음부터 다시 센다.
    /// </summary>
    public sealed class BossHazardCadence
    {
        private readonly float interval;
        private readonly int maxConcurrent;
        private float timer;

        public BossHazardCadence(float intervalSeconds, int maxConcurrent)
        {
            interval = Mathf.Max(0.01f, intervalSeconds);
            this.maxConcurrent = Mathf.Max(1, maxConcurrent);
        }

        /// <summary>다음 시작까지 남은 시간(0이면 빈자리를 기다리는 중).</summary>
        public float Remaining => Mathf.Max(0f, interval - timer);

        public void Reset() => timer = 0f;

        /// <summary>시간을 흘리고, 지금 새 환경 공격을 시작해야 하면 true.</summary>
        public bool Tick(float deltaTime, int activeCount)
        {
            if (deltaTime > 0f)
            {
                timer = Mathf.Min(interval, timer + deltaTime);
            }

            if (timer < interval || activeCount >= maxConcurrent)
            {
                return false;
            }

            timer = 0f;
            return true;
        }
    }
}
