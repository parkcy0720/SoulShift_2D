using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 빙의에 성공할 때마다 현재 HP를 조금 회복한다(#450, 2026-11-16 박서현 결정, 시험값).
    /// 빙의 담당 코드는 고치지 않고 공개 이벤트(PossessionSystem.Possessed)와 공개 회복 API(PlayerStateController.Heal)만 쓴다.
    /// 빙의 직후 히트스톱(#348)으로 시간이 멈춘 동안에는 Heal이 거부되므로, 시간이 다시 흐르면 그때 회복한다.
    /// 그 사이 영혼으로 돌아가거나 새 판이 시작되면 회복을 취소한다. 최대 HP를 넘지 않는 것은 Heal이 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PossessionHeal : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("비우면 같은 오브젝트에서 찾는다.")]
        [SerializeField] private PossessionSystem possession;

        [Tooltip("비우면 같은 오브젝트에서 찾는다.")]
        [SerializeField] private PlayerStateController player;

        [Tooltip("빙의할 때마다 회복하는 HP. 시험값 5(#450). 0이면 회복하지 않는다.")]
        [SerializeField, Min(0f)] private float healPerPossession = 5f;

        private float pending;
        private bool subscribed;

        /// <summary>아직 적용하지 못한 회복량. 시험용.</summary>
        public float PendingHeal => pending;

        private void OnEnable()
        {
            if (possession == null) possession = GetComponent<PossessionSystem>();
            if (player == null) player = GetComponent<PlayerStateController>();
            if (gameFlow == null || possession == null || player == null)
            {
                Debug.LogError("[PossessionHeal] Inspector 참조가 없습니다: gameFlow·possession·player", this);
                return;
            }

            possession.Possessed += OnPossessed;
            player.FormChanged += OnFormChanged;
            gameFlow.RunResetRequested += Cancel;
            subscribed = true;
        }

        private void OnDisable()
        {
            if (!subscribed) return;
            subscribed = false;
            possession.Possessed -= OnPossessed;
            player.FormChanged -= OnFormChanged;
            gameFlow.RunResetRequested -= Cancel;
            Cancel();
        }

        // 영혼→육체, 육체→육체 직접 빙의 모두 같은 양을 회복한다. 같은 프레임에 두 번 빙의해도 각각 더한다.
        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            if (healPerPossession <= 0f) return;
            pending += healPerPossession;
            TryApply();
        }

        private void Update()
        {
            if (pending > 0f) TryApply();
        }

        private void TryApply()
        {
            if (player.Form != PlayerForm.Body || player.CurrentHp <= 0f)
            {
                Cancel();
                return;
            }

            // 정지·히트스톱 중이면 다음 프레임에 다시 본다.
            if (!gameFlow.IsPlaying || Time.timeScale <= 0f) return;

            // 이미 최대 HP면 더할 것이 없으므로 회복량을 버린다(물약처럼 남겨 두지 않는다).
            player.Heal(pending);
            pending = 0f;
        }

        // 영혼으로 돌아가면 이번 빙의 회복은 사라진다. 육체→육체 전환은 새 빙의 이벤트가 따로 더한다.
        private void OnFormChanged(PlayerForm form)
        {
            if (form != PlayerForm.Body) Cancel();
        }

        private void Cancel() => pending = 0f;
    }
}
