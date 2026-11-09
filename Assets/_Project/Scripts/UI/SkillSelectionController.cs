using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Skills;
using SoulShift.SkillsIntegration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>후보 카드 한 장의 화면 요소. 선택 화면 최대 5장과 교체 화면의 새 스킬 카드가 같은 구조를 쓴다.</summary>
    [Serializable]
    public sealed class SkillCardView
    {
        public Button button;
        public Image frame;
        public Image icon;
        public Text nameText;
        public Text levelText;
        public Text descriptionText;
        public Image[] levelPips = Array.Empty<Image>();
        public GameObject newBadge;
    }

    /// <summary>교체 화면의 기존 스킬 칸 하나.</summary>
    [Serializable]
    public sealed class SkillSlotView
    {
        public Button button;
        public Image frame;
        public Image icon;
        public Text levelText;
    }

    [Serializable]
    public struct BodyCrest
    {
        [Tooltip("A의 BodyDefinition.Id (knight·mage·assassin·golem)")]
        public string bodyId;
        public Sprite sprite;
    }

    /// <summary>
    /// 빙의 후 스킬 선택·교체 화면(FR-S01·S03·S04·U03). C의 선택 세션 상태를 그대로 따라가며 화면만 바꾸고,
    /// 결정은 세션 명령(TrySelect·TryConfirmReplacement·TryCancelReplacement)으로 넘긴다.
    /// 명령에는 화면을 열 때 저장한 세션 ID만 쓴다. 그래야 이전 화면의 클릭이나 중복 클릭이 새 선택에 섞이지 않는다.
    /// 열려 있는 동안 PauseReason.Selection으로 정지하고, 닫을 때 자기가 건 정지만 푼다.
    /// </summary>
    public class SkillSelectionController : MonoBehaviour
    {
        private enum View { None, Choose, Coin, Replace }

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerSkillSelectionBinding selection;

        [Tooltip("비우면 selection과 같은 오브젝트에서 찾는다.")]
        [SerializeField] private SkillInventory inventory;

        [Tooltip("후보 0개일 때 코인 지급(FR-S10). 비우면 selection과 같은 오브젝트에서 찾는다.")]
        [SerializeField] private CoinWallet wallet;

        [Header("화면")]
        [SerializeField] private UIPanel panel;
        [SerializeField] private Text titleText;
        [SerializeField] private Image crestImage;
        [SerializeField] private BodyCrest[] bodyCrests = Array.Empty<BodyCrest>();

        [Header("선택 화면")]
        [SerializeField] private GameObject chooseGroup;
        [SerializeField] private SkillCardView[] cards = Array.Empty<SkillCardView>();
        [SerializeField] private Button chooseConfirmButton;
        [SerializeField] private Text chooseHintText;

        [Header("교체 화면")]
        [SerializeField] private GameObject replaceGroup;
        [SerializeField] private SkillCardView newSkillCard;
        [SerializeField] private SkillSlotView[] slots = Array.Empty<SkillSlotView>();
        [SerializeField] private Text replaceInfoText;
        [SerializeField] private Button replaceConfirmButton;
        [SerializeField] private Button replaceCancelButton;

        [Header("상태 이미지")]
        [SerializeField] private Sprite cardNormal;
        [SerializeField] private Sprite cardChosen;
        [SerializeField] private Sprite slotNormal;
        [SerializeField] private Sprite slotReplace;
        [SerializeField] private Sprite pipFilled;
        [SerializeField] private Sprite pipEmpty;
        [SerializeField] private Sprite coinIcon;

        [Header("규칙 값")]
        [Tooltip("만렙 제외 후 최대 5종을 카탈로그 순서대로 모두 표시한다.")]
        [SerializeField, Min(1)] private int maxCandidates = 5;

        [SerializeField] private Color enabledLabelColor = Color.white;
        [SerializeField] private Color disabledLabelColor = new Color(0.45f, 0.5f, 0.55f, 1f);

        private SkillSelectionSession session;
        private readonly List<SkillOffer> offers = new List<SkillOffer>();
        private View view = View.None;
        private long openedSessionId = -1;
        private long dismissedSessionId = -1;
        private long warnedSessionId = -1;
        private int chosenCard = -1;
        private int chosenSlot = -1;
        private bool pausedBySelection;
        private bool started;

        /// <summary>지금 열린 화면이 있는지(확인·테스트용).</summary>
        public bool IsOpen => view != View.None;

        // 세션은 C 연결 컴포넌트의 Awake에서 만들어지므로 Start에서 구독한다(README "D: Start 이후 Session.Changed 구독").
        // 화면을 숨겨도 선택은 이어져야 해서 OnDisable이 아니라 OnDestroy에서 해제한다.
        private void Start()
        {
            if (!HasRequiredReferences())
            {
                return;
            }

            if (inventory == null) inventory = selection.GetComponent<SkillInventory>();
            if (wallet == null) wallet = selection.GetComponent<CoinWallet>();

            session = selection.Session;
            if (session == null)
            {
                Debug.LogError("[SkillSelection] 선택 세션이 없습니다. PlayerSkillSelectionBinding이 켜져 있는지 확인하세요.", this);
                return;
            }

            BindButtons();
            session.Changed += Refresh;
            gameFlow.StateChanged += OnStateChanged;
            started = true;
            Close();
            Refresh();
        }

        private void OnDestroy()
        {
            if (!started)
            {
                return;
            }

            started = false;
            session.Changed -= Refresh;
            gameFlow.StateChanged -= OnStateChanged;
        }

        private bool HasRequiredReferences()
        {
            var missing = new List<string>();
            if (gameFlow == null) missing.Add(nameof(gameFlow));
            if (selection == null) missing.Add(nameof(selection));
            if (panel == null) missing.Add(nameof(panel));
            if (chooseGroup == null) missing.Add(nameof(chooseGroup));
            if (replaceGroup == null) missing.Add(nameof(replaceGroup));
            if (chooseConfirmButton == null) missing.Add(nameof(chooseConfirmButton));
            if (replaceConfirmButton == null) missing.Add(nameof(replaceConfirmButton));
            if (replaceCancelButton == null) missing.Add(nameof(replaceCancelButton));
            if (cards == null || cards.Length == 0) missing.Add(nameof(cards));
            if (newSkillCard == null) missing.Add(nameof(newSkillCard));
            if (slots == null || slots.Length != SkillInventory.Capacity) missing.Add($"{nameof(slots)}({SkillInventory.Capacity}칸)");

            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError($"[SkillSelection] Inspector 참조가 없습니다: {string.Join(", ", missing)}", this);
            return false;
        }

        private void BindButtons()
        {
            for (var index = 0; index < cards.Length; index++)
            {
                var captured = index;
                cards[index].button?.onClick.AddListener(() => ChooseCard(captured));
            }

            for (var index = 0; index < slots.Length; index++)
            {
                var captured = index;
                slots[index].button?.onClick.AddListener(() => ChooseSlot(captured));
            }

            chooseConfirmButton.onClick.AddListener(ConfirmChoice);
            replaceConfirmButton.onClick.AddListener(ConfirmReplacement);
            replaceCancelButton.onClick.AddListener(CancelReplacement);
        }

        // START·결과 화면으로 가면 선택 화면도 닫는다. 정지 사유는 PAUSE를 벗어날 때 GameFlow가 모두 푼다.
        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play && next != GameState.Pause)
            {
                Close();
            }
        }

        /// <summary>세션 상태가 바뀔 때마다 그에 맞는 화면을 고른다. 명령 실행 중에도 동기로 불린다.</summary>
        private void Refresh()
        {
            if (session == null)
            {
                return;
            }

            switch (session.State)
            {
                case SkillSelectionState.Choosing:
                case SkillSelectionState.EmptyCandidatesPolicyRequired:
                    if (session.SessionId == dismissedSessionId || !CanShow())
                    {
                        Close();
                        return;
                    }

                    // 후보가 비었어도 코인 보상 대상이 아니면(원본 후보 목록이 빔) 지급할 것이 없으므로 닫는다.
                    if (session.State == SkillSelectionState.EmptyCandidatesPolicyRequired && !session.HasCoinReward)
                    {
                        WarnOnce($"후보가 없고 코인 보상 대상도 아니어서 선택을 닫습니다(body {session.BodyId}). 카탈로그를 확인하세요.");
                        dismissedSessionId = session.SessionId;
                        Close();
                        return;
                    }

                    ShowChoose();
                    return;

                case SkillSelectionState.Replacing:
                    if (!CanShow())
                    {
                        Close();
                        return;
                    }

                    ShowReplace();
                    return;

                case SkillSelectionState.MaxLevelPolicyRequired:
                    // 만렙 후보는 표시 규칙에서 빼므로 정상 흐름에서는 오지 않는다. 멈춘 채로 두지 않고 닫는다.
                    WarnOnce($"Lv.{SkillDefinition.MaxLevel} 스킬 재획득 상태가 되어 선택을 닫습니다(body {session.BodyId}).");
                    dismissedSessionId = session.SessionId;
                    Close();
                    return;

                case SkillSelectionState.LookupFailed:
                    // 카탈로그에 없는 육체는 선택 없이 진행한다. 게임이 멈추지 않게 하고 원인만 알린다.
                    WarnOnce($"후보 조회 실패({session.LookupResult}, body {session.BodyId}). 카탈로그를 확인하세요.");
                    Close();
                    return;

                default:
                    Close();
                    return;
            }
        }

        private bool CanShow() => gameFlow.State == GameState.Play || gameFlow.State == GameState.Pause;

        private void WarnOnce(string message)
        {
            if (warnedSessionId == session.SessionId) return;
            warnedSessionId = session.SessionId;
            Debug.LogWarning($"[SkillSelection] {message}", this);
        }

        // ---------------------------------------------------------------- 선택 화면

        private void ShowChoose()
        {
            // 같은 세션을 다시 그릴 때(예: 인벤토리 알림)는 고른 카드를 유지한다.
            var sameSession = (view == View.Choose || view == View.Coin) && openedSessionId == session.SessionId;
            if (!sameSession)
            {
                chosenCard = -1;
            }

            offers.Clear();
            offers.AddRange(SkillSelectionRules.BuildOffers(session.Candidates, inventory, maxCandidates));
            if (offers.Count == 0 && !session.HasCoinReward)
            {
                WarnOnce("표시할 유효 후보와 코인 보상이 없어 선택을 닫습니다.");
                dismissedSessionId = session.SessionId;
                Close();
                return;
            }

            view = offers.Count > 0 ? View.Choose : View.Coin;
            Open(session.SessionId, "스킬 선택");
            chooseGroup.SetActive(true);
            replaceGroup.SetActive(false);

            if (view == View.Coin)
            {
                // FR-S10: 후보 0개면 스킬 대신 코인 선택지 하나만 보여 준다.
                chosenCard = 0;
                for (var index = 0; index < cards.Length; index++)
                {
                    cards[index].button.gameObject.SetActive(index == 0);
                }

                FillCoinCard(cards[0]);
                SetCardChosen(cards[0], true);
                SetHint($"받을 수 있는 스킬이 없습니다. 코인 {session.EmptyCandidateCoinReward}을 받습니다.");
            }
            else
            {
                for (var index = 0; index < cards.Length; index++)
                {
                    var visible = index < offers.Count;
                    cards[index].button.gameObject.SetActive(visible);
                    if (!visible) continue;
                    FillCard(cards[index], offers[index]);
                    SetCardChosen(cards[index], index == chosenCard);
                }

                SetHint("스킬 하나를 고르세요.");
            }

            SetButtonEnabled(chooseConfirmButton, chosenCard >= 0);
            if (!sameSession)
            {
                SelectForKeyboard(cards[0].button);
            }
        }

        private void ChooseCard(int index)
        {
            if (view != View.Choose || index < 0 || index >= offers.Count)
            {
                return;
            }

            chosenCard = index;
            for (var card = 0; card < cards.Length; card++)
            {
                SetCardChosen(cards[card], card == index);
            }

            SetButtonEnabled(chooseConfirmButton, true);
        }

        private void ConfirmChoice()
        {
            if (view == View.Coin)
            {
                // 코인은 C 세션이 한 번만 지급한다. 성공하면 세션 Changed가 동기로 와서 Refresh가 화면을 닫는다.
                // 지갑이 없거나 지급이 거절되면 정지된 채 갇히지 않도록 이 세션의 화면은 닫고 이유를 알린다.
                var sessionId = openedSessionId;
                if (wallet == null || !session.TrySelectCoinReward(sessionId, wallet))
                {
                    Debug.LogWarning("[SkillSelection] 코인 지갑이 없거나 코인 보상이 거절되어 선택을 닫습니다.", this);
                    dismissedSessionId = sessionId;
                    Close();
                }

                return;
            }

            if (view != View.Choose || chosenCard < 0 || chosenCard >= offers.Count)
            {
                return;
            }

            // 성공하면 세션 Changed가 동기로 와서 Refresh가 다음 화면(닫기·교체)을 고른다.
            if (!session.TrySelect(openedSessionId, offers[chosenCard].CandidateIndex, out var result, out _))
            {
                Debug.LogWarning($"[SkillSelection] 선택이 거부되었습니다({result}, 상태 {session.State}).", this);
                Refresh();
            }
        }

        // ---------------------------------------------------------------- 교체 화면

        private void ShowReplace()
        {
            var sameSession = view == View.Replace && openedSessionId == session.SessionId;
            if (!sameSession)
            {
                chosenSlot = -1;
            }

            view = View.Replace;
            Open(session.SessionId, "스킬 교체");
            chooseGroup.SetActive(false);
            replaceGroup.SetActive(true);

            var pending = inventory != null ? inventory.PendingReplacement : null;
            FillCard(newSkillCard, new SkillOffer(-1, pending, 0));
            SetCardChosen(newSkillCard, true);
            if (newSkillCard.button != null) newSkillCard.button.interactable = false;

            for (var index = 0; index < slots.Length; index++)
            {
                FillSlot(slots[index], index);
            }

            RefreshReplaceInfo();
            if (!sameSession)
            {
                SelectForKeyboard(slots[0].button);
            }
        }

        private void ChooseSlot(int index)
        {
            if (view != View.Replace || inventory == null
                || !inventory.TryGetSlot(index, out var slot) || slot.IsEmpty)
            {
                return;
            }

            chosenSlot = index;
            for (var slotIndex = 0; slotIndex < slots.Length; slotIndex++)
            {
                FillSlot(slots[slotIndex], slotIndex);
            }

            RefreshReplaceInfo();
        }

        private void RefreshReplaceInfo()
        {
            var hasSlot = chosenSlot >= 0 && !string.IsNullOrEmpty(SlotName(chosenSlot));
            if (replaceInfoText != null)
            {
                replaceInfoText.text = hasSlot
                    ? $"{SlotName(chosenSlot)} 대신 새 스킬을 Lv.1로 받습니다."
                    : "슬롯이 가득 찼습니다. 바꿀 스킬을 고르세요.";
            }

            SetButtonEnabled(replaceConfirmButton, hasSlot);
            SetButtonEnabled(replaceCancelButton, true);
        }

        private string SlotName(int index)
        {
            return inventory != null && inventory.TryGetSlot(index, out var slot) && !slot.IsEmpty
                ? $"{slot.Definition.DisplayName} Lv.{slot.Level}"
                : string.Empty;
        }

        private void ConfirmReplacement()
        {
            if (view != View.Replace || chosenSlot < 0)
            {
                return;
            }

            if (!session.TryConfirmReplacement(openedSessionId, chosenSlot, out _))
            {
                Debug.LogWarning($"[SkillSelection] 교체가 거부되었습니다(상태 {session.State}).", this);
                Refresh();
            }
        }

        // FR-S04: 취소하면 빙의와 기존 스킬은 그대로, 새 스킬만 포기한다(세션이 처리).
        private void CancelReplacement()
        {
            if (view != View.Replace)
            {
                return;
            }

            if (!session.TryCancelReplacement(openedSessionId))
            {
                Refresh();
            }
        }

        // ---------------------------------------------------------------- 공통

        private void Open(long sessionId, string title)
        {
            openedSessionId = sessionId;
            if (titleText != null) titleText.text = title;
            RefreshCrest();
            panel.SetVisible(true);

            if (!gameFlow.IsPausedFor(PauseReason.Selection) && gameFlow.Pause(PauseReason.Selection))
            {
                pausedBySelection = true;
            }
        }

        private void Close()
        {
            var wasOpen = view != View.None;
            view = View.None;
            openedSessionId = -1;
            chosenCard = -1;
            chosenSlot = -1;
            if (panel != null) panel.SetVisible(false);
            if (chooseGroup != null) chooseGroup.SetActive(false);
            if (replaceGroup != null) replaceGroup.SetActive(false);

            // 자기가 건 Selection 정지만 푼다. Menu 등 다른 사유는 그대로 남는다.
            if (pausedBySelection && gameFlow != null && gameFlow.IsPausedFor(PauseReason.Selection))
            {
                gameFlow.Resume(PauseReason.Selection);
            }

            pausedBySelection = false;
            if (wasOpen && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void RefreshCrest()
        {
            if (crestImage == null) return;
            Sprite sprite = null;
            foreach (var crest in bodyCrests)
            {
                if (string.Equals(crest.bodyId, session.BodyId, StringComparison.Ordinal))
                {
                    sprite = crest.sprite;
                    break;
                }
            }

            crestImage.sprite = sprite;
            crestImage.enabled = sprite != null;
        }

        private void FillCard(SkillCardView card, SkillOffer offer)
        {
            var definition = offer.Definition;
            if (card.icon != null)
            {
                card.icon.sprite = definition != null ? definition.Icon : null;
                card.icon.enabled = card.icon.sprite != null;
            }

            SetText(card.nameText, definition != null ? definition.DisplayName : string.Empty);
            SetText(card.levelText, definition != null ? SkillSelectionRules.LevelLabel(offer) : string.Empty);
            SetText(card.descriptionText, SkillSelectionRules.Description(definition, offer.NextLevel));
            if (card.newBadge != null) card.newBadge.SetActive(definition != null && offer.IsNew);
            SetPips(card.levelPips, definition != null ? offer.NextLevel : 0);
        }

        private void FillCoinCard(SkillCardView card)
        {
            if (card.icon != null)
            {
                card.icon.sprite = coinIcon;
                card.icon.enabled = coinIcon != null;
            }

            SetText(card.nameText, $"코인 {session.EmptyCandidateCoinReward}");
            SetText(card.levelText, string.Empty);
            SetText(card.descriptionText, "이 육체의 스킬이 모두 최대 레벨입니다.");
            if (card.newBadge != null) card.newBadge.SetActive(false);
            SetPips(card.levelPips, 0, false);
        }

        private void FillSlot(SkillSlotView slotView, int index)
        {
            SkillSlot current = default;
            var occupied = inventory != null && inventory.TryGetSlot(index, out current) && !current.IsEmpty;
            if (slotView.icon != null)
            {
                slotView.icon.sprite = occupied ? current.Definition.Icon : null;
                slotView.icon.enabled = slotView.icon.sprite != null;
            }

            SetText(slotView.levelText, occupied ? current.Level.ToString() : string.Empty);
            if (slotView.frame != null) slotView.frame.sprite = index == chosenSlot ? slotReplace : slotNormal;
            if (slotView.button != null) slotView.button.interactable = occupied;
        }

        private void SetCardChosen(SkillCardView card, bool chosen)
        {
            if (card.frame != null) card.frame.sprite = chosen ? cardChosen : cardNormal;
        }

        private void SetPips(Image[] pips, int filled, bool visible = true)
        {
            if (pips == null) return;
            for (var index = 0; index < pips.Length; index++)
            {
                if (pips[index] == null) continue;
                pips[index].enabled = visible;
                pips[index].sprite = index < filled ? pipFilled : pipEmpty;
            }
        }

        private void SetHint(string message) => SetText(chooseHintText, message);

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

        // 키보드로도 고를 수 있게 첫 버튼을 선택해 둔다(마우스 선택이 기본, FR-U08).
        private static void SelectForKeyboard(Button button)
        {
            if (button != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(button.gameObject);
            }
        }
    }
}
