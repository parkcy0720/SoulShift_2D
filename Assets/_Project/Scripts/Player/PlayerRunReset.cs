using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 새 런이 시작될 때(GameFlow.RunResetRequested) 플레이어를 처음 상태로 되돌린다.
    /// 상태 값은 PlayerStateController.ResetForNewRun이 정하고, 이 컴포넌트는 이동·위치까지 함께 맞춘다.
    /// 붕괴 수치와 애니메이션은 FormChanged(Soul)을 따라가므로 여기서 건드리지 않는다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerMovement), typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public sealed class PlayerRunReset : MonoBehaviour
    {
        private PlayerStateController player;
        private PlayerMovement movement;
        private Rigidbody2D body;
        private Vector2 startPosition;
        private GameFlow subscribedFlow;
        private bool started;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            movement = GetComponent<PlayerMovement>();
            body = GetComponent<Rigidbody2D>();
            startPosition = transform.position;
        }

        // GameFlow는 Awake에서 Instance를 정하므로 모든 Awake가 끝난 Start에서 구독한다.
        private void Start()
        {
            started = true;
            Subscribe();
        }

        private void OnEnable()
        {
            // 비활성화 뒤 다시 켜진 경우. 최초 활성화는 Start가 구독한다.
            if (started) Subscribe();
        }

        private void OnDisable()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= ResetRun;
            subscribedFlow = null;
        }

        private void Subscribe()
        {
            var flow = GameFlow.Instance;
            if (flow == null)
            {
                Debug.LogWarning($"{name}: GameFlow가 없어 재시작 초기화를 받을 수 없습니다.", this);
                return;
            }

            if (subscribedFlow == flow) return;
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= ResetRun;
            subscribedFlow = flow;
            flow.RunResetRequested += ResetRun;
        }

        /// <summary>플레이어 상태·이동·위치를 새 런 기준으로 되돌린다.</summary>
        public void ResetRun()
        {
            player.ResetForNewRun();
            movement.ResetForNewRun();
            body.linearVelocity = Vector2.zero;
            body.position = startPosition;
            transform.position = startPosition;
        }
    }
}
