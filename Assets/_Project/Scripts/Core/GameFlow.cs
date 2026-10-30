using System;
using System.Collections.Generic;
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

        [Tooltip("능력 선택 화면이 열린 중 ESC로 Pause 메뉴를 위에 열지. 미정이라 기본은 끔(ESC는 선택 화면이 처리).")]
        [SerializeField] private bool allowMenuDuringSelection;

        // 정지를 건 이유들. 비어 있지 않을 때만 PAUSE다.
        private readonly HashSet<PauseReason> pauseReasons = new HashSet<PauseReason>();

        /// <summary>(이전 상태, 새 상태). 상태가 실제로 바뀐 뒤에 호출된다.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>
        /// 정지 사유가 바뀐 뒤 호출된다. PAUSE 상태가 유지된 채 사유만 바뀌면 StateChanged는 오지 않으므로,
        /// 사유에 따라 화면을 고르는 쪽(Pause 메뉴·선택 화면)은 이 이벤트도 구독한다.
        /// </summary>
        public event Action PauseReasonsChanged;

        /// <summary>
        /// 새 런이 시작되기 직전(START → PLAY, GAME_OVER → PLAY)에 호출된다.
        /// 각 담당은 자기 시스템의 런 상태·오브젝트를 여기서 초기화한다(TEAM_ROLES 재시작 규칙, FR-G07).
        /// PAUSE → PLAY(계속하기)에서는 호출되지 않는다.
        /// </summary>
        public event Action RunResetRequested;

        public GameState State { get; private set; }
        public bool IsPlaying => State == GameState.Play;

        /// <summary>그 사유로 정지 중인지. PAUSE 메뉴 표시처럼 사유별로 다르게 보여줄 때 쓴다.</summary>
        public bool IsPausedFor(PauseReason reason) => pauseReasons.Contains(reason);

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

            // ESC는 "일시정지 또는 이전 화면"이다(01 §13). SHOP의 이전 화면은 START다(FR-U04와 같은 전이).
            if (State == GameState.Shop)
            {
                BackToStart();
                return;
            }

            // ESC는 Pause 메뉴 사유만 켜고 끈다. 선택 화면 사유는 선택 화면이 직접 푼다.
            if (State == GameState.Play)
            {
                Pause(PauseReason.Menu);
            }
            else if (IsPausedFor(PauseReason.Menu))
            {
                Resume(PauseReason.Menu);
            }
            else if (State == GameState.Pause && CanOpenMenuDuringSelection())
            {
                Pause(PauseReason.Menu);
            }
        }

        /// <summary>
        /// 선택 화면이 열린 중 ESC로 Pause 메뉴를 열지 정하는 정책. 미정 사항이라 Inspector 값으로 분리했다.
        /// 끄면 ESC는 GameFlow가 아니라 선택 화면(취소 등)이 처리한다.
        /// </summary>
        private bool CanOpenMenuDuringSelection() => allowMenuDuringSelection;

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
        public bool GameOver() => TryChangeState(GameState.GameOver);
        public bool Clear() => TryChangeState(GameState.Clear);

        // 기존 호출부(ESC 메뉴·RESUME 버튼·디버그 패널)는 Pause 메뉴 사유로 동작한다.
        public bool Pause() => Pause(PauseReason.Menu);
        public bool Resume() => Resume(PauseReason.Menu);

        /// <summary>
        /// 이 사유로 정지를 건다. PLAY면 PAUSE로 바꾸고, 이미 PAUSE면 사유만 더한다.
        /// 이미 같은 사유로 정지 중이거나 PLAY·PAUSE가 아니면 false.
        /// </summary>
        public bool Pause(PauseReason reason)
        {
            if (State == GameState.Play)
            {
                pauseReasons.Add(reason);
                if (TryChangeState(GameState.Pause))
                {
                    return true;
                }

                pauseReasons.Remove(reason);
                return false;
            }

            if (State != GameState.Pause || !pauseReasons.Add(reason))
            {
                return false;
            }

            LogReasons();
            PauseReasonsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 이 사유의 정지를 푼다. 다른 사유가 남아 있으면 PAUSE를 유지하고, 마지막 사유였으면 PLAY로 돌아간다.
        /// 그 사유로 정지 중이 아니면 false.
        /// </summary>
        public bool Resume(PauseReason reason)
        {
            if (State != GameState.Pause || !pauseReasons.Remove(reason))
            {
                return false;
            }

            if (pauseReasons.Count == 0)
            {
                // 계속하기(PAUSE → PLAY)는 새 런이 아니므로 RunResetRequested가 오지 않는다.
                if (!TryChangeState(GameState.Play))
                {
                    pauseReasons.Add(reason);
                    return false;
                }

                // 사유는 이미 비웠으므로 TryChangeState 안에서는 사유 변경으로 보지 않는다.
                // 상태·timeScale이 바뀐 뒤 마지막 해제를 여기서 한 번 알린다.
                PauseReasonsChanged?.Invoke();
                return true;
            }

            LogReasons();
            PauseReasonsChanged?.Invoke();
            return true;
        }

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

            // 정지 사유가 남은 PAUSE에서 바로 PLAY로 가면 "모든 사유가 풀려야 PLAY" 규칙을 우회한다.
            // 계속하기는 Resume(reason)으로 사유를 하나씩 풀어야 한다. 타이틀(PAUSE → START)은 그대로 허용한다.
            if (State == GameState.Pause && next == GameState.Play && pauseReasons.Count > 0)
            {
                if (logTransitions)
                {
                    Debug.LogWarning($"[GameFlow] 정지 사유가 남아 있어 PLAY로 바꾸지 않습니다: {string.Join(", ", pauseReasons)}. Resume(reason)으로 해제하세요.");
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

            // PAUSE를 벗어나면 남은 사유를 모두 지워 다음 PLAY·PAUSE에 이전 사유가 남지 않게 한다.
            // 사유 없이 TryChangeState(Pause)를 직접 부르면 메뉴 사유로 본다(ESC로 다시 풀 수 있게).
            var reasonsChanged = false;
            if (next == GameState.Pause)
            {
                reasonsChanged = pauseReasons.Count == 0 && pauseReasons.Add(PauseReason.Menu);
            }
            else if (pauseReasons.Count > 0)
            {
                pauseReasons.Clear();
                reasonsChanged = true;
            }

            State = next;
            ApplyTimeScale();

            if (logTransitions)
            {
                Debug.Log($"[GameFlow] {previous} → {next}");
                LogReasons();
            }

            StateChanged?.Invoke(previous, next);
            if (reasonsChanged || next == GameState.Pause)
            {
                PauseReasonsChanged?.Invoke();
            }

            return true;
        }

        private void LogReasons()
        {
            if (logTransitions && State == GameState.Pause)
            {
                Debug.Log($"[GameFlow] 정지 사유: {string.Join(", ", pauseReasons)}");
            }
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
