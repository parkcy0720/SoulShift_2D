using System;
using SoulShift.Bosses;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>선택창에서 고른 결과를 받는 쪽(B·C)이 돌려주는 값.</summary>
    public enum ChestChoiceOutcome
    {
        /// <summary>받았다. 선택창을 닫고 진행한다.</summary>
        Granted,

        /// <summary>새 종류를 받을 슬롯이 없다. 선택창은 그대로 두고 안내한다(같은 종류를 가진 카드로는 받을 수 있다).</summary>
        SlotsFull,

        /// <summary>그 종류를 더 가질 수 없다(종류당 최대 5개). 선택창은 그대로 두고 안내한다.</summary>
        KindFull,
    }

    /// <summary>선택창 카드 한 장에 보여 줄 환경 공격. 순서는 EnvironmentAttackKind(#456)와 같다.</summary>
    [Serializable]
    public struct ChestSelectionOption
    {
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;
    }

    /// <summary>
    /// 보스 상자 일회용 환경 공격 선택창(#461, 01 §18.2). 화로 불꽃·감시 광선·영혼 균열 중 하나를 고른다.
    /// 열린 동안 PauseReason.Selection으로 멈춘다. 선택 화면과 같은 사유라 HUD도 숨는다(#442).
    /// 스킬 선택창과 겹칠 수 있어 GameFlow.Hold/Release로 정지를 함께 건다. 먼저 닫힌 창이 남은 창의 정지를 풀지 않는다.
    /// 받는 판단(보유·슬롯)은 하지 않고 Open에 넘긴 콜백(B·C)의 결과만 따른다. 닫기·Esc는 '선택을 미룸'으로 알려 상자가 남게 한다.
    /// 열린 채 꺼져도 닫기와 같이 자기 정지를 놓고 미룸을 한 번 알린다(상자가 잠긴 채 남지 않게).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChestSelectionController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private UIPanel panel;
        [SerializeField] private SkillCardView[] cards = Array.Empty<SkillCardView>();
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text hintText;
        [SerializeField] private Text keyGuideText;
        [SerializeField] private Sprite cardNormal;
        [SerializeField] private Sprite cardChosen;
        [Tooltip("보스 상자 보상 화면의 코인 카드 아이콘(#754). 스킬 선택창과 같은 코인 그림을 쓴다.")]
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Color enabledLabelColor = Color.white;
        [SerializeField] private Color disabledLabelColor = new Color(0.45f, 0.5f, 0.55f, 1f);

        [Header("내용 (순서 = EnvironmentAttackKind: 화로 불꽃·감시 광선·영혼 균열)")]
        [SerializeField] private ChestSelectionOption[] options = Array.Empty<ChestSelectionOption>();

        [Header("문구 (시험값)")]
        [SerializeField] private string chooseHint = "환경 공격 하나를 고르세요. 한 번 쓸 수 있습니다.";
        [SerializeField] private string slotsFullHint = "숫자키 슬롯이 가득 찼습니다. 슬롯을 비운 뒤 상자를 다시 여세요.";
        [SerializeField] private string kindFullHint = "이 공격은 더 가질 수 없습니다(최대 5개). 다른 공격을 고르세요.";
        [SerializeField] private string keyGuide = "방향키 이동 · Enter 선택 · Esc 닫기";

        [Header("키보드 (스킬 선택창과 같은 규칙)")]
        [Tooltip("열린 뒤 이 시간(초) 동안 키보드 입력을 무시한다. 상자를 연 E 입력이 넘어오지 않게 한다. 실제 시간 기준.")]
        [SerializeField, Min(0f)] private float inputIgnoreSeconds = 0.3f;

        [Header("보스 상자 보상 화면 (#692)")]
        [Tooltip("보상 화면이 열린 뒤 이 시간(초) 동안 확인(마우스 버튼·Enter·Space)을 막는다. 전투 중 누르던 입력이 바로 확인되지 않게 한다. 실제 시간 기준.")]
        [SerializeField, Min(0f)] private float rewardInputIgnoreSeconds = 0.5f;

        private Func<int, ChestChoiceOutcome> choose;
        private Action deferred;
        private BossChestRewardSession rewardSession;
        private int chosen = -1;
        private bool pausedBySelf;
        private float keyboardReadyAt;
        private bool rewardConfirmPending;
        // 프리팹에 놓인 확인 버튼 자리. 닫기 버튼을 감추는 보상 화면에서는 두 버튼 자리의 가운데로 옮긴다(#692).
        private Vector2 confirmHome;
        private bool confirmHomeCaptured;
        // 사운드(#637, C): 메뉴와 같은 UI 소리·음량(MenuCursor 0.18 × 뱅크 배수)을 쓰며, 새 음원은 없다. 정지(Selection) 중이라 표시용으로 재생한다.
        private const float UiSoundGain = 0.18f * SoulShift.Player.SoulSfx.LegacyVolumeToBankGain;
        private static void PlayUi(string id) => SoulShift.Player.SoulSfx.Play(id, UiSoundGain, true);

        public bool IsOpen => panel != null && panel.IsVisible;

        /// <summary>지금 고른 카드 번호(0~2). 없으면 -1. 시험용.</summary>
        public int ChosenIndex => chosen;

        private void Awake()
        {
            for (var index = 0; index < cards.Length; index++)
            {
                var captured = index;
                if (cards[index]?.button != null) cards[index].button.onClick.AddListener(() => Choose(captured));
            }

            if (confirmButton != null) confirmButton.onClick.AddListener(Confirm);
            if (closeButton != null) closeButton.onClick.AddListener(CloseAndDefer);
        }

        private void OnEnable()
        {
            if (gameFlow == null) return;
            gameFlow.StateChanged += OnStateChanged;
            gameFlow.RunResetRequested += Dismiss;
            if (!IsOpen && panel != null) panel.SetVisible(false);
        }

        private void OnDisable()
        {
            if (gameFlow == null) return;
            gameFlow.StateChanged -= OnStateChanged;
            gameFlow.RunResetRequested -= Dismiss;

            // 열린 채 꺼지면 닫기와 같다: 자기 정지만 놓고 미룸을 한 번 알린다. 정지가 남거나 상자가 잠기지 않게 한다.
            if (IsOpen) Close(notifyDeferred: true);
            else Dismiss();
        }

        /// <summary>
        /// 선택창을 연다. onChoose는 고른 번호(0~2)를 받아 결과를 돌려준다. onDeferred는 닫기·Esc로 미뤘을 때 한 번 불린다.
        /// PLAY가 아니거나 이미 열려 있거나 정지를 걸지 못하면 false이고 아무 콜백도 부르지 않는다.
        /// </summary>
        public bool Open(Func<int, ChestChoiceOutcome> onChoose, Action onDeferred)
        {
            if (panel == null || gameFlow == null)
            {
                // 연결 누락은 조용히 넘어가면 상자가 안 열리는 원인을 찾기 어렵다.
                Debug.LogWarning("[ChestSelection] panel 또는 gameFlow가 연결되지 않아 선택창을 열 수 없습니다.", this);
                return false;
            }

            if (onChoose == null || IsOpen || !gameFlow.IsPlaying) return false;
            if (!gameFlow.Hold(PauseReason.Selection, this)) return false;

            pausedBySelf = true;
            choose = onChoose;
            deferred = onDeferred;
            chosen = -1;
            for (var index = 0; index < cards.Length; index++) FillCard(index);
            SetText(hintText, chooseHint);
            SetText(keyGuideText, keyGuide);
            SetConfirmLabel("선택");
            SetButtonEnabled(confirmButton, false);
            SetButtonEnabled(closeButton, true);
            SetCloseButtonVisible(true);
            rewardConfirmPending = false;
            panel.SetVisible(true);
            keyboardReadyAt = Time.unscaledTime + inputIgnoreSeconds;
            Select(null);
            PlayUi("ui.confirm");
            return true;
        }

        public bool OpenReward(BossChestRewardSession session, Sprite potionIcon)
        {
            if (session == null || !Open(_ => ChestChoiceOutcome.Granted, session.Dismiss)) return false;
            rewardSession = session;
            var reward = session.Context;
            var hasOption = reward.EnvironmentAttackId >= 0 && reward.EnvironmentAttackId < options.Length;
            var attack = hasOption ? options[reward.EnvironmentAttackId] : default;
            ShowRewardCard(0, "환경 공격", hasOption ? attack.displayName : "없음", attack.description, attack.icon);
            ShowRewardCard(1, "코인", reward.Coins > 0 ? $"+{reward.Coins:N0}" : "수령 완료", "보유 코인에 추가", coinIcon);
            ShowRewardCard(2, "체력 물약", reward.HealAmount > 0 ? $"+{reward.HealAmount:N0} HP" : "수령 완료", "현재 육체를 회복", potionIcon);
            SetText(hintText, "확인을 누르면 상자 보상을 받습니다.");
            SetText(keyGuideText, "Enter · Space 확인  /  Esc 닫기");
            SetConfirmLabel("확인");
            // #692: 확인 버튼만 둔다(Esc 닫기는 남김). 열린 직후 0.5초는 마우스·키보드 확인을 모두 막고, 지나면 버튼을 켠다.
            SetCloseButtonVisible(false);
            keyboardReadyAt = Time.unscaledTime + rewardInputIgnoreSeconds;
            rewardConfirmPending = true;
            SetButtonEnabled(confirmButton, false);
            UnlockRewardConfirmIfReady();
            return true;
        }

        private void ShowRewardCard(int index, string title, string amount, string description, Sprite icon)
        {
            if (index >= cards.Length || cards[index] == null) return;
            var card = cards[index];
            if (card.button != null)
            {
                card.button.gameObject.SetActive(true);
                card.button.enabled = false;
            }
            SetText(card.nameText, title);
            SetText(card.levelText, amount);
            SetText(card.descriptionText, description);
            if (card.icon != null)
            {
                card.icon.sprite = icon;
                card.icon.enabled = icon != null;
            }
            SetCardChosen(index, false);
        }

        /// <summary>카드를 고른다(마우스·키보드). 받기는 Confirm에서 한다.</summary>
        public void Choose(int index)
        {
            if (!IsOpen || rewardSession != null || index < 0 || index >= VisibleCount) return;
            if (chosen != index) PlayUi("ui.move");
            chosen = index;
            for (var card = 0; card < cards.Length; card++) SetCardChosen(card, card == chosen);
            SetButtonEnabled(confirmButton, true);
            // 앞서 다른 카드로 받은 '가득 참' 안내는 새 카드에 맞지 않으므로 기본 안내로 되돌린다.
            SetText(hintText, chooseHint);
        }

        /// <summary>고른 카드로 받는다. 받았으면 닫고, 슬롯·보유 한도에 걸리면 안내만 바꾸고 열어 둔다.</summary>
        public void Confirm()
        {
            if (!IsOpen) return;
            if (rewardSession != null)
            {
                ConfirmReward();
                return;
            }
            if (chosen < 0 || choose == null) return;

            ChestChoiceOutcome outcome;
            try { outcome = choose(chosen); }
            catch (Exception exception)
            {
                // 받는 쪽 오류로 게임이 멈춘 채 남지 않게, 미룬 것으로 닫는다.
                Debug.LogException(exception, this);
                CloseAndDefer();
                return;
            }

            switch (outcome)
            {
                case ChestChoiceOutcome.Granted:
                    PlayUi("ui.chest_claim");
                    Close(notifyDeferred: false);
                    break;
                case ChestChoiceOutcome.SlotsFull:
                    PlayUi("ui.cancel");
                    SetText(hintText, slotsFullHint);
                    break;
                default:
                    PlayUi("ui.cancel");
                    SetText(hintText, kindFullHint);
                    break;
            }
        }

        private void ConfirmReward()
        {
            if (rewardConfirmPending || Time.unscaledTime < keyboardReadyAt
                || (confirmButton != null && !confirmButton.interactable)
                || !gameFlow.IsOnlyPausedFor(PauseReason.Selection) || !gameFlow.IsLatestHolder(PauseReason.Selection, this))
                return;

            switch (rewardSession.Confirm())
            {
                case BossChestConfirmResult.Claimed:
                    PlayUi("ui.chest_claim");
                    Close(notifyDeferred: false);
                    break;
                case BossChestConfirmResult.RewardFailed:
                    PlayUi("ui.cancel");
                    SetText(hintText, "보상을 지급하지 못했습니다. 다시 확인해 주세요.");
                    break;
                case BossChestConfirmResult.EnvironmentBlocked:
                    PlayUi("ui.cancel");
                    SetText(hintText, "코인과 회복 보상을 받았습니다. 슬롯을 비운 뒤 상자를 다시 여세요.");
                    SetButtonEnabled(confirmButton, false);
                    break;
                default:
                    Close(notifyDeferred: false);
                    break;
            }
        }

        /// <summary>닫기 버튼·Esc. 선택을 미룬 것으로 알리고 닫는다(상자는 남아 다시 열 수 있다).</summary>
        public void CloseAndDefer()
        {
            if (!IsOpen) return;
            PlayUi("ui.cancel");
            Close(notifyDeferred: true);
        }

        // Esc로 닫으면 그 자리에서 PLAY가 되므로, 모든 Update(GameFlow의 ESC 처리 포함)가 끝난 뒤에 본다.
        private void Update() => UnlockRewardConfirmIfReady();

        private void UnlockRewardConfirmIfReady()
        {
            if (!rewardConfirmPending || !IsOpen || Time.unscaledTime < keyboardReadyAt) return;
            rewardConfirmPending = false;
            SetButtonEnabled(confirmButton, true);
        }

        private void LateUpdate()
        {
            if (!IsOpen || gameFlow == null || gameFlow.IsPausedFor(PauseReason.Menu)) return;
            // 스킬 선택창이 나중에 위에 열렸으면 키는 그 창이 쓴다(Enter·Esc 한 번이 두 창에 함께 작용하지 않게).
            if (!gameFlow.IsLatestHolder(PauseReason.Selection, this)) return;
            var keyboard = Keyboard.current;
            if (keyboard == null || Time.unscaledTime < keyboardReadyAt) return;
            // 위 창이 이번 키로 닫히며 이 창이 맨 위가 됐으면 그 키는 이미 쓰였다. 키 한 번에 창 하나만(#463 리뷰).
            if (SkillSelectionRules.AnySelectionKeyPressed(keyboard) && !gameFlow.TryClaimSelectionInput()) return;

            // 같은 Esc를 GameFlow가 이미 처리했으면(선택 중 메뉴 허용 시 메뉴 닫기) 이 창은 닫지 않는다. Esc 한 번에 화면 하나만.
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (gameFlow.EscapeHandledFrame != Time.frameCount) CloseAndDefer();
                return;
            }

            var dx = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ? -1
                : keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ? 1 : 0;
            if (dx != 0) Choose(SkillSelectionRules.MoveInRow(chosen, VisibleCount, dx));

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                Confirm();
        }

        private int VisibleCount => Mathf.Min(cards.Length, options.Length);

        private void Close(bool notifyDeferred)
        {
            var callback = notifyDeferred ? deferred : null;
            Hide();
            if (callback == null) return;
            try { callback(); }
            catch (Exception exception) { Debug.LogException(exception, this); }
        }

        // 결과·타이틀 화면으로 나가면 GameFlow가 정지 사유를 지우므로 화면만 닫는다. 새 판도 같다(상자 정리는 B가 한다).
        private void OnStateChanged(GameState before, GameState after)
        {
            if (after != GameState.Play && after != GameState.Pause) Dismiss();
        }

        private void Dismiss()
        {
            // 보통은 GameFlow가 PAUSE를 벗어나며 보유자를 이미 지웠다(그러면 Release는 아무것도 안 한다).
            // 그래도 자기 몫이 남아 있을 수 있는 경로에 대비해 놓는다.
            var release = pausedBySelf;
            rewardSession?.Dismiss();
            rewardSession = null;
            rewardConfirmPending = false;
            choose = null;
            deferred = null;
            pausedBySelf = false;
            if (release && gameFlow != null) gameFlow.Release(PauseReason.Selection, this);
            if (panel != null && panel.IsVisible) panel.SetVisible(false);
        }

        private void Hide()
        {
            var resume = pausedBySelf;
            rewardSession = null;
            rewardConfirmPending = false;
            choose = null;
            deferred = null;
            pausedBySelf = false;
            chosen = -1;
            if (panel != null) panel.SetVisible(false);
            Select(null);
            if (resume && gameFlow != null) gameFlow.Release(PauseReason.Selection, this);
        }

        private void FillCard(int index)
        {
            var card = cards[index];
            if (card == null) return;
            var visible = index < options.Length;
            if (card.button != null)
            {
                card.button.enabled = true;
                card.button.gameObject.SetActive(visible);
            }
            if (!visible) return;

            var option = options[index];
            if (card.icon != null)
            {
                card.icon.sprite = option.icon;
                card.icon.enabled = option.icon != null;
            }

            SetText(card.nameText, option.displayName);
            SetText(card.levelText, "1회 사용");
            SetText(card.descriptionText, option.description);
            if (card.newBadge != null) card.newBadge.SetActive(false);
            foreach (var pip in card.levelPips) if (pip != null) pip.gameObject.SetActive(false);
            SetCardChosen(index, false);
        }

        private void SetCardChosen(int index, bool isChosen)
        {
            var card = index >= 0 && index < cards.Length ? cards[index] : null;
            if (card?.frame == null) return;
            var sprite = isChosen ? cardChosen : cardNormal;
            if (sprite != null) card.frame.sprite = sprite;
        }

        private void SetCloseButtonVisible(bool visible)
        {
            if (closeButton != null) closeButton.gameObject.SetActive(visible);
            if (confirmButton == null) return;
            var confirmRect = (RectTransform)confirmButton.transform;
            if (!confirmHomeCaptured)
            {
                confirmHome = confirmRect.anchoredPosition;
                confirmHomeCaptured = true;
            }

            // 확인 버튼만 남으면 [확인][닫기] 한 쌍이 차지하던 자리의 가운데에 둔다.
            var position = confirmHome;
            if (!visible && closeButton != null)
                position.x = (confirmHome.x + ((RectTransform)closeButton.transform).anchoredPosition.x) * 0.5f;
            confirmRect.anchoredPosition = position;
        }

        private void SetConfirmLabel(string text)
        {
            if (confirmButton != null) SetText(confirmButton.GetComponentInChildren<Text>(true), text);
        }

        private void SetButtonEnabled(Button button, bool enabled)
        {
            if (button == null) return;
            button.interactable = enabled;
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.color = enabled ? enabledLabelColor : disabledLabelColor;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null) text.text = value;
        }

        private static void Select(GameObject target)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target);
        }
    }
}
