using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Core
{
    /// <summary>
    /// 게임 진행 상태 전이와 전체 시간 정지를 담당한다.
    /// 다른 시스템은 <see cref="StateChanged"/>를 구독하거나 <see cref="IsPlaying"/>을 확인한다.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public static GameFlow Instance { get; private set; }

        [SerializeField] private GameState initialState = GameState.Start;
        [SerializeField] private bool logTransitions = true;

        /// <summary>(이전 상태, 새 상태). 상태가 실제로 바뀐 뒤에 호출된다.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>
        /// 새 런이 시작되기 직전(START → PLAY, GAME_OVER → PLAY)에 호출된다.
        /// 각 담당은 자기 시스템의 런 상태·오브젝트를 여기서 초기화한다(TEAM_ROLES 재시작 규칙, FR-G07).
        /// PAUSE → PLAY(계속하기)에서는 호출되지 않는다.
        /// </summary>
        public event Action RunResetRequested;

        public GameState State { get; private set; }
        public bool IsPlaying => State == GameState.Play;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            State = initialState;
            ApplyTimeScale();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (State == GameState.Play)
            {
                Pause();
            }
            else if (State == GameState.Pause)
            {
                Resume();
            }
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            Instance = null;
            Time.timeScale = 1f; // 에디터에 정지 상태가 남지 않게 한다.
        }

        // 화면 UI 버튼과 다른 시스템이 호출하는 명령.
        public bool StartGame() => TryChangeState(GameState.Play);
        public bool OpenShop() => TryChangeState(GameState.Shop);
        public bool BackToStart() => TryChangeState(GameState.Start);
        public bool Pause() => TryChangeState(GameState.Pause);
        public bool Resume() => TryChangeState(GameState.Play);
        public bool GameOver() => TryChangeState(GameState.GameOver);
        public bool Clear() => TryChangeState(GameState.Clear);

        /// <summary>허용된 전이일 때만 상태를 바꾸고 true를 반환한다.</summary>
        public bool TryChangeState(GameState next)
        {
            if (!IsTransitionAllowed(State, next))
            {
                if (logTransitions)
                {
                    Debug.LogWarning($"[GameFlow] 허용되지 않은 전이: {State} → {next}");
                }

                return false;
            }

            var previous = State;

            // 상태를 바꾸기 전(시간 정지 중)에 초기화해 새 런의 첫 프레임에 이전 런 값이 보이지 않게 한다.
            if (IsNewRun(previous, next))
            {
                if (logTransitions)
                {
                    Debug.Log("[GameFlow] 런 초기화 요청");
                }

                RunResetRequested?.Invoke();
            }

            State = next;
            ApplyTimeScale();

            if (logTransitions)
            {
                Debug.Log($"[GameFlow] {previous} → {next}");
            }

            StateChanged?.Invoke(previous, next);
            return true;
        }

        /// <summary>요구사항 명세서 2장의 상태 전이표.</summary>
        public static bool IsTransitionAllowed(GameState from, GameState to)
        {
            switch (from)
            {
                case GameState.Start:
                    return to == GameState.Play || to == GameState.Shop;
                case GameState.Shop:
                    return to == GameState.Start;
                case GameState.Play:
                    return to == GameState.Pause || to == GameState.GameOver || to == GameState.Clear;
                case GameState.Pause:
                    return to == GameState.Play || to == GameState.Start;
                case GameState.GameOver:
                    return to == GameState.Play || to == GameState.Start; // 재시작 / 타이틀
                case GameState.Clear:
                    return to == GameState.Start;
                default:
                    return false;
            }
        }

        /// <summary>PLAY로 들어가는 전이 중 계속하기(PAUSE → PLAY)를 뺀 나머지는 새 런의 시작이다.</summary>
        public static bool IsNewRun(GameState from, GameState to)
        {
            return to == GameState.Play && from != GameState.Pause;
        }

        // PLAY 외 상태에서는 이동·공격·스폰·타이머·붕괴가 모두 멈춰야 한다.
        // UI 연출은 unscaled time을 써야 한다.
        private void ApplyTimeScale()
        {
            Time.timeScale = State == GameState.Play ? 1f : 0f;
        }
    }
}
