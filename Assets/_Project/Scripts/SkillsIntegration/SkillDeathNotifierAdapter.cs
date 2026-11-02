using System;
using SoulShift.Enemies;
using SoulShift.Player;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Forward only confirmed HP deaths. Disable, reset and body changes never emit deaths.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillDeathNotifierAdapter : MonoBehaviour, ISkillDeathNotifier
    {
        private EnemyHealth enemy;
        private PlayerStateController player;
        public event Action<Vector2> SkillDied;
        public event Action SkillDeathInvalidated;
        private void OnEnable()
        {
            enemy = GetComponent<EnemyHealth>();
            if (enemy != null) { enemy.Died += OnEnemyDied; return; }
            player = GetComponent<PlayerStateController>();
            if (player != null)
            {
                player.BodyDied += OnBodyDied;
                player.FormChanged += OnPlayerFormChanged;
            }
        }
        private void OnDisable()
        {
            if (enemy != null) enemy.Died -= OnEnemyDied;
            if (player != null)
            {
                player.BodyDied -= OnBodyDied;
                player.FormChanged -= OnPlayerFormChanged;
            }
            enemy = null; player = null;
            InvalidateLifetime();
        }
        /// <summary>Call before an in-place pool/reset initialization that does not disable this adapter.</summary>
        public void InvalidateLifetime()
        {
            var handlers = SkillDeathInvalidated;
            if (handlers == null) return;
            foreach (Action handler in handlers.GetInvocationList())
            {
                try { handler(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }
        private void OnPlayerFormChanged(PlayerForm _) => InvalidateLifetime();
        private void OnEnemyDied(EnemyDeathInfo info) => Notify(info.Position);
        private void OnBodyDied() => Notify(transform.position);
        private void Notify(Vector2 position)
        {
            var handlers = SkillDied;
            if (handlers == null) return;
            foreach (Action<Vector2> handler in handlers.GetInvocationList())
            {
                try { handler(position); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }
    }
}
