using System;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.ShopShield
{
    /// <summary>
    /// 상점 쉴드 실행기(#416, AD-SH05). <see cref="Use"/>가 true면 아이템 1개가 쓰이고, false(지속 중·플레이어 없음)면 수량이 유지된다.
    /// 지속 중에는 플레이어(IPlayerShieldHost)가 피해·기절·둔화·밀쳐내기를 받지 않는다. 붕괴(영혼 시간 감소)는 계속된다.
    /// 시간은 Time.deltaTime으로 센다: 일시정지·선택창·상점·히트스톱은 timeScale 0이라 같이 멈춘다(Time.unscaledTime 사용 금지).
    /// 새 판 시작·사망은 호스트가 쉴드를 끄면 다음 프레임에 이 실행기도 정리한다.
    /// 표시·에셋 교체 지점: <see cref="Activated"/>/<see cref="Deactivated"/>, <see cref="IsActive"/>, <see cref="Remaining"/>, <see cref="Duration"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopShieldEffect : MonoBehaviour
    {
        [SerializeField, Min(0.1f), Tooltip("지속 시간(초). 상품 데이터(ShopProduct.DurationSeconds)가 있으면 사용할 때 그 값이 우선한다. 시험값.")]
        private float durationSeconds = ShopShieldRules.DefaultDurationSeconds;

        private IPlayerShieldHost host;
        private float duration;
        private float remaining;
        private bool active;

        /// <summary>쉴드가 켜질 때 한 번.</summary>
        public event Action Activated;

        /// <summary>쉴드가 꺼질 때 한 번(만료·새 판·사망·비활성화 모두).</summary>
        public event Action Deactivated;

        public bool IsActive => active;

        /// <summary>남은 시간(초). 꺼져 있으면 0.</summary>
        public float Remaining => active ? remaining : 0f;

        /// <summary>이번(또는 마지막) 쉴드의 전체 시간(초).</summary>
        public float Duration => active ? duration : 0f;

        /// <summary>설정된 기본 지속 시간(초).</summary>
        public float ConfiguredSeconds => durationSeconds;

        /// <summary>지금 쉴드를 받는 플레이어 호스트. 없으면 null.</summary>
        public IPlayerShieldHost Host => IsAlive(host) ? host : null;

        /// <summary>기본 지속 시간을 바꾼다. 켜져 있는 쉴드에는 영향 없다. 0 이하는 무시한다.</summary>
        public void Configure(float seconds)
        {
            if (seconds > 0f && !float.IsInfinity(seconds)) durationSeconds = seconds;
        }

        /// <summary>코드·테스트에서 플레이어 호스트를 직접 지정한다. 켜져 있는 쉴드는 먼저 끈다.</summary>
        public void Bind(IPlayerShieldHost shieldHost)
        {
            if (!ReferenceEquals(host, shieldHost)) End();
            host = shieldHost;
        }

        /// <summary>
        /// 쉴드를 켠다. 켜졌으면 true. 이미 켜져 있거나 플레이어를 못 찾으면 false이고 아무것도 바뀌지 않는다(ShopInventory가 수량 유지).
        /// seconds가 0 이하면 설정값을 쓴다.
        /// </summary>
        public bool Use(float seconds = 0f)
        {
            if (!enabled) return false;
            if (!IsAlive(host)) host = FindHost();
            if (!ShopShieldRules.CanActivate(active, IsAlive(host))) return false;

            duration = ShopShieldRules.ResolveDuration(seconds, durationSeconds);
            remaining = duration;
            active = true;
            host.SetShielded(true);
            PlayerInputReversal.Clear(); // 사용 즉시 기존 입력 반전 해제(#555, AD-BS04). 지속 중 새 반전 차단은 아래 OnEnable 질의가 맡는다.
            Activated?.Invoke();
            return true;
        }

        /// <summary>쉴드를 즉시 끈다. 꺼져 있으면 아무 일도 없다.</summary>
        public void End()
        {
            if (!active) return;

            active = false;
            remaining = 0f;
            if (IsAlive(host)) host.SetShielded(false);
            Deactivated?.Invoke();
        }

        private void Update()
        {
            if (!active) return;

            // 새 판 시작·사망으로 호스트가 쉴드를 껐거나 플레이어가 사라졌으면 같이 정리한다.
            if (!IsAlive(host) || !host.IsShielded)
            {
                End();
                return;
            }

            remaining = ShopShieldRules.Tick(remaining, Time.deltaTime);
            if (remaining <= 0f) End();
        }

        // 입력 반전(#555)이 "쉴드 지속 중인가"를 묻는 질의 한 곳. #556에서 쉴드를 확장해도 이 등록만 유지하면 된다.
        private void OnEnable() => PlayerInputReversal.RegisterBlockSource(this, () => active);

        private void OnDisable()
        {
            End();
            PlayerInputReversal.UnregisterBlockSource(this);
        }

        private static bool IsAlive(IPlayerShieldHost value)
        {
            if (value == null) return false;
            return !(value is UnityEngine.Object unityObject) || unityObject != null;
        }

        private static IPlayerShieldHost FindHost()
        {
            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (var i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IPlayerShieldHost found) return found;
            }

            return null;
        }
    }
}
