using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 보스가 만든 반복·지속 VFX가 남지 않게 정리한다. 만든 쪽(owner)이 파괴되거나 꺼지면, 새 런이 시작되면,
    /// 지정한 수명이 끝나면 스스로 지운다. 시간은 deltaTime이라 일시정지·슬로모션을 따른다.
    /// 패턴 종료·취소는 BossAttackVfx.Stop이 처리한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossVfxLifetime : MonoBehaviour
    {
        private GameObject owner;
        private bool hasOwner;
        private float remaining = -1f;
        private GameFlow subscribedFlow;

        /// <summary>vfx에 정리 규칙을 붙인다. owner가 null이면 소유자 검사는 하지 않고, lifetimeSeconds가 0 미만이면 수명 제한이 없다.</summary>
        public static BossVfxLifetime Bind(GameObject vfx, GameObject owner, float lifetimeSeconds = -1f)
        {
            if (vfx == null) return null;
            var component = vfx.GetComponent<BossVfxLifetime>();
            if (component == null) component = vfx.AddComponent<BossVfxLifetime>();
            component.owner = owner;
            component.hasOwner = owner != null;
            component.remaining = lifetimeSeconds;
            return component;
        }

        private void OnEnable() => Subscribe();

        private void Start() => Subscribe();

        private void OnDisable()
        {
            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow.StateChanged -= OnStateChanged;
                subscribedFlow = null;
            }
        }

        private void Update()
        {
            if (hasOwner && (owner == null || !owner.activeInHierarchy))
            {
                Destroy(gameObject);
                return;
            }

            if (remaining >= 0f)
            {
                remaining -= Time.deltaTime;
                if (remaining <= 0f) Destroy(gameObject);
            }
        }

        private void Subscribe()
        {
            if (subscribedFlow != null || GameFlow.Instance == null) return;
            subscribedFlow = GameFlow.Instance;
            subscribedFlow.RunResetRequested += OnRunResetRequested;
            subscribedFlow.StateChanged += OnStateChanged;
        }

        private void OnRunResetRequested() => Destroy(gameObject);

        // 게임 오버·클리어·시작·상점으로 넘어가면 결과 화면에 남지 않게 지운다(PLAY↔PAUSE는 유지).
        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play && next != GameState.Pause) Destroy(gameObject);
        }
    }
}
