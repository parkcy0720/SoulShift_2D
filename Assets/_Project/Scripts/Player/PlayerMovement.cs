using System;
using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// WASD 8방향 이동. 입력은 Update에서 읽고, 실제 이동은 FixedUpdate에서 Rigidbody2D로 처리한다.
    /// 이동속도는 Inspector 기본값을 쓰고, 육체·영혼 전환 시 PlayerStateController가 SetMoveSpeed로 바꾼다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMovement : MonoBehaviour
    {
        [Tooltip("InputSystem_Actions의 Player/Move 액션을 연결한다.")]
        [SerializeField] private InputActionReference moveAction;

        [Tooltip("초당 이동 거리(유닛). 1유닛 = 32px.")]
        [SerializeField, Min(0f)] private float moveSpeed = 4f;

        private Rigidbody2D body;
        private PlayerStateController player;
        private Vector2 moveInput;
        private float statusSpeedMultiplier = 1f;
        private Vector2 statusVelocity;

        // 스킬이 요청하는 이동 속도 배율(요청자별). 곱해서 적용하며 해제하면 즉시 원복된다(#364).
        private readonly Dictionary<object, float> skillSpeedMultipliers = new Dictionary<object, float>();
        private float skillSpeedMultiplier = 1f;
        private object rollOwner;
        private float rollSpeed;
        private Vector2 rollDirection;

        // 개발자 창 단축키(Ctrl + Shift + D)로 누른 D는 키를 뗄 때까지 이동 입력에서 뺀다(#393).
        // 창을 닫는 프레임에 정지가 풀려도 아직 누르고 있는 D 때문에 오른쪽으로 미끄러지지 않게 한다.
        private bool ignoreShortcutD;

        // 보스가 거는 끌어당김(#362). 걸려 있는 동안 입력·상태이상·구르기 속도 대신 목표 쪽 속도를 쓴다.
        private object pullOwner;
        private Vector2 pullTarget;
        private float pullSpeed;
        private float pullRemaining;
        private Vector2 pullVelocity;

        /// <summary>끌어당김이 끝났을 때(source, 이유). 호출자가 도착·만료를 알 수 있다.</summary>
        public event Action<object, PullEndReason> PullEnded;

        /// <summary>현재 입력 방향(길이 0~1). 정지 중이면 Vector2.zero.</summary>
        public Vector2 MoveInput => moveInput;

        /// <summary>마지막으로 움직인 방향. 8방향 애니메이션 선택에 사용한다.</summary>
        public Vector2 FacingDirection { get; private set; } = Vector2.down;

        public float MoveSpeed => moveSpeed;

        /// <summary>입력 이동에 상태이상(기절·둔화)을 곱하고 밀쳐내기 속도를 더한, 이번 물리 프레임에 적용할 속도.</summary>
        public Vector2 DesiredVelocity => PlayerPauseRule.IsPlayerControlLocked() || IsMovementLocked
            ? Vector2.zero : IsPulled ? pullVelocity : BaseVelocity * statusSpeedMultiplier + statusVelocity;

        // 빙의 연출 중이거나 죽은 뒤(사망 슬로우 #625)에는 입력·밀림·끌림 모두 움직이지 않는다.
        private bool IsMovementLocked => player != null && (player.IsPossessionAnimating || player.IsGameOverRequested);

        /// <summary>스킬이 요청한 이동 속도 배율들의 곱(요청이 없으면 1).</summary>
        public float SkillSpeedMultiplier => skillSpeedMultiplier;

        /// <summary>구르기 중인지. 구르기 중에는 WASD가 방향만 즉시 정하고 속도는 구르기 속도를 쓴다.</summary>
        public bool IsRolling => rollOwner != null;

        /// <summary>구르기 진행 방향(길이 1). 구르기 중이 아니면 (0, 0).</summary>
        public Vector2 RollDirection => IsRolling ? rollDirection : Vector2.zero;

        /// <summary>끌어당김을 받는 중인지. 끌리는 동안은 입력·기절·둔화·구르기보다 끌림이 우선한다.</summary>
        public bool IsPulled => pullOwner != null;

        private Vector2 BaseVelocity => IsRolling
            ? rollDirection * rollSpeed
            : moveInput * moveSpeed * skillSpeedMultiplier;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            player = GetComponent<PlayerStateController>();
        }

        private void OnEnable()
        {
            if (moveAction != null)
            {
                moveAction.action.Enable();
            }
            else
            {
                Debug.LogError($"{name}: PlayerMovement의 Move Action이 비어 있습니다.", this);
            }
        }

        private void OnDisable()
        {
            moveInput = Vector2.zero;
            ClearSkillMovement();
            body.linearVelocity = Vector2.zero;
        }

        private void Update()
        {
            if (moveAction == null) return;

            var keyboard = Keyboard.current;
            TrackShortcutD(keyboard);

            // timeScale이 0이어도 Update는 계속 돌기 때문에, 정지 중에는 입력을 비우고 방향은 그대로 둔다.
            if (PlayerPauseRule.IsPlayerControlLocked() || IsMovementLocked)
            {
                moveInput = Vector2.zero;
                body.linearVelocity = Vector2.zero;
                return;
            }

            // 키보드 대각선 입력은 (1,1)이 되므로 길이를 1로 제한해 직선과 같은 속도로 맞춘다.
            var rawInput = moveAction.action.ReadValue<Vector2>();
            if (ignoreShortcutD) rawInput = WithoutShortcutD(rawInput, keyboard);
            moveInput = PlayerInputReversal.Apply(Vector2.ClampMagnitude(rawInput, 1f)); // 영혼 사냥꾼 입력 반전(#555)

            if (moveInput.sqrMagnitude > 0.01f)
            {
                FacingDirection = moveInput.normalized;
                // 구르기는 입력이 있는 프레임에 방향을 바로 바꾼다. 입력이 없으면 가던 방향을 유지한다.
                if (IsRolling) rollDirection = moveInput.normalized;
            }
        }

        private void FixedUpdate()
        {
            if (IsPulled) TickPull(Time.fixedDeltaTime);
            body.linearVelocity = DesiredVelocity;
        }

        // D를 Ctrl + Shift와 함께 누른 순간부터 D를 뗄 때까지 단축키 입력으로 본다.
        // D를 먼저 누르고 이동하던 중 Ctrl + Shift를 누른 경우는 단축키가 아니므로 이동을 유지한다.
        private void TrackShortcutD(Keyboard keyboard)
        {
            if (keyboard == null || !keyboard.dKey.isPressed)
            {
                ignoreShortcutD = false;
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // 릴리스 빌드에는 개발자 창이 없으므로 D를 빼지 않는다.
            if (DeveloperShortcut.WasPressedThisFrame(keyboard)) ignoreShortcutD = true;
#endif
        }

        /// <summary>
        /// 키보드가 만든 이동 입력에서 D만 뺀 값을 다시 계산한다. 키 목록은 InputSystem_Actions의 Move(WASD·방향키)와 같다.
        /// 게임패드 등 다른 장치가 입력을 만들었으면 그대로 둔다.
        /// </summary>
        private Vector2 WithoutShortcutD(Vector2 rawInput, Keyboard keyboard)
        {
            if (keyboard == null || !(moveAction.action.activeControl?.device is Keyboard)) return rawInput;

            float x = (keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            var input = new Vector2(x, y);
            return input.sqrMagnitude > 1f ? input.normalized : input;
        }

        private void OnCollisionEnter2D(Collision2D collision) => BounceOffWall(collision);
        private void OnCollisionStay2D(Collision2D collision) => BounceOffWall(collision);

        // 구르는 중 벽·장애물(적 제외)에 부딪히면 법선 기준으로 방향을 바꿔 남은 시간 동안 계속 구른다(#299).
        private void BounceOffWall(Collision2D collision)
        {
            if (!IsRolling || collision.collider.gameObject.layer == LayerMask.NameToLayer("Enemy")) return;
            for (var i = 0; i < collision.contactCount; i++)
            {
                var normal = collision.GetContact(i).normal;
                if (Vector2.Dot(rollDirection, normal) >= -0.1f) continue;
                rollDirection = Vector2.Reflect(rollDirection, normal).normalized;
                return;
            }
        }

        // 정지 중에는 제자리에 멈추고 시간도 세지 않는다. 도착·만료되면 같은 프레임부터 일반 이동으로 돌아간다.
        private void TickPull(float deltaTime)
        {
            if (PlayerPauseRule.IsPlayerControlLocked())
            {
                pullVelocity = Vector2.zero;
                return;
            }

            pullRemaining -= deltaTime;
            pullVelocity = PlayerPullRules.Velocity(body.position, pullTarget, pullSpeed, deltaTime,
                PlayerPullRules.DefaultArriveRadius, out var arrived);
            if (arrived) EndPullInternal(PullEndReason.Arrived);
            else if (pullRemaining <= 0f) EndPullInternal(PullEndReason.Expired);
        }

        /// <summary>재시작 시 입력과 방향을 처음 상태로 되돌린다. 이동 속도는 PlayerStateController가 정한다.</summary>
        public void ResetForNewRun()
        {
            moveInput = Vector2.zero;
            FacingDirection = Vector2.down;
            statusSpeedMultiplier = 1f;
            statusVelocity = Vector2.zero;
            ClearSkillMovement();
            PlayerInputReversal.Clear(); // 새 판에서 입력 반전 해제(#555)
        }

        /// <summary>
        /// source가 target 쪽으로 speed(유닛/초)로 최대 maxSeconds 동안 끌어당긴다. 맵 경계·장애물은 Rigidbody2D 충돌이 막는다.
        /// 같은 source는 값만 갱신하고, 다른 source는 이전 끌림을 대체한다(Replaced). 형태별 허용 여부는 PlayerStatusEffects가 정한다.
        /// </summary>
        public bool BeginPull(object source, Vector2 target, float speed, float maxSeconds)
        {
            if (source == null || !PlayerPullRules.IsValid(target, speed, maxSeconds)) return false;

            if (pullOwner != null && !ReferenceEquals(pullOwner, source)) EndPullInternal(PullEndReason.Replaced);
            pullOwner = source;
            pullTarget = target;
            pullSpeed = speed;
            pullRemaining = maxSeconds;
            pullVelocity = Vector2.zero;
            return true;
        }

        /// <summary>source의 끌어당김을 끝낸다. source가 다르면 무시한다.</summary>
        public void EndPull(object source)
        {
            if (source == null || !ReferenceEquals(pullOwner, source)) return;
            EndPullInternal(PullEndReason.Cancelled);
        }

        /// <summary>누가 걸었든 끌어당김을 끝낸다. 기절·밀쳐내기·영혼 전환·재시작에서 호출된다.</summary>
        public void CancelPull()
        {
            if (pullOwner != null) EndPullInternal(PullEndReason.Cancelled);
        }

        private void EndPullInternal(PullEndReason reason)
        {
            var owner = pullOwner;
            pullOwner = null;
            pullSpeed = 0f;
            pullRemaining = 0f;
            pullVelocity = Vector2.zero;
            if (owner != null) PullEnded?.Invoke(owner, reason);
        }

        internal void FaceDirection(int index)
        {
            FacingDirection = DirectionFromIndex(index);
        }

        /// <summary>8방향 인덱스(아래부터 시계방향 S, SW, W, NW, N, NE, E, SE)를 길이 1의 방향 벡터로 바꾼다.</summary>
        internal static Vector2 DirectionFromIndex(int index)
        {
            float angle = index * (Mathf.PI / 4f);
            return new Vector2(-Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        /// <summary>순간이동 직후 호출된다(출발 위치, 도착 위치). 이펙트·효과음이 쓴다. 이동할 공간이 없으면 두 값이 같다.</summary>
        public event Action<Vector2, Vector2> Teleported;

        /// <summary>벽 앞에서 멈출 때 남기는 여유 거리(유닛). 충돌체가 벽에 파묻히지 않게 한다.</summary>
        private const float TeleportWallSkin = 0.02f;

        /// <summary>도착 지점이 적과 겹칠 때 뒤로 물러나며 다시 확인하는 간격(유닛).</summary>
        private const float TeleportBackOffStep = 0.1f;

        /// <summary>
        /// 지금 표시 중인 8방향으로 최대 maxDistance(유닛)만큼 순간이동한다(상점 순간이동, 01 §18.1).
        /// 벽·맵 경계(움직이지 않는 충돌체)는 직전까지만 가고, 살아 있는 적(움직이는 충돌체)은 통과한다.
        /// 이동할 공간이 전혀 없어도 사용은 성립해 true를 돌려준다(아이템 소비). 영혼 상태에서도 쓸 수 있다(막는 상품은 체력 포션뿐, 01 §18.1).
        /// 정지 중이거나 빙의 연출 중이거나 끌려가는 중이면 사용하지 않고 false를 돌려준다. 기절·구르기 중 허용 여부는 기획서에 없어 막지 않는다.
        /// </summary>
        public bool TryTeleport(float maxDistance, out Vector2 destination)
        {
            destination = body != null ? body.position : (Vector2)transform.position;
            if (!isActiveAndEnabled) return false; // 보스 등장 연출 등으로 이동 컴포넌트가 꺼져 있으면 쓰지 않는다.
            if (body == null || !(maxDistance > 0f) || float.IsInfinity(maxDistance)) return false;
            if (player == null || player.IsPossessionAnimating) return false;
            if (PlayerPauseRule.IsPlayerControlLocked() || IsPulled) return false;

            var origin = body.position;
            var direction = DirectionFromIndex(PlayerSpriteAnimator.DirectionIndex(FacingDirection));
            var distance = PlayerTeleportRules.ClearDistance(maxDistance, NearestWallDistance(direction, maxDistance), TeleportWallSkin);
            distance = BackOffFromMovingBodies(origin, direction, distance);
            destination = origin + direction * distance;

            if (distance > 0f)
            {
                body.position = destination;
                transform.position = destination; // 보간 중 잔상이 남지 않게 Transform도 같이 옮긴다.
            }

            Teleported?.Invoke(origin, destination);
            return true;
        }

        /// <summary>도착 지점이 적 같은 움직이는 충돌체와 겹치면, 겹치지 않는 가장 먼 지점까지 뒤로 물러난 거리를 돌려준다(01 §18.6).</summary>
        private float BackOffFromMovingBodies(Vector2 origin, Vector2 direction, float distance)
        {
            var own = GetComponent<Collider2D>();
            if (own == null) return distance;
            var bounds = own.bounds;
            var size = (Vector2)bounds.size;
            var offset = (Vector2)bounds.center - origin;
            var filter = new ContactFilter2D { useTriggers = false };
            var results = new List<Collider2D>(16); // 겹친 충돌체가 많아도 잘리지 않게 List로 받는다.
            for (var d = distance; d > 0f; d -= TeleportBackOffStep)
            {
                Physics2D.OverlapBox(origin + offset + direction * d, size, 0f, filter, results);
                var blocked = false;
                for (var i = 0; i < results.Count && !blocked; i++)
                {
                    var other = results[i];
                    if (other == null || other.attachedRigidbody == body) continue;
                    blocked = other.attachedRigidbody != null && other.attachedRigidbody.bodyType != RigidbodyType2D.Static;
                }

                if (!blocked) return d;
            }

            return 0f;
        }

        /// <summary>direction으로 maxDistance 안에서 가장 가까운 벽(움직이지 않는 충돌체)까지의 거리. 없으면 무한대.</summary>
        private float NearestWallDistance(Vector2 direction, float maxDistance)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            // 고정 크기 배열이면 앞의 적 충돌체가 칸을 채워 뒤의 벽이 빠지므로, 개수 제한이 없는 List로 받는다.
            var hits = new List<RaycastHit2D>(16);
            body.Cast(direction, filter, hits, maxDistance);
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < hits.Count; i++)
            {
                var rigidbody = hits[i].collider.attachedRigidbody;
                if (rigidbody != null && rigidbody.bodyType != RigidbodyType2D.Static) continue; // 적·투사체 등 움직이는 것은 통과
                nearest = Mathf.Min(nearest, hits[i].distance);
            }

            return nearest;
        }

        public void SetMoveSpeed(float speed)
        {
            moveSpeed = Mathf.Max(0f, speed);
        }

        /// <summary>
        /// 상태이상(PlayerStatusEffects)이 이동에 주는 영향. speedMultiplier는 입력 이동에 곱하고(기절 0·둔화 0~1),
        /// externalVelocity는 입력과 무관하게 더해지는 속도(밀쳐내기)다.
        /// </summary>
        public void SetStatusModifiers(float speedMultiplier, Vector2 externalVelocity)
        {
            statusSpeedMultiplier = Mathf.Clamp01(speedMultiplier);
            statusVelocity = externalVelocity;
        }

        /// <summary>
        /// 스킬이 입력 이동 속도에 곱할 배율을 요청한다. 같은 source가 다시 호출하면 값만 바꾼다.
        /// 배율은 0보다 큰 유한 값이어야 한다. 기절·둔화는 이 배율과 별개로 곱해진다.
        /// </summary>
        public bool SetSkillSpeedMultiplier(object source, float multiplier)
        {
            if (source == null || float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f) return false;

            skillSpeedMultipliers[source] = multiplier;
            RecalculateSkillSpeedMultiplier();
            return true;
        }

        /// <summary>source가 요청한 배율을 해제한다. 속도는 즉시 원복된다.</summary>
        public void ClearSkillSpeedMultiplier(object source)
        {
            if (source == null || !skillSpeedMultipliers.Remove(source)) return;
            RecalculateSkillSpeedMultiplier();
        }

        /// <summary>
        /// 구르기를 시작한다. 구르기 중에는 입력 크기와 상관없이 speed로 이동하고 WASD가 방향을 즉시 정한다.
        /// 맵 경계·장애물은 Rigidbody2D 충돌이 그대로 막는다. 이미 다른 요청자가 구르는 중이면 거부한다.
        /// </summary>
        public bool BeginRoll(object source, float speed, Vector2 initialDirection)
        {
            if (source == null || float.IsNaN(speed) || float.IsInfinity(speed) || speed <= 0f) return false;
            if (rollOwner != null && !ReferenceEquals(rollOwner, source)) return false;

            rollOwner = source;
            rollSpeed = speed;
            if (initialDirection.sqrMagnitude > 0.0001f) rollDirection = initialDirection.normalized;
            else if (rollDirection.sqrMagnitude < 0.0001f) rollDirection = FacingDirection;
            return true;
        }

        /// <summary>source의 구르기를 끝낸다. 일반 입력 이동으로 즉시 돌아간다.</summary>
        public void EndRoll(object source)
        {
            if (source == null || !ReferenceEquals(rollOwner, source)) return;
            rollOwner = null;
            rollSpeed = 0f;
            rollDirection = Vector2.zero;
        }

        /// <summary>모든 스킬 이동 요청(배율·구르기)을 해제한다. 재시작·비활성화에서 호출된다.</summary>
        public void ClearSkillMovement()
        {
            CancelPull();
            skillSpeedMultipliers.Clear();
            skillSpeedMultiplier = 1f;
            rollOwner = null;
            rollSpeed = 0f;
            rollDirection = Vector2.zero;
        }

        private void RecalculateSkillSpeedMultiplier()
        {
            var product = 1f;
            foreach (var value in skillSpeedMultipliers.Values) product *= value;
            skillSpeedMultiplier = product;
        }
    }
}
