using System;
using System.Collections.Generic;
using System.Globalization;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>결과 화면 후보 항목(에셋 문서 순서). 실제로 보일 항목은 TBD-12라 Inspector 목록으로 고른다.</summary>
    public enum ResultStat { SurvivalTime, Kills, Coins, Bosses, LastBody }

    /// <summary>결과 카드 한 장의 화면 요소.</summary>
    [Serializable]
    public sealed class ResultStatCard
    {
        public ResultStat stat;
        public RectTransform root;
        public Image icon;
        public Text valueText;
    }

    [Serializable]
    public struct BodyIcon
    {
        [Tooltip("A의 BodyDefinition.Id (knight·mage·assassin·golem)")]
        public string bodyId;
        public Sprite sprite;
    }

    /// <summary>
    /// 게임 오버·클리어 결과 카드(FR-U06). 화면에 들어가는 순간 값을 한 번 읽어 고정한다.
    /// 재시작 초기화(RunResetRequested)는 다음 START에서 오므로 그 전에 읽은 값이 그대로 보인다.
    /// 처치한 보스·마지막 육체는 진행 중에 모아 두어야 해서, 화면이 숨겨져 있어도 Awake~OnDestroy 동안 구독한다.
    /// </summary>
    public class ResultScreenView : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("이 화면을 보여 주는 상태(GameOver 또는 Clear).")]
        [SerializeField] private GameState showOn = GameState.GameOver;

        [Header("데이터 (비우면 그 항목은 '-' 또는 숨김)")]
        [SerializeField] private RunClock runClock;
        [SerializeField] private PlayerStateController player;
        [SerializeField] private CoinWallet wallet;
        [SerializeField] private BossDirector bossDirector;

        [Tooltip("이번 런 처치 수. HUD와 같은 집계기를 읽는다. 비우면 처치 수 카드는 '-' 또는 숨김.")]
        [SerializeField] private RunKillCounter killCounter;

        [Header("표시 항목 (TBD-12)")]
        [Tooltip("보일 항목과 순서. 위 3개·아래 2개 순으로 가운데 정렬한다.")]
        [SerializeField] private ResultStat[] stats =
            { ResultStat.SurvivalTime, ResultStat.Kills, ResultStat.Coins, ResultStat.Bosses, ResultStat.LastBody };

        [Tooltip("켜면 데이터 연결이 없는 항목(집계기·보스 미배치 등)은 카드를 숨긴다. 끄면 '-'로 보인다.")]
        [SerializeField] private bool hideUnavailable = true;

        [Header("화면")]
        [SerializeField] private RectTransform statPanel;
        [SerializeField] private ResultStatCard[] cards = Array.Empty<ResultStatCard>();
        [SerializeField] private Sprite lastBodyFallbackIcon;
        [SerializeField] private BodyIcon[] bodyIcons = Array.Empty<BodyIcon>();

        [Header("배치(640x360 기준 px)")]
        [SerializeField] private int panelTop = 86;
        [SerializeField] private int panelPadding = 16;
        [SerializeField] private Vector2Int cardSize = new Vector2Int(88, 42);
        [SerializeField] private Vector2Int cardGap = new Vector2Int(10, 10);
        [SerializeField] private int panelWidth = 336;

        [Header("효과음 (믹서·볼륨은 사운드 연결 확정 전 임시값)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip enterClip;
        [SerializeField, Range(0f, 1f)] private float volume = 0.18f;

        private bool subscribed;
        private int bossesDefeated;
        private BodyDefinition lastBody;

        private void Awake()
        {
            if (gameFlow == null)
            {
                Debug.LogError("[ResultScreen] Inspector 참조가 없습니다: gameFlow", this);
                return;
            }

            gameFlow.StateChanged += OnStateChanged;
            gameFlow.RunResetRequested += OnRunReset;
            if (player != null) player.FormChanged += OnFormChanged;
            if (bossDirector != null) bossDirector.BossDefeated += OnBossDefeated;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed) return;
            subscribed = false;
            gameFlow.StateChanged -= OnStateChanged;
            gameFlow.RunResetRequested -= OnRunReset;
            if (player != null) player.FormChanged -= OnFormChanged;
            if (bossDirector != null) bossDirector.BossDefeated -= OnBossDefeated;
        }

        private void OnRunReset()
        {
            bossesDefeated = 0;
            lastBody = null;
        }

        // 빙의할 때마다 기억해 두면, 육체가 사라진 뒤 영혼으로 죽어도 마지막 육체를 보여 줄 수 있다.
        private void OnFormChanged(PlayerForm form)
        {
            if (form == PlayerForm.Body && player.CurrentBody != null) lastBody = player.CurrentBody;
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp) => bossesDefeated++;

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != showOn) return;
            if (player != null && player.Form == PlayerForm.Body && player.CurrentBody != null) lastBody = player.CurrentBody;
            Show();
            if (SoulSfx.IsAvailable) SoulSfx.Play(next == GameState.Clear ? "result.clear" : "result.game_over", volume * SoulSfx.LegacyVolumeToBankGain, true);
            else if (audioSource != null && enterClip != null) audioSource.PlayOneShot(enterClip, volume);
        }

        /// <summary>지금 값으로 카드를 채우고 배치한다. 확인용으로 외부에서도 부를 수 있다.</summary>
        public void Show()
        {
            var visible = new List<ResultStatCard>();
            foreach (var stat in stats)
            {
                var card = FindCard(stat);
                if (card == null || (hideUnavailable && !IsAvailable(stat))) continue;
                Fill(card);
                visible.Add(card);
            }

            foreach (var card in cards)
            {
                if (card.root != null) card.root.gameObject.SetActive(visible.Contains(card));
            }

            Layout(visible);
        }

        public bool IsAvailable(ResultStat stat)
        {
            switch (stat)
            {
                case ResultStat.SurvivalTime: return runClock != null;
                case ResultStat.Kills: return killCounter != null;
                case ResultStat.Coins: return wallet != null;
                case ResultStat.Bosses: return bossDirector != null;
                case ResultStat.LastBody: return player != null;
                default: return false;
            }
        }

        /// <summary>카드에 쓸 값 문자열. 데이터가 없으면 "-".</summary>
        public string ValueText(ResultStat stat)
        {
            if (!IsAvailable(stat)) return "-";
            switch (stat)
            {
                case ResultStat.SurvivalTime: return RunClock.FormatTime(runClock.Elapsed);
                // 집계기는 다음 런이 시작될 때 0으로 돌아가므로 결과 화면에서는 끝난 런의 값이 그대로다.
                case ResultStat.Kills: return killCounter.Count.ToString("N0", CultureInfo.InvariantCulture);
                case ResultStat.Coins: return wallet.Balance.ToString("N0", CultureInfo.InvariantCulture);
                case ResultStat.Bosses: return bossesDefeated.ToString(CultureInfo.InvariantCulture);
                case ResultStat.LastBody: return lastBody != null ? lastBody.DisplayName : "-";
                default: return "-";
            }
        }

        private void Fill(ResultStatCard card)
        {
            if (card.valueText != null) card.valueText.text = ValueText(card.stat);
            if (card.stat != ResultStat.LastBody || card.icon == null) return;

            // 마지막 육체 카드는 실제 육체 아이콘으로 바꾼다. 없으면 기본 아이콘.
            var sprite = lastBodyFallbackIcon;
            if (lastBody != null)
            {
                foreach (var body in bodyIcons)
                {
                    if (string.Equals(body.bodyId, lastBody.Id, StringComparison.Ordinal) && body.sprite != null)
                    {
                        sprite = body.sprite;
                        break;
                    }
                }
            }

            card.icon.sprite = sprite;
        }

        /// <summary>
        /// 위 줄 최대 3장, 아래 줄 나머지. 줄마다 가운데 정렬하고 패널 높이를 줄 수에 맞춘다.
        /// 기준점이 화면 위 가운데라 x는 중심 오프셋이다. 카드 폭·간격이 짝수라 좌표가 정수로 떨어진다.
        /// </summary>
        private void Layout(List<ResultStatCard> visible)
        {
            var rows = visible.Count == 0 ? 0 : visible.Count <= 3 ? 1 : 2;
            for (var index = 0; index < visible.Count; index++)
            {
                var row = index < 3 ? 0 : 1;
                var inRow = row == 0 ? Mathf.Min(visible.Count, 3) : visible.Count - 3;
                var column = row == 0 ? index : index - 3;
                var rowWidth = inRow * cardSize.x + (inRow - 1) * cardGap.x;
                var x = -rowWidth / 2 + column * (cardSize.x + cardGap.x) + cardSize.x / 2;
                var y = panelTop + panelPadding + row * (cardSize.y + cardGap.y);
                var rect = visible[index].root;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(x, -y);
                rect.sizeDelta = cardSize;
            }

            if (statPanel == null) return;
            statPanel.gameObject.SetActive(rows > 0);
            var height = panelPadding * 2 + rows * cardSize.y + Mathf.Max(0, rows - 1) * cardGap.y;
            statPanel.anchorMin = statPanel.anchorMax = statPanel.pivot = new Vector2(0.5f, 1f);
            statPanel.anchoredPosition = new Vector2(0f, -panelTop);
            statPanel.sizeDelta = new Vector2(panelWidth, height);
        }

        private ResultStatCard FindCard(ResultStat stat)
        {
            foreach (var card in cards)
            {
                if (card != null && card.stat == stat) return card;
            }

            return null;
        }
    }
}
