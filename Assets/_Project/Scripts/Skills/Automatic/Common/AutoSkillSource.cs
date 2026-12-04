using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Read-only bridge to the owning player's/game's state. No HP or pause state is duplicated.</summary>
    public abstract class AutoSkillSource : MonoBehaviour
    {
        /// <summary>Common progress gate: pause, owner alive and game running.</summary>
        public abstract bool CanSimulate { get; }

        public virtual float SimulationSpeed => 1f;
        /// <summary>Interrupt pending enemy warnings on pause/status, independently of new-cast distance.</summary>
        public virtual bool CanMaintainWarning => CanSimulate;
        public virtual bool IsEnemyCaster => false;
        public virtual MonoBehaviour ResolveLeapReceiver() => null;

        /// <summary>플레이어 피해 필터(불굴의 의지·가시 갑주)를 등록받는 쪽. 플레이어가 아니면 null.</summary>
        public virtual SoulShift.Combat.IPlayerDamageFilterHost DamageFilterHost => null;

        /// <summary>HP 피해가 실제로 반영된 순간을 알려 주는 플레이어(가시 갑주 반사). 플레이어가 아니면 null.</summary>
        public virtual SoulShift.Combat.IPlayerDamageNotifier DamageNotifier => null;

        /// <summary>
        /// 소유자의 현재 육체를 가리키는 비교용 토큰. 영혼이거나 플레이어가 아니면 null.
        /// 육체→다른 육체(직접 빙의)로 바뀌면 값이 바뀌므로, 직접 빙의 때 끝나야 하는 한시 효과가 변화를 감지한다.
        /// </summary>
        public virtual object OwnerBodyToken => null;

        /// <summary>New casts and cooldown only. Action restrictions belong here; already-created effects keep running.</summary>
        public virtual bool CanStartNewCast => true;

        /// <summary>Existing effects. Defaults to the common progress gate.</summary>
        public virtual bool CanAdvanceEffects => CanSimulate;

        /// <summary>시전자가 얼어 있다(#418). 시전자에 붙어 도는 효과(유령 검진)만 이 값으로 멈춘다. 이미 발사된 투사체는 영향이 없다.</summary>
        public virtual bool IsCasterFrozen => false;

        /// <summary>Confirmed end of the owner's lifetime, unlike a temporary pause or disable.</summary>
        public virtual bool IsTerminal => false;

        /// <summary>Opt in explicitly; a missing external level never falls back to player slots.</summary>
        public virtual bool UsesExternalSkillLevel => false;

        /// <summary>Read at execution time. The skill validates that its definition contains this level.</summary>
        public virtual bool TryGetSkillLevel(out int level)
        {
            level = 0;
            return false;
        }
        /// <summary>
        /// Ask the owner's HP owner to heal. The owner applies its own caps and state rules
        /// (soul, pause, max HP). Default: no healable owner (enemies, tests).
        /// </summary>
        public virtual bool TryHealOwner(float amount) => false;

        /// <summary>Read-only world-space rect the player currently sees (정신 지배의 "화면 안"). Default: unknown.</summary>
        public virtual bool TryGetVisibleArea(out Rect area)
        {
            area = default;
            return false;
        }

        /// <summary>Whether mind control may convert this target (잡몹만, 일반 적·보스 제외). Default: allow; adapters narrow it.</summary>
        public virtual bool CanMindControl(Component target) => true;

        /// <summary>
        /// Ask the owner to apply a temporary basic-attack multiplier on behalf of <paramref name="effectOwner"/>.
        /// A value of 1 or less removes that owner's multiplier. Each owner keeps one value, so re-casting replaces
        /// instead of stacking. Default: no attacking owner (enemies, tests).
        /// </summary>
        public virtual bool TrySetOwnerAttackMultiplier(UnityEngine.Object effectOwner, float multiplier) => false;

        /// <summary>
        /// Multiplier applied to this owner's attack-skill "damage" values when a skill reads them (전장의 포효, 01 §16).
        /// Read at cast time, so an active cast keeps its snapshot. Enemy casters never use it. Default 1.
        /// </summary>
        public virtual float OwnerSkillDamageMultiplier => 1f;

        /// <summary>
        /// 스킬이 쿨타임을 시작하는 순간 한 번 읽는 쿨타임 배율(#557). 1이면 기본, 0.9면 10% 감소다.
        /// 진행 중인 쿨타임은 바뀌지 않고 다음 쿨타임부터 적용한다. 새 감소 효과는 이 곱에 (1 − 감소율)로 더한다.
        /// 적 시전자는 읽지 않는다. 기본값 1.
        /// </summary>
        public virtual float GetSkillCooldownMultiplier(SkillDefinition definition) => 1f;

        /// <summary>
        /// 적 시전자의 스킬 쿨타임을 정의 값 대신 이 초로 고정한다(#677 엘리트 2.5초). 0 이하면 정의 값을 그대로 쓴다.
        /// 플레이어 소스는 읽지 않는다. 기본값 0.
        /// </summary>
        public virtual float EnemyCooldownSecondsOverride => 0f;

        /// <summary>
        /// #297 그림자 질주: owner(스킬)가 이동 속도 배율과 적 통과를 요청한다. 이동·충돌 처리는 소유자(A)의 시스템이 맡는다.
        /// 기본값은 이동 가능한 소유자가 없음(적·테스트)이다. 같은 owner가 다시 호출하면 배율만 갱신한다.
        /// </summary>
        public virtual bool TryBeginPhaseDash(object owner, float speedMultiplier) => false;

        /// <summary>#297: owner의 질주를 끝낸다. 속도는 즉시 원복되고 겹친 적이 있으면 빠져나올 때까지만 통과가 유지된다.</summary>
        public virtual void EndPhaseDash(object owner) { }

        /// <summary>
        /// #299 거석 폭주: owner(스킬)가 구르기를 요청한다. 속도는 소유자의 현재 이동 속도 × speedMultiplier이며
        /// WASD 즉시 조향·벽 반사·기절 중 정지는 소유자의 이동 시스템이 맡는다. 기본값은 이동 가능한 소유자 없음.
        /// </summary>
        public virtual bool TryBeginRoll(object owner, float speedMultiplier) => false;

        /// <summary>#299: owner의 구르기를 끝내고 일반 입력 이동으로 즉시 돌아간다.</summary>
        public virtual void EndRoll(object owner) { }

        /// <summary>소유 플레이어의 형태·육체가 바뀔 때(영혼 전환·직접 빙의 포함) 발생한다. 한시 이동 효과를 즉시 끝내는 데 쓴다.</summary>
        public event Action OwnerFormChanged;

        protected void RaiseOwnerFormChanged() => OwnerFormChanged?.Invoke();

        public event Action ResetRequested;

        /// <summary>Optional read-only world-space map limit supplied by the integration adapter.</summary>
        public virtual bool TryGetPlayableArea(out Rect area)
        {
            area = default;
            return false;
        }

        /// <summary>D's explicit new-run request. Also deliver this while the source is disabled.</summary>
        public void RequestReset()
        {
            // A broken optional observer must not leave other skills from the previous run alive.
            var handlers = ResetRequested;
            if (handlers == null) return;
            foreach (Action handler in handlers.GetInvocationList())
            {
                try { handler(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }
    }
}
