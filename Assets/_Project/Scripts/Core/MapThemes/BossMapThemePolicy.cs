using System;
using System.Collections.Generic;

namespace SoulShift.Core
{
    /// <summary>보스 중첩 우선순위를 한곳에 둔다. 가장 높은 생존 인덱스 우선은 교체 가능한 임시 정책이다.</summary>
    public sealed class BossMapThemePolicy
    {
        private readonly SortedSet<int> alive = new SortedSet<int>();
        public int ActiveIndex => alive.Count == 0 ? -1 : alive.Max;
        public void Spawn(int index) { if (index >= 0 && index < 3) alive.Add(index); }
        public void Defeat(int index) => alive.Remove(index);
        public void Reset() => alive.Clear();

        /// <summary>보스 위치에서 가까운 타일일수록 먼저, 같은 거리라도 해시에 따라 조금씩 어긋나게 시작한다.</summary>
        public static float StartDelay(float distance, float maxDistance, float spreadSeconds, float jitterSeconds, int hash)
        {
            var ratio = Math.Max(0f, Math.Min(1f, distance / Math.Max(0.001f, maxDistance)));
            var noise = (float)(((uint)hash * 2654435761u) % 1000u) / 1000f;
            return ratio * spreadSeconds + noise * Math.Max(0f, jitterSeconds);
        }

        /// <summary>타일 하나의 진행도. 시작 전 0, 끝난 뒤 1이다.</summary>
        public static float TileProgress(float elapsed, float start, float tileSeconds)
        {
            var t = Math.Max(0f, Math.Min(1f, (elapsed - start) / Math.Max(0.001f, tileSeconds)));
            return t * t * (3f - 2f * t);
        }

        /// <summary>뒤집히는 한가운데에서 1이 되고 양 끝에서 0인 값. 타일이 잠깐 어두워지는 정도에 곱한다.</summary>
        public static float FlipPulse(float progress) => (float)Math.Sin(Math.Max(0f, Math.Min(1f, progress)) * Math.PI);
    }
}
