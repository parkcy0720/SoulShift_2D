using System;

namespace SoulShift.MapEffects
{
    /// <summary>
    /// 육체×맵 면역 판정의 단일 지점(명세서 20.2, 01 §19.1). 면역 표는 이 파일에만 둔다.
    /// 면역은 해당 맵 효과에만 적용하며 다른 보스 공격 전체의 면역이 아니다. 육체별 차등 저항 수치는 없다.
    /// 발판 맵에서 "면역"은 발판을 작동시키지 않는다는 뜻이다(발판은 유지).
    /// </summary>
    public static class MapImmunity
    {
        /// <summary>이 몸이 이 맵의 효과를 받지 않으면 true. 맵이 None이거나 몸이 Unknown이면 false.</summary>
        public static bool IsImmune(MapEffectMap map, MapEffectBody body)
        {
            switch (map)
            {
                case MapEffectMap.Lava: return body == MapEffectBody.Golem || body == MapEffectBody.Soul;
                case MapEffectMap.Platform: return body == MapEffectBody.Assassin || body == MapEffectBody.Soul;
                case MapEffectMap.FearGraveyard: return body == MapEffectBody.Knight || body == MapEffectBody.Soul;
                case MapEffectMap.ManaRuins: return body == MapEffectBody.Mage || body == MapEffectBody.Soul;
                default: return false;
            }
        }

        /// <summary>BodyDefinition.Id(knight, mage, assassin, golem)와 영혼 여부를 몸 종류로 바꾼다. 영혼이면 id는 무시한다.</summary>
        public static MapEffectBody BodyFromId(string bodyId, bool isSoul)
        {
            if (isSoul) return MapEffectBody.Soul;
            if (string.IsNullOrEmpty(bodyId)) return MapEffectBody.Unknown;
            var id = bodyId.ToLowerInvariant();
            if (id.Contains("knight")) return MapEffectBody.Knight;
            if (id.Contains("mage")) return MapEffectBody.Mage;
            if (id.Contains("assassin")) return MapEffectBody.Assassin;
            if (id.Contains("golem")) return MapEffectBody.Golem;
            return MapEffectBody.Unknown;
        }

        public static bool IsValidMap(MapEffectMap map) => Enum.IsDefined(typeof(MapEffectMap), map);
    }
}
