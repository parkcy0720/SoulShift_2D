using SoulShift.Core;
using SoulShift.MapEffects;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.MapEffectsIntegration
{
    /// <summary>
    /// 맵 환경 효과 관리자(<see cref="MapEffectManager"/>)를 씬에 붙이는 얇은 어댑터(#547).
    /// - 플레이어 FormChanged → 현재 몸(BodyDefinition.Id, 영혼)을 관리자에 전달. 면역 판정은 MapImmunity 한 곳이다.
    /// - GameFlow가 PLAY가 아니거나 timeScale 0이면 정지 사유 "일시정지"를 건다(PlayerPauseRule과 같은 기준).
    /// - 맵 전환 연출은 D가 <see cref="HoldTransition"/>/<see cref="ReleaseTransition"/>으로 건다.
    /// - 새 판(RunResetRequested)·타이틀로 가면 효과를 모두 제거하고 초기화한다. 게임 오버·클리어 때는 그대로 둔다(#781).
    /// 씬 배치 없이 <see cref="Instance"/>로 쓰면 자동 생성된다. 맵 4종의 실제 효과는 #548~#551이 Manager.Register로 등록한다.
    ///
    /// 사용 예(다른 담당자):
    ///   var host = MapEffectHost.Instance;
    ///   host.Manager.Register(MapEffectMap.Lava, () => new LavaEffect());   // 한 번 등록
    ///   host.Manager.SetMap(MapEffectMap.Lava);                             // 맵 진입(이전 효과는 자동 Remove)
    ///   // 효과 안에서: if (!context.IsImmune) player.TakeDamage(10f, null);
    ///   host.HoldTransition(this); /* 전환 연출 시작 */ host.Manager.SetMap(next); host.ReleaseTransition(this);
    ///   host.Manager.ClearMap();                                            // 보스전 종료
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapEffectHost : MonoBehaviour
    {
        private static MapEffectHost instance;
        private static readonly object PauseHolder = new object();

        private PlayerStateController player;
        private GameFlow flow;
        private bool pausedByGame;

        public MapEffectManager Manager { get; } = new MapEffectManager();

        /// <summary>현재 활성 호스트. 조회만 필요한 곳에서 새 오브젝트를 만들지 않고 쓴다.</summary>
        public static MapEffectHost Current => instance != null && instance.isActiveAndEnabled ? instance : null;

        /// <summary>씬에 있으면 그것을, 없으면 새로 만든다.</summary>
        public static MapEffectHost Instance
        {
            get
            {
                if (instance == null) instance = FindFirstObjectByType<MapEffectHost>();
                if (instance == null) instance = new GameObject("MapEffectHost").AddComponent<MapEffectHost>();
                return instance;
            }
        }

        /// <summary>맵 전환 연출 중 정지(holder는 호출한 쪽 객체). 연출이 끝나면 <see cref="ReleaseTransition"/>.</summary>
        public void HoldTransition(object holder) => Manager.HoldPause(holder);

        public void ReleaseTransition(object holder) => Manager.ReleasePause(holder);

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }

            instance = this;
        }

        private void OnEnable() => Subscribe();

        private void Start() => Subscribe();

        private void OnDisable()
        {
            Unsubscribe();
            Manager.ResetRun();
            pausedByGame = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            Subscribe();
            var paused = IsGamePaused();
            if (paused != pausedByGame)
            {
                pausedByGame = paused;
                if (paused) Manager.HoldPause(PauseHolder);
                else Manager.ReleasePause(PauseHolder);
            }

            Manager.Tick(Time.deltaTime);
        }

        private static bool IsGamePaused()
        {
            var f = GameFlow.Instance;
            if (f != null && !f.IsPlaying) return true;
            return Time.timeScale <= 0f;
        }

        private void Subscribe()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerStateController>();
                if (player != null)
                {
                    player.FormChanged += OnFormChanged;
                    SyncBody();
                }
            }

            var f = GameFlow.Instance;
            if (f != null && f != flow)
            {
                UnsubscribeFlow();
                f.RunResetRequested += ResetRun;
                f.StateChanged += OnStateChanged;
                flow = f;
            }
        }

        private void Unsubscribe()
        {
            if (player != null) player.FormChanged -= OnFormChanged;
            player = null;
            UnsubscribeFlow();
        }

        private void UnsubscribeFlow()
        {
            if (flow == null) return;
            flow.RunResetRequested -= ResetRun;
            flow.StateChanged -= OnStateChanged;
            flow = null;
        }

        private void OnFormChanged(PlayerForm form) => SyncBody();

        private void SyncBody()
        {
            if (player == null) return;
            var isSoul = player.Form == PlayerForm.Soul;
            var id = player.CurrentBody != null ? player.CurrentBody.Id : null;
            Manager.SetBody(MapImmunity.BodyFromId(id, isSoul));
        }

        // 타이틀로 가면 남은 효과를 즉시 지운다. 일시정지(Pause)는 지우지 않고 Update가 정지만 건다.
        // #781: 게임 오버·클리어 때는 맵 효과를 그대로 두고(멈춘 채) 그 위에 창만 띄운다. 다시 시작하면 RunResetRequested가 지운다.
        private void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Start) ResetRun();
        }

        private void ResetRun()
        {
            Manager.ResetRun();
            pausedByGame = false;
            SyncBody();
        }
    }
}
