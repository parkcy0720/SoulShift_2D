using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>플레이어 피해 필터 체인의 순수 규칙(#363). 유니티 오브젝트 없이 EditMode에서 검증한다.</summary>
    public static class PlayerDamageFilterRules
    {
        /// <summary>Order 기준 안정 정렬(같은 Order의 상대 순서 유지). 필터 목록을 호출 순서대로 둔다.</summary>
        public static void SortByOrder(List<IPlayerDamageFilter> filters)
        {
            if (filters == null || filters.Count < 2) return;
            // 삽입 정렬: 필터 수가 적고 같은 Order의 상대 순서를 유지한다.
            for (int i = 1; i < filters.Count; i++)
            {
                var item = filters[i];
                int j = i - 1;
                while (j >= 0 && filters[j].Order > item.Order)
                {
                    filters[j + 1] = filters[j];
                    j--;
                }
                filters[j + 1] = item;
            }
        }

        /// <summary>
        /// 필터 하나의 반환값을 정리한다. NaN은 필터가 값을 모르는 것으로 보고 피해를 그대로 둔다.
        /// 음수·0은 전부 방어(0), 입력보다 큰 값은 입력으로 제한한다.
        /// </summary>
        public static float Sanitize(float returned, float current)
        {
            if (float.IsNaN(returned)) return current;
            if (returned <= 0f) return 0f;
            return Mathf.Min(returned, current);
        }

        /// <summary>정렬된 필터를 차례로 적용해 최종 피해를 돌려준다. 전부 방어되면 이후 필터는 호출하지 않는다.</summary>
        public static float Resolve(IReadOnlyList<IPlayerDamageFilter> sortedFilters, float amount, GameObject source)
        {
            if (sortedFilters == null) return amount;
            float current = amount;
            for (int i = 0; i < sortedFilters.Count && current > 0f; i++)
            {
                var filter = sortedFilters[i];
                if (filter == null) continue;
                current = Sanitize(filter.Filter(new PlayerDamageContext(amount, current, source)), current);
            }

            return current;
        }
    }
}
