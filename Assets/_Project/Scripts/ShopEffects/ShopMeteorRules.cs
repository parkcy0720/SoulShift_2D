using System;
using UnityEngine;

namespace SoulShift.ShopEffects
{
    /// <summary>
    /// 상점 메테오(#417)의 순수 규칙. 개수·간격·반경·피해와 낙하 위치 생성 정책을 한곳에 둔다.
    /// 아래 기본값은 모두 시험값(TBD)이며 실제 값은 <see cref="ShopMeteorEffect"/>의 Inspector에서 바꾼다.
    /// </summary>
    public static class ShopMeteorRules
    {
        /// <summary>한 번 사용에 떨어지는 운석 수(시험값, TC-43).</summary>
        public const int DefaultMeteorCount = 8;

        /// <summary>운석 사이 간격 초(시험값, TC-43).</summary>
        public const float DefaultSpawnInterval = 0.12f;

        /// <summary>폭발 반경 유닛(시험값, TC-43).</summary>
        public const float DefaultBlastRadius = 2f;

        /// <summary>폭발 1회 피해(시험값, TC-43).</summary>
        public const float DefaultDamage = 40f;

        /// <summary>운석 본체 지름 유닛. 표시용이며 피해 판정에는 쓰지 않는다.</summary>
        public const float DefaultBodyDiameter = 1f;

        /// <summary>운석이 나타나서 착탄할 때까지 걸리는 초(표시용 임시값, TBD).</summary>
        public const float DefaultFallSeconds = 0.35f;

        /// <summary>화면 가장자리에서 안쪽으로 띄우는 거리 유닛(임시값, TBD). 폭발이 화면 밖에서 시작되지 않게 한다.</summary>
        public const float DefaultEdgeMargin = 0.5f;

        public static bool IsValidSettings(int count, float interval, float radius, float damage, float fallSeconds)
        {
            return count > 0 && IsNonNegative(interval) && IsPositive(radius) && IsPositive(damage) && IsNonNegative(fallSeconds);
        }

        /// <summary>index번째 운석이 나타나는 시각(사용 시점 기준 초).</summary>
        public static float SpawnTime(int index, float interval) => Mathf.Max(0, index) * Mathf.Max(0f, interval);

        /// <summary>정사영 카메라가 보여주는 월드 영역. 정사영이 아니거나 크기가 0이면 false. 읽기 전용이며 카메라를 바꾸지 않는다.</summary>
        public static bool TryGetVisibleArea(Camera camera, out Rect area)
        {
            area = default;
            if (camera == null || !camera.orthographic) return false;
            var height = camera.orthographicSize * 2f;
            var width = height * camera.aspect;
            if (!(width > 0f) || !(height > 0f) || float.IsInfinity(width) || float.IsInfinity(height)) return false;
            var center = camera.transform.position;
            area = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            return true;
        }

        /// <summary>
        /// 화면 영역 안(가장자리에서 margin만큼 안쪽)의 무작위 낙하 위치. random01은 0 이상 1 이하 값을 돌려주는 주입 난수다.
        /// 영역이 margin의 두 배보다 작으면 그 축은 중앙으로 모은다. 영역이 비정상이면 false.
        /// </summary>
        public static bool TryGetLandingPoint(Rect visibleArea, float margin, Func<float> random01, out Vector2 point)
        {
            point = default;
            if (random01 == null || !(visibleArea.width > 0f) || !(visibleArea.height > 0f)) return false;
            margin = Mathf.Max(0f, margin);
            point = new Vector2(Pick(visibleArea.xMin, visibleArea.xMax, margin, random01()),
                Pick(visibleArea.yMin, visibleArea.yMax, margin, random01()));
            return true;
        }

        /// <summary>폭발 피해를 받을 수 있는 대상인지. 죽은 대상과 정신 지배로 아군이 된 잡몹은 제외한다.</summary>
        public static bool IsEligibleTarget(bool alive, bool isAlly) => alive && !isAlly;

        private static float Pick(float min, float max, float margin, float t)
        {
            var lo = min + margin;
            var hi = max - margin;
            if (lo >= hi) return (min + max) * 0.5f;
            return Mathf.Lerp(lo, hi, Mathf.Clamp01(t));
        }

        private static bool IsPositive(float value) => value > 0f && !float.IsInfinity(value);

        private static bool IsNonNegative(float value) => value >= 0f && !float.IsInfinity(value);
    }
}
