using System;
using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 설정 화면(#518). 시작 화면 SETTINGS와 일시정지 SETTINGS가 연다. 왼쪽 분류(BGM·조작/키 설정·스토리)를 고르면 오른쪽 내용이 바뀐다.
    /// - BGM: 배경음·효과음 크기(GameSettings), 아래에 BGM 출처(BgmCredits).
    /// - 조작/키 설정: 이동 4방향·빙의(Space)·상점(P)을 바꾸고(KeyBindingRules), 고정 키는 안내만 한다. 바꾼 키는 InputActionAsset 덮어쓰기로 저장한다.
    /// - 스토리: 켜기/끄기 값만 저장한다(스토리 연출은 아직 없음, #334).
    /// 열린 동안 GameFlow의 ESC 처리를 막고(AddEscapeOwner) 이 화면이 ESC로 자기만 닫는다. 게임 상태·정지 사유는 바꾸지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsView : MonoBehaviour
    {
        /// <summary>키 한 줄의 버튼과 키 이름 글자.</summary>
        [Serializable]
        public struct KeyRow
        {
            public Button button;
            public Text keyText;
        }

        public enum Tab { Bgm = 0, Keys = 1, Story = 2, Display = 3 }

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private UIPanel panel;
        [Tooltip("이 화면을 여는 버튼(시작 화면 SETTINGS, 일시정지 SETTINGS).")]
        [SerializeField] private Button[] openButtons = Array.Empty<Button>();
        [SerializeField] private Button backButton;

        [Header("분류 (순서 = BGM, 조작/키 설정, 스토리)")]
        [SerializeField] private Button[] tabButtons = Array.Empty<Button>();
        [SerializeField] private GameObject[] pages = Array.Empty<GameObject>();
        [SerializeField] private Sprite tabNormal;
        [SerializeField] private Sprite tabActive;

        [Header("BGM")]
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Text bgmValueText;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Text sfxValueText;
        [SerializeField] private Text creditsText;

        [Header("조작/키 설정 (순서 = KeyBindingRules.Rebindable)")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private KeyRow[] keyRows = Array.Empty<KeyRow>();
        [SerializeField] private Button resetKeysButton;
        [SerializeField] private Text keyHintText;
        [SerializeField] private Sprite keyCapListening;
        [SerializeField] private string keyHint = "바꿀 키를 누른 뒤 새 키를 누르세요. Esc는 취소입니다.";
        [SerializeField] private string listeningText = "...";

        [Header("스토리")]
        [SerializeField] private Button storyToggleButton;
        [SerializeField] private Text storyToggleText;

        [Header("혼잣말 (비우면 스토리 줄을 복제해 Awake에서 만든다, #703)")]
        [SerializeField] private Button monologueToggleButton;
        [SerializeField] private Text monologueToggleText;

        [Header("화면 (비우면 BGM 줄을 복제해 Awake에서 만든다, #558)")]
        [SerializeField] private Slider hudOpacitySlider;
        [SerializeField] private Text hudOpacityValueText;

        private InputActionRebindingExtensions.RebindingOperation rebinding;
        private int rebindingRow = -1;
        private bool rebindingActionWasEnabled;
        private int rebindEndedFrame = -1;
        private Button lastOpener;
        private Func<bool> escapeOwner;

        // 등록한 리스너만 지우려고 보관한다(같은 버튼에 메뉴 커서 등 다른 컴포넌트가 붙인 리스너는 건드리지 않는다).
        private readonly List<(Button button, UnityEngine.Events.UnityAction action)> listeners =
            new List<(Button, UnityEngine.Events.UnityAction)>();

        // 키 줄의 원래 그림(키 바꾸기 중 '듣는 중' 그림으로 바꿨다가 되돌린다).
        private Sprite[] keyRowSprites = Array.Empty<Sprite>();

        // 열린 동안 조작을 막은 뒤 화면(시작 화면·일시정지 메뉴)과 원래 interactable 값. 닫을 때 되돌린다(#521 리뷰).
        private readonly List<(CanvasGroup group, bool interactable)> blockedBehind = new List<(CanvasGroup, bool)>();

        public bool IsOpen => panel != null && panel.IsVisible;
        public Tab CurrentTab { get; private set; }
        public bool IsRebinding => rebinding != null;

        /// <summary>시작 화면, 또는 Esc 메뉴로 일시정지한 동안에만 연다(선택창·상점 위에서는 열지 않는다).</summary>
        public static bool CanOpen(GameState state, bool pausedForMenu) =>
            state == GameState.Start || (state == GameState.Pause && pausedForMenu);

        private void Awake()
        {
            escapeOwner = () => IsOpen;
            EnsureDisplayTab();
            EnsureMonologueRow();
            keyRowSprites = new Sprite[keyRows.Length];
            for (var i = 0; i < keyRows.Length; i++)
                keyRowSprites[i] = keyRows[i].button != null && keyRows[i].button.targetGraphic is Image image ? image.sprite : null;
            // 저장한 키 배치를 게임 입력에 적용한다. 같은 InputActionAsset을 플레이어 이동·빙의가 쓴다.
            ApplySavedBindings(inputActions);
        }

        private void OnEnable()
        {
            foreach (var button in openButtons)
            {
                var opener = button;
                Listen(opener, () => OpenFrom(opener));
            }

            Listen(backButton, Close);
            for (var i = 0; i < tabButtons.Length; i++)
            {
                var tab = (Tab)i;
                Listen(tabButtons[i], () => SelectTab(tab));
            }

            if (bgmSlider != null) bgmSlider.onValueChanged.AddListener(OnBgmChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            if (hudOpacitySlider != null) hudOpacitySlider.onValueChanged.AddListener(OnHudTransparencyChanged);
            for (var i = 0; i < keyRows.Length; i++)
            {
                var row = i;
                Listen(keyRows[i].button, () => StartRebind(row));
            }

            Listen(resetKeysButton, ResetKeys);
            Listen(storyToggleButton, ToggleStory);
            Listen(monologueToggleButton, ToggleMonologue);
            if (gameFlow != null)
            {
                gameFlow.StateChanged += OnStateChanged;
                gameFlow.AddEscapeOwner(escapeOwner);
            }

            if (panel != null && !panel.IsVisible) panel.SetVisible(false);
        }

        private void OnDisable()
        {
            foreach (var (button, action) in listeners)
            {
                if (button != null) button.onClick.RemoveListener(action);
            }

            listeners.Clear();
            if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(OnBgmChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
            if (hudOpacitySlider != null) hudOpacitySlider.onValueChanged.RemoveListener(OnHudTransparencyChanged);
            if (gameFlow != null)
            {
                gameFlow.StateChanged -= OnStateChanged;
                gameFlow.RemoveEscapeOwner(escapeOwner);
            }

            CancelRebind();
            RestoreBehind();
        }

        private void OnDestroy() => CancelRebind();

        private void Listen(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.AddListener(action);
            listeners.Add((button, action));
        }

        // 다른 Update(GameFlow 포함)가 끝난 뒤 본다. 키 바꾸기를 Esc로 취소한 같은 프레임에는 화면을 닫지 않는다.
        private void LateUpdate()
        {
            if (!IsOpen || IsRebinding || rebindEndedFrame == Time.frameCount) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        public void Open() => OpenFrom(null);

        private void OpenFrom(Button opener)
        {
            if (panel == null || gameFlow == null || IsOpen) return;
            if (!CanOpen(gameFlow.State, gameFlow.IsPausedFor(PauseReason.Menu))) return;
            lastOpener = opener;
            panel.SetVisible(true);
            BlockBehind();
            SelectTab(Tab.Bgm);
            RefreshAll();
            // 키보드 포커스를 설정 화면 안(고른 분류 탭)으로 옮긴다. 뒤의 SETTINGS 버튼에 남으면 Submit·이동이 뒤 메뉴를 누른다.
            if (EventSystem.current != null && tabButtons.Length > 0 && tabButtons[0] != null)
                EventSystem.current.SetSelectedGameObject(tabButtons[0].gameObject);
        }

        // 여는 버튼이 있는 화면(시작 화면·일시정지 메뉴)을 열린 동안 조작할 수 없게 한다.
        // 그 화면의 버튼은 키보드 이동 대상에서 빠지고 눌리지도 않는다(그림은 그대로 뒤에 보인다).
        private void BlockBehind()
        {
            RestoreBehind();
            foreach (var opener in openButtons)
            {
                if (opener == null) continue;
                var group = opener.GetComponentInParent<CanvasGroup>(true);
                if (group == null || group.transform.IsChildOf(transform) || blockedBehind.Exists(entry => entry.group == group)) continue;
                blockedBehind.Add((group, group.interactable));
                group.interactable = false;
            }
        }

        private void RestoreBehind()
        {
            foreach (var (group, interactable) in blockedBehind)
            {
                if (group != null) group.interactable = interactable;
            }

            blockedBehind.Clear();
        }

        public void Close()
        {
            CancelRebind();
            if (panel == null || !panel.IsVisible) return;
            panel.SetVisible(false);
            RestoreBehind();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(lastOpener != null ? lastOpener.gameObject : null);
        }

        public void SelectTab(Tab tab)
        {
            CancelRebind();
            CurrentTab = tab;
            for (var i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null) pages[i].SetActive(i == (int)tab);
            }

            for (var i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                var image = tabButtons[i].targetGraphic as Image;
                var sprite = i == (int)tab ? tabActive : tabNormal;
                if (image != null && sprite != null) image.sprite = sprite;
            }
        }

        // ---------------------------------------------------------------- BGM

        private void OnBgmChanged(float value)
        {
            GameSettings.BgmVolume = value;
            SetText(bgmValueText, GameSettings.FormatPercent(GameSettings.BgmVolume));
        }

        private void OnSfxChanged(float value)
        {
            GameSettings.SfxVolume = value;
            SetText(sfxValueText, GameSettings.FormatPercent(GameSettings.SfxVolume));
        }

        // ---------------------------------------------------------------- 화면(HUD 배경 투명도, #558)

        private void OnHudTransparencyChanged(float value)
        {
            GameSettings.HudBackgroundTransparency = value;
            SetText(hudOpacityValueText, GameSettings.FormatPercent(GameSettings.HudBackgroundTransparency));
        }

        // Prefab에 화면 분류가 없으면 기존 BGM 줄·분류 버튼을 복제해 '화면' 분류와 HUD 투명도 줄을 만든다.
        // Prefab을 다시 만들지 않아도 되고, 이미 만든 Prefab(hudOpacitySlider 연결)이면 아무것도 하지 않는다.
        private void EnsureDisplayTab()
        {
            if (hudOpacitySlider != null || pages.Length < 3 || tabButtons.Length < 3 || pages[0] == null || tabButtons[2] == null
                || bgmSlider == null || bgmValueText == null) return;

            var bgmPage = pages[0].transform;
            var page = new GameObject("DisplayPage", typeof(RectTransform));
            var pageRect = (RectTransform)page.transform;
            var bgmPageRect = (RectTransform)bgmPage;
            pageRect.SetParent(bgmPage.parent, false);
            pageRect.anchorMin = bgmPageRect.anchorMin; pageRect.anchorMax = bgmPageRect.anchorMax;
            pageRect.pivot = bgmPageRect.pivot; pageRect.offsetMin = bgmPageRect.offsetMin; pageRect.offsetMax = bgmPageRect.offsetMax;
            page.SetActive(false);

            Transform label = bgmPage.Find("BgmLabel");
            if (label != null)
            {
                var copy = Instantiate(label.gameObject, pageRect, false);
                copy.name = "HudOpacityLabel";
                var text = copy.GetComponent<Text>();
                if (text != null) text.text = "HUD 배경 투명도";
            }

            hudOpacitySlider = Instantiate(bgmSlider.gameObject, pageRect, false).GetComponent<Slider>();
            hudOpacitySlider.gameObject.name = "HudOpacitySlider";
            hudOpacityValueText = Instantiate(bgmValueText.gameObject, pageRect, false).GetComponent<Text>();
            hudOpacityValueText.gameObject.name = "HudOpacityValue";

            var tabTemplate = tabButtons[2];
            var tab = Instantiate(tabTemplate.gameObject, tabTemplate.transform.parent, false);
            tab.name = "Tab_3";
            var tabRect = (RectTransform)tab.transform;
            var templateRect = (RectTransform)tabTemplate.transform;
            tabRect.anchoredPosition = templateRect.anchoredPosition + new Vector2(0f, templateRect.anchoredPosition.y - ((RectTransform)tabButtons[1].transform).anchoredPosition.y);
            var tabText = tab.GetComponentInChildren<Text>(true);
            if (tabText != null) tabText.text = "화면";

            System.Array.Resize(ref pages, pages.Length + 1);
            pages[pages.Length - 1] = page;
            System.Array.Resize(ref tabButtons, tabButtons.Length + 1);
            tabButtons[tabButtons.Length - 1] = tab.GetComponent<Button>();
        }

        // ---------------------------------------------------------------- 스토리

        public void ToggleStory()
        {
            GameSettings.StoryEnabled = !GameSettings.StoryEnabled;
            RefreshStory();
        }

        // ---------------------------------------------------------------- 혼잣말(#703)

        /// <summary>스토리 분류에서 스토리 줄 아래 한 줄 간격.</summary>
        private const float MonologueRowStep = 28f;

        // 혼잣말 대사 시스템(SoulMonologueController)이 읽는 값과 같은 것을 읽고 쓴다(#712 리뷰).
        // 끄면 컨트롤러가 다음 프레임에 표시 중·대기 중 대사를 지우고, 켜면 이후 대사부터 다시 나온다.
        public void ToggleMonologue()
        {
            Player.SoulMonologueSettings.Enabled = !Player.SoulMonologueSettings.Enabled;
            RefreshMonologue();
        }

        // Prefab에 혼잣말 줄이 없으면 스토리 줄(이름표·켜짐 버튼)을 복제해 바로 아래에 만들고, 안내 글은 한 줄 내린다.
        // Prefab을 다시 만들지 않아도 되고, 이미 연결된 Prefab이면 아무것도 하지 않는다.
        private void EnsureMonologueRow()
        {
            if (monologueToggleButton != null || storyToggleButton == null) return;
            var page = storyToggleButton.transform.parent;

            var label = page.Find("StoryLabel");
            if (label != null)
            {
                var copy = Instantiate(label.gameObject, page, false);
                copy.name = "MonologueLabel";
                ((RectTransform)copy.transform).anchoredPosition += Vector2.down * MonologueRowStep;
                var text = copy.GetComponent<Text>();
                if (text != null) text.text = "혼잣말 말풍선";
            }

            var button = Instantiate(storyToggleButton.gameObject, page, false);
            button.name = "MonologueToggleButton";
            ((RectTransform)button.transform).anchoredPosition += Vector2.down * MonologueRowStep;
            monologueToggleButton = button.GetComponent<Button>();
            monologueToggleText = button.GetComponentInChildren<Text>(true);

            var note = page.Find("StoryNote");
            if (note != null) ((RectTransform)note).anchoredPosition += Vector2.down * MonologueRowStep;
        }

        // ---------------------------------------------------------------- 키 설정

        /// <summary>저장한 키 배치를 적용한다. 저장한 것이 없거나 읽지 못하면 기본 배치를 그대로 둔다.</summary>
        public static void ApplySavedBindings(InputActionAsset actions)
        {
            if (actions == null) return;
            var json = GameSettings.InputOverridesJson;
            if (!string.IsNullOrEmpty(json))
            {
                try { actions.LoadBindingOverridesFromJson(json); }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[SettingsView] 저장한 키 배치를 읽지 못해 기본 배치를 씁니다: {exception.Message}");
                }
            }

            MigrateSavedBindings(actions);
        }

        /// <summary>
        /// 키 배치 저장 형식이 옛 것(버전 0)이면 한 번만 정책을 적용한다(#619). 빙의 기본 키가 E → Space로 바뀌었으므로
        /// 옛 기본값 E를 저장한 사용자는 KeyBindingRules.ShouldResetSavedInteract에 따라 저장을 지운다. 다른 키 저장은 그대로 둔다.
        /// </summary>
        public static void MigrateSavedBindings(InputActionAsset actions)
        {
            if (actions == null) return;
            var version = GameSettings.InputBindingsVersion;
            if (version >= KeyBindingRules.CurrentBindingVersion) return;

            var changed = false;
            var interact = actions.FindAction("Interact");
            if (interact != null)
            {
                for (var i = 0; i < interact.bindings.Count; i++)
                {
                    var binding = interact.bindings[i];
                    if (binding.isComposite || binding.isPartOfComposite) continue;
                    if (!KeyBindingRules.Normalize(binding.path).StartsWith("<keyboard>/", StringComparison.Ordinal)) continue;
                    if (!KeyBindingRules.ShouldResetSavedInteract(version, binding.overridePath)) continue;
                    interact.RemoveBindingOverride(i);
                    changed = true;
                }
            }

            // 새 기본값(빙의 Space, 상점 P)과 옛 저장(예: 이동을 Space·P로 지정, 빙의를 P로 지정)이 겹치면
            // 저장을 둔 줄의 저장을 지워 그 줄의 기본 키로 되돌린다. 겹침을 둔 채 저장하면 키 하나가 두 동작을 함께 실행한다.
            changed |= ResolveSavedDuplicates(actions);

            if (changed) GameSettings.InputOverridesJson = actions.SaveBindingOverridesAsJson();
            GameSettings.InputBindingsVersion = KeyBindingRules.CurrentBindingVersion;
        }

        /// <summary>
        /// 바꿀 수 있는 모든 줄의 실제 키를 비교해, 다른 줄과 키가 같고 저장(override)이 있는 줄의 저장을 지운다.
        /// 지운 줄이 있으면 true. 한 줄을 지우면 겹침이 풀릴 수 있어 줄마다 다시 비교한다.
        /// </summary>
        private static bool ResolveSavedDuplicates(InputActionAsset actions)
        {
            var removed = false;
            var count = KeyBindingRules.Rebindable.Length;
            for (var row = 0; row < count; row++)
            {
                if (!TryFindBinding(actions, row, out var action, out var index)) continue;
                var binding = action.bindings[index];
                if (string.IsNullOrEmpty(binding.overridePath)) continue;
                var path = KeyBindingRules.Normalize(binding.effectivePath);
                for (var other = 0; other < count; other++)
                {
                    if (other == row || !TryFindBinding(actions, other, out var otherAction, out var otherIndex)) continue;
                    if (KeyBindingRules.Normalize(otherAction.bindings[otherIndex].effectivePath) != path) continue;
                    action.RemoveBindingOverride(index);
                    removed = true;
                    break;
                }
            }

            return removed;
        }

        /// <summary>
        /// row 줄에 키를 배정한다(키 바꾸기가 새 키를 받았을 때와 시험에서 부른다). 규칙에 걸리면 바꾸지 않고 안내를 띄운 뒤 false.
        /// </summary>
        public bool TryAssignKey(int row, string path)
        {
            if (!TryFindBinding(row, out var action, out var index)) return false;
            var verdict = KeyBindingRules.Check(path, row, CurrentPaths());
            if (verdict != KeyBindingRules.Verdict.Ok)
            {
                SetText(keyHintText, KeyBindingRules.Message(verdict));
                RefreshKeys();
                return false;
            }

            action.ApplyBindingOverride(index, path);
            SaveBindings();
            SetText(keyHintText, keyHint);
            RefreshKeys();
            return true;
        }

        /// <summary>지금 row 줄의 키 경로(바꿨으면 바꾼 키).</summary>
        public string GetKeyPath(int row) => TryFindBinding(row, out var action, out var index) ? action.bindings[index].effectivePath : string.Empty;

        public void ResetKeys()
        {
            CancelRebind();
            if (inputActions == null) return;
            inputActions.RemoveAllBindingOverrides();
            SaveBindings();
            SetText(keyHintText, keyHint);
            RefreshKeys();
        }

        private void StartRebind(int row)
        {
            if (!IsOpen || IsRebinding || !TryFindBinding(row, out var action, out var index)) return;
            rebindingRow = row;
            rebindingActionWasEnabled = action.enabled;
            if (rebindingActionWasEnabled) action.Disable(); // 바꾸는 동안 게임 입력으로 쓰지 않는다.
            var previous = action.bindings[index].overridePath;

            SetText(keyRows[row].keyText, listeningText);
            if (keyRows[row].button != null && keyCapListening != null && keyRows[row].button.targetGraphic is Image image)
                image.sprite = keyCapListening;

            rebinding = action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(operation =>
                {
                    // 받은 키를 규칙으로 다시 본다. 걸리면 이전 키로 되돌린다.
                    var chosen = action.bindings[index].effectivePath;
                    if (string.IsNullOrEmpty(previous)) action.RemoveBindingOverride(index);
                    else action.ApplyBindingOverride(index, previous);
                    FinishRebind(action);
                    TryAssignKey(row, chosen);
                })
                .OnCancel(_ => FinishRebind(action))
                .Start();
        }

        private void FinishRebind(InputAction action)
        {
            rebinding?.Dispose();
            rebinding = null;
            rebindEndedFrame = Time.frameCount;
            if (rebindingActionWasEnabled && action != null && !action.enabled) action.Enable();
            rebindingActionWasEnabled = false;
            rebindingRow = -1;
            RefreshKeys();
        }

        private void CancelRebind()
        {
            if (rebinding == null) return;
            rebinding.Cancel();
            // Cancel이 OnCancel을 부르지 않은 경우에도 정리한다.
            if (rebinding != null) FinishRebind(null);
        }

        private bool TryFindBinding(int row, out InputAction action, out int index) =>
            TryFindBinding(inputActions, row, out action, out index);

        private static bool TryFindBinding(InputActionAsset actions, int row, out InputAction action, out int index)
        {
            action = null;
            index = -1;
            if (actions == null || row < 0 || row >= KeyBindingRules.Rebindable.Length) return false;
            var entry = KeyBindingRules.Rebindable[row];
            action = actions.FindAction(entry.Action);
            if (action == null) return false;

            var bindings = action.bindings;
            var wanted = KeyBindingRules.Normalize(entry.DefaultPath);
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isComposite) continue;
                var partMatches = entry.Part == null ? !binding.isPartOfComposite : binding.isPartOfComposite && binding.name == entry.Part;
                if (partMatches && KeyBindingRules.Normalize(binding.path) == wanted)
                {
                    index = i;
                    return true;
                }
            }

            return false;
        }

        private List<string> CurrentPaths()
        {
            var paths = new List<string>(KeyBindingRules.Rebindable.Length);
            for (var i = 0; i < KeyBindingRules.Rebindable.Length; i++) paths.Add(GetKeyPath(i));
            return paths;
        }

        private void SaveBindings()
        {
            if (inputActions != null) GameSettings.InputOverridesJson = inputActions.SaveBindingOverridesAsJson();
        }

        // ---------------------------------------------------------------- 표시

        private void RefreshAll()
        {
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(GameSettings.BgmVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            SetText(bgmValueText, GameSettings.FormatPercent(GameSettings.BgmVolume));
            SetText(sfxValueText, GameSettings.FormatPercent(GameSettings.SfxVolume));
            if (hudOpacitySlider != null) hudOpacitySlider.SetValueWithoutNotify(GameSettings.HudBackgroundTransparency);
            SetText(hudOpacityValueText, GameSettings.FormatPercent(GameSettings.HudBackgroundTransparency));
            SetText(creditsText, BgmCredits.BuildText());
            SetText(keyHintText, keyHint);
            RefreshKeys();
            RefreshStory();
            RefreshMonologue();
        }

        private void RefreshKeys()
        {
            for (var i = 0; i < keyRows.Length; i++)
            {
                if (i == rebindingRow) continue;
                SetText(keyRows[i].keyText, KeyName(GetKeyPath(i)));
                if (i < keyRowSprites.Length && keyRowSprites[i] != null && keyRows[i].button != null
                    && keyRows[i].button.targetGraphic is Image image)
                    image.sprite = keyRowSprites[i];
            }
        }

        private void RefreshStory() => SetText(storyToggleText, GameSettings.StoryEnabled ? "켜짐" : "꺼짐");

        private void RefreshMonologue() => SetText(monologueToggleText, Player.SoulMonologueSettings.Enabled ? "켜짐" : "꺼짐");

        /// <summary>키 경로를 화면 글자로(예: "&lt;Keyboard&gt;/w" → "W").</summary>
        public static string KeyName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "-";
            var name = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return string.IsNullOrEmpty(name) ? "-" : name.ToUpperInvariant();
        }

        private void OnStateChanged(GameState before, GameState after)
        {
            // 게임이 시작되거나 결과 화면으로 가면 닫는다. 일시정지 메뉴가 풀려 PLAY가 되는 경우도 닫는다.
            if (IsOpen && !CanOpen(after, gameFlow.IsPausedFor(PauseReason.Menu))) Close();
        }

        private static void SetText(Text text, string value)
        {
            if (text != null) text.text = value;
        }
    }
}
