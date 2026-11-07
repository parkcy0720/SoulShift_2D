using System;
using System.Collections.Generic;

namespace SoulShift.Core
{
    /// <summary>보스 중첩 우선순위와 필드 확장 계산을 한곳에 둔다. 가장 높은 생존 인덱스 우선은 교체 가능한 임시 정책이다.</summary>
    public sealed class BossMapThemePolicy
    {
        private readonly SortedSet<int> alive = new SortedSet<int>();
        public int ActiveIndex => alive.Count == 0 ? -1 : alive.Max;
        public void Spawn(int index) { if (index >= 0 && index < 3) alive.Add(index); }
        public void Defeat(int index) => alive.Remove(index);
        public void Reset() => alive.Clear();

        /// <summary>
        /// 필드 경계의 반지름. 보스 발밑 크기에서 시작해 갈수록 빨라진다(연출 시안의 가속 확장).
        /// 시작 전(음수 시간)은 -1이라 아직 아무 칸도 바뀌지 않는다.
        /// </summary>
        public static float FrontRadius(float elapsed, float startRadius, float speed, float acceleration)
        {
            if (elapsed < 0f) return -1f;
            return startRadius + speed * elapsed + 0.5f * acceleration * elapsed * elapsed;
        }

        /// <summary>
        /// 각도별 경계의 들쭉날쭉함. 같은 seed면 항상 같은 모양이고 360도에서 끊기지 않는다.
        /// 결과는 [-amplitude, amplitude] 안이다. 타일 전환과 테두리 선이 같은 값을 써서 모양이 어긋나지 않는다.
        /// </summary>
        public static float EdgeOffset(float angle, int seed, float amplitude)
        {
            var phase = (uint)seed * 2654435761u;
            double P(int shift) => ((phase >> shift) & 1023u) / 1023.0 * 2.0 * Math.PI;
            // 큰 굴곡(3·7) 위에 잘게 깨진 가장자리(17·31)를 얹어 연출 시안의 들쭉날쭉한 테두리를 만든다. 가중치 합 1.
            var wave = 0.4 * Math.Sin(3.0 * angle + P(0)) + 0.25 * Math.Sin(7.0 * angle + P(10))
                + 0.2 * Math.Sin(17.0 * angle + P(20)) + 0.15 * Math.Sin(31.0 * angle + P(5));
            return (float)wave * Math.Max(0f, amplitude);
        }

        /// <summary>작은 원이 별 모양으로 찢어지지 않게, 들쭉날쭉함을 반지름에 비례해 키운다(fullRadius에서 최대).</summary>
        public static float JaggednessAt(float radius, float maxAmplitude, float fullRadius)
        {
            var t = Math.Max(0f, Math.Min(1f, radius / Math.Max(0.001f, fullRadius)));
            return maxAmplitude * t;
        }

        /// <summary>경계를 막 지난 칸의 밝기 배율. 경계 바로 안쪽은 edgeShade, band만큼 들어가면 1(목표색)이다.</summary>
        public static float EdgeShade(float radius, float effectiveDistance, float band, float edgeShade)
        {
            var t = Math.Max(0f, Math.Min(1f, (radius - effectiveDistance) / Math.Max(0.001f, band)));
            return edgeShade + (1f - edgeShade) * t;
        }
    }
}
