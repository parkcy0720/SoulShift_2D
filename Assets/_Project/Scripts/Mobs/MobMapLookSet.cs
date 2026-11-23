using System;
using System.Collections.Generic;
using SoulShift.MapEffects;
using UnityEngine;

namespace SoulShift.Mobs
{
    /// <summary>
    /// 맵별 잡몹 외형(애니메이터 오버라이드 컨트롤러) 목록(#560). 코드 수정 없이 Inspector에서 바꾼다.
    /// 숲(None)은 목록에 두지 않고, 프리팹의 원래 컨트롤러를 그대로 쓴다.
    /// </summary>
    [CreateAssetMenu(fileName = "MobMapLookSet", menuName = "SoulShift/Mobs/Map Look Set")]
    public sealed class MobMapLookSet : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("이 외형을 쓸 맵. None(숲)은 쓰지 않는다.")]
            public MapEffectMap map;

            [Tooltip("그 맵에서 쓸 컨트롤러. 원래 잡몹 컨트롤러의 걷기 클립만 바꾼 오버라이드 컨트롤러.")]
            public RuntimeAnimatorController controller;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        [Tooltip("맵 환경 효과 관리자가 맵을 알려주지 않을 때, 맵 테마가 보여 주는 보스 번호로 맵을 정한다. 순서 = 보스 번호"
            + " (0 철쇄 집행관 = 용암, 1 영혼 감찰관 = 발판, 2 영혼 사냥꾼 = None: 사냥꾼은 맵을 계속 바꾸므로 #552가 알려 준다). 명세서 20.2.")]
        [SerializeField] private MapEffectMap[] bossMaps = { MapEffectMap.Lava, MapEffectMap.Platform, MapEffectMap.None };

        public IReadOnlyList<MapEffectMap> BossMaps => bossMaps;

        /// <summary>맵에 쓸 컨트롤러. 목록에 없거나 None(숲)이면 null이며, 이때는 프리팹 원래 외형을 쓴다.</summary>
        public RuntimeAnimatorController ControllerFor(MapEffectMap map)
        {
            if (map == MapEffectMap.None) return null;
            foreach (var entry in entries)
                if (entry != null && entry.map == map) return entry.controller;
            return null;
        }
    }
}
