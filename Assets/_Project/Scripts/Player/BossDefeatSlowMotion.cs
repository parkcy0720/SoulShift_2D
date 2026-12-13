using SoulShift.Bosses;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>
    /// 보스를 처치하는 순간 게임 시간을 잠깐 느리게 한다(처치 연출). BossDirector.BossDefeated를 구독해
    /// GameFlow.RequestSlowMotion만 부른다. timeScale을 직접 만지지 않으므로 일시정지·히트스톱·결과 화면과 충돌하지 않는다.
    /// 수치는 모두 시험값이다(Inspector). 끄면 아무 일도 하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossDefeatSlowMotion : MonoBehaviour
    {
        [Tooltip("끄면 보스를 처치해도 느려지지 않는다(설정 화면 연결용).")]
        [SerializeField] private bool slowEnabled = true;

        [Tooltip("느려지는 배율(0.1~1). 0.15이면 평소의 15% 속도.")]
        [SerializeField, Range(GameFlow.MinSlowMotionScale, 1f)] private float slowScale = GameFlow.DefaultSlowMotionScale;

        [Tooltip("느려지는 시간(실제 초). 마지막 0.3초에서 부드럽게 1배속으로 돌아온다.")]
        [SerializeField, Range(0.1f, GameFlow.MaxSlowMotionSeconds)] private float slowSeconds = 2f;

        private BossDirector director;
        private GameFlow flow;
        private float nextSearchAt;

        public int SlowCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var state in FindObjectsByType<PlayerStateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (state.gameObject.scene == scene && state.GetComponent<BossDefeatSlowMotion>() == null)
                    state.gameObject.AddComponent<BossDefeatSlowMotion>();
        }

        private void OnDisable() => Unbind();

        private void OnDestroy() => Unbind();

        // BossDirector는 플레이어보다 늦게 생길 수 있어 없으면 0.5초마다(실제 시간) 다시 찾는다.
        private void Update()
        {
            if (director != null) return;
            if (Time.unscaledTime < nextSearchAt) return;
            nextSearchAt = Time.unscaledTime + 0.5f;
            Bind(FindFirstObjectByType<BossDirector>());
        }

        /// <summary>시험·수동 연결용. 이미 연결된 대상은 해제하고 새로 연결한다.</summary>
        public void Bind(BossDirector target)
        {
            Unbind();
            if (target == null) return;
            director = target;
            director.BossDefeated += OnBossDefeated;
        }

        private void Unbind()
        {
            if (director != null) director.BossDefeated -= OnBossDefeated;
            director = null;
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp)
        {
            if (!slowEnabled) return;
            if (flow == null) flow = GameFlow.Instance;
            if (flow == null) return;
            if (BossKillSlow.Play(slowScale, slowSeconds)) SlowCount++;
        }
    }
}
