using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Skills;
using SoulShift.SkillsIntegration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        [Tooltip("일반 선택창(후보 1~5장)의 취소 버튼(AD-SK02). Esc와 같은 동작이며 코인만 있는 화면에서는 숨긴다. 비워도 Esc는 동작한다.")]
        [SerializeField] private Button chooseCancelButton;
        [SerializeField] private Text chooseHintText;

        [Header("교체 화면")]
        [SerializeField] private GameObject replaceGroup;
        [SerializeField] private SkillCardView newSkillCard;
        [SerializeField] private SkillSlotView[] slots = Array.Empty<SkillSlotView>();
        [SerializeField] private Text replaceInfoText;
        [Tooltip("교체 화면 위쪽 \"가득 찼습니다\" 메시지(#634). 비워도 동작한다.")]
        [SerializeField] private Text replaceFullText;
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
        [Tooltip("세션이 제공한 후보를 표시할 수 있는 카드 수 상한입니다.")]
        [SerializeField, Min(1)] private int maxCandidates = 5;

        [SerializeField] private Color enabledLabelColor = Color.white;
        [SerializeField] private Color disabledLabelColor = new Color(0.45f, 0.5f, 0.55f, 1f);

        [Header("키보드 조작 (AD-U01)")]
        [Tooltip("화면이 열린 뒤 이 시간(초) 동안 키보드 입력을 무시한다. 빙의 때 누른 E·이동 입력이 넘어오지 않게 한다. 실제 시간 기준.")]
        [SerializeField, Min(0f)] private float inputIgnoreSeconds = 0.3f;

        [Tooltip("교체 화면 칸의 열 수. 패널 배치(5열 2줄)와 같아야 위·아래 이동이 맞는다.")]
        [SerializeField, Min(1)] private int slotColumns = 5;

        [Header("조작 키 안내 (#367)")]
        [Tooltip("선택. 패널 아래 한 줄. 비우면 안내를 쓰지 않는다.")]
        [SerializeField] private Text keyGuideText;
        [Tooltip("일반 선택 화면. 칸을 클릭하면 바로 획득한다(#634). 취소 버튼·Esc(#428)가 있다.")]
        [SerializeField] private string chooseKeyGuide = "클릭 또는 방향키 이동 · Enter 선택 · Esc 취소";
        [Tooltip("리롤 버튼이 보이는 일반 선택 화면(#766). 버튼에는 비용만 쓰고 R 키는 이 줄에서 알려 준다.")]
        [SerializeField] private string chooseRerollKeyGuide = "클릭 또는 방향키 이동 · Enter 선택 · R 리롤 · Esc 취소";
        [SerializeField] private string coinKeyGuide = "클릭 또는 Enter 받기";
        [SerializeField] private string replaceKeyGuide = "클릭 또는 방향키 이동 · Enter 버리기 · Esc 취소";

        [Header("가득 참 문구 (#634)")]
        [SerializeField] private string chooseHint = "스킬 하나를 클릭하세요.";
        [SerializeField] private string replaceTitle = "스킬 가득 참";
        [SerializeField] private string replaceFullMessage = "스킬 칸이 가득 찼습니다.";
        [SerializeField] private string replacePickMessage = "버릴 스킬을 고른 뒤 버리기를 누르세요. 취소하면 새 스킬을 받지 않습니다.";
        [Tooltip("{0}=버릴 스킬 이름과 레벨")]
        [SerializeField] private string replaceChosenMessage = "{0}을(를) 버리고 새 스킬을 Lv.1로 받습니다.";

        [Header("가득 찬 채 빙의했을 때 먼저 묻는 문구 (선택창 전)")]
        [SerializeField] private string discardFullMessage = "스킬 칸이 가득 찼습니다. 스킬을 버리시겠습니까?";
        [SerializeField] private string discardPickMessage = "버릴 스킬을 고른 뒤 버리기를 누르면 새 스킬을 고를 수 있습니다. 취소하면 스킬 선택 없이 게임으로 돌아갑니다.";
        [Tooltip("{0}=버릴 스킬 이름과 레벨")]
        [SerializeField] private string discardChosenMessage = "{0}을(를) 버리고 새 스킬을 고릅니다.";

        private SkillSelectionSession session;
        private UnityEngine.UI.Button rerollButton;
        // #752: 프리팹에 놓인 취소 버튼 자리(선택 화면 아래 가운데). 리롤 버튼이 보이면 두 버튼을 이 자리 기준으로 함께 가운데에 둔다.
        private Vector2 chooseCancelHome;
        private const float ChooseButtonGap = 10f;
        private const float RerollLabelPadding = 4f; // 리롤 버튼 글씨 좌우 여백(#766)
        private readonly List<SkillOffer> offers = new List<SkillOffer>();
        private View view = View.None;
        private long openedSessionId = -1;
        private long dismissedSessionId = -1;
        private long warnedSessionId = -1;
        private int chosenCard = -1;
        private int chosenSlot = -1;
        private bool pausedBySelection;
        private bool started;
        // 이 시각(Time.unscaledTime) 전에는 키보드 입력을 받지 않는다. 정지 중이라 실제 시간으로 잰다.
        private float keyboardReadyAt;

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
            if (wallet != null) wallet.Changed += RefreshRerollButton;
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
            if (wallet != null) wallet.Changed -= RefreshRerollButton;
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
            // Reuse the selection panel's button art and font on existing prefab instances.
            if (chooseCancelButton != null)
            {
                chooseCancelHome = ((RectTransform)chooseCancelButton.transform).anchoredPosition;
                rerollButton = Instantiate(chooseCancelButton, chooseGroup.transform, false);
                rerollButton.name = "RerollButton";
                var rect = (RectTransform)rerollButton.transform;
                rect.anchoredPosition += Vector2.left * (rect.rect.width + ChooseButtonGap);
                SetText(rerollButton.GetComponentInChildren<Text>(true), $"리롤({SkillSelectionSession.RerollCoinCost}코인)");
                FitRerollButtonToLabel(rect);
                rerollButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                rerollButton.onClick.AddListener(() => { if (!IsLockedKeyboardSubmit()) Reroll(); });
            }

            // 버튼 클릭은 마우스뿐 아니라 EventSystem의 Submit(Enter·Space)으로도 들어온다.
            // Submit도 키보드 입력이라 열린 직후 잠금 시간에는 막는다(PR #383 리뷰 P2). 마우스 클릭은 바로 받는다.
            for (var index = 0; index < cards.Length; index++)
            {
                var captured = index;
                var button = cards[index].button;
                if (button == null) continue;

                long? pressedOffer = null;
                var trigger = button.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();
                var captureOffer = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                captureOffer.callback.AddListener(data =>
                {
                    if (data is PointerEventData { button: PointerEventData.InputButton.Left })
                        pressedOffer = openedSessionId;
                });
                trigger.triggers.Add(captureOffer);

                // #634: 칸을 클릭하면 고르는 즉시 획득한다. 선택 확정 버튼은 없다.
                button.onClick.AddListener(() =>
                {
                    var stalePress = pressedOffer.HasValue && pressedOffer.Value != openedSessionId;
                    pressedOffer = null;
                    var keyboardSubmit = IsKeyboardSubmit();
                    if (keyboardSubmit ? Time.unscaledTime >= keyboardReadyAt : !stalePress)
                        PickCard(captured);
                });
            }

            for (var index = 0; index < slots.Length; index++)
            {
                var captured = index;
                slots[index].button?.onClick.AddListener(() => { if (!IsLockedKeyboardSubmit()) ChooseSlot(captured); });
            }

            chooseCancelButton?.onClick.AddListener(() => { if (!IsLockedKeyboardSubmit()) CancelSelection(); });
            replaceConfirmButton.onClick.AddListener(() => { if (!IsLockedKeyboardSubmit()) ConfirmReplacement(); });
            replaceCancelButton.onClick.AddListener(() => { if (!IsLockedKeyboardSubmit()) CancelReplacement(); });

            // 포커스 이동은 이 컨트롤러가 직접 한다(아래 LateUpdate). UI 기본 이동이 함께 움직이면
            // 고른 카드와 UI가 선택한 버튼이 어긋나므로 이 화면 버튼의 자동 이동은 끈다.
            var none = new Navigation { mode = Navigation.Mode.None };
            foreach (var card in cards) if (card.button != null) card.button.navigation = none;
            foreach (var slot in slots) if (slot.button != null) slot.button.navigation = none;
            if (chooseCancelButton != null) chooseCancelButton.navigation = none;
            if (rerollButton != null) rerollButton.navigation = none;
            replaceConfirmButton.navigation = none;
            replaceCancelButton.navigation = none;
        }

        // ---------------------------------------------------------------- 키보드 조작 (AD-U01)

        // 정지(timeScale 0) 중에도 매 프레임 돌고, 키는 그 프레임에 새로 눌린 것만 본다.
        // 그래서 빙의 전부터 누르고 있던 이동 키는 반응하지 않고, 열린 직후 새로 누른 키는 inputIgnoreSeconds가 막는다.
        // Update가 아니라 LateUpdate인 이유: Esc로 교체를 취소하면 그 자리에서 PLAY로 돌아가는데,
        // GameFlow.Update가 이 뒤에 돌면 같은 Esc로 일시정지 메뉴를 연다. 모든 Update가 끝난 뒤에 처리해 이를 막는다.
        private void LateUpdate()
        {
            if (!started || view == View.None)
            {
                return;
            }

            // Pause 메뉴가 위에 열려 있으면(GameFlow.allowMenuDuringSelection) 키는 메뉴가 쓴다.
            var keyboard = Keyboard.current;
            if (keyboard == null || Time.unscaledTime < keyboardReadyAt || !OwnsSelectionInput())
            {
                return;
            }

            // 위 창이 이번 키로 닫히며 이 창이 맨 위가 됐으면 그 키는 이미 쓰였다. 키 한 번에 창 하나만(#463 리뷰).
            var rerollPressed = view == View.Choose && keyboard.rKey.wasPressedThisFrame;
            if ((rerollPressed || SkillSelectionRules.AnySelectionKeyPressed(keyboard)) && !gameFlow.TryClaimSelectionInput())
            {
                return;
            }

            var dx = (Pressed(keyboard.rightArrowKey, keyboard.dKey) ? 1 : 0) - (Pressed(keyboard.leftArrowKey, keyboard.aKey) ? 1 : 0);
            var dy = (Pressed(keyboard.downArrowKey, keyboard.sKey) ? 1 : 0) - (Pressed(keyboard.upArrowKey, keyboard.wKey) ? 1 : 0);

            if (view == View.Replace)
            {
                // 교체 화면의 Esc는 교체 취소(새 스킬만 포기)다. 일반 선택창의 Esc는 아래에서 이번 선택 포기로 처리한다.
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    CancelReplacement();
                }
                else if (dx != 0 || dy != 0)
                {
                    FocusSlot(SkillSelectionRules.MoveInGrid(chosenSlot, slots.Length, slotColumns, dx, dy));
                }
                else if (IsConfirmPressed(keyboard, View.Replace))
                {
                    ConfirmReplacement();
                }

                return;
            }

            // 일반 선택창의 Esc는 취소 버튼과 같다(AD-SK02). 코인만 있는 화면은 취소할 수 없어 Esc도 닫지 않는다.
            if (view == View.Choose && keyboard.escapeKey.wasPressedThisFrame)
            {
                CancelSelection();
                return;
            }

            if (rerollPressed)
            {
                Reroll();
                return;
            }

            // 코인 화면은 선택지가 하나라 이동이 없고 확정만 받는다.
            if (view == View.Choose && dx != 0)
            {
                FocusCard(SkillSelectionRules.MoveInRow(chosenCard, offers.Count, dx));
            }
            else if (IsConfirmPressed(keyboard, view))
            {
                ConfirmChoice();
            }
        }

        private bool OwnsSelectionInput() => !gameFlow.IsPausedFor(PauseReason.Menu)
            && (!pausedBySelection || gameFlow.IsLatestHolder(PauseReason.Selection, this));

        private void Reroll()
        {
            if (view == View.Choose && OwnsSelectionInput()) selection.TryReroll(openedSessionId);
        }

        /// <summary>
        /// 확정 키 정책(01 §17). 선택 화면은 Enter·Space, 교체 화면은 Enter만 받는다.
        /// 교체는 스킬을 버리는 결정이라 문서가 Enter만 적었다. 바꾸려면 여기만 고친다.
        /// </summary>
        private static bool IsConfirmPressed(Keyboard keyboard, View current)
        {
            var enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            return current == View.Replace ? enter : enter || keyboard.spaceKey.wasPressedThisFrame;
        }

        /// <summary>
        /// 지금 들어온 버튼 클릭이 잠금 시간 안의 키보드 Submit인지. 이번 프레임에 Enter·Space가 눌렸고
        /// 마우스 왼쪽 버튼 입력은 없으면 키보드에서 온 클릭으로 본다.
        /// </summary>
        private bool IsLockedKeyboardSubmit() => Time.unscaledTime < keyboardReadyAt && IsKeyboardSubmit();

        private static bool IsKeyboardSubmit()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var submit = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                         || keyboard.spaceKey.wasPressedThisFrame;
            if (!submit) return false;
            var mouse = Mouse.current;
            var clicked = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame);
            return !clicked;
        }

        private static bool Pressed(UnityEngine.InputSystem.Controls.KeyControl first, UnityEngine.InputSystem.Controls.KeyControl second) =>
            first.wasPressedThisFrame || second.wasPressedThisFrame;

        // 키보드에서는 포커스가 곧 고른 카드다(1단계: 이동으로 고르기, 2단계: Enter·Space로 확정).
        private void FocusCard(int index)
        {
            if (index < 0 || index >= offers.Count) return;
            ChooseCard(index);
            SelectForKeyboard(cards[index].button);
        }

        private void FocusSlot(int index)
        {
            if (index < 0 || index >= slots.Length) return;
            ChooseSlot(index);
            if (chosenSlot == index) SelectForKeyboard(slots[index].button);
        }

        // 새로 열린 화면: 입력 무시 시간을 다시 재고, UI가 선택해 둔 버튼을 비워 Enter가 엉뚱한 버튼을 누르지 않게 한다.
        private void BeginKeyboardInput()
        {
            keyboardReadyAt = Time.unscaledTime + inputIgnoreSeconds;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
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
                case SkillSelectionState.DiscardPromptRequired:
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
                SetText(keyGuideText, coinKeyGuide);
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

                SetHint(chooseHint);
                SetText(keyGuideText, chooseKeyGuide);
            }

            if (chooseCancelButton != null)
            {
                // AD-SK01: 코인만 있는 화면은 취소 없이 코인을 받아야 닫힌다.
                chooseCancelButton.gameObject.SetActive(view == View.Choose);
                SetButtonEnabled(chooseCancelButton, true);
            }

            RefreshRerollButton();

            if (!sameSession)
            {
                BeginKeyboardInput();
            }
        }

        private void RefreshRerollButton()
        {
            if (rerollButton == null) return;
            var visible = view == View.Choose && session.HasRerollChoices;
            rerollButton.gameObject.SetActive(visible);
            if (visible) SetButtonEnabled(rerollButton, selection.CanReroll(openedSessionId));
            if (view == View.Choose) SetText(keyGuideText, visible ? chooseRerollKeyGuide : chooseKeyGuide);
            PlaceChooseButtons(visible);
        }

        // 리롤 버튼은 취소 버튼을 복사해 만들어 폭이 '취소'에 맞춰져 있다. 글씨가 버튼 밖으로 넘치지 않게 글씨 폭에 맞춰 넓힌다(#766).
        private static void FitRerollButtonToLabel(RectTransform rect)
        {
            var label = rect.GetComponentInChildren<Text>(true);
            if (label == null) return;
            var needed = Mathf.Ceil(label.preferredWidth) + RerollLabelPadding * 2f;
            if (needed > rect.rect.width) rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, needed);
        }

        // 리롤이 있으면 [리롤][취소] 한 쌍을, 없으면 취소 하나를 패널 가운데에 둔다(#752). 두 버튼의 폭이 달라도(#766) 쌍 전체가 가운데에 온다.
        private void PlaceChooseButtons(bool rerollVisible)
        {
            if (chooseCancelButton == null) return;
            var cancelRect = (RectTransform)chooseCancelButton.transform;
            var cancelWidth = cancelRect.rect.width;
            if (!rerollVisible || rerollButton == null)
            {
                cancelRect.anchoredPosition = chooseCancelHome;
                return;
            }

            // 취소 버튼의 원래 자리(가운데) 중심을 기준으로, 쌍의 왼쪽 끝 = 중심 - 전체 폭/2.
            var rerollRect = (RectTransform)rerollButton.transform;
            var rerollWidth = rerollRect.rect.width;
            var homeCenter = chooseCancelHome.x + (0.5f - cancelRect.pivot.x) * cancelWidth;
            var pairLeft = homeCenter - (rerollWidth + ChooseButtonGap + cancelWidth) * 0.5f;
            rerollRect.anchoredPosition = new Vector2(pairLeft + rerollRect.pivot.x * rerollWidth, chooseCancelHome.y);
            cancelRect.anchoredPosition = new Vector2(pairLeft + rerollWidth + ChooseButtonGap + cancelRect.pivot.x * cancelWidth, chooseCancelHome.y);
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
        }

        // 마우스 클릭·UI Submit: 칸을 고르고 바로 획득한다(#634). 코인 화면은 코인 칸 하나를 바로 받는다.
        // 한 번 성공하면 화면이 바뀌거나 닫혀 view가 달라지므로 같은 클릭이 두 번 처리되지 않는다.
        private void PickCard(int index)
        {
            if (view == View.Choose)
            {
                ChooseCard(index);
            }

            ConfirmChoice();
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

        // AD-SK02: 취소 버튼과 Esc는 같은 동작이다. 빙의·보유 스킬은 그대로, 스킬·코인 지급 없이 이번 선택만 포기하고,
        // 세션이 Cancelled가 되어 같은 빙의에서는 선택창이 다시 열리지 않는다. 교체 화면의 취소(CancelReplacement)와 별개다.
        private void CancelSelection()
        {
            if (view != View.Choose)
            {
                return;
            }

            if (!session.TryCancelSelection(openedSessionId))
            {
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
            SetText(keyGuideText, replaceKeyGuide);
            Open(session.SessionId, replaceTitle);
            chooseGroup.SetActive(false);
            replaceGroup.SetActive(true);

            // 가득 찬 채 빙의한 직후(선택창 전)에는 받을 새 스킬이 아직 없으므로 새 스킬 카드를 숨긴다.
            var discardFirst = IsDiscardPrompt;
            var pending = discardFirst || inventory == null ? null : inventory.PendingReplacement;
            FillCard(newSkillCard, new SkillOffer(-1, pending, 0));
            SetCardChosen(newSkillCard, !discardFirst);
            if (newSkillCard.button != null)
            {
                newSkillCard.button.interactable = false;
                newSkillCard.button.gameObject.SetActive(!discardFirst);
            }

            for (var index = 0; index < slots.Length; index++)
            {
                FillSlot(slots[index], index);
            }

            RefreshReplaceInfo();
            if (!sameSession)
            {
                BeginKeyboardInput();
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
            var discardFirst = IsDiscardPrompt;
            SetText(replaceFullText, discardFirst ? discardFullMessage : replaceFullMessage);
            var chosenMessage = discardFirst ? discardChosenMessage : replaceChosenMessage;
            var pickMessage = discardFirst ? discardPickMessage : replacePickMessage;
            SetText(replaceInfoText, hasSlot ? string.Format(chosenMessage, SlotName(chosenSlot)) : pickMessage);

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

            // 선택창 전 가득 참 확인이면 칸만 비우고 선택창으로 넘어간다(세션이 Choosing으로 바꿔 Refresh가 선택창을 연다).
            var accepted = IsDiscardPrompt
                ? session.TryDiscardForSelection(openedSessionId, chosenSlot, out _)
                : session.TryConfirmReplacement(openedSessionId, chosenSlot, out _);
            if (!accepted)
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

            // 선택창 전 가득 참 확인의 취소는 스킬 선택 없이 인게임으로 돌아간다(세션이 Cancelled가 되어 닫는다).
            var accepted = IsDiscardPrompt
                ? session.TryCancelDiscardPrompt(openedSessionId)
                : session.TryCancelReplacement(openedSessionId);
            if (!accepted)
            {
                Refresh();
            }
        }

        private bool IsDiscardPrompt => session != null && session.State == SkillSelectionState.DiscardPromptRequired;

        // ---------------------------------------------------------------- 공통

        private void Open(long sessionId, string title)
        {
            openedSessionId = sessionId;
            if (titleText != null) titleText.text = title;
            RefreshCrest();
            panel.SetVisible(true);

            // 상자 선택창(#461)도 Selection을 쓰므로 Hold로 함께 건다. 먼저 닫힌 쪽이 남은 화면의 정지를 풀지 않는다.
            if (gameFlow.Hold(PauseReason.Selection, this))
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

            // 자기 몫의 Selection 정지만 놓는다. 다른 선택 화면이 아직 열려 있거나 Menu 등 다른 사유가 있으면 PAUSE가 남는다.
            if (pausedBySelection && gameFlow != null)
            {
                gameFlow.Release(PauseReason.Selection, this);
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

        // 키보드로 고른 버튼을 UI 선택에도 맞춘다. Enter가 UI 기본 동작으로 버튼을 눌러도 같은 버튼이라 결과가 같다.
        private static void SelectForKeyboard(Button button)
        {
            if (button != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(button.gameObject);
            }
        }
    }
}
