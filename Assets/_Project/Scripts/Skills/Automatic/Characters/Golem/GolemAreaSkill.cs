using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Shared C-owned area damage; movement and status timers stay with their owners.</summary>
    public abstract class GolemAreaSkill : AutoSkillBehaviour
    {
        private readonly List<SkillTarget> impactTargets = new List<SkillTarget>();
        private readonly List<MonoBehaviour> statusReceivers = new List<MonoBehaviour>();

        protected bool IsInsidePlayableArea(Vector2 position)
        {
            return Source != null && (!Source.TryGetPlayableArea(out var area) || Inside(area, position));
        }

        protected static bool Inside(Rect area, Vector2 point) => point.x >= area.xMin
            && point.x <= area.xMax && point.y >= area.yMin && point.y <= area.yMax;

        protected void Impact(Vector2 center, float damage, float radius, float stunSeconds = 0f)
        {
            var version = RuntimeVersion;
            if (!IsRuntimeCurrent(version) || !IsInsidePlayableArea(center)) return;
            var hasArea = Source.TryGetPlayableArea(out var area);
            SkillTargetQuery.Collect(center, radius, TargetLayers, Source.transform, impactTargets);
            for (var i = 0; i < impactTargets.Count; i++)
            {
                if (!IsRuntimeCurrent(version)) return;
                var target = impactTargets[i];
                if (!target.IsValid || (hasArea && !Inside(area, target.Position))) continue;
                var accepted = target.Damageable.TryTakeDamage(new DamageInfo(damage, Source.gameObject));
                if (this == null || !IsRuntimeCurrent(version)) return;
                if (!accepted || !target.IsValid || stunSeconds <= 0f) continue;
                statusReceivers.Clear();
                target.Component.GetComponentsInParent(false, statusReceivers);
                foreach (var component in statusReceivers)
                {
                    if (!component.isActiveAndEnabled || !(component is ISkillStunReceiver receiver)) continue;
                    receiver.TryStun(stunSeconds, Source.gameObject);
                    break;
                }
                if (this == null || !IsRuntimeCurrent(version)) return;
            }
        }

        protected override void ClearEffects()
        {
            impactTargets.Clear();
            statusReceivers.Clear();
        }
    }
}
