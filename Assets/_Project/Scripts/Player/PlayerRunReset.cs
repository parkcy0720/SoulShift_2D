using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 새 런이 시작될 때(GameFlow.RunResetRequested) 플레이어를 처음 상태로 되돌린다.
    /// 상태 값은 PlayerStateController.ResetForNewRun이 정하고, 이 컴포넌트는 이동·위치까지 함께 맞춘다.
    /// 붕괴 수치와 애니메이션은 FormChanged(Soul)을 따라가므로 여기서 건드리지 않는다.
    /// 플레이어나 이 컴포넌트가 꺼져 있는 동안 시작한 새 런도 놓치지 않도록, 구독은 Start에서 한 번 하고 OnDestroy에서만 해제한다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerMovement), typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public sealed class PlayerRunReset : MonoBehaviour
    {
        private PlayerStateController player;
        private PlayerMovement movement;
        private Rigidbody2D body;
        private PlayerCollisionByForm collision;
        private Vector2 startPosition;
        private GameFlow subscribedFlow;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            movement = GetComponent<PlayerMovement>();
            body = GetComponent<Rigidbody2D>();
            collision = GetComponent<PlayerCollisionByForm>();
            startPosition = transform.position;
        }

        // GameFlow는 Awake에서 Instance를 정하므로 모든 Awake가 끝난 Start에서 구독한다.
        private void Start()
        {
            var flow = GameFlow.Instance;
            if (flow == null)
            {
                Debug.LogWarning($"{name}: GameFlow가 없어 재시작 초기화를 받을 수 없습니다.", this);
                return;
            }

            subscribedFlow = flow;
            flow.RunResetRequested += ResetRun;
        }

        private void OnDestroy()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= ResetRun;
            subscribedFlow = null;
        }

        /// <summary>플레이어 상태·이동·위치를 새 런 기준으로 되돌린다. 꺼진 상태에서도 호출될 수 있다.</summary>
        public void ResetRun()
        {
            player.ResetForNewRun();
            if (TryGetComponent<PossessionStacks>(out var stacks)) stacks.ResetForNewRun(); // 4종 빙의 스택 초기화(#424)
            if (TryGetComponent<PossessionSkinSweep>(out var sweep)) sweep.Cancel(); // 스킨 전환 연출 중 새 판이면 ghost를 바로 지운다(Reset 구독이 없을 때의 안전망)
            if (TryGetComponent<CollapseSystem>(out var collapse)) collapse.ResetForNewRun(); // 시험용 붕괴 고정 해제(#688)
            movement.ResetForNewRun();
            if (TryGetComponent<GolemRampageVisual>(out var rampage)) rampage.ResetForNewRun(); // 구르기 연출·먼지 즉시 정리(#299)
            if (collision != null) collision.ClearSkillPass();
            body.linearVelocity = Vector2.zero;
            body.position = startPosition;
            transform.position = startPosition;
        }
    }
}
