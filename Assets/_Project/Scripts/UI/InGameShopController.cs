using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 인게임 상점 정지 관리(#413). #488 하단 빠른 구매 또는 HUD 상점 버튼으로 열고 닫기·ESC로 닫는다.
    /// 열린 동안 PauseReason.Shop으로 게임을 정지하고, 닫을 때 자기가 건 정지만 푼다(ESC 메뉴·선택창 정지는 남긴다).
    /// BGM은 Menu 사유에서만 멈추므로(BgmDirector) 상점 중에도 계속되고, 게임 효과음은 PAUSE 규칙대로 멈춘다.
    /// 상품 목록·구매 표시는 QuickBuyShopView가 #414 데이터를 읽어 처리한다. 이 컴포넌트는 화면과 정지만 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InGameShopController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private UIPanel panel;
        [Tooltip("HUD 코인 표시 옆 상점 버튼. 마우스 클릭이나 상점 키로 연다.")]
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;

        [Tooltip("상점 키(기본 P, 설정에서 변경)의 입력. 누를 때마다 열고 닫는다(#619·#633).")]
        [SerializeField] private ShopKeyInput shopKey;

        [Header("열기 금지 연출 (비워 두면 그 검사를 건너뜀)")]
        [SerializeField] private BossArrivalSequence bossArrival;
        [SerializeField] private PossessionEffect possessionEffect;

        [Tooltip("ESC로 상점을 닫을지. 01 §13 'ESC는 이전 화면' 해석에 따른 임시값(문서 미정).")]
        [SerializeField] private bool closeWithEscape = true;

        private bool pausedByShop;

        public bool IsOpen => panel != null && panel.IsVisible;
        public Button OpenButton => openButton;

        /// <summary>지금 상점을 열 수 있는지. 상점 버튼의 눌림 가능 여부도 이 값을 따른다.</summary>
        public bool CanOpenNow => gameFlow != null && InGameShopRules.CanOpen(gameFlow.State, gameFlow.IsHitStopActive,
            bossArrival != null && bossArrival.IsCinematic, possessionEffect != null && possessionEffect.IsPlaying);

        private void OnEnable()
        {
            if (openButton != null) openButton.onClick.AddListener(OnOpenClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (shopKey != null) shopKey.Pressed += OnShopKey;
            if (gameFlow != null)
            {
                gameFlow.StateChanged += OnStateChanged;
                gameFlow.RunResetRequested += Hide;
            }

            Hide();
            RefreshButton();
        }

        private void OnDisable()
        {
            Close();
            if (openButton != null) openButton.onClick.RemoveListener(OnOpenClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (shopKey != null) shopKey.Pressed -= OnShopKey;
            if (gameFlow != null)
            {
                gameFlow.StateChanged -= OnStateChanged;
                gameFlow.RunResetRequested -= Hide;
            }
        }

        private void Update() => RefreshButton();

        // GameFlow의 ESC 처리(Update)가 끝난 뒤에 본다. ESC 한 번에는 맨 위 화면 하나만 닫는다(#439 리뷰):
        // GameFlow가 이 프레임의 ESC로 Pause 메뉴를 열거나 닫았으면 상점은 그대로 둔다.
        // 상점을 먼저 닫아 PLAY가 된 뒤 같은 ESC로 메뉴가 열리는 일도 없다(GameFlow가 먼저 처리하므로).
        private void LateUpdate()
        {
            if (!closeWithEscape || !IsOpen || gameFlow == null || gameFlow.IsPausedFor(PauseReason.Menu)) return;
            if (gameFlow.EscapeHandledFrame == Time.frameCount) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        /// <summary>상점을 연다. 열 수 없는 상태이거나 정지를 걸지 못하면 false.</summary>
        public bool Open()
        {
            if (panel == null || IsOpen || !CanOpenNow) return false;
            if (!gameFlow.Pause(PauseReason.Shop)) return false;

            pausedByShop = true;
            panel.SetVisible(true);
            Select(closeButton != null ? closeButton.gameObject : null);
            RefreshButton();
            return true;
        }

        /// <summary>상점을 닫고 자기가 건 정지만 푼다. 다른 정지 사유가 남아 있으면 PAUSE를 유지한다.</summary>
        public void Close()
        {
            if (!IsOpen && !pausedByShop) return;
            var resume = pausedByShop;
            Hide();
            if (resume && gameFlow != null && gameFlow.IsPausedFor(PauseReason.Shop)) gameFlow.Resume(PauseReason.Shop);
            RefreshButton();
        }

        private void OnOpenClicked()
        {
            var view=GetComponent<QuickBuyShopView>();
            if(view!=null) view.Open(); else Open();
        }

        // 버튼과 같은 경로로 열어 선택·자동 닫힘 규칙을 맞춘다. ESC 메뉴가 위에 있으면 아래 상점은 그대로 둔다(ESC와 같은 규칙).
        private void OnShopKey()
        {
            if (gameFlow != null && gameFlow.IsPausedFor(PauseReason.Menu)) return;
            if (IsOpen) Close();
            else OnOpenClicked();
        }

        // PLAY·PAUSE를 벗어나면(결과·타이틀) GameFlow가 정지 사유를 모두 지우므로 화면만 닫는다.
        private void OnStateChanged(GameState before, GameState after)
        {
            if (after != GameState.Play && after != GameState.Pause) Hide();
        }

        private void Hide()
        {
            pausedByShop = false;
            if (panel != null && panel.IsVisible)
            {
                panel.SetVisible(false);
                if (closeButton != null && EventSystem.current != null
                    && EventSystem.current.currentSelectedGameObject == closeButton.gameObject)
                    Select(null);
            }
        }

        private void RefreshButton()
        {
            if (openButton == null) return;
            var interactable = !IsOpen && CanOpenNow;
            if (openButton.interactable != interactable) openButton.interactable = interactable;
        }

        private static void Select(GameObject target)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target);
        }
    }
}
