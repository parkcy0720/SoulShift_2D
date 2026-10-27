using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// PLAY 중 HUD를 표시한다. 플레이어 상태를 읽어 보여주기만 하고 게임 데이터는 바꾸지 않는다.
    /// 처치 수·코인·붕괴·패시브 슬롯은 이후 이슈에서 연결한다.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStateController player;

        [Header("Panel")]
        [SerializeField] private UIPanel hudPanel;

        [Header("육체 상태")]
        [SerializeField] private GameObject bodyGroup;
        [SerializeField] private Image portraitImage;
        [SerializeField] private Text bodyNameText;
        [Tooltip("Image Type을 Filled로 두면 fillAmount로 HP 비율을 표시한다.")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private Text hpText;

        [Tooltip("BodyDefinition에 초상화 필드가 확정되기 전까지 쓰는 임시 이미지.")]
        [SerializeField] private Sprite placeholderPortrait;

        [Header("영혼 상태")]
        [SerializeField] private GameObject soulGroup;
        [SerializeField] private Text soulTimeText;

        [Header("진행 시간 (선택)")]
        [Tooltip("비워 두면 시간 영역은 자리 표시(--:--)만 남는다.")]
        [SerializeField] private RunClock runClock;
        [SerializeField] private Text playTimeText;
        [SerializeField] private Text nextBossText;

        private bool subscribed;
        private bool hasRunClock;

        // 같은 초를 매 프레임 다시 쓰지 않도록 마지막으로 표시한 값을 기억한다.
        private int shownSoulSeconds = -1;
        private int shownPlaySeconds = -1;
        private int shownBossSeconds = -1;

        private void OnEnable()
        {
            if (!HasAllReferences())
            {
                return;
            }

            hasRunClock = HasRunClockReferences();

            gameFlow.StateChanged += OnStateChanged;
            player.FormChanged += OnFormChanged;
            player.HpChanged += OnHpChanged;
            subscribed = true;

            RefreshAll();
        }

        // 플레이어 Awake가 HUD의 OnEnable보다 늦게 실행될 수 있어, 첫 프레임 전에 한 번 더 맞춘다.
        private void Start()
        {
            if (subscribed)
            {
                RefreshAll();
            }
        }

        private void OnDisable()
        {
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            gameFlow.StateChanged -= OnStateChanged;
            player.FormChanged -= OnFormChanged;
            player.HpChanged -= OnHpChanged;
        }

        // 영혼 남은 시간과 진행 시간은 이벤트가 없어서 매 프레임 읽는다. 일시정지 중에는 값이 변하지 않아 그대로 유지된다.
        private void Update()
        {
            if (!subscribed)
            {
                return;
            }

            if (player.Form == PlayerForm.Soul)
            {
                RefreshSoulTime();
            }

            if (hasRunClock)
            {
                RefreshRunTime();
            }
        }

        // Inspector 연결이 빠졌을 때 어떤 항목이 비었는지 알려준다. 임시 초상화는 없어도 된다.
        private bool HasAllReferences()
        {
            var missing = new List<string>();
            Check(gameFlow, nameof(gameFlow), missing);
            Check(player, nameof(player), missing);
            Check(hudPanel, nameof(hudPanel), missing);
            Check(bodyGroup, nameof(bodyGroup), missing);
            Check(portraitImage, nameof(portraitImage), missing);
            Check(bodyNameText, nameof(bodyNameText), missing);
            Check(hpFillImage, nameof(hpFillImage), missing);
            Check(hpText, nameof(hpText), missing);
            Check(soulGroup, nameof(soulGroup), missing);
            Check(soulTimeText, nameof(soulTimeText), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError($"[HUDController] Inspector 참조가 없습니다: {string.Join(", ", missing)}", this);
            return false;
        }

        // 진행 시간 연결. 모두 비면 시간 없는 Scene으로 보고, 일부만 비면 경고 후 시간 표시만 끈다.
        private bool HasRunClockReferences()
        {
            var missing = new List<string>();
            Check(runClock, nameof(runClock), missing);
            Check(playTimeText, nameof(playTimeText), missing);
            Check(nextBossText, nameof(nextBossText), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            if (missing.Count < 3)
            {
                Debug.LogWarning($"[HUDController] 진행 시간 참조가 일부 없어 시간 표시를 끕니다: {string.Join(", ", missing)}", this);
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

        private void OnStateChanged(GameState previous, GameState next) => RefreshVisibility(next);
        private void OnFormChanged(PlayerForm form) => RefreshForm();
        private void OnHpChanged(float current, float max) => RefreshHp(current, max);

        private void RefreshAll()
        {
            RefreshVisibility(gameFlow.State);
            RefreshForm();

            if (hasRunClock)
            {
                shownPlaySeconds = -1;
                shownBossSeconds = -1;
                RefreshRunTime();
            }
        }

        // PAUSE에서도 HUD는 뒤에 남겨 둔다. START·SHOP·결과 화면에서는 숨긴다.
        private void RefreshVisibility(GameState state)
        {
            hudPanel.SetVisible(state == GameState.Play || state == GameState.Pause);
        }

        // 육체·영혼 중 한쪽 그룹만 켠다. 전환할 때마다 현재 값으로 다시 채워 이전 값이 남지 않게 한다.
        private void RefreshForm()
        {
            bool isBody = player.Form == PlayerForm.Body && player.CurrentBody != null;
            bodyGroup.SetActive(isBody);
            soulGroup.SetActive(!isBody);

            if (isBody)
            {
                bodyNameText.text = player.CurrentBody.DisplayName;
                portraitImage.sprite = placeholderPortrait;
                portraitImage.enabled = placeholderPortrait != null;
                RefreshHp(player.CurrentHp, player.MaxHp);
            }
            else
            {
                shownSoulSeconds = -1;
                RefreshSoulTime();
            }
        }

        private void RefreshHp(float current, float max)
        {
            hpFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            // 소수점 피해가 남아 있어도 HP 1 미만이 0으로 보이지 않도록 올림한다.
            hpText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }

        private void RefreshSoulTime()
        {
            int seconds = Mathf.CeilToInt(player.SoulTimeRemaining);
            if (seconds == shownSoulSeconds)
            {
                return;
            }

            shownSoulSeconds = seconds;
            soulTimeText.text = $"{seconds / 60}:{seconds % 60:00}";
        }

        // 진행 시간은 내림(0:00부터 증가), 다음 보스는 올림(도달 순간 0:00)으로 표시한다.
        private void RefreshRunTime()
        {
            int playSeconds = Mathf.FloorToInt(runClock.Elapsed);
            if (playSeconds != shownPlaySeconds)
            {
                shownPlaySeconds = playSeconds;
                playTimeText.text = RunClock.FormatTime(playSeconds);
            }

            // 최종 보스 시각이 지나면 다음 보스가 없으므로 표시를 비운다.
            int bossSeconds = runClock.HasNextBoss ? Mathf.CeilToInt(runClock.TimeUntilNextBoss) : -2;
            if (bossSeconds != shownBossSeconds)
            {
                shownBossSeconds = bossSeconds;
                nextBossText.text = runClock.HasNextBoss ? $"다음 보스 {RunClock.FormatTime(bossSeconds)}" : string.Empty;
            }
        }
    }
}
