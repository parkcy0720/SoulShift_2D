using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    public enum PossessionKind
    {
        FromSoul,
        FromBody
    }

    /// <summary>
    /// E 입력으로 가장 가까운 유효 시체에 빙의한다. 육체 전환 자체는 PlayerStateController.EnterBody가 수행하고,
    /// 이 컴포넌트는 시체 선택·유효 여부 재검사·소비만 맡는다.
    /// 유효 시체가 없을 때의 E(자발 이탈)와 E 우선순위는 미정이라 이 컴포넌트에서 처리하지 않는다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController))]
    public class PossessionSystem : MonoBehaviour
    {
        [Tooltip("InputSystem_Actions의 Player/Interact 액션(E 키)을 연결한다.")]
        [SerializeField] private InputActionReference possessAction;

        [Tooltip("이 거리(유닛) 안의 시체만 빙의할 수 있다. 기획 수치 미정이라 임시값. 1유닛 = 32px.")]
        [SerializeField, Min(0.1f)] private float possessRange = 2f;

        [Tooltip("시체 Trigger가 속한 레이어. 기본은 전체를 검사하고 IPossessableCorpse가 있는 것만 쓴다.")]
        [SerializeField] private LayerMask corpseLayers = ~0;

        // List 오버로드가 결과 수에 맞춰 확장한다. 매 탐색마다 재사용한다.
        private readonly List<Collider2D> hits = new List<Collider2D>(32);
        private PlayerStateController player;
        private ContactFilter2D filter;

        /// <summary>빙의에 성공한 직후 한 번 호출된다. 인자는 새 육체와 전환 경로. 능력 선택(C·D)이 사용한다.</summary>
        public event Action<BodyDefinition, PossessionKind> Possessed;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
        }

        private void OnEnable()
        {
            if (possessAction != null)
            {
                possessAction.action.Enable();
            }
            else
            {
                Debug.LogError($"{name}: PossessionSystem의 Possess Action이 비어 있습니다.", this);
            }
        }

        private void Update()
        {
            if (possessAction == null) return;
            if (!possessAction.action.WasPressedThisFrame()) return;

            TryPossess();
        }

        /// <summary>
        /// 가장 가까운 유효 시체에 빙의한다. 정지 중·게임 오버 요청 뒤·유효 시체가 없으면 false.
        /// </summary>
        public bool TryPossess()
        {
            if (PlayerPauseRule.IsGamePaused() || player.IsGameOverRequested) return false;

            var corpse = FindNearestCorpse();
            if (corpse == null) return false;

            // 시체가 만료되기 직전의 입력을 위해 소비 시점에 시체 쪽에서 다시 검사한다.
            var body = corpse.Body;
            if (!corpse.TryConsume()) return false;

            var kind = player.Form == PlayerForm.Body ? PossessionKind.FromBody : PossessionKind.FromSoul;
            if (!player.EnterBody(body))
            {
                Debug.LogWarning($"{name}: 시체를 소비했지만 육체 전환에 실패했습니다.", this);
                return false;
            }

            Debug.Log($"{name}: 빙의({kind}) → {body.Id}", this);
            Possessed?.Invoke(body, kind);
            return true;
        }

        /// <summary>범위 안의 유효 시체 중 가장 가까운 것. 없으면 null. 빙의 안내 표시(D)도 이 값을 쓸 수 있다.</summary>
        public IPossessableCorpse FindNearestCorpse()
        {
            filter.useTriggers = true;
            filter.useLayerMask = true;
            filter.layerMask = corpseLayers;

            Vector2 origin = transform.position;
            int count = Physics2D.OverlapCircle(origin, possessRange, filter, hits);

            IPossessableCorpse nearest = null;
            float nearestSqr = float.MaxValue;
            float rangeSqr = possessRange * possessRange;

            for (int i = 0; i < count; i++)
            {
                if (!hits[i].TryGetComponent(out IPossessableCorpse corpse)) continue;
                if (!corpse.IsPossessable || corpse.Body == null) continue;

                // OverlapCircle은 Collider 가장자리로도 검출하므로 중심 거리를 다시 검사한다.
                float sqr = (corpse.Position - origin).sqrMagnitude;
                if (sqr > rangeSqr) continue;
                if (sqr < nearestSqr)
                {
                    nearestSqr = sqr;
                    nearest = corpse;
                }
            }

            return nearest;
        }
    }
}
