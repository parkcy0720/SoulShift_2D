using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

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

        // Hold로 같은 사유를 함께 건 화면들(예: 상자 선택창·스킬 선택창이 모두 Selection). 마지막 화면이 Release할 때만 사유를 푼다.
        // 건 순서를 지켜 마지막 보유자(가장 나중에 열린 화면)를 알 수 있게 List로 둔다.
        private readonly Dictionary<PauseReason, List<object>> pauseHolders = new Dictionary<PauseReason, List<object>>();

        // Hold 전에 Pause(reason)로 이미 걸려 있던 정지를 나타낸다. Release로는 풀리지 않고 Resume(reason)이나 상태 전환으로만 풀린다.
        private static readonly object ExternalHolder = new object();

        /// <summary>히트스톱 한 번의 최대 길이(초). 실수로 긴 값이 들어와도 게임이 오래 멈추지 않게 한다.</summary>
        public const float MaxHitStopSeconds = 0.5f;

        // 히트스톱이 끝나는 시각(Time.unscaledTime). 히트스톱 중이 아니면 음수다.
        private float hitStopUntil = -1f;

        /// <summary>슬로모션 한 번의 최대 길이(실제 초). 실수로 긴 값이 들어와도 게임이 오래 느려지지 않게 한다.</summary>
        public const float MaxSlowMotionSeconds = 2f;

        /// <summary>슬로모션 배율의 하한. 0에 가까우면 정지처럼 보이므로 막는다.</summary>
        public const float MinSlowMotionScale = 0.1f;
        public const float DefaultSlowMotionScale = 0.15f;

        // 슬로모션이 시작·끝나는 시각(Time.unscaledTime)과 배율. 슬로모션 중이 아니면 끝 시각이 음수다.
        private float slowStart = -1f;
        private float slowUntil = -1f;
        private float slowScale = 1f;

        [Tooltip("플레이어가 죽는 순간의 게임 속도(#625). 0.15이면 평소의 15%.")]
        [SerializeField, Range(MinSlowMotionScale, 1f)] private float defeatSlowScale = DefaultSlowMotionScale;

        [Tooltip("사망 슬로우 시간(실제 초, #625). 영혼 시간이 끝나 죽으면 이 시간 뒤 게임 오버가 된다. 마지막 0.3초에 1배속으로 돌아온다. 0이면 느려지지 않는다.")]
        [SerializeField, Range(0f, MaxSlowMotionSeconds)] private float defeatSlowSeconds = 2f;

        // 플레이어가 죽어 슬로우 뒤의 게임 오버를 기다리는 중인지. 게임 오버가 되거나 타이틀로 나가면 지운다.
        private bool defeatPending;

        /// <summary>사망 슬로우 중이라 곧 게임 오버가 되는지(#625). 이 동안 상태는 PLAY(또는 ESC 메뉴의 PAUSE)다.</summary>
        public bool IsDefeatPending => defeatPending;

        /// <summary>사망 슬로우가 시작될 때 한 번 호출된다. 사망 효과음 같은 연출을 연결하는 곳이다(#625).</summary>
        public event Action DefeatStarted;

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

        /// <summary>상태 전이 전에 스토리를 재생한다. true면 연출 종료 후 같은 전이를 다시 요청한다.</summary>
        public event Func<GameState, bool> TransitionDeferralRequested;

        public GameState State { get; private set; }
        public bool IsPlaying => State == GameState.Play;

        /// <summary>히트스톱(타격·빙의 순간의 짧은 멈춤)으로 시간이 멈춰 있는지. 상태는 PLAY 그대로다.</summary>
        public bool IsHitStopActive => hitStopUntil >= 0f;

        /// <summary>
        /// 이 컴포넌트가 ESC를 처리한(메뉴 열기·닫기·타이틀 복귀) 마지막 프레임(Time.frameCount). 처리하지 않았으면 -1.
        /// 같은 ESC 한 번으로 여러 화면이 닫히지 않게, 자기 화면을 ESC로 닫는 쪽(인게임 상점 #413)이 이 프레임이면 건너뛴다.
        /// </summary>
        public int EscapeHandledFrame { get; private set; } = -1;

        // 이 화면들이 열려 있으면 GameFlow는 ESC를 처리하지 않는다(그 화면이 ESC로 자기를 닫는다). 예: 일시정지 위의 설정 화면(#518).
        private readonly List<Func<bool>> escapeOwners = new List<Func<bool>>();

        /// <summary>
        /// isOpen이 true인 동안 GameFlow의 ESC 처리(메뉴 열기·닫기·타이틀 복귀)를 건너뛴다. 위에 겹친 화면이 ESC로 자기만 닫게 할 때 쓴다.
        /// 같은 함수를 두 번 등록해도 한 번만 남는다.
        /// </summary>
        public void AddEscapeOwner(Func<bool> isOpen)
        {
            if (isOpen != null && !escapeOwners.Contains(isOpen)) escapeOwners.Add(isOpen);
        }

        public void RemoveEscapeOwner(Func<bool> isOpen) => escapeOwners.Remove(isOpen);

        private bool IsEscapeOwnedElsewhere()
        {
            foreach (var isOpen in escapeOwners)
            {
                if (isOpen()) return true;
            }

            return false;
        }

        private uint selectionInputUpdate;
        private bool selectionInputClaimed;

        /// <summary>
        /// 선택 화면(스킬 선택·상자 선택)이 이번 입력 갱신의 키를 쓰겠다고 가져간다. 이미 다른 선택 화면이 가져갔으면 false.
        /// 맨 위 창이 Enter·Esc로 닫히며 보유자에서 빠지면 같은 프레임에 아래 창이 최신 보유자가 되는데,
        /// 이 기록으로 아래 창이 같은 키를 다시 쓰지 않게 한다(#463 리뷰). 키 한 번에 선택 화면 하나만 반응한다.
        /// 프레임 번호가 아니라 InputSystem 갱신 번호로 센다. wasPressedThisFrame이 그 갱신 기준이라 같은 기준을 써야 한다.
        /// </summary>
        public bool TryClaimSelectionInput()
        {
            var update = InputState.updateCount;
            if (selectionInputClaimed && selectionInputUpdate == update)
            {
                return false;
            }

            selectionInputUpdate = update;
            selectionInputClaimed = true;
            return true;
        }

        /// <summary>그 사유로 정지 중인지. PAUSE 메뉴 표시처럼 사유별로 다르게 보여줄 때 쓴다.</summary>
        public bool IsPausedFor(PauseReason reason) => pauseReasons.Contains(reason);

        public bool IsOnlyPausedFor(PauseReason reason) => pauseReasons.Count == 1 && IsPausedFor(reason);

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
            // 히트스톱은 실제 시간으로 잰다(멈춘 동안 게임 시간은 흐르지 않는다).
            if (hitStopUntil >= 0f && Time.unscaledTime >= hitStopUntil)
            {
                hitStopUntil = -1f;
                ApplyTimeScale();
            }

            // 슬로모션은 실제 시간으로 잰다. 끝나기 전에는 배율이 매 프레임 달라지므로(끝 구간에서 부드럽게 1로 복귀) 다시 적용한다.
            if (slowUntil >= 0f)
            {
                if (Time.unscaledTime >= slowUntil) slowUntil = -1f;
                ApplyTimeScale();
            }

            // 사망 슬로우가 끝났거나, 도중에 ESC 메뉴로 끊긴 뒤 재개했으면 게임 오버를 확정한다(#625).
            if (defeatPending && State == GameState.Play && slowUntil < 0f)
            {
                GameOver();
            }

            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame || IsEscapeOwnedElsewhere())
            {
                return;
            }

            // ESC는 "일시정지 또는 이전 화면"이다(01 §13). SHOP의 이전 화면은 START다(FR-U04와 같은 전이).
            if (State == GameState.Shop)
            {
                if (BackToStart()) EscapeHandledFrame = Time.frameCount;
                return;
            }

            // ESC는 Pause 메뉴 사유만 켜고 끈다. 선택 화면 사유는 선택 화면이 직접 푼다.
            var handled = false;
            if (State == GameState.Play)
            {
                handled = Pause(PauseReason.Menu);
            }
            else if (IsPausedFor(PauseReason.Menu))
            {
                handled = Resume(PauseReason.Menu);
            }
            else if (State == GameState.Pause && CanOpenMenuDuringSelection())
            {
                handled = Pause(PauseReason.Menu);
            }

            if (handled) EscapeHandledFrame = Time.frameCount;
        }

        /// <summary>
        /// 선택 화면이 열린 중 ESC로 Pause 메뉴를 열지 정하는 정책. 미정 사항이라 Inspector 값으로 분리했다.
        /// 끄면 ESC는 GameFlow가 아니라 선택 화면(취소 등)이 처리한다.
        /// </summary>
        /// 선택 화면 정지(PauseReason.Selection)일 때만 적용한다. 상점·개발자 창 정지에서는 ESC가 그 화면을 닫도록 메뉴를 열지 않는다(#439).
        private bool CanOpenMenuDuringSelection() => allowMenuDuringSelection && IsPausedFor(PauseReason.Selection);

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
            // 죽은 뒤에는 새 화면·연출(상점·선택창·스토리·맵 전환)을 열지 않는다(#625). 코인·보상을 쓸 수 없게 하고,
            // 정지가 슬로우를 끊어 결과 화면이 입력을 기다리는 일을 막는다. ESC 메뉴와 개발자 창은 그대로다.
            if (defeatPending && reason != PauseReason.Menu && reason != PauseReason.DeveloperTool)
            {
                return false;
            }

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
        /// holder 이름으로 이 사유의 정지를 함께 건다. 아직 그 사유로 정지 중이 아니면 Pause(reason)로 걸고,
        /// 이미 걸려 있으면 보유자만 더한다. 같은 사유를 여러 화면이 쓸 때 한 화면이 닫히며 다른 화면의 정지를 푸는 일을 막는다.
        /// 정지를 걸 수 없으면(PLAY·PAUSE가 아님 등) false.
        /// </summary>
        public bool Hold(PauseReason reason, object holder)
        {
            if (holder == null)
            {
                return false;
            }

            var alreadyPaused = IsPausedFor(reason);
            if (!alreadyPaused && !Pause(reason))
            {
                return false;
            }

            if (!pauseHolders.TryGetValue(reason, out var holders))
            {
                holders = new List<object>();
                pauseHolders[reason] = holders;
            }

            // Hold 없이 Pause(reason)로 걸린 정지에 끼어들면, 그 정지를 건 쪽 몫을 남겨 Release가 풀지 않게 한다.
            if (alreadyPaused && holders.Count == 0)
            {
                holders.Add(ExternalHolder);
            }

            if (!holders.Contains(holder))
            {
                holders.Add(holder);
            }

            return true;
        }

        /// <summary>
        /// holder가 이 사유를 가장 나중에 Hold한 보유자인지. 같은 사유의 화면이 겹쳐 열렸을 때 키 입력을 맨 위 화면 하나만 받게 할 때 쓴다.
        /// </summary>
        public bool IsLatestHolder(PauseReason reason, object holder)
        {
            return holder != null && pauseHolders.TryGetValue(reason, out var holders)
                && holders.Count > 0 && ReferenceEquals(holders[holders.Count - 1], holder);
        }

        /// <summary>
        /// Hold로 건 holder 몫의 정지를 놓는다. 다른 보유자가 남아 있으면 PAUSE를 유지하고, 마지막 보유자면 Resume(reason)한다.
        /// holder가 그 사유를 보유하지 않았으면 false.
        /// </summary>
        public bool Release(PauseReason reason, object holder)
        {
            if (holder == null || !pauseHolders.TryGetValue(reason, out var holders) || !holders.Remove(holder))
            {
                return false;
            }

            return holders.Count > 0 || Resume(reason);
        }

        /// <summary>
        /// 이 사유의 정지를 푼다. 다른 사유가 남아 있으면 PAUSE를 유지하고, 마지막 사유였으면 PLAY로 돌아간다.
        /// Hold로 함께 건 보유자도 모두 지운다. 그 사유로 정지 중이 아니면 false.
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

                // PAUSE를 벗어나며 TryChangeState가 보유자도 지웠다.
                // 사유는 이미 비웠으므로 TryChangeState 안에서는 사유 변경으로 보지 않는다.
                // 상태·timeScale이 바뀐 뒤 마지막 해제를 여기서 한 번 알린다.
                PauseReasonsChanged?.Invoke();
                return true;
            }

            pauseHolders.Remove(reason);
            LogReasons();
            PauseReasonsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// PLAY 중에 게임 시간을 seconds(실제 시간)만큼 잠깐 멈춘다. 상태는 PLAY 그대로이고 timeScale만 0이 된다.
        /// ESC·능력 선택·결과 화면 같은 상태 전환이 오면 히트스톱은 그 자리에서 끝나고 그 화면의 정지가 우선한다.
        /// 그래서 히트스톱이 다른 정지를 풀거나 덮어쓰는 일이 없다. PLAY가 아니거나 값이 0 이하면 false.
        /// 이미 히트스톱 중이면 더 늦게 끝나는 쪽을 따른다(짧은 요청이 긴 멈춤을 줄이지 않는다).
        /// </summary>
        public bool RequestHitStop(float seconds)
        {
            if (!IsPlaying || float.IsNaN(seconds) || seconds <= 0f)
            {
                return false;
            }

            var until = Time.unscaledTime + Mathf.Min(seconds, MaxHitStopSeconds);
            if (until > hitStopUntil)
            {
                hitStopUntil = until;
            }

            ApplyTimeScale();
            return true;
        }

        /// <summary>슬로모션 중인지(보스 처치 연출 등).</summary>
        public bool IsSlowMotionActive => slowUntil >= 0f;
        public enum SlowMotionCue { Generic, PlayerDeath, BossKill }

        public SlowMotionCue ActiveSlowMotionCue { get; private set; }

        /// <summary>
        /// PLAY 중에 게임 시간을 seconds(실제 시간) 동안 scale배로 느리게 한다(보스 처치 연출용). 상태는 PLAY 그대로다.
        /// 마지막 실제 0.3초에 배율이 부드럽게 1로 돌아온다. 히트스톱(0)이 우선하고, ESC·결과 화면 같은 상태 전환이 오면 그 자리에서 끝난다.
        /// 이미 슬로모션 중이면 더 늦게 끝나는 쪽을 따른다. PLAY가 아니거나 값이 잘못됐으면 false.
        /// </summary>
        public bool RequestSlowMotion(float scale, float seconds) => StartSlowMotion(scale, seconds, SlowMotionCue.Generic);

        public bool RequestBossKillSlowMotion(float scale, float seconds) => StartSlowMotion(scale, seconds, SlowMotionCue.BossKill);

        private bool StartSlowMotion(float scale, float seconds, SlowMotionCue cue)
        {
            if (!IsPlaying || float.IsNaN(scale) || float.IsNaN(seconds) || seconds <= 0f)
            {
                return false;
            }

            var until = Time.unscaledTime + Mathf.Min(seconds, MaxSlowMotionSeconds);
            if (until > slowUntil)
            {
                slowStart = Time.unscaledTime;
                slowUntil = until;
                ActiveSlowMotionCue = cue;
                slowScale = Mathf.Clamp(scale, MinSlowMotionScale, 1f);
            }

            ApplyTimeScale();
            return true;
        }

        /// <summary>
        /// 플레이어가 죽은 순간 부른다(#625). 게임 시간을 잠깐 느리게 한 뒤 게임 오버로 바꾼다.
        /// 이미 기다리는 중이면 시간을 늘리지 않고 true. PLAY가 아니면 false이므로 부르는 쪽이 재개 뒤 다시 요청한다.
        /// </summary>
        public bool RequestDefeat()
        {
            if (!IsPlaying)
            {
                return false;
            }

            if (defeatPending)
            {
                return true;
            }

            // 시간이 0이면 느리게 하지 않고 바로 끝낸다.
            if (!RequestDeathSlowMotion())
            {
                return GameOver();
            }

            defeatPending = true;
            DefeatStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// 기존 호출자 호환용 슬로우 요청. 육체→영혼 전환에서는 호출하지 않는다(2026-12-04 A 결정).
        /// PLAY가 아니거나 시간이 0이면 false.
        /// </summary>
        public bool RequestDeathSlowMotion() => StartSlowMotion(defeatSlowScale, defeatSlowSeconds, SlowMotionCue.PlayerDeath);

        // 슬로모션 배율. 마지막 실제 0.3초에 선형으로 1까지 돌아온다.
        private float SlowFactor()
        {
            if (slowUntil < 0f) return 1f;
            var length = slowUntil - slowStart;
            if (length <= 0f) return 1f;
            var recovery = Mathf.Min(0.3f, length);
            var t = Mathf.Clamp01((Time.unscaledTime - (slowUntil - recovery)) / recovery);
            return Mathf.Lerp(slowScale, 1f, t);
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

            // 먼저 죽었으면 사망 슬로우 중에 보스가 함께 죽어도 클리어하지 않는다(#625). 클리어 연출이 시작되기 전에 거른다.
            if (defeatPending && next == GameState.Clear)
            {
                return false;
            }

            if (TransitionDeferralRequested != null)
            {
                foreach (Func<GameState, bool> defer in TransitionDeferralRequested.GetInvocationList())
                    if (defer(next)) return true;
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
            else
            {
                pauseHolders.Clear();
                if (pauseReasons.Count > 0)
                {
                    pauseReasons.Clear();
                    reasonsChanged = true;
                }
            }

            // 상태가 바뀌면 진행 중이던 히트스톱·슬로모션은 끝낸다. 이후 시간은 새 상태가 정한다.
            hitStopUntil = -1f;
            slowUntil = -1f;
            if (next == GameState.GameOver || next == GameState.Start) defeatPending = false;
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
        // UI 연출은 unscaled time을 써야 한다. timeScale은 여기 한 곳에서만 정한다(히트스톱 포함).
        private void ApplyTimeScale()
        {
            Time.timeScale = State == GameState.Play && hitStopUntil < 0f ? SlowFactor() : 0f;
        }
    }
}
