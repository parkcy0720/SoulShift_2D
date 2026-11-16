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
            if (pattern != null) { pattern.PatternStarted += PatternStarted; pattern.PatternActivated += PatternActivated; }
            bound = true; lastPosition = transform.position;
        }
        private void OnDisable()
        {
            if (!bound) return;
            if (health != null) { health.Died -= Died; health.Damaged -= Hurt; }
            if (attack != null) attack.AttackStarted -= BossAttack;
            else if (brain != null) brain.AttackRequested -= Attack;
            if (pattern != null) { pattern.PatternStarted -= PatternStarted; pattern.PatternActivated -= PatternActivated; }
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
            if ((transform.position - lastPosition).sqrMagnitude > .0001f && Time.time >= nextStep)
            { Play(IsBoss ? "step.boss" : "step.enemy", IsBoss ? .17f : .055f); nextStep = Time.time + (IsBoss ? .65f : .48f); }
            lastPosition = transform.position;
        }
        // 적 이벤트(피해·사망)를 내는 쪽으로 예외가 번지지 않게 표현 처리 전체를 막는다.
        private void Play(string id, float gain, bool priority = false)
        {
            try
            {
                if (!SoulSfx.IsAudible(transform.position)) return;
                if (priority) SoulSfx.PlayPriority(id, gain); else SoulSfx.Play(id, gain);
            }
            catch (System.Exception exception) { Debug.LogException(exception, this); }
        }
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
        // 보스 공격 예고음은 겹쳐도 우선 재생한다(2026-11-10 확정 규칙).
        private void PatternStarted(BossPatternKind kind) => Play("boss.warning", .4f, true);
        // 실행 시작 이벤트로 받아야 실행 시간 0초인 방사형·충격파도 한 번 소리가 난다.
        private void PatternActivated(BossPatternKind kind)
        {
            var id = PatternSoundId(kind);
            if (id != null) Play(id, .55f);
        }

        /// <summary>
        /// 패턴 종류 → 실행음 ID. 소리가 없는 종류는 null(소리 없음). 패턴별 소리는 #372(B)가 이 표에 채운다.
        /// 새 종류가 생겨도 기본값이 null이라 엉뚱한 소리(충격파음)가 나지 않는다.
        /// </summary>
        public static string PatternSoundId(BossPatternKind kind)
        {
            switch (kind)
            {
                case BossPatternKind.Charge: return "boss.charge";
                case BossPatternKind.Radial: return "boss.radial";
                case BossPatternKind.Shockwave: return "boss.shockwave";
                // 영혼 사냥꾼 모듈 (1xx) — #372에서 채움
                case BossPatternKind.ChainCharge: return null;
                case BossPatternKind.SoulAbsorb: return null;
                case BossPatternKind.SpiralBarrage: return null;
                case BossPatternKind.ShadowClone: return null;
                // 집행관 모듈 (2xx)
                case BossPatternKind.ChainPull: return null;
                case BossPatternKind.ChainSweep: return null;
                case BossPatternKind.GroundSlam: return null;
                case BossPatternKind.ChainFence: return null;
                // 감찰관 모듈 (3xx)
                case BossPatternKind.TrackingBeam: return null;
                case BossPatternKind.WatcherEyes: return null;
                case BossPatternKind.Teleport: return null;
                case BossPatternKind.HomingBarrage: return null;
                default: return null;
            }
        }
    }
}
