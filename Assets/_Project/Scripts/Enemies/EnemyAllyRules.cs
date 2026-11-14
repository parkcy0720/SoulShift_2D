using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>아군 전환 규칙의 순수 로직(제안, 팀 합의 대기). 수치는 모두 임시(TBD)이며 비정상 입력 방어용 클램프다.</summary>
    public static class EnemyAllyRules
    {
        /// <summary>전환 한 번의 최대 지속 시간(초). 이보다 길게 받아도 잘린다(임시, TBD).</summary>
        public const float MaxAllySeconds = 30f;

        /// <summary>동시에 아군인 적 수 상한. 넘으면 새 전환은 받지 않는다(임시, TBD).</summary>
        public const int MaxConcurrentAllies = 16;

        /// <summary>한 적이 들고 있는 전환 출처 수 상한(임시, TBD).</summary>
        public const int MaxSourcesPerEnemy = 8;

        public static bool IsValidSeconds(float seconds) => seconds > 0f && !float.IsInfinity(seconds);

        public static float ClampSeconds(float seconds) => Mathf.Min(seconds, MaxAllySeconds);

        /// <summary>전환을 받을 수 있는지. 이미 아군인 적이 같은 출처로 다시 받는 것은 동시 수 상한에 걸리지 않는다.</summary>
        public static bool CanConvert(bool alive, bool immune, float seconds, bool alreadyAlly, int currentAllyCount)
        {
            if (!alive || immune || !IsValidSeconds(seconds)) return false;
            return alreadyAlly || currentAllyCount < MaxConcurrentAllies;
        }

        /// <summary>
        /// 비아군 적이 플레이어 대신 아군을 노릴지(#365, 제안). 플레이어가 없으면 아군, 있으면 아군이 플레이어보다 엄격히 가까울 때만 아군.
        /// </summary>
        public static bool PrefersAlly(Vector2 origin, Vector2 allyPosition, bool hasPlayer, Vector2 playerPosition)
        {
            if (!hasPlayer) return true;
            return (allyPosition - origin).sqrMagnitude < (playerPosition - origin).sqrMagnitude;
        }

        /// <summary>origin에서 가장 가까운 후보의 인덱스. 후보가 없으면 -1. 같은 거리면 앞쪽 후보를 쓴다.</summary>
        public static int PickNearest(Vector2 origin, IReadOnlyList<Vector2> candidates)
        {
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < candidates.Count; i++)
            {
                var distance = (candidates[i] - origin).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }
    }
}
