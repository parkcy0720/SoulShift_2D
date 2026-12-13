using System;
using SoulShift.Skills;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 시간 종료 사망의 정책 한 곳(#685, AD-Q53). 값은 여기서만 정한다.
    /// </summary>
    public static class PlayerTimeOverPolicy
    {
        /// <summary>
        /// 시간 종료 사망이 부활권을 소비하는지. 미정(PR 질문)이라 임시로 false: 부활권은 영혼 시간 만료에만 반응하므로
        /// "무조건 사망"과 맞게 쓰지 않고 그대로 남긴다. true로 바꾸면 사망 처리 때 부활권 1개를 차감만 한다(복귀는 하지 않는다).
        /// </summary>
        public const bool ConsumesRevivalTicket = false;

        public static bool ShouldConsumeRevivalTicket(int tickets) => ConsumesRevivalTicket && tickets >= ShopRevivalPolicy.TicketsPerExpiry;
    }

    /// <summary>
    /// 시간 종료 사망 API(#685, AD-Q53·AD-Q59). 3보스(중간 보스 2명·영혼 사냥꾼)의 시간이 끝나 보스 점프 일격이 플레이어에 닿는 순간
    /// <see cref="Kill(string)"/>을 부르면 육체·영혼(무적) 모두 무조건 사망 처리하고 기존 게임 오버로 보낸다.
    /// 점프 동작·시작 신호·타이머는 B·D 영역이고 이 컴포넌트는 플레이어 쪽 사망·소리·훅만 맡는다.
    /// PlayerStateController가 코드로 붙이므로 Player 프리팹은 수정하지 않는다. 재시작 시 상태를 따로 갖지 않는다(사망 확정 값은 PlayerStateController.ResetForNewRun이 비운다).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed class PlayerTimeOverDeath : MonoBehaviour
    {
        /// <summary>점프 시작 소리 ID(AD-Q59). 클립은 Audio/Resources/SoulSfx/boss.timeover_jump 로 넣으면 된다(없으면 무음).</summary>
        public const string JumpSfxId = "boss.timeover_jump";

        /// <summary>착지 타격 소리 ID(AD-Q59). 클립은 Audio/Resources/SoulSfx/boss.timeover_slam.</summary>
        public const string SlamSfxId = "boss.timeover_slam";

        [Header("사운드 슬롯")]
        [Tooltip("점프 시작음 ID. 비우면 소리 없음.")]
        [SerializeField] private string jumpSfxId = JumpSfxId;

        [Tooltip("착지 타격음 ID. Kill이 호출되는 순간(일격이 닿는 순간) 재생한다. 비우면 소리 없음.")]
        [SerializeField] private string slamSfxId = SlamSfxId;

        [SerializeField, Range(0f, 2f)] private float sfxGain = 1f;

        private PlayerStateController player;

        /// <summary>시간 종료 일격이 확정된 순간 한 번 호출된다(사유, 플레이어 위치). 착지 충격 이펙트 연결용 훅. PlayerTimeOverImpactFx가 구독한다.</summary>
        public event Action<string, Vector3> Struck;

        /// <summary>이 판에서 시간 종료 사망이 확정됐는지. 재시작하면 false로 돌아온다.</summary>
        public bool IsKilledByTimeOver { get; private set; }

        /// <summary>마지막으로 확정된 사유. 재시작하면 null.</summary>
        public string LastReason { get; private set; }

        /// <summary>씬의 플레이어에 붙은 인스턴스. 없으면 null.</summary>
        public static PlayerTimeOverDeath Instance { get; private set; }

        /// <summary>
        /// B가 보스 일격이 닿는 순간 부르는 진입점. 플레이어가 없거나 이미 게임 오버를 요청했으면 false.
        /// <paramref name="reason"/> 예: "시간 종료(영혼 사냥꾼)". 비우면 기본 문구.
        /// </summary>
        public static bool Kill(string reason)
        {
            var target = Instance;
            return target != null && target.KillNow(reason);
        }

        /// <summary>점프 시작 순간 B가 부르는 소리 재생 지점. 시간 종료 정지(PauseReason.TimeOver) 중에도 들리도록 연출용 경로(presentation)로 재생한다.</summary>
        public static void PlayJumpSound()
        {
            if (Instance != null) Instance.PlaySfx(Instance.jumpSfxId);
        }

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            Instance = this;
            if (!TryGetComponent<PlayerTimeOverImpactFx>(out _)) gameObject.AddComponent<PlayerTimeOverImpactFx>();
        }

        private void OnEnable()
        {
            Instance = this;
            player.FormChanged += OnFormChanged;
        }

        private void OnDisable()
        {
            if (player != null) player.FormChanged -= OnFormChanged;
            if (Instance == this) Instance = null;
        }

        // ResetForNewRun은 항상 EnterSoul → FormChanged(Soul)을 거치므로 게임 오버 요청이 풀린 상태에서만 표시를 지운다.
        private void OnFormChanged(PlayerForm form)
        {
            if (IsKilledByTimeOver && !player.IsGameOverRequested)
            {
                IsKilledByTimeOver = false;
                LastReason = null;
            }
        }

        /// <summary>인스턴스 진입점. 정책에 따라 부활권을 차감한 뒤 사망을 확정한다.</summary>
        public bool KillNow(string reason)
        {
            if (!player.KillByTimeOver(reason)) return false;

            IsKilledByTimeOver = true;
            LastReason = reason;
            if (PlayerTimeOverPolicy.ConsumesRevivalTicket) ConsumeTicket();
            PlaySfx(slamSfxId);
            Struck?.Invoke(reason, transform.position);
            return true;
        }

        private void ConsumeTicket()
        {
            var shop = FindFirstObjectByType<ShopInventory>();
            if (shop != null && PlayerTimeOverPolicy.ShouldConsumeRevivalTicket(shop.ResurrectionTickets)) shop.TryConsumeResurrectionTicket();
        }

        private void PlaySfx(string id)
        {
            if (PlayerTimeOverImpactFx.CanPresent(GameFlow.Instance) && !string.IsNullOrEmpty(id))
                SoulSfx.Play(id, sfxGain, true);
        }
    }
}
