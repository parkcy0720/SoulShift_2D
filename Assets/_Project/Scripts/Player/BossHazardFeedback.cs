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

        private static bool CanPlay => Time.timeScale > 0f && (GameFlow.Instance == null || GameFlow.Instance.State == GameState.Play);
        private static string Key(BossHazardKind kind) => kind == BossHazardKind.Circle ? "furnace" : kind == BossHazardKind.Band ? "watch_beam" : "soul_rift";

        private void OnTelegraphed(int index, BossHazardShape shape)
        {
            if (CanPlay) SoulSfx.PlayPriority("hazard.warning." + Key(shape.Kind), warningGain);
        }

        private void OnResolved(int index, BossHazardShape shape, bool hit)
        {
            // 적중 여부와 관계없이 같은 위치에서 재생. 치명타로 런이 끝난 뒤 새 연출을 만들지 않는다.
            if (!CanPlay) return;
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
            var key = index == 0 ? "furnace" : index == 1 ? "watch_beam" : index == 2 ? "soul_rift" : null;
            if (key != null) SoulSfx.StopMatching(id => id == "hazard." + key || id == "hazard.warning." + key);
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
            for (int i = 0; i < 3; i++) Clear(i);
        }
    }
}
