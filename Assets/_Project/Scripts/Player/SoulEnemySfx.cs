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
            if (pattern != null) { pattern.PatternStarted += PatternStarted; pattern.PatternActivated += PatternActivated; pattern.PatternImpact += PatternImpact; }
            bound = true; lastPosition = transform.position;
        }
        private void OnDisable()
        {
            if (!bound) return;
            if (health != null) { health.Died -= Died; health.Damaged -= Hurt; }
            if (attack != null) attack.AttackStarted -= BossAttack;
            else if (brain != null) brain.AttackRequested -= Attack;
            if (pattern != null) { pattern.PatternStarted -= PatternStarted; pattern.PatternActivated -= PatternActivated; pattern.PatternImpact -= PatternImpact; StopPatternSounds(); }
            bound = false;
        }
        private void Update()
        {
            if (health == null || !health.IsAlive || Time.timeScale <= 0f) return;
            if (entrance != null)
            {
                var visibleEntrance = entrance.IsPlaying && entrance.HasPresentationStarted;
                if (visibleEntrance && !portalPlaying) Play("cinematic.portal", .35f);
                portalPlaying = visibleEntrance;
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
        private void Died(EnemyDeathInfo info)
        {
            // 처치 뒤에는 진행 중이던 보스 패턴 예고·실행음을 먼저 끊고 사망음만 낸다(#372).
            if (pattern != null) StopPatternSounds();
            Play(IsBoss ? "boss.death" : IsMob ? "mob.death" : "enemy.death", IsBoss ? .65f : .22f);
        }
        // 보스 공격 예고음은 겹쳐도 우선 재생한다(2026-11-10 확정 규칙).
        // 기본 3종은 공통 boss.warning, 모듈 12종은 패턴별 예고음(PatternWarningSoundId).
        private void PatternStarted(BossPatternKind kind) => Play(PatternWarningSoundId(kind), .4f, true);
        // 실행 시작 이벤트로 받아야 실행 시간 0초인 방사형·충격파도 한 번 소리가 난다.
        private void PatternActivated(BossPatternKind kind)
        {
            if (BossPatternController.IsImpactTimed(kind)) return; // 도약 착지는 실제 착지(PatternImpact)에서 낸다
            var id = PatternSoundId(kind);
            if (id != null) Play(id, .55f);
        }
        // 충격 순간이 늦은 패턴(도약 착지)의 충격파음. 빗나가도 한 번 난다. 피해를 줬을 때의 타격음은 PatternHit이 따로 맡는다.
        private void PatternImpact(BossPatternKind kind)
        {
            if (!BossPatternController.IsImpactTimed(kind)) return;
            var id = PatternSoundId(kind);
            if (id != null) Play(id, .55f);
        }

        /// <summary>
        /// 패턴 종류 → 실행음 ID. 소리가 없는 종류는 null(소리 없음). 새 종류가 생겨도 기본값이 null이라 엉뚱한 소리가 나지 않는다.
        /// 모듈 12종은 서로 다른 ID다(#372). 클립은 전용 파일이 없으면 SoulSfxTemporaryClips의 임시 클립을 쓴다.
        /// </summary>
        public static string PatternSoundId(BossPatternKind kind)
        {
            switch (kind)
            {
                case BossPatternKind.Charge: return "boss.charge";
                case BossPatternKind.Radial: return "boss.radial";
                case BossPatternKind.Shockwave: return "boss.shockwave";
                // 영혼 사냥꾼 모듈 (1xx)
                case BossPatternKind.ChainCharge: return "boss.chain_charge";
                case BossPatternKind.SoulAbsorb: return "boss.soul_absorb";
                case BossPatternKind.SpiralBarrage: return "boss.spiral_barrage";
                case BossPatternKind.ShadowClone: return "boss.shadow_clone";
                case BossPatternKind.SoulBomb: return "boss.soul_bomb";
                // 집행관 모듈 (2xx)
                case BossPatternKind.ChainPull: return "boss.chain_pull";
                case BossPatternKind.ChainSweep: return "boss.chain_sweep";
                case BossPatternKind.GroundSlam: return "boss.ground_slam";
                case BossPatternKind.ChainFence: return "boss.chain_fence";
                case BossPatternKind.ChainMarch: return "boss.chain_march";
                case BossPatternKind.LeapLanding: return "boss.leap_landing";
                // 감찰관 모듈 (3xx)
                case BossPatternKind.TrackingBeam: return "boss.tracking_beam";
                case BossPatternKind.WatcherEyes: return "boss.watcher_eyes";
                case BossPatternKind.Teleport: return "boss.teleport";
                case BossPatternKind.HomingBarrage: return "boss.homing_barrage";
                case BossPatternKind.PrismCross: return "boss.prism_cross";
                default: return null;
            }
        }

        /// <summary>
        /// 패턴 종류 → 예고음 ID(우선 재생). 모듈 12종은 패턴별 ID, 기본 3종과 알 수 없는 종류는 공통 "boss.warning"을 유지한다.
        /// </summary>
        public static string PatternWarningSoundId(BossPatternKind kind)
        {
            switch (kind)
            {
                case BossPatternKind.ChainCharge: return "boss.warning.chain_charge";
                case BossPatternKind.SoulAbsorb: return "boss.warning.soul_absorb";
                case BossPatternKind.SpiralBarrage: return "boss.warning.spiral_barrage";
                case BossPatternKind.ShadowClone: return "boss.warning.shadow_clone";
                case BossPatternKind.SoulBomb: return "boss.warning.soul_bomb";
                case BossPatternKind.ChainPull: return "boss.warning.chain_pull";
                case BossPatternKind.ChainSweep: return "boss.warning.chain_sweep";
                case BossPatternKind.GroundSlam: return "boss.warning.ground_slam";
                case BossPatternKind.ChainFence: return "boss.warning.chain_fence";
                case BossPatternKind.ChainMarch: return "boss.warning.chain_march";
                case BossPatternKind.LeapLanding: return "boss.warning.leap_landing";
                case BossPatternKind.TrackingBeam: return "boss.warning.tracking_beam";
                case BossPatternKind.WatcherEyes: return "boss.warning.watcher_eyes";
                case BossPatternKind.Teleport: return "boss.warning.teleport";
                case BossPatternKind.HomingBarrage: return "boss.warning.homing_barrage";
                case BossPatternKind.PrismCross: return "boss.warning.prism_cross";
                default: return "boss.warning";
            }
        }

        /// <summary>
        /// 패턴 종류 → 타격음 ID(`boss.&lt;snake&gt;_hit`, 기본 돌진의 boss.charge_hit과 같은 규칙, #566).
        /// 피해가 실제로 들어간 순간 한 번 낸다. 소리가 없는 종류(ChainFence: 피해 없음)·알 수 없는 종류는 null.
        /// </summary>
        public static string PatternHitSoundId(BossPatternKind kind)
        {
            switch (kind)
            {
                case BossPatternKind.Charge: return "boss.charge_hit";
                case BossPatternKind.Radial: return "boss.radial_hit";
                case BossPatternKind.Shockwave: return "boss.shockwave_hit";
                case BossPatternKind.ChainCharge: return "boss.chain_charge_hit";
                case BossPatternKind.SoulAbsorb: return "boss.soul_absorb_hit";
                case BossPatternKind.SpiralBarrage: return "boss.spiral_barrage_hit";
                case BossPatternKind.ShadowClone: return "boss.shadow_clone_hit";
                case BossPatternKind.SoulBomb: return "boss.soul_bomb_hit";
                case BossPatternKind.ChainPull: return "boss.chain_pull_hit";
                case BossPatternKind.ChainSweep: return "boss.chain_sweep_hit";
                case BossPatternKind.GroundSlam: return "boss.ground_slam_hit";
                case BossPatternKind.ChainMarch: return "boss.chain_march_hit";
                case BossPatternKind.LeapLanding: return "boss.leap_landing_hit";
                case BossPatternKind.TrackingBeam: return "boss.tracking_beam_hit";
                case BossPatternKind.WatcherEyes: return "boss.watcher_eyes_hit";
                case BossPatternKind.Teleport: return "boss.teleport_hit";
                case BossPatternKind.HomingBarrage: return "boss.homing_barrage_hit";
                case BossPatternKind.PrismCross: return "boss.prism_cross_hit";
                default: return null;
            }
        }

        /// <summary>틱 피해 패턴(지속 구역·빔)은 틱마다 울리지 않도록 이 간격(초)보다 촘촘하게 재생하지 않는다.</summary>
        public const float TickHitSoundInterval = 0.7f;
        /// <summary>같은 프레임에 겹쳐 울릴 수 있는 타격음 수 상한.</summary>
        public const int MaxHitSoundsPerFrame = 2;

        private static readonly System.Collections.Generic.Dictionary<BossPatternKind, float> nextHitSound
            = new System.Collections.Generic.Dictionary<BossPatternKind, float>();
        private static int hitSoundFrame = -1;
        private static int hitSoundsThisFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHitStatics() { nextHitSound.Clear(); hitSoundFrame = -1; hitSoundsThisFrame = 0; }

        /// <summary>시험·재시작용: 틱 간격·프레임 상한 기록을 지운다.</summary>
        public static void ResetPatternHitLimits() => ResetHitStatics();

        private static bool IsTickHitKind(BossPatternKind kind)
            => kind == BossPatternKind.SoulAbsorb || kind == BossPatternKind.TrackingBeam;

        /// <summary>
        /// 보스 패턴이 플레이어에게 피해를 준 순간 호출한다. 일반(비우선) 재생이라 예고음(PlayPriority)을 밀어내지 않는다.
        /// 틱 패턴은 첫 타격과 TickHitSoundInterval 간격으로만 울리고, 한 프레임에는 MaxHitSoundsPerFrame개까지만 허용한다.
        /// 표현 전용이므로 어떤 예외도 호출자(보스 피해 처리)로 번지지 않는다.
        /// </summary>
        public static bool PatternHit(BossPatternKind kind, float gain = .5f)
        {
            try
            {
                var id = PatternHitSoundId(kind);
                if (id == null) return false;
                var now = Time.unscaledTime;
                if (IsTickHitKind(kind) && nextHitSound.TryGetValue(kind, out var next) && now < next) return false;
                if (hitSoundFrame != Time.frameCount) { hitSoundFrame = Time.frameCount; hitSoundsThisFrame = 0; }
                if (hitSoundsThisFrame >= MaxHitSoundsPerFrame) return false;
                if (!SoulSfx.Play(id, gain)) return false;
                hitSoundsThisFrame++;
                if (IsTickHitKind(kind)) nextHitSound[kind] = now + TickHitSoundInterval;
                return true;
            }
            catch (System.Exception exception) { Debug.LogException(exception); return false; }
        }

        private static System.Collections.Generic.HashSet<string> patternSoundIds;

        /// <summary>보스 패턴 예고·실행음 ID인지(사망음·보상음·기본 공격음은 아니다). 처치·비활성 뒤 정리에 쓴다.</summary>
        public static bool IsPatternSound(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (patternSoundIds == null)
            {
                var set = new System.Collections.Generic.HashSet<string>();
                foreach (BossPatternKind kind in System.Enum.GetValues(typeof(BossPatternKind)))
                {
                    set.Add(PatternWarningSoundId(kind));
                    var execution = PatternSoundId(kind);
                    if (execution != null) set.Add(execution);
                }
                patternSoundIds = set;
            }
            return patternSoundIds.Contains(id);
        }

        // 처치·새 판·비활성 뒤 이 보스의 패턴 소리가 남지 않게 한다(다른 소리는 끊지 않는다).
        private void StopPatternSounds()
        {
            try { SoulSfx.StopMatching(IsPatternSound); }
            catch (System.Exception exception) { Debug.LogException(exception, this); }
        }
    }
}
