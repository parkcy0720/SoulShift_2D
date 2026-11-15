using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>빙의 동안 주변 일반 적과 잡몹의 행동 시간과 애니메이션 재생 속도를 맞춘다.</summary>
    internal sealed class PossessionEnemySlow
    {
        private sealed class Enemy
        {
            public EnemyBrain2D Brain;
            public EnemyHealth Health;
            public Animator Animator;
            public float? OriginalSpeed;
            public float? OriginalActionTimeScale;
        }

        private readonly Dictionary<EnemyBrain2D, Enemy> enemies = new Dictionary<EnemyBrain2D, Enemy>();
        private float refreshAt = float.NegativeInfinity;

        internal void Apply(Vector3 center, float radius, float multiplier)
        {
            if (Time.time >= refreshAt)
            {
                refreshAt = Time.time + 0.12f;
                foreach (var brain in Object.FindObjectsByType<EnemyBrain2D>(FindObjectsSortMode.None))
                {
                    if (enemies.ContainsKey(brain) || brain.GetComponent<BossAttackSequence>() != null
                        || brain.GetComponent<BossPatternController>() != null) continue;
                    var visual = brain.GetComponentInChildren<EnemyAnimator2D>();
                    enemies.Add(brain, new Enemy
                    {
                        Brain = brain,
                        Health = brain.GetComponent<EnemyHealth>(),
                        Animator = visual != null ? visual.GetComponent<Animator>() : null
                    });
                }
            }

            foreach (var enemy in enemies.Values)
            {
                if (enemy.Brain == null || !enemy.Brain.isActiveAndEnabled || enemy.Health == null || !enemy.Health.IsAlive
                    || ((Vector2)(enemy.Brain.transform.position - center)).sqrMagnitude > radius * radius)
                {
                    Restore(enemy);
                    continue;
                }

                if (!enemy.OriginalActionTimeScale.HasValue) enemy.OriginalActionTimeScale = enemy.Brain.ActionTimeScale;
                enemy.Brain.ActionTimeScale = enemy.OriginalActionTimeScale.Value * multiplier;
                if (enemy.Animator == null) continue;
                if (!enemy.OriginalSpeed.HasValue) enemy.OriginalSpeed = enemy.Animator.speed;
                enemy.Animator.speed = enemy.OriginalSpeed.Value * multiplier;
            }
        }

        internal void Clear()
        {
            foreach (var enemy in enemies.Values) Restore(enemy);
            enemies.Clear();
            refreshAt = float.NegativeInfinity;
        }

        private static void Restore(Enemy enemy)
        {
            if (enemy.OriginalActionTimeScale.HasValue && enemy.Brain != null)
                enemy.Brain.ActionTimeScale = enemy.OriginalActionTimeScale.Value;
            enemy.OriginalActionTimeScale = null;
            if (enemy.OriginalSpeed.HasValue && enemy.Animator != null) enemy.Animator.speed = enemy.OriginalSpeed.Value;
            enemy.OriginalSpeed = null;
        }
    }
}
