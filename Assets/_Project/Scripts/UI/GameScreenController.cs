using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// GameFlow 상태에 맞는 패널만 보여주고, 버튼 입력을 GameFlow 명령으로 전달한다.
    /// 게임 데이터는 직접 바꾸지 않는다.
    /// </summary>
    public class GameScreenController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Header("Panels")]
        [SerializeField] private UIPanel startPanel;
        [SerializeField] private UIPanel shopPanel;
        [Tooltip("비워 두면 PAUSE 화면 없이 START·SHOP만 동작한다.")]
        [SerializeField] private UIPanel pausePanel;
        [Tooltip("비워 두면 GAME_OVER 화면 없이 동작한다.")]
        [SerializeField] private UIPanel gameOverPanel;
        [Tooltip("비워 두면 CLEAR 화면 없이 동작한다.")]
        [SerializeField] private UIPanel clearPanel;
        [Tooltip("BGM 크레딧(CC BY 4.0, #322). 비워 두면 크레딧 화면 없이 동작한다. START 안의 화면이라 GameFlow 상태는 바뀌지 않는다.")]
        [SerializeField] private UIPanel creditsPanel;

        [Header("START Buttons")]
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button openShopButton;
        [SerializeField] private Button quitButton;
        [Tooltip("크레딧 화면을 여는 버튼. creditsPanel·creditsBackButton과 함께 있어야 켜진다.")]
        [SerializeField] private Button openCreditsButton;

        [Header("SHOP Buttons")]
        [SerializeField] private Button shopBackButton;

        [Header("CREDITS Buttons")]
        [SerializeField] private Button creditsBackButton;

        [Header("PAUSE Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseSettingsButton;
        [SerializeField] private Button pauseTitleButton;

        [Tooltip("설정 항목이 미정(TBD-12)이라 기본은 꺼 둔다. 확정되면 켜고 설정 화면 연결을 추가한다.")]
        [SerializeField] private bool settingsEnabled;

        [Header("GAME_OVER Buttons")]
        [SerializeField] private Button gameOverRestartButton;
        [SerializeField] private Button gameOverTitleButton;

        [Header("CLEAR Buttons")]
        [SerializeField] private Button clearTitleButton;

        private bool subscribed;
        private bool hasPause;
        private bool hasGameOver;
        private bool hasClear;
        private bool hasCredits;
        // 크레딧은 START 안에서만 열린다. GameFlow 상태를 늘리지 않고 컨트롤러가 화면 표시만 정한다.
        private bool creditsOpen;

        private void OnEnable()
        {
            if (!HasRequiredReferences())
            {
                return;
            }

            // 선택 화면은 참조가 일부만 빠져도 START·SHOP까지 막지 않도록 화면별로 따로 판단한다.
            hasPause = HasOptionalReferences("PAUSE",
                (pausePanel, nameof(pausePanel)),
                (resumeButton, nameof(resumeButton)),
                (pauseSettingsButton, nameof(pauseSettingsButton)),
                (pauseTitleButton, nameof(pauseTitleButton)));
            hasGameOver = HasOptionalReferences("GAME_OVER",
                (gameOverPanel, nameof(gameOverPanel)),
                (gameOverRestartButton, nameof(gameOverRestartButton)),
                (gameOverTitleButton, nameof(gameOverTitleButton)));
            hasClear = HasOptionalReferences("CLEAR",
                (clearPanel, nameof(clearPanel)),
                (clearTitleButton, nameof(clearTitleButton)));

            hasCredits = HasOptionalReferences("CREDITS",
                (creditsPanel, nameof(creditsPanel)),
                (openCreditsButton, nameof(openCreditsButton)),
                (creditsBackButton, nameof(creditsBackButton)));

            startGameButton.onClick.AddListener(OnStartGameClicked);
            openShopButton.onClick.AddListener(OnOpenShopClicked);
            quitButton.onClick.AddListener(OnQuitClicked);
            shopBackButton.onClick.AddListener(OnShopBackClicked);

            if (hasCredits)
            {
                openCreditsButton.onClick.AddListener(OnOpenCreditsClicked);
                creditsBackButton.onClick.AddListener(OnCreditsBackClicked);
            }

            if (hasPause)
            {
                resumeButton.onClick.AddListener(OnResumeClicked);
                pauseTitleButton.onClick.AddListener(OnPauseTitleClicked);

                // 설정 버튼의 사용 여부는 여기 한 곳에서만 정한다(Prefab에는 기본값으로 둔다).
                pauseSettingsButton.interactable = settingsEnabled;
            }

            if (hasGameOver)
            {
                gameOverRestartButton.onClick.AddListener(OnRestartClicked);
                gameOverTitleButton.onClick.AddListener(OnResultTitleClicked);
            }

            if (hasClear)
            {
                clearTitleButton.onClick.AddListener(OnResultTitleClicked);
            }

            gameFlow.StateChanged += OnStateChanged;
            gameFlow.PauseReasonsChanged += OnPauseReasonsChanged;
            subscribed = true;
            Refresh(gameFlow.State);
        }

        // START·SHOP에 꼭 필요한 연결. 빠지면 어떤 항목이 비었는지 알려주고 동작하지 않는다.
        private bool HasRequiredReferences()
        {
            var missing = new List<string>();
            Check(gameFlow, nameof(gameFlow), missing);
            Check(startPanel, nameof(startPanel), missing);
            Check(shopPanel, nameof(shopPanel), missing);
            Check(startGameButton, nameof(startGameButton), missing);
            Check(openShopButton, nameof(openShopButton), missing);
            Check(quitButton, nameof(quitButton), missing);
            Check(shopBackButton, nameof(shopBackButton), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError($"[GameScreenController] Inspector 참조가 없습니다: {string.Join(", ", missing)}", this);
            return false;
        }

        // 선택 화면 연결. 모두 비어 있으면 그 화면을 쓰지 않는 Scene으로 보고, 일부만 비면 경고 후 그 화면만 끈다.
        private bool HasOptionalReferences(string screen, params (Object reference, string fieldName)[] references)
        {
            var missing = new List<string>();
            foreach (var (reference, fieldName) in references)
            {
                Check(reference, fieldName, missing);
            }

            if (missing.Count == 0)
            {
                return true;
            }

            if (missing.Count < references.Length)
            {
                Debug.LogWarning($"[GameScreenController] {screen} 참조가 일부 없어 {screen} 화면을 끕니다: {string.Join(", ", missing)}", this);
            }

            return false;
        }

        private static void Check(Object reference, string fieldName, List<string> missing)
        {
            if (reference == null)
            {
                missing.Add(fieldName);
            }
        }

        private void OnDisable()
        {
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            startGameButton.onClick.RemoveListener(OnStartGameClicked);
            openShopButton.onClick.RemoveListener(OnOpenShopClicked);
            quitButton.onClick.RemoveListener(OnQuitClicked);
            shopBackButton.onClick.RemoveListener(OnShopBackClicked);

            if (hasCredits)
            {
                openCreditsButton.onClick.RemoveListener(OnOpenCreditsClicked);
                creditsBackButton.onClick.RemoveListener(OnCreditsBackClicked);
            }

            creditsOpen = false;

            if (hasPause)
            {
                resumeButton.onClick.RemoveListener(OnResumeClicked);
                pauseTitleButton.onClick.RemoveListener(OnPauseTitleClicked);
            }

            if (hasGameOver)
            {
                gameOverRestartButton.onClick.RemoveListener(OnRestartClicked);
                gameOverTitleButton.onClick.RemoveListener(OnResultTitleClicked);
            }

            if (hasClear)
            {
                clearTitleButton.onClick.RemoveListener(OnResultTitleClicked);
            }

            gameFlow.StateChanged -= OnStateChanged;
            gameFlow.PauseReasonsChanged -= OnPauseReasonsChanged;
        }

        // 크레딧이 열린 동안 ESC는 "이전 화면"이라 START로 돌아간다(01 §13). GameFlow는 START의 ESC를 쓰지 않는다.
        private void Update()
        {
            if (!creditsOpen)
            {
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseCredits();
            }
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            // START를 벗어나면 크레딧은 닫는다. 다시 타이틀로 오면 처음 화면부터 보인다.
            if (next != GameState.Start)
            {
                creditsOpen = false;
            }

            Refresh(next);
        }

        // PAUSE가 유지된 채 사유만 바뀌면(선택 화면 위로 메뉴 열기 등) StateChanged가 오지 않는다.
        private void OnPauseReasonsChanged() => Refresh(gameFlow.State);

        // 상태에 맞는 패널 하나만 보인다.
        private void Refresh(GameState state)
        {
            var showCredits = hasCredits && creditsOpen && state == GameState.Start;
            startPanel.SetVisible(state == GameState.Start && !showCredits);
            shopPanel.SetVisible(state == GameState.Shop);
            if (hasCredits)
            {
                creditsPanel.SetVisible(showCredits);
            }

            // 키보드·게임패드로도 바로 고를 수 있게 열린 선택 화면의 첫 버튼에 선택을 둔다.
            // 상태는 하나뿐이라 많아야 한 화면만 버튼을 돌려준다.
            // PAUSE 메뉴는 ESC 메뉴 사유일 때만 보인다. 능력 선택 때문에 멈춘 동안에는 선택 화면이 대신 보인다.
            // START·SHOP도 첫 버튼을 선택해 두어야 메뉴 커서가 보이고 키보드로 바로 고를 수 있다.
            var menuPaused = state == GameState.Pause && gameFlow.IsPausedFor(PauseReason.Menu);
            var selected = showCredits ? creditsBackButton.gameObject
                : state == GameState.Start ? startGameButton.gameObject
                : state == GameState.Shop ? shopBackButton.gameObject
                : null;
            selected = ShowOptional(pausePanel, hasPause, menuPaused, resumeButton) ?? selected;
            selected = ShowOptional(gameOverPanel, hasGameOver, state == GameState.GameOver, gameOverRestartButton) ?? selected;
            selected = ShowOptional(clearPanel, hasClear, state == GameState.Clear, clearTitleButton) ?? selected;

            // 숨긴 패널의 버튼에 선택이 남아 다음 화면의 키보드 조작을 막지 않게 한다.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(selected);
            }
        }

        /// <summary>
        /// 선택 화면 하나를 보이거나 숨기고, 보일 때 선택할 버튼을 돌려준다.
        /// 참조가 일부만 빠진 화면은 남은 패널이 START·SHOP 버튼을 덮지 않게 항상 숨긴다.
        /// </summary>
        private static GameObject ShowOptional(UIPanel panel, bool enabled, bool visible, Button firstButton)
        {
            if (panel == null)
            {
                return null;
            }

            var show = enabled && visible;
            panel.SetVisible(show);
            return show ? firstButton.gameObject : null;
        }

        private void OnStartGameClicked() => gameFlow.StartGame();
        private void OnOpenShopClicked() => gameFlow.OpenShop();
        private void OnShopBackClicked() => gameFlow.BackToStart();

        private void OnOpenCreditsClicked()
        {
            if (gameFlow.State != GameState.Start)
            {
                return;
            }

            creditsOpen = true;
            Refresh(gameFlow.State);
        }

        private void OnCreditsBackClicked() => CloseCredits();

        private void CloseCredits()
        {
            creditsOpen = false;
            Refresh(gameFlow.State);
            // 닫은 뒤에는 CREDITS 버튼에 커서를 둬서 열기 전 위치로 돌아온 느낌을 준다.
            if (hasCredits && gameFlow.State == GameState.Start && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(openCreditsButton.gameObject);
            }
        }
        private void OnResumeClicked() => gameFlow.Resume();

        // 런 초기화는 다음 START에서 GameFlow.RunResetRequested로 요청한다(TC-20).
        private void OnPauseTitleClicked() => gameFlow.BackToStart();

        // GAME_OVER → PLAY는 새 런이라 GameFlow가 RunResetRequested를 먼저 보낸다(TC-20).
        private void OnRestartClicked() => gameFlow.StartGame();

        // CLEAR에는 재시작이 없다(전이표: CLEAR → START만 허용).
        private void OnResultTitleClicked() => gameFlow.BackToStart();

        private void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
