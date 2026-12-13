using System;
using System.Collections.Generic;
using SoulShift.MapEffects;

namespace SoulShift.HunterMapChange
{
    /// <summary>사냥꾼이 쓸 수 있는 맵 하나를 켜고 끄는 어댑터(공포 묘지·마력 유적 등). 맵 효과의 수명은 공통 맵 효과 관리자가 맡는다.</summary>
    public interface IHunterMapHandle
    {
        /// <summary>이 어댑터가 쓰는 맵 효과 종류.</summary>
        MapEffectMap Map { get; }

        bool IsActive { get; }

        /// <summary>맵을 켠다(이전 맵 효과는 관리자가 먼저 제거한다).</summary>
        void Activate();

        /// <summary>맵 화면·충돌체와 효과를 모두 지운다. 켜져 있지 않아도 안전하다.</summary>
        void Deactivate();
    }

    /// <summary>맵 변경 연출 단계. None은 연출 중이 아니다.</summary>
    public enum HunterMapChangePhase { None, Raise, Flash, Spread }

    /// <summary>
    /// 영혼 사냥꾼 맵 변경 규칙(#552, 기획서 §19.3·명세서 AD-MP06). 시간과 선택만 다루는 순수 규칙이라 Unity 장면 없이 시험한다.
    /// 승인된 시험값(2026-11-20, 플레이테스트 후 조정): 연출 총 2.5초 = 낫 들기 0.7 → 섬광·효과음 0.3 → 맵 확산 1.5,
    /// 새 맵 전투 재개 뒤부터 30초를 세고, 진행 중인 보스 공격이 끝난 뒤 시작한다.
    /// </summary>
    public static class HunterMapChangeRules
    {
        public const float IntervalSeconds = 30f;
        public const float RaiseSeconds = 0.7f;
        public const float FlashSeconds = 0.3f;
        public const float SpreadSeconds = 1.5f;
        public const float TransitionSeconds = RaiseSeconds + FlashSeconds + SpreadSeconds;

        /// <summary>연출 경과 시간에 해당하는 단계. 총 시간 이상이면 None(연출 끝).</summary>
        public static HunterMapChangePhase PhaseAt(float elapsed)
        {
            if (float.IsNaN(elapsed) || elapsed < 0f) return HunterMapChangePhase.Raise;
            if (elapsed < RaiseSeconds) return HunterMapChangePhase.Raise;
            if (elapsed < RaiseSeconds + FlashSeconds) return HunterMapChangePhase.Flash;
            if (elapsed < TransitionSeconds) return HunterMapChangePhase.Spread;
            return HunterMapChangePhase.None;
        }

        /// <summary>맵 확산 진행도(0~1). 확산 단계 밖에서는 Raise·Flash면 0, 끝났으면 1이다.</summary>
        public static float SpreadProgress(float elapsed)
        {
            var start = RaiseSeconds + FlashSeconds;
            if (!(elapsed > start)) return 0f;
            return elapsed >= TransitionSeconds ? 1f : (elapsed - start) / SpreadSeconds;
        }

        /// <summary>첫 맵: 쓸 수 있는 맵 전체 중 무작위 하나. 목록이 비면 None.</summary>
        public static MapEffectMap PickFirst(IReadOnlyList<MapEffectMap> pool, System.Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (pool == null || pool.Count == 0) return MapEffectMap.None;
            return pool[rng.Next(pool.Count)];
        }

        /// <summary>다음 맵: 현재 맵을 뺀 나머지 중 무작위 하나. 나머지가 없으면(맵이 하나뿐) 현재 맵을 그대로 돌려준다.</summary>
        public static MapEffectMap PickNext(IReadOnlyList<MapEffectMap> pool, MapEffectMap current, System.Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var others = new List<MapEffectMap>();
            if (pool != null) foreach (var map in pool) if (map != current && !others.Contains(map)) others.Add(map);
            return others.Count == 0 ? current : others[rng.Next(others.Count)];
        }

        /// <summary>전투 시간이 주기에 닿았고 보스 공격이 진행 중이 아니면 연출을 시작한다.</summary>
        public static bool ShouldBegin(float combatSeconds, bool bossPatternBusy) =>
            combatSeconds >= IntervalSeconds && !bossPatternBusy;
    }
}
