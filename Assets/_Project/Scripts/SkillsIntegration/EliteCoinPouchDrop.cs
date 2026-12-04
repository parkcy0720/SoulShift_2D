using UnityEngine.SceneManagement;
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
            MobElite.EliteDied -= OnDeath;
            MobElite.EliteDied += OnDeath;
        }

        private static void OnDeath(string enemyId, Vector3 position)
        {
            if (pouch == null) pouch = Resources.Load<DropDefinition>("Drop_EliteCoinPouch");
            if (pouch == null || pouch.Kind != DropKind.Coin) return;

            var scene = SceneManager.GetActiveScene();
            foreach (var system in Object.FindObjectsByType<DropSystem>(FindObjectsSortMode.None))
            {
                if (system.gameObject.scene == scene && system.TrySpawn(pouch, position, out _))
                    return;
            }
        }
    }
}
