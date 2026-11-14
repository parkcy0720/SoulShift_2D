using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// 주기 발동이 아니라 피격 때 반응하는 플레이어 전용 스킬의 공통 기반(#363: 불굴의 의지·가시 갑주).
    /// 인벤토리 보유·레벨·정지/상태 판단은 AutoSkillBehaviour를 그대로 쓰고, Cast 스케줄은 사용하지 않는다.
    /// Source가 제공하는 피해 필터 호스트(플레이어)에 스스로 등록하며, 스킬을 잃거나 비활성화되면 필터 효과가 없다.
    /// 적 시전자에게는 동작하지 않는다.
    /// </summary>
    public abstract class PlayerDamageFilterSkill : AutoSkillBehaviour, IPlayerDamageFilter
    {
        private IPlayerDamageFilterHost host;

        public abstract int Order { get; }
        public abstract float Filter(in PlayerDamageContext context);

        protected override bool RequiresDamage => false;

        /// <summary>
        /// 기본은 주기 발동을 쓰지 않으므로 호출되지 않는다. 주기마다 한시 효과를 켜는 스킬(가시 갑주, #298)은
        /// 이 메서드와 <c>Update</c>(Step 호출)를 덮어써 주기 발동과 피해 필터를 함께 쓴다.
        /// </summary>
        protected override void Cast(int level) { }

        protected override void OnEnable()
        {
            base.OnEnable();
            SyncHost();
        }

        // Step(주기 스케줄)을 부르지 않고, 호스트 등록 유지와 연출 진행만 한다.
        protected override void Update()
        {
            SyncHost();
            if (Source != null && Source.CanAdvanceEffects && Time.deltaTime > 0f) AdvancePresentation(Time.deltaTime);
        }

        protected override void OnDisable()
        {
            Unregister();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            Unregister();
            base.OnDestroy();
        }

        protected virtual void AdvancePresentation(float deltaTime) { }

        /// <summary>
        /// 지금 필터가 동작할 수 있고(활성·플레이어 시전자·정지/종료 아님) 보유 레벨에 값이 있으면 읽는다.
        /// 스킬을 잃었거나 레벨 데이터가 잘못되면 false라 피해에 관여하지 않는다.
        /// </summary>
        protected bool TryReadActive(string key, out float value)
        {
            value = 0f;
            if (!isActiveAndEnabled || Source == null || Source.IsEnemyCaster || Source.IsTerminal
                || !Source.CanSimulate || !TryResolveLevel(out var level)) return false;
            return TryRead(level, key, out value);
        }

        /// <summary>Source의 피해 필터 호스트에 등록한다. Update가 매 프레임 호출하며, 구성 직후 즉시 필요할 때 직접 호출한다.</summary>
        public void SyncHost()
        {
            var next = Source != null ? Source.DamageFilterHost : null;
            if (ReferenceEquals(next, host)) return;
            Unregister();
            host = next;
            host?.RegisterDamageFilter(this);
        }

        private void Unregister()
        {
            if (host == null) return;
            if (!(host is Object unityHost) || unityHost != null) host.UnregisterDamageFilter(this);
            host = null;
        }
    }
}
