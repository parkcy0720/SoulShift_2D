using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 효과음 AudioSource를 정지(PAUSE) 동안 멈췄다가 재개한다(FR-W06 공통 Pause 정책).
    /// BgmDirector가 BGM에 쓰는 방식과 같다. 효과음 재생·음량은 각 소유 컴포넌트가 정하고, 이 컴포넌트는 정지만 맡는다.
    /// 믹서 연결은 TBD-12라 여기서 하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SfxPauseGate : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("정지 때 멈출 효과음 AudioSource. 비어 있으면 같은 오브젝트와 자식에서 찾는다.")]
        [SerializeField] private AudioSource[] sources = System.Array.Empty<AudioSource>();

        private bool subscribed;

        private void Awake()
        {
            if (gameFlow == null)
            {
                Debug.LogError("[SfxPauseGate] Inspector 참조가 없습니다: gameFlow", this);
                return;
            }

            if (sources == null || sources.Length == 0) sources = GetComponentsInChildren<AudioSource>(true);
            gameFlow.StateChanged += OnStateChanged;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed) return;
            subscribed = false;
            if (gameFlow != null) gameFlow.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            foreach (var source in sources)
            {
                if (source == null) continue;
                if (to == GameState.Pause) source.Pause();
                else if (from == GameState.Pause) source.UnPause();
            }
        }
    }
}
