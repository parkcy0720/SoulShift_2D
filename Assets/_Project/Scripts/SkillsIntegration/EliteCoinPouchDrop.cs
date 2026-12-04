using SoulShift.Enemies;
using SoulShift.Mobs;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Turns a confirmed elite death into one collectible coin pouch.</summary>
    internal static class EliteCoinPouchDrop
    {
        private static DropDefinition pouch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Subscribe()
        {
            pouch = null;
            // This single source covers both elite implementations and retains the enemy's scene.
            EnemyDeathEvents.Died -= OnDeath;
            EnemyDeathEvents.Died += OnDeath;
        }

        private static void OnDeath(EnemyDeathInfo death)
        {
            var enemy = death.EnemyObject;
            if (enemy == null || !enemy.TryGetComponent<MobElite>(out var elite) || !elite.IsElite)
                return;

            if (pouch == null) pouch = Resources.Load<DropDefinition>("Drop_EliteCoinPouch");
            if (pouch == null || pouch.Kind != DropKind.Coin) return;

            foreach (var system in Object.FindObjectsByType<DropSystem>(FindObjectsSortMode.None))
            {
                if (system.gameObject.scene == enemy.scene && system.TrySpawn(pouch, death.Position, out _))
                    return;
            }
        }
    }
}
