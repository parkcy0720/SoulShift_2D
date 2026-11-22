using System;
using System.Collections.Generic;

namespace SoulShift.MapEffects
{
    /// <summary>
    /// 활성 맵 효과를 하나만 유지하는 순수 C# 관리자(유니티 의존 없음).
    /// 맵을 바꾸면 이전 효과를 Remove한 뒤 새 효과를 Apply한다. 같은 맵 재요청은 무시한다.
    /// 일시정지·맵 전환 연출은 <see cref="HoldPause"/>/<see cref="ReleasePause"/>로 사유별로 건다(하나라도 남으면 정지).
    /// </summary>
    public sealed class MapEffectManager : IMapEffectContext
    {
        private readonly Dictionary<MapEffectMap, Func<IMapEffect>> factories = new Dictionary<MapEffectMap, Func<IMapEffect>>();
        private readonly HashSet<object> pauseHolders = new HashSet<object>();
        private IMapEffect active;
        private MapEffectBody body = MapEffectBody.Soul;

        public MapEffectMap Map { get; private set; } = MapEffectMap.None;
        public MapEffectBody CurrentBody => body;
        public bool IsImmune => MapImmunity.IsImmune(Map, body);
        public bool IsImmuneTo(MapEffectBody other) => MapImmunity.IsImmune(Map, other);
        public bool IsPaused => pauseHolders.Count > 0;
        public IMapEffect ActiveEffect => active;

        /// <summary>몸이 바뀔 때(빙의·이탈·붕괴·새 판). 효과는 판정 때 IsImmune을 다시 읽는다.</summary>
        public event Action<MapEffectBody> BodyChanged;

        /// <summary>활성 맵이 바뀐 뒤 호출된다(이전 효과 제거, 새 효과 적용 후).</summary>
        public event Action<MapEffectMap> MapChanged;

        /// <summary>맵 종류별 효과 생성기를 등록한다(#548~#551이 각자 호출). 이미 있으면 교체한다. 활성 효과는 바꾸지 않는다.</summary>
        public void Register(MapEffectMap map, Func<IMapEffect> factory)
        {
            if (map == MapEffectMap.None) throw new ArgumentException("None에는 효과를 등록할 수 없다.", nameof(map));
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            factories[map] = factory;
        }

        public bool IsRegistered(MapEffectMap map) => factories.ContainsKey(map);

        /// <summary>
        /// 활성 맵을 바꾼다. 같은 맵이면 false(아무 일 없음). 다른 맵이면 이전 효과를 Remove하고 새 효과를 Apply한다.
        /// 등록되지 않은 맵·None이면 이전 효과만 제거하고 활성 맵으로 기록한다(효과 없음).
        /// </summary>
        public bool SetMap(MapEffectMap map)
        {
            if (!MapImmunity.IsValidMap(map)) throw new ArgumentOutOfRangeException(nameof(map));
            if (map == Map) return false;

            RemoveActive();
            Map = map;
            if (map != MapEffectMap.None && factories.TryGetValue(map, out var factory))
            {
                active = factory();
                if (active != null)
                {
                    active.Apply(this);
                    if (IsPaused) active.Pause();
                }
            }

            MapChanged?.Invoke(map);
            return true;
        }

        /// <summary>맵 효과를 모두 끈다(보스전 종료 등).</summary>
        public void ClearMap() => SetMap(MapEffectMap.None);

        public void SetBody(MapEffectBody newBody)
        {
            if (newBody == body) return;
            body = newBody;
            BodyChanged?.Invoke(newBody);
        }

        /// <summary>정지 사유를 건다(일시정지·맵 전환 연출 등). 같은 holder를 여러 번 걸어도 한 번으로 센다.</summary>
        public void HoldPause(object holder)
        {
            if (holder == null) throw new ArgumentNullException(nameof(holder));
            var wasPaused = IsPaused;
            pauseHolders.Add(holder);
            if (!wasPaused && IsPaused) active?.Pause();
        }

        public void ReleasePause(object holder)
        {
            if (holder == null) return;
            var wasPaused = IsPaused;
            pauseHolders.Remove(holder);
            if (wasPaused && !IsPaused) active?.Resume();
        }

        /// <summary>정지 중이 아니면 활성 효과를 한 프레임 진행한다.</summary>
        public void Tick(float deltaTime)
        {
            if (IsPaused || active == null || deltaTime <= 0f) return;
            active.Tick(deltaTime);
        }

        /// <summary>새 판·사망 초기화: 효과 제거, 맵 None, 정지 사유 비움, 몸은 영혼. 등록된 생성기는 유지한다.</summary>
        public void ResetRun()
        {
            RemoveActive();
            pauseHolders.Clear();
            var hadMap = Map != MapEffectMap.None;
            Map = MapEffectMap.None;
            SetBody(MapEffectBody.Soul);
            if (hadMap) MapChanged?.Invoke(Map);
        }

        private void RemoveActive()
        {
            var old = active;
            active = null;
            old?.Remove();
        }
    }
}
