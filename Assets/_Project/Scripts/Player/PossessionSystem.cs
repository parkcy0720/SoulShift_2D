using System;
using System.Collections.Generic;
using SoulShift.Bosses;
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
    /// 빙의 키(기본 Space, 설정에서 변경, #619) 입력을 처리한다. 아래 주석의 'E'는 이 키를 뜻한다. 가장 가까운 유효 시체에 빙의하고, 육체 상태에서 시체가 없으면 자발 이탈한다(HandleInteract).
    /// 육체 전환·소멸 자체는 PlayerStateController(EnterBody·LeaveBody)가 수행하고,
    /// 이 컴포넌트는 시체 선택·유효 여부 재검사·소비와 E 판정 순서만 맡는다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController))]
    public class PossessionSystem : MonoBehaviour
    {
        [Tooltip("InputSystem_Actions의 Player/Interact 액션(기본 Space 키)을 연결한다.")]
        [SerializeField] private InputActionReference possessAction;

        [Tooltip("이 거리(유닛) 안의 시체만 빙의할 수 있다. 기획 수치 미정이라 임시값. 1유닛 = 32px.")]
        [SerializeField, Min(0.1f)] private float possessRange = 2f;

        [Tooltip("시체 Trigger가 속한 레이어. 기본은 전체를 검사하고 IPossessableCorpse가 있는 것만 쓴다.")]
        [SerializeField] private LayerMask corpseLayers = ~0;

        // List 오버로드가 결과 수에 맞춰 확장한다. 매 탐색마다 재사용한다.
        private readonly List<Collider2D> hits = new List<Collider2D>(32);
        private PlayerStateController player;
        private ContactFilter2D filter;
        private PossessionEffect effect;
        private PossessionStacks stacks;
        private bool blockedLastFrame;
        private BossArrivalSequence bossArrival;
        private float nextArrivalSearch;

        /// <summary>육체 종류별 빙의 스택(#424). HUD·이펙트가 이 값을 읽고 이벤트를 구독한다.</summary>
        public PossessionStacks Stacks => stacks;

        /// <summary>빙의에 성공한 직후 한 번 호출된다. 인자는 새 육체와 전환 경로. 능력 선택(C·D)이 사용한다.</summary>
        public event Action<BodyDefinition, PossessionKind> Possessed;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            effect = GetComponent<PossessionEffect>();
            // 공용 Player 프리팹을 고치지 않고 코드로 붙인다. 이미 있으면 그 값(Inspector 시험값)을 쓴다.
            if (!TryGetComponent(out stacks)) stacks = gameObject.AddComponent<PossessionStacks>();
            if (!TryGetComponent<CorpsePossessionHighlight>(out _))
                gameObject.AddComponent<CorpsePossessionHighlight>();
            if (!TryGetComponent<PossessionStackFx>(out _))
                gameObject.AddComponent<PossessionStackFx>();
            // 상점 부활권(#420): 영혼 만료를 가로채 복귀한다. 빙의 연출을 재사용하므로 이 컴포넌트가 함께 붙인다.
            if (!TryGetComponent<ShopRevival>(out _))
                gameObject.AddComponent<ShopRevival>();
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
            // Space는 선택창·스토리의 확인 키이기도 하다(#619). 그 화면을 닫아 정지가 풀린 같은 프레임의 입력이
            // 빙의·자발 이탈로 넘어오지 않게, 직전 프레임에 정지 중이었으면 이번 입력은 무시한다.
            var blockedNow = InteractionBlocked();
            var ignore = blockedNow || blockedLastFrame;
            blockedLastFrame = blockedNow;
            if (!possessAction.action.WasPressedThisFrame() || ignore) return;

            HandleInteract();
        }

        /// <summary>
        /// E 입력의 판정 순서(확정 2026-10-26, #53). 입력 분기는 이 함수 한 곳에서만 처리한다.
        /// 1) 범위 안에 유효 시체가 있으면 빙의한다. 영혼은 새 육체로, 육체는 직접 전환한다.
        /// 2) 열 수 있는 보스 상자도 범위 안에 있으면 더 가까운 쪽만 처리한다. 같은 거리면 빙의 우선(#422, §18.2).
        ///    상자만 있으면 자발 이탈 대신 상자를 열고, 영혼 상태에서도 연다. 상자 열기가 실패해도 이탈하지 않는다.
        /// 3) 둘 다 없고 육체 상태면 자발 이탈한다(몸 소멸, 스킬 1개 상실은 BodyDissolved를 받은 쪽이 처리).
        /// 4) 둘 다 없고 영혼 상태면 아무 동작도 하지 않는다.
        /// 정지 중·게임 오버 요청 뒤에는 모두 무시한다. 한 번의 호출에서 한 동작만 실행한다.
        /// </summary>
        public bool HandleInteract()
        {
            if (InteractionBlocked()) return false;

            var corpse = FindNearestCorpse();
            var chest = FindNearestChest();
            var origin = (Vector2)transform.position;

            var action = PossessionInteractionRules.Choose(
                corpse != null, corpse != null ? (corpse.Position - origin).sqrMagnitude : 0f,
                chest != null, chest != null ? (chest.Position - origin).sqrMagnitude : 0f,
                player.Form == PlayerForm.Body);

            switch (action)
            {
                case PossessionInteraction.Possess: return PossessCorpse(corpse);
                case PossessionInteraction.OpenChest: return chest.TryOpen();
                case PossessionInteraction.LeaveBody: return player.LeaveBody(BodyLeaveReason.Voluntary);
                default: return false;
            }
        }

        /// <summary>
        /// 지금 E를 누르면 시체 빙의나 상자 열기가 실행될 대상(외곽선 표시용). HandleInteract와 같은 판정 규칙을 쓴다.
        /// 자발 이탈·아무 동작 없음·연출 중·정지 중이면 null.
        /// </summary>
        public Component FindInteractionTarget()
        {
            if (InteractionBlocked()) return null;

            var corpse = FindNearestCorpse();
            var chest = FindNearestChest();
            var origin = (Vector2)transform.position;

            var action = PossessionInteractionRules.Choose(
                corpse != null, corpse != null ? (corpse.Position - origin).sqrMagnitude : 0f,
                chest != null, chest != null ? (chest.Position - origin).sqrMagnitude : 0f,
                player.Form == PlayerForm.Body);

            switch (action)
            {
                case PossessionInteraction.Possess: return corpse as Component;
                case PossessionInteraction.OpenChest: return chest as Component;
                default: return null;
            }
        }

        /// <summary>범위(빙의 거리와 같음) 안에서 열 수 있는 가장 가까운 보스 상자. 없으면 null.</summary>
        public IOpenableChest FindNearestChest()
        {
            filter.useTriggers = true;
            filter.useLayerMask = true;
            filter.layerMask = corpseLayers;

            Vector2 origin = transform.position;
            int count = Physics2D.OverlapCircle(origin, possessRange, filter, hits);

            IOpenableChest nearest = null;
            float nearestSqr = float.MaxValue;
            float rangeSqr = possessRange * possessRange;

            for (int i = 0; i < count; i++)
            {
                if (!hits[i].TryGetComponent(out IOpenableChest chest)) continue;
                if (!chest.CanOpen) continue;

                float sqr = (chest.Position - origin).sqrMagnitude;
                if (sqr > rangeSqr) continue;
                if (sqr < nearestSqr)
                {
                    nearestSqr = sqr;
                    nearest = chest;
                }
            }

            return nearest;
        }

        /// <summary>
        /// 가장 가까운 유효 시체에 빙의한다(자발 이탈은 하지 않는다).
        /// 정지 중·게임 오버 요청 뒤·유효 시체가 없으면 false.
        /// </summary>
        public bool TryPossess()
        {
            if (InteractionBlocked()) return false;

            var corpse = FindNearestCorpse();
            return corpse != null && PossessCorpse(corpse);
        }

        private bool InteractionBlocked() => PlayerPauseRule.IsPlayerControlLocked() || player.IsGameOverRequested
            || (effect != null && effect.IsPlaying) || IsBossDialogueActive();

        // 보스 등장·처치 대사가 나오는 동안은 빙의·자발 이탈·상자 열기를 모두 막는다. 보스 쪽 컴포넌트는 한 번 찾아 두고,
        // 없는 Scene에서는 1초에 한 번만 다시 찾는다(매 프레임 검색 방지).
        private bool IsBossDialogueActive()
        {
            if (bossArrival == null && Time.unscaledTime >= nextArrivalSearch)
            {
                nextArrivalSearch = Time.unscaledTime + 1f;
                bossArrival = FindFirstObjectByType<BossArrivalSequence>();
            }

            return bossArrival != null && bossArrival.isActiveAndEnabled && bossArrival.IsBossDialogueActive;
        }

        private bool PossessCorpse(IPossessableCorpse corpse)
        {
            // 시체가 만료되기 직전의 입력을 위해 소비 시점에 시체 쪽에서 다시 검사한다.
            // 소비에 실패해도 같은 입력으로 자발 이탈하지 않는다.
            var body = corpse.Body;
            var kind = player.Form == PlayerForm.Body ? PossessionKind.FromBody : PossessionKind.FromSoul;
            bool animated = effect != null && effect.WillPlayFor(body);
            var position = corpse.Position;
            var shot = animated ? PossessionEffect.CorpseShot.Capture(corpse as Component) : default;
            if (!corpse.TryConsume()) return false;

            // FormChanged 구독자가 전용 연출 여부를 알 수 있게 먼저 준비한다.
            if (animated) effect.Begin(body, kind, position, shot);

            // 스택을 먼저 기록해야 임계 도달 빙의가 보너스 반영 최대 HP로 시작한다(#424, §18.6).
            var stackRecord = stacks.RecordPossession(body);
            if (!player.EnterBody(body))
            {
                stacks.Undo(stackRecord);
                if (animated) effect.Cancel();
                Debug.LogWarning($"{name}: 시체를 소비했지만 육체 전환에 실패했습니다.", this);
                return false;
            }

            stacks.Announce(stackRecord);
            Debug.Log($"{name}: 빙의({kind}) → {body.Id} (스택 {stackRecord.NewStacks})", this);
            Possessed?.Invoke(body, kind);
            return true;
        }

        /// <summary>범위 안의 유효 시체 중 가장 가까운 것. 없으면 null. 빙의 안내 표시(D)도 이 값을 쓸 수 있다.</summary>
        public IPossessableCorpse FindNearestCorpse()
        {
            if (effect != null && effect.IsPlaying) return null;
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
