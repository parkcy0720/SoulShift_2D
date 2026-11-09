using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>One runtime observer per enemy. Unsubscribes on disable; owns no combat state.</summary>
    [DisallowMultipleComponent]
    public sealed class SoulEnemySfx : MonoBehaviour
    {
        private EnemyHealth health;
        private EnemyBrain2D brain;
        private BossAttackSequence attack;
        private BossPatternController pattern;
        private BossEntrance entrance;
        private bool portalPlaying;
        private Vector3 lastPosition;
        private float nextStep;
        private BossPatternPhase previousPhase;
        private bool bound;
        private string Id => health != null && health.Definition != null ? health.Definition.Id.ToLowerInvariant() : "";
        private bool IsBoss => Id.Contains("boss");
        private bool IsMob => !IsBoss && health != null && health.Definition != null && !health.Definition.LeavesPossessableCorpse;
        private string BossName => Id.Contains("mid1") || Id.Contains("warden") ? "warden"
            : Id.Contains("mid2") || Id.Contains("inspector") ? "inspector" : "hunter";

        private void OnEnable()
        {
            health = GetComponent<EnemyHealth>(); brain = GetComponent<EnemyBrain2D>();
            attack = GetComponent<BossAttackSequence>(); pattern = GetComponent<BossPatternController>();
            entrance = GetComponent<BossEntrance>();
            if (health == null) return;
            health.Died += Died;
            health.Damaged += Hurt;
            if (attack != null) attack.AttackStarted += BossAttack;
            else if (brain != null) brain.AttackRequested += Attack;
            if (pattern != null) pattern.PatternStarted += PatternStarted;
            bound = true; lastPosition = transform.position;
        }
        private void OnDisable()
        {
            if (!bound) return;
            if (health != null) { health.Died -= Died; health.Damaged -= Hurt; }
            if (attack != null) attack.AttackStarted -= BossAttack;
            else if (brain != null) brain.AttackRequested -= Attack;
            if (pattern != null) pattern.PatternStarted -= PatternStarted;
            bound = false;
        }
        private void Update()
        {
            if (health == null || !health.IsAlive || Time.timeScale <= 0f) return;
            if (entrance != null)
            {
                if (entrance.IsPlaying && !portalPlaying) Play("cinematic.portal", .35f);
                portalPlaying = entrance.IsPlaying;
            }
            if (pattern != null)
            {
                var phase = pattern.Phase;
                if (phase == BossPatternPhase.Active && previousPhase != phase)
                    Play(pattern.CurrentPattern == BossPatternKind.Charge ? "boss.charge"
                        : pattern.CurrentPattern == BossPatternKind.Radial ? "boss.radial" : "boss.shockwave", .55f);
                previousPhase = phase;
            }
            if ((transform.position - lastPosition).sqrMagnitude > .0001f && Time.time >= nextStep)
            { Play(IsBoss ? "step.boss" : "step.enemy", IsBoss ? .17f : .055f); nextStep = Time.time + (IsBoss ? .65f : .48f); }
            lastPosition = transform.position;
        }
        private void Play(string id, float gain)
        { if (SoulSfx.IsAudible(transform.position)) SoulSfx.Play(id, gain); }
        private void BossAttack(EnemyAttackRequest request) => Play("boss." + BossName + ".attack", .5f);
        private void Attack(EnemyAttackRequest request)
        {
            if (IsBoss) { BossAttack(request); return; }
            if (IsMob) { Play("mob.attack", .25f); return; }
            var kind = Id.Contains("knight") ? "knight" : Id.Contains("mage") ? "mage" : Id.Contains("assassin") ? "assassin" : "golem";
            Play("attack." + kind, .25f);
        }
        private void Hurt(float amount) { if (IsBoss) Play("boss.hurt", .22f); else if (IsMob) Play("mob.hurt", .13f); }
        private void Died(EnemyDeathInfo info) => Play(IsBoss ? "boss.death" : IsMob ? "mob.death" : "enemy.death", IsBoss ? .65f : .22f);
        private void PatternStarted(BossPatternKind kind) => Play("boss.warning", .4f);
    }
}
