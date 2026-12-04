using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>환경 공격의 표시·사운드만 맡는다. 피해·수량·주기·위치는 B 이벤트가 결정한다.</summary>
    [DisallowMultipleComponent]
    public sealed class BossHazardFeedback : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float warningGain = .5f;
        [SerializeField, Range(0f, 1f)] private float impactGain = .7f;
        private BossEnvironmentHazardDirector source;
        private BossHazardVfxLibrary library;
        private readonly List<(int index, BossHazardVfxInstance fx)> active = new List<(int, BossHazardVfxInstance)>();
        // 보스 번호별로 실제 재생한 소리 키. 정리할 때 에셋의 kind가 바뀌어도 재생했던 소리만 정확히 끈다.
        private readonly Dictionary<int, HashSet<string>> playedKeys = new Dictionary<int, HashSet<string>>();

        public static void Ensure(BossEnvironmentHazardDirector director)
        {
            if (director != null && director.GetComponent<BossHazardFeedback>() == null)
                director.gameObject.AddComponent<BossHazardFeedback>();
        }

        private void OnEnable()
        {
            source = GetComponent<BossEnvironmentHazardDirector>();
            library = Resources.Load<BossHazardVfxLibrary>(BossHazardVfxLibrary.ResourcePath);
            if (source == null) return;
            source.HazardTelegraphed += OnTelegraphed;
            source.HazardResolved += OnResolved;
            source.HazardsCleared += Clear;
        }

        private static bool CanPlay => !PlayerPauseRule.IsPresentationPaused() && (GameFlow.Instance == null || GameFlow.Instance.State == GameState.Play);
        private static string Key(BossHazardKind kind) => kind == BossHazardKind.Circle ? "furnace" : kind == BossHazardKind.Band ? "watch_beam" : "soul_rift";

        private void OnTelegraphed(int index, BossHazardShape shape)
        {
            if (!CanPlay) return;
            Remember(index, shape.Kind);
            SoulSfx.PlayPriority("hazard.warning." + Key(shape.Kind), warningGain);
        }

        private void OnResolved(int index, BossHazardShape shape, bool hit)
        {
            // 적중 여부와 관계없이 같은 위치에서 재생. 치명타로 런이 끝난 뒤 새 연출을 만들지 않는다.
            if (!CanPlay) return;
            Remember(index, shape.Kind);
            SoulSfx.Play("hazard." + Key(shape.Kind), impactGain);
            if (library == null) library = Resources.Load<BossHazardVfxLibrary>(BossHazardVfxLibrary.ResourcePath);
            if (library == null) return;
            active.RemoveAll(entry => entry.fx == null);
            var fx = BossHazardVfxInstance.Create(library, shape, gameObject);
            if (fx != null) active.Add((index, fx));
        }

        private void Clear(int index)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].index != index) continue;
                if (active[i].fx != null) active[i].fx.Remove();
                active.RemoveAt(i);
            }
            if (!playedKeys.TryGetValue(index, out var keys)) return;
            playedKeys.Remove(index);
            SoulSfx.StopMatching(id => { foreach (var key in keys) if (id == "hazard." + key || id == "hazard.warning." + key) return true; return false; });
        }

        private void Remember(int index, BossHazardKind kind)
        {
            if (!playedKeys.TryGetValue(index, out var keys)) playedKeys[index] = keys = new HashSet<string>();
            keys.Add(Key(kind));
        }

        private void OnDisable()
        {
            if (source != null)
            {
                source.HazardTelegraphed -= OnTelegraphed;
                source.HazardResolved -= OnResolved;
                source.HazardsCleared -= Clear;
            }
            foreach (var entry in active) if (entry.fx != null) entry.fx.Remove();
            active.Clear();
            foreach (var index in new List<int>(playedKeys.Keys)) Clear(index);
        }
    }
}
