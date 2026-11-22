using System.Collections.Generic;
using SoulShift.MapEffects;

namespace SoulShift.Mobs
{
    /// <summary>
    /// 잡몹이 어떤 맵 외형을 쓸지 정하는 규칙(#560). 화면·Scene 없이 시험할 수 있게 상태 없는 함수로 분리했다.
    /// 맵 종류는 맵 환경 효과의 <see cref="MapEffectMap"/>(용암·발판·공포 묘지·마력 유적)을 그대로 쓴다. None은 일반 숲 맵이다.
    /// </summary>
    public static class MobMapLookPolicy
    {
        /// <summary>
        /// 지금 보여 줄 맵. 맵 환경 효과 관리자가 맵을 알려주면 그것이 우선이다(영혼 사냥꾼의 맵 변경 #552가 쓸 경로).
        /// 알려주지 않으면 맵 테마가 보여 주는 보스 번호(0 철쇄 집행관·1 영혼 감찰관·2 영혼 사냥꾼)를 bossMaps로 맵에 대응시킨다.
        /// 어느 쪽도 없으면 숲(None)이다.
        /// </summary>
        public static MapEffectMap Resolve(MapEffectMap managerMap, int themeBossIndex, IReadOnlyList<MapEffectMap> bossMaps)
        {
            if (managerMap != MapEffectMap.None) return managerMap;
            if (bossMaps != null && themeBossIndex >= 0 && themeBossIndex < bossMaps.Count) return bossMaps[themeBossIndex];
            return MapEffectMap.None;
        }

        /// <summary>
        /// 실제로 적용할 맵. 맵이 퍼지는 연출 중에는 지금 외형을 유지하고, 퍼짐이 끝나는 순간 목표 맵으로 바꾼다.
        /// 이 규칙 덕분에 이미 있는 잡몹과 새로 생긴 잡몹이 같은 순간에 같은 외형이 된다.
        /// </summary>
        public static MapEffectMap NextApplied(MapEffectMap applied, MapEffectMap target, bool fieldSpreading)
        {
            return fieldSpreading ? applied : target;
        }
    }
}
