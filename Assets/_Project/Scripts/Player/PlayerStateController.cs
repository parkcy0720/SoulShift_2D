using System;
using UnityEngine;

namespace SoulShift.Player
{
    public enum PlayerForm
    {
        Soul,
        Body
    }

    /// <summary>
    /// 플레이어의 육체·영혼 상태를 소유한다. 상태 전환은 이 컴포넌트에서만 수행한다.
    /// 1단계에서는 영혼 상태(시작, 무적, 제한 시간)만 다루고, 육체 전환은 빙의 작업에서 추가한다.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerStateController : MonoBehaviour
    {
        [Header("영혼")]
        [Tooltip("영혼 상태로 버틸 수 있는 시간(초). 넘기면 SoulTimeExpired가 발생한다.")]
        [SerializeField, Min(1f)] private float soulTimeLimit = 60f;

        [Tooltip("영혼 이동속도(유닛/초). 기획 수치 미정이라 임시값.")]
        [SerializeField, Min(0f)] private float soulMoveSpeed = 4f;

        private PlayerMovement movement;
        private float soulTimeRemaining;
        private bool soulTimeExpired;

        public PlayerForm Form { get; private set; }

        /// <summary>영혼은 피해·넉백·상태 이상을 받지 않는다. 전투 쪽은 피해 전에 이 값을 확인한다.</summary>
        public bool IsInvincible => Form == PlayerForm.Soul;

        /// <summary>영혼 상태의 남은 시간(초). 육체 상태에서는 의미 없다.</summary>
        public float SoulTimeRemaining => soulTimeRemaining;

        public float SoulTimeLimit => soulTimeLimit;

        /// <summary>상태가 바뀐 뒤 한 번 호출된다.</summary>
        public event Action<PlayerForm> FormChanged;

        /// <summary>영혼 제한 시간이 끝났을 때 한 번만 호출된다. 게임 오버 처리는 GameFlow가 맡는다.</summary>
        public event Action SoulTimeExpired;

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
        }

        private void Start()
        {
            ResetForNewRun();
        }

        private void Update()
        {
            if (Form != PlayerForm.Soul || soulTimeExpired) return;

            // Time.deltaTime은 timeScale이 0이면 0이므로 일시정지 중에는 줄지 않는다.
            soulTimeRemaining = Mathf.Max(0f, soulTimeRemaining - Time.deltaTime);

            if (soulTimeRemaining <= 0f)
            {
                soulTimeExpired = true;
                Debug.Log($"{name}: 영혼 제한 시간 만료", this);
                SoulTimeExpired?.Invoke();
            }
        }

        /// <summary>런 시작·재시작 시 영혼 상태로 초기화한다.</summary>
        public void ResetForNewRun()
        {
            EnterSoul();
        }

        private void EnterSoul()
        {
            Form = PlayerForm.Soul;
            soulTimeRemaining = soulTimeLimit;
            soulTimeExpired = false;
            movement.SetMoveSpeed(soulMoveSpeed);
            FormChanged?.Invoke(Form);
        }
    }
}
