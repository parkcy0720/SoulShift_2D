using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.EventSystems;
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

        [Header("START Buttons")]
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button openShopButton;
        [SerializeField] private Button quitButton;

        [Header("SHOP Buttons")]
        [SerializeField] private Button shopBackButton;

        [Header("PAUSE Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseSettingsButton;
        [SerializeField] private Button pauseTitleButton;

        [Tooltip("설정 항목이 미정(TBD-12)이라 기본은 꺼 둔다. 확정되면 켜고 설정 화면 연결을 추가한다.")]
        [SerializeField] private bool settingsEnabled;

        private bool subscribed;
        private bool hasPause;

        private void OnEnable()
        {
            if (!HasRequiredReferences())
            {
                return;
            }

            // PAUSE 참조가 일부만 빠졌을 때 START·SHOP까지 막지 않도록 PAUSE는 따로 판단한다.
            hasPause = HasPauseReferences();

            startGameButton.onClick.AddListener(OnStartGameClicked);
            openShopButton.onClick.AddListener(OnOpenShopClicked);
            quitButton.onClick.AddListener(OnQuitClicked);
            shopBackButton.onClick.AddListener(OnShopBackClicked);

            if (hasPause)
            {
                resumeButton.onClick.AddListener(OnResumeClicked);
                pauseTitleButton.onClick.AddListener(OnPauseTitleClicked);

                // 설정 버튼의 사용 여부는 여기 한 곳에서만 정한다(Prefab에는 기본값으로 둔다).
                pauseSettingsButton.interactable = settingsEnabled;
            }

            gameFlow.StateChanged += OnStateChanged;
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

        // PAUSE 연결. 모두 비어 있으면 PAUSE 화면을 쓰지 않는 Scene으로 보고, 일부만 비면 경고 후 PAUSE만 끈다.
        private bool HasPauseReferences()
        {
            var missing = new List<string>();
            Check(pausePanel, nameof(pausePanel), missing);
            Check(resumeButton, nameof(resumeButton), missing);
            Check(pauseSettingsButton, nameof(pauseSettingsButton), missing);
            Check(pauseTitleButton, nameof(pauseTitleButton), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            if (missing.Count < 4)
            {
                Debug.LogWarning($"[GameScreenController] PAUSE 참조가 일부 없어 PAUSE 화면을 끕니다: {string.Join(", ", missing)}", this);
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

            if (hasPause)
            {
                resumeButton.onClick.RemoveListener(OnResumeClicked);
                pauseTitleButton.onClick.RemoveListener(OnPauseTitleClicked);
            }

            gameFlow.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState previous, GameState next) => Refresh(next);

        // 상태에 맞는 패널 하나만 보인다. GAME_OVER·CLEAR 패널은 이후 이슈에서 추가한다.
        private void Refresh(GameState state)
        {
            startPanel.SetVisible(state == GameState.Start);
            shopPanel.SetVisible(state == GameState.Shop);

            if (!hasPause)
            {
                // PAUSE 참조가 일부만 빠진 경우 남아 있는 패널이 START·SHOP 버튼을 덮지 않게 숨긴다.
                if (pausePanel != null)
                {
                    pausePanel.SetVisible(false);
                }

                return;
            }

            var paused = state == GameState.Pause;
            pausePanel.SetVisible(paused);

            // 키보드·게임패드로도 바로 고를 수 있게 RESUME에 선택을 둔다.
            if (paused && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
            }
        }

        private void OnStartGameClicked() => gameFlow.StartGame();
        private void OnOpenShopClicked() => gameFlow.OpenShop();
        private void OnShopBackClicked() => gameFlow.BackToStart();
        private void OnResumeClicked() => gameFlow.Resume();

        // 런 초기화는 다음 START에서 GameFlow.RunResetRequested로 요청한다(TC-20).
        private void OnPauseTitleClicked() => gameFlow.BackToStart();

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
