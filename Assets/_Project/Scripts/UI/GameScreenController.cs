using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;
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

        private bool subscribed;

        private void OnEnable()
        {
            if (!HasAllReferences())
            {
                return;
            }

            startGameButton.onClick.AddListener(OnStartGameClicked);
            openShopButton.onClick.AddListener(OnOpenShopClicked);
            quitButton.onClick.AddListener(OnQuitClicked);
            shopBackButton.onClick.AddListener(OnShopBackClicked);
            resumeButton.onClick.AddListener(OnResumeClicked);
            pauseTitleButton.onClick.AddListener(OnPauseTitleClicked);

            // 설정 항목이 미정(TBD-12)이라 버튼 자리만 두고 누를 수 없게 한다. 확정되면 여기서 연결한다.
            pauseSettingsButton.interactable = false;

            gameFlow.StateChanged += OnStateChanged;
            subscribed = true;
            Refresh(gameFlow.State);
        }

        // Inspector 연결이 빠졌을 때 어떤 항목이 비었는지 알려준다.
        private bool HasAllReferences()
        {
            var missing = new List<string>();
            Check(gameFlow, nameof(gameFlow), missing);
            Check(startPanel, nameof(startPanel), missing);
            Check(shopPanel, nameof(shopPanel), missing);
            Check(pausePanel, nameof(pausePanel), missing);
            Check(startGameButton, nameof(startGameButton), missing);
            Check(openShopButton, nameof(openShopButton), missing);
            Check(quitButton, nameof(quitButton), missing);
            Check(shopBackButton, nameof(shopBackButton), missing);
            Check(resumeButton, nameof(resumeButton), missing);
            Check(pauseSettingsButton, nameof(pauseSettingsButton), missing);
            Check(pauseTitleButton, nameof(pauseTitleButton), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError($"[GameScreenController] Inspector 참조가 없습니다: {string.Join(", ", missing)}", this);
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
            resumeButton.onClick.RemoveListener(OnResumeClicked);
            pauseTitleButton.onClick.RemoveListener(OnPauseTitleClicked);

            gameFlow.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState previous, GameState next) => Refresh(next);

        // 상태에 맞는 패널 하나만 보인다. GAME_OVER·CLEAR 패널은 이후 이슈에서 추가한다.
        private void Refresh(GameState state)
        {
            startPanel.SetVisible(state == GameState.Start);
            shopPanel.SetVisible(state == GameState.Shop);
            pausePanel.SetVisible(state == GameState.Pause);
        }

        private void OnStartGameClicked() => gameFlow.StartGame();
        private void OnOpenShopClicked() => gameFlow.OpenShop();
        private void OnShopBackClicked() => gameFlow.BackToStart();
        private void OnResumeClicked() => gameFlow.Resume();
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
