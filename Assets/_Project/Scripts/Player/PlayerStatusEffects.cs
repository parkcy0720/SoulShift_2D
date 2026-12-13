using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 육체가 적 스킬에서 받는 기절·둔화·밀쳐내기(FR-P10). 영혼과 무적 중(빙의 연출)에는 받지 않는다.
    /// 적·스킬 쪽은 이 컴포넌트의 Apply 함수만 호출한다. 이동에 미치는 영향은 PlayerMovement.SetStatusModifiers 한 곳으로 전달한다.
    /// 시간은 Time.deltaTime으로 세므로 일시정지 중에는 지속 시간도 함께 멈춘다.
    /// 수치(기절 시간·둔화율·밀쳐내기 거리)는 호출하는 스킬이 정한다(게임 규칙 9.1절).
    /// </summary>
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerMovement))]
    [DisallowMultipleComponent]
    public sealed class PlayerStatusEffects : MonoBehaviour, IPlayerPullReceiver
    {
        /// <summary>밀쳐내기 시간을 따로 주지 않을 때 쓰는 기본값(초).</summary>
        public const float DefaultKnockbackSeconds = 0.15f;

        private PlayerStateController player;
        private PlayerMovement movement;

        private float stunRemaining;
        private float slowRemaining;
        private float slowMultiplier = 1f;
        private float mapSlowMultiplier = 1f;
        private float knockbackRemaining;
        private Vector2 knockbackVelocity;
        private int knockbackSerial;

        public bool IsStunned => stunRemaining > 0f;
        public bool IsSlowed => slowRemaining > 0f;

        /// <summary>맵 환경의 지속 둔화 여부. 시간제 IsSlowed와 별개로 조회한다.</summary>
        public bool IsMapSlowed => mapSlowMultiplier < 1f;
        public bool IsKnockedBack => knockbackRemaining > 0f;

        /// <summary>밀려나는 방향(길이 1). 밀려나는 중이 아니면 (0, 0).</summary>
        public Vector2 KnockbackDirection => IsKnockedBack ? knockbackVelocity.normalized : Vector2.zero;

        /// <summary>밀쳐내기가 새로 걸릴 때마다 1씩 늘어난다. 표시가 연속 밀쳐내기를 새로 재생하는 기준이다.</summary>
        public int KnockbackSerial => knockbackSerial;

        /// <summary>현재 둔화로 곱해지는 이동 속도 배율(둔화 중이 아니면 1).</summary>
        public float SlowMultiplier => IsSlowed ? slowMultiplier : 1f;

        /// <summary>맵 환경 효과(공포 묘지, #550)가 거는 지속 둔화 배율(없으면 1). 시간으로 끝나지 않고 맵 효과가 직접 해제한다.</summary>
        public float MapSlowMultiplier => mapSlowMultiplier;

        /// <summary>이동 속도에 실제로 곱해지는 배율. 시간 둔화와 맵 둔화가 겹쳐도 곱하지 않고 더 강한(작은) 하나만 쓴다.</summary>
        public float EffectiveSlowMultiplier => Mathf.Min(SlowMultiplier, mapSlowMultiplier);

        public bool IsPulled => movement != null && movement.IsPulled;

        private bool CanReceive =>
            player.Form == PlayerForm.Body && !player.IsInvincible && !player.IsGameOverRequested;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            movement = GetComponent<PlayerMovement>();
        }

        private void OnEnable()
        {
            player.FormChanged += OnFormChanged;
        }

        private void OnDisable()
        {
            player.FormChanged -= OnFormChanged;
            ClearAll();
            ClearMapSlow();
        }

        private void Update()
        {
            if (PlayerPauseRule.IsPlayerControlLocked()) return;
            Tick(Time.deltaTime);
        }

        /// <summary>이동할 수 없게 만든다. 이미 기절 중이면 남은 시간이 더 긴 쪽을 따른다.</summary>
        public bool ApplyStun(float seconds)
        {
            if (!CanReceive || seconds <= 0f) return false;

            stunRemaining = Mathf.Max(stunRemaining, seconds);
            movement.CancelPull();
            Push();
            return true;
        }

        /// <summary>이동 속도를 줄인다. speedMultiplier는 0보다 크고 1 이하인 배율이며 0.7이면 30% 느려진다.
        /// 이미 둔화 중이면 더 강한(작은) 배율과 더 긴 시간을 따르고 곱해지지는 않는다.</summary>
        public bool ApplySlow(float speedMultiplier, float seconds)
        {
            if (!CanReceive || seconds <= 0f || speedMultiplier <= 0f || speedMultiplier > 1f) return false;

            slowMultiplier = IsSlowed ? Mathf.Min(slowMultiplier, speedMultiplier) : speedMultiplier;
            slowRemaining = Mathf.Max(slowRemaining, seconds);
            Push();
            return true;
        }

        /// <summary>
        /// 맵 환경 효과의 지속 둔화를 건다(0 초과 1 미만). 시간 둔화(<see cref="ApplySlow"/>)와는 별개 채널이며 겹치면 더 강한 하나만 적용한다.
        /// 영혼 전환·육체 교체로는 풀리지 않는다(맵 효과가 면역 여부를 매번 다시 판정해 직접 건다). <see cref="ClearMapSlow"/>로 해제한다.
        /// </summary>
        public bool SetMapSlow(float speedMultiplier)
        {
            if (!(speedMultiplier > 0f) || speedMultiplier >= 1f) return false;
            if (Mathf.Approximately(mapSlowMultiplier, speedMultiplier)) return true;
            mapSlowMultiplier = speedMultiplier;
            Push();
            return true;
        }

        /// <summary>맵 환경 효과의 지속 둔화를 해제한다. 걸려 있지 않으면 아무 일도 없다.</summary>
        public void ClearMapSlow()
        {
            if (mapSlowMultiplier >= 1f) return;
            mapSlowMultiplier = 1f;
            Push();
        }

        /// <summary>direction 방향으로 distance 유닛을 seconds 동안 밀어낸다. 벽에는 막힌다.
        /// 이미 밀려나는 중이면 새 밀쳐내기로 바꾼다.</summary>
        public bool ApplyKnockback(Vector2 direction, float distance, float seconds = DefaultKnockbackSeconds)
        {
            if (!CanReceive || distance <= 0f || seconds <= 0f || direction.sqrMagnitude < 0.0001f) return false;

            knockbackVelocity = direction.normalized * (distance / seconds);
            knockbackRemaining = seconds;
            knockbackSerial++;
            movement.CancelPull();
            Push();
            return true;
        }

        /// <summary>
        /// 보스 패턴의 끌어당김(#362, 제안). 육체는 모든 종류를, 영혼은 SoulAbsorb만 받는다(피해 없음, 다른 상태이상 면역은 그대로).
        /// 빙의 연출 중(무적)·게임 오버 요청 후에는 받지 않는다. 끌리는 동안 새로 걸린 기절·밀쳐내기는 끌림을 끝낸다.
        /// </summary>
        public bool BeginPull(object source, Vector2 target, float speed, float maxSeconds, PullKind kind)
        {
            if (player.IsGameOverRequested || !isActiveAndEnabled) return false;
            var isBody = player.Form == PlayerForm.Body;
            if (isBody && player.IsInvincible) return false;
            if (!PlayerPullRules.Accepts(isBody, kind)) return false;

            return movement.BeginPull(source, target, speed, maxSeconds);
        }

        public void EndPull(object source) => movement.EndPull(source);

        /// <summary>모든 상태이상을 해제한다. 영혼 전환·육체 교체·재시작에서 호출된다.</summary>
        public void ClearAll()
        {
            stunRemaining = 0f;
            slowRemaining = 0f;
            slowMultiplier = 1f;
            knockbackRemaining = 0f;
            knockbackVelocity = Vector2.zero;
            if (movement != null) movement.CancelPull();
            Push();
        }

        // 영혼 전환과 새 육체 진입 모두 이전 몸의 상태이상을 이어받지 않는다.
        private void OnFormChanged(PlayerForm _) => ClearAll();

        private void Tick(float deltaTime)
        {
            if (!IsStunned && !IsSlowed && !IsKnockedBack) return;

            stunRemaining = Mathf.Max(0f, stunRemaining - deltaTime);
            slowRemaining = Mathf.Max(0f, slowRemaining - deltaTime);
            knockbackRemaining = Mathf.Max(0f, knockbackRemaining - deltaTime);
            Push();
        }

        private void Push()
        {
            if (movement == null) return;

            var speedMultiplier = IsStunned ? 0f : EffectiveSlowMultiplier;
            movement.SetStatusModifiers(speedMultiplier, IsKnockedBack ? knockbackVelocity : Vector2.zero);
        }
    }
}
