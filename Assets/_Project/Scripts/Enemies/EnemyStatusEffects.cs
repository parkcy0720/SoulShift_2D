using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>
    /// 적이 스킬에서 받는 기절·둔화·밀쳐내기(IEnemyStatusEffects). 겹침 규칙은 PlayerStatusEffects와 같다.
    /// 상태만 들고 있고, 실제 이동·공격 정지는 EnemyBrain2D와 BossPatternController가 이 값을 읽어 반영한다.
    /// 시간은 Time.deltaTime으로 세므로 일시정지(timeScale 0) 중에는 지속 시간도 멈춘다.
    /// 사망하면 모든 효과가 끝나고 이후에는 받지 않는다. 새 런 정리는 Integration의 EnemyStatusEffectsRunResetBinding이 ClearAll을 호출한다.
    /// 보스 면역(기절·밀쳐내기)은 프리팹에서 정한다(임시, TBD).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class EnemyStatusEffects : MonoBehaviour, IEnemyStatusEffects, IEnemyChaseBlock, IEnemyAllyConversion
    {
        // 지금 아군인 적들(동시 아군 수 상한 확인용). 아군이 되거나 풀릴 때만 갱신한다.
        private static readonly HashSet<EnemyStatusEffects> LiveAllies = new HashSet<EnemyStatusEffects>();

        /// <summary>지금 아군으로 전환돼 있는 적 수.</summary>
        public static int AllyCount => LiveAllies.Count;

        /// <summary>PlayerStatusEffects.DefaultKnockbackSeconds와 같은 값.</summary>
        public const float DefaultKnockbackSeconds = 0.15f;

        /// <summary>추적 차단 한 번의 최대 지속 시간(초). 이보다 길게 받아도 잘린다(임시, 제안, 팀 합의 대기).</summary>
        public const float MaxChaseBlockSeconds = 10f;

        /// <summary>얼림 한 번의 최대 지속 시간(초). 이보다 길게 받아도 잘린다(임시, TBD).</summary>
        public const float MaxFreezeSeconds = 10f;

        /// <summary>동시에 들고 있는 차단 출처 수 상한. 넘으면 새 출처는 받지 않는다(임시, TBD).</summary>
        public const int MaxChaseBlockSources = 8;

        [SerializeField, Tooltip("켜면 기절을 받지 않는다(보스 임시 규칙, TBD)")] private bool immuneToStun;
        [SerializeField, Tooltip("켜면 밀쳐내기를 받지 않는다(보스 임시 규칙, TBD)")] private bool immuneToKnockback;
        [SerializeField, Tooltip("켜면 추적 차단을 받지 않는다(보스 제외 규칙, 제안, 팀 합의 대기)")] private bool immuneToChaseBlock;

        [SerializeField, Tooltip("켜면 얼림(상점 얼리기, #418)을 받지 않는다. 기본 꺼짐: 일반 적·잡몹·보스 모두 얼린다(TBD)")] private bool immuneToFreeze;
        [SerializeField, Tooltip("켜면 아군 전환을 받지 않는다(보스 제외 규칙, 제안, 팀 합의 대기). 기본 꺼짐 = 기존 동작")] private bool immuneToAllyConversion;

        private readonly List<int> allyIds = new List<int>(EnemyAllyRules.MaxSourcesPerEnemy);
        private readonly List<float> allyRemaining = new List<float>(EnemyAllyRules.MaxSourcesPerEnemy);
        private readonly List<int> chaseBlockIds = new List<int>(MaxChaseBlockSources);
        private readonly List<float> chaseBlockRemaining = new List<float>(MaxChaseBlockSources);
        private EnemyHealth health;
        private bool subscribed;
        private float stunRemaining;
        private float slowRemaining;
        private float slowMultiplier = 1f;
        private float frostSlowRemaining;
        private float knockbackRemaining;
        private float freezeRemaining;
        private Vector2 knockbackVelocity;
        private int knockbackSerial;

        public bool IsStunned => stunRemaining > 0f;
        public bool IsSlowed => slowRemaining > 0f;

        /// <summary>서리 지대 둔화(<see cref="ApplyFrostSlow"/>)가 걸려 있는 동안 true. 눈송이 표시(#430)가 쓴다.</summary>
        public bool IsFrostSlowed => frostSlowRemaining > 0f && IsSlowed;
        public bool IsKnockedBack => knockbackRemaining > 0f;
        public float SlowMultiplier => IsSlowed ? slowMultiplier : 1f;

        /// <summary>
        /// 얼림(상점 얼리기, #418) 중이면 true. 기절과 별개 상태라 기절 면역인 보스도 얼는다.
        /// 이동·공격(새 시전·진행 중 패턴 타이머)이 멈추고, 서리 둔화·기절과 서로 덮어쓰지 않고 따로 센다. 파란 필터 표시는 EnemyStatusIndicator가 맡는다.
        /// </summary>
        public bool IsFrozen => freezeRemaining > 0f;

        /// <summary>얼림이 끝날 때까지 남은 초(얼려 있지 않으면 0).</summary>
        public float FreezeRemaining => freezeRemaining;

        public bool ImmuneToFreeze => immuneToFreeze;

        /// <summary>기절·밀쳐내기·얼림 중이면 이동·공격 판단을 멈춰야 한다.</summary>
        public bool IsActionBlocked => IsStunned || IsKnockedBack || IsFrozen;

        /// <summary>밀려나는 중이면 그 속도, 아니면 0. 얼어 있는 동안은 밀리지 않는다(0).</summary>
        public Vector2 KnockbackVelocity => IsKnockedBack && !IsFrozen ? knockbackVelocity : Vector2.zero;

        /// <summary>밀쳐내기가 새로 적용될 때마다 1씩 늘어난다. 표시가 연속 밀쳐내기를 처음부터 다시 재생하는 데 쓴다.</summary>
        public int KnockbackSerial => knockbackSerial;

        /// <summary>유효한 추적 차단 출처가 하나라도 있으면 true. 사망·면역이면 항상 false.</summary>
        public bool IsChaseBlocked => chaseBlockIds.Count > 0;

        public bool ImmuneToChaseBlock => immuneToChaseBlock;

        /// <summary>유효한 아군 전환 출처가 하나라도 있으면 true. 사망·면역이면 항상 false.</summary>
        public bool IsAlly => allyIds.Count > 0;

        public bool ImmuneToAllyConversion => immuneToAllyConversion;

        public bool ImmuneToStun => immuneToStun;
        public bool ImmuneToKnockback => immuneToKnockback;

        private bool CanReceive
        {
            get
            {
                Subscribe();
                return health != null && health.IsAlive;
            }
        }

        private void Awake() => Subscribe();

        private void OnEnable() => Subscribe();

        // Awake·OnEnable이 불리지 않는 곳(EditMode 테스트)에서도 쓰이도록 처음 필요할 때 한 번 구독한다.
        private void Subscribe()
        {
            if (health == null) health = GetComponent<EnemyHealth>();
            if (subscribed || health == null) return;

            health.Died += OnDied;
            subscribed = true;
        }

        private void OnDisable()
        {
            if (subscribed && health != null)
            {
                health.Died -= OnDied;
                subscribed = false;
            }

            ClearAll();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Tick(Time.deltaTime);
        }

        /// <summary>면역을 바꾼다. 새로 면역이 된 효과는 바로 해제한다.</summary>
        public void SetImmunity(bool stun, bool knockback)
        {
            immuneToStun = stun;
            immuneToKnockback = knockback;
            if (stun) stunRemaining = 0f;
            if (knockback)
            {
                knockbackRemaining = 0f;
                knockbackVelocity = Vector2.zero;
            }
        }

        /// <summary>추적 차단 면역을 바꾼다. 새로 면역이 되면 걸려 있던 차단은 바로 해제한다.</summary>
        public void SetChaseBlockImmunity(bool value)
        {
            immuneToChaseBlock = value;
            if (value) ClearChaseBlocks();
        }

        /// <summary>아군 전환 면역을 바꾼다. 새로 면역이 되면 걸려 있던 전환은 바로 해제한다.</summary>
        public void SetAllyConversionImmunity(bool value)
        {
            immuneToAllyConversion = value;
            if (value) ClearAllies();
        }

        public bool ConvertToAlly(int sourceId, float seconds)
        {
            var index = allyIds.IndexOf(sourceId);
            var canReceive = CanReceive;
            if (!EnemyAllyRules.CanConvert(canReceive, immuneToAllyConversion, seconds, IsAlly, LiveAllies.Count)) return false;

            var capped = EnemyAllyRules.ClampSeconds(seconds);
            if (index >= 0)
            {
                allyRemaining[index] = Mathf.Max(allyRemaining[index], capped);
                return true;
            }

            if (allyIds.Count >= EnemyAllyRules.MaxSourcesPerEnemy) return false;

            allyIds.Add(sourceId);
            allyRemaining.Add(capped);
            LiveAllies.Add(this);
            freezeRemaining = 0f; // 아군이 된 적은 얼림 대상이 아니다.
            return true;
        }

        public bool ReleaseAlly(int sourceId)
        {
            var index = allyIds.IndexOf(sourceId);
            if (index < 0) return false;

            allyIds.RemoveAt(index);
            allyRemaining.RemoveAt(index);
            if (allyIds.Count == 0) LiveAllies.Remove(this);
            return true;
        }

        public bool ApplyChaseBlock(int sourceId, float seconds)
        {
            if (!CanReceive || immuneToChaseBlock || !IsPositive(seconds)) return false;

            var capped = Mathf.Min(seconds, MaxChaseBlockSeconds);
            var index = chaseBlockIds.IndexOf(sourceId);
            if (index >= 0)
            {
                chaseBlockRemaining[index] = Mathf.Max(chaseBlockRemaining[index], capped);
                return true;
            }

            if (chaseBlockIds.Count >= MaxChaseBlockSources) return false;

            chaseBlockIds.Add(sourceId);
            chaseBlockRemaining.Add(capped);
            return true;
        }

        public bool ReleaseChaseBlock(int sourceId)
        {
            var index = chaseBlockIds.IndexOf(sourceId);
            if (index < 0) return false;

            chaseBlockIds.RemoveAt(index);
            chaseBlockRemaining.RemoveAt(index);
            return true;
        }

        public bool ApplyStun(float seconds)
        {
            if (!CanReceive || immuneToStun || !IsPositive(seconds)) return false;

            stunRemaining = Mathf.Max(stunRemaining, seconds);
            return true;
        }

        /// <summary>
        /// 얼린다(이동·공격 정지, 보스 포함). 이미 얼어 있으면 남은 시간이 더 긴 쪽을 따른다. 사망·면역·아군(정신 지배 중)·잘못된 인자면 false.
        /// seconds는 <see cref="MaxFreezeSeconds"/>로 잘린다. 시간은 scaled deltaTime이라 일시정지 중에는 흐르지 않는다.
        /// </summary>
        public bool ApplyFreeze(float seconds)
        {
            if (!CanReceive || immuneToFreeze || IsAlly || !IsPositive(seconds)) return false;

            freezeRemaining = Mathf.Max(freezeRemaining, Mathf.Min(seconds, MaxFreezeSeconds));
            return true;
        }

        /// <summary>얼림만 즉시 해제한다. 해제할 것이 있었으면 true.</summary>
        public bool ReleaseFreeze()
        {
            var had = freezeRemaining > 0f;
            freezeRemaining = 0f;
            return had;
        }

        public bool ApplySlow(float speedMultiplier, float seconds)
        {
            if (!CanReceive || !IsPositive(seconds) || !(speedMultiplier > 0f) || speedMultiplier > 1f) return false;

            slowMultiplier = IsSlowed ? Mathf.Min(slowMultiplier, speedMultiplier) : speedMultiplier;
            slowRemaining = Mathf.Max(slowRemaining, seconds);
            return true;
        }

        /// <summary>
        /// 서리 지대가 거는 둔화. 이동 속도 효과는 <see cref="ApplySlow"/>와 같고(겹침 규칙 포함), 눈송이 표시용 출처만 따로 기억한다.
        /// 다른 둔화(빙의·보스 패턴 등)는 눈송이를 띄우지 않는다.
        /// </summary>
        public bool ApplyFrostSlow(float speedMultiplier, float seconds)
        {
            if (!ApplySlow(speedMultiplier, seconds)) return false;

            frostSlowRemaining = Mathf.Max(frostSlowRemaining, seconds);
            return true;
        }

        public bool ApplyKnockback(Vector2 direction, float distance, float seconds = DefaultKnockbackSeconds)
        {
            var sqrMagnitude = direction.sqrMagnitude;
            if (!CanReceive || immuneToKnockback || !IsPositive(distance) || !IsPositive(seconds)
                || !(sqrMagnitude >= 0.0001f) || float.IsInfinity(sqrMagnitude)) return false;

            knockbackVelocity = direction.normalized * (distance / seconds);
            knockbackRemaining = seconds;
            knockbackSerial++;
            return true;
        }

        public void ClearAll()
        {
            stunRemaining = 0f;
            slowRemaining = 0f;
            slowMultiplier = 1f;
            frostSlowRemaining = 0f;
            knockbackRemaining = 0f;
            knockbackVelocity = Vector2.zero;
            freezeRemaining = 0f;
            ClearChaseBlocks();
            ClearAllies();
        }

        private void ClearAllies()
        {
            allyIds.Clear();
            allyRemaining.Clear();
            LiveAllies.Remove(this);
        }

        private void TickAllies(float deltaTime)
        {
            for (var i = allyIds.Count - 1; i >= 0; i--)
            {
                allyRemaining[i] -= deltaTime;
                if (allyRemaining[i] <= 0f)
                {
                    allyIds.RemoveAt(i);
                    allyRemaining.RemoveAt(i);
                }
            }

            if (allyIds.Count == 0) LiveAllies.Remove(this);
        }

        private void ClearChaseBlocks()
        {
            chaseBlockIds.Clear();
            chaseBlockRemaining.Clear();
        }

        private void OnDied(EnemyDeathInfo _) => ClearAll();

        private void TickChaseBlocks(float deltaTime)
        {
            for (var i = chaseBlockIds.Count - 1; i >= 0; i--)
            {
                chaseBlockRemaining[i] -= deltaTime;
                if (chaseBlockRemaining[i] <= 0f)
                {
                    chaseBlockIds.RemoveAt(i);
                    chaseBlockRemaining.RemoveAt(i);
                }
            }
        }

        private void Tick(float deltaTime)
        {
            TickChaseBlocks(deltaTime);
            TickAllies(deltaTime);
            if (!IsStunned && !IsSlowed && !IsKnockedBack && !IsFrozen) return;

            stunRemaining = Mathf.Max(0f, stunRemaining - deltaTime);
            slowRemaining = Mathf.Max(0f, slowRemaining - deltaTime);
            frostSlowRemaining = Mathf.Max(0f, frostSlowRemaining - deltaTime);
            knockbackRemaining = Mathf.Max(0f, knockbackRemaining - deltaTime);
            freezeRemaining = Mathf.Max(0f, freezeRemaining - deltaTime);
        }

        private static bool IsPositive(float value) => value > 0f && !float.IsInfinity(value);
    }
}
