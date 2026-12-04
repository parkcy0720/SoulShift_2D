using System;
using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    public enum PlayerForm
    {
        Soul,
        Body
    }

    public enum BodyLeaveReason
    {
        Collapse,
        Voluntary,
        /// <summary>육체 HP 0(#620). 붕괴 0과 같이 영혼으로 돌아간다.</summary>
        Death
    }

    /// <summary>
    /// 플레이어의 육체·영혼 상태와 육체 HP를 소유한다. 상태 전환은 이 컴포넌트에서만 수행한다.
    /// 빙의(시체 선택)·자발 이탈·붕괴는 이후 작업에서 이 컴포넌트의 전환 함수를 호출하도록 추가한다.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerStateController : MonoBehaviour, IPlayerDamageFilterHost, IPlayerDamageNotifier, IPlayerShieldHost
    {
        [Header("영혼")]
        [Tooltip("영혼 상태로 버틸 수 있는 시간(초). 넘기면 게임 오버를 요청한다. 영혼으로 돌아올 때마다 이 값으로 새로 시작한다(#620, 30초).")]
        [SerializeField, Min(1f)] private float soulTimeLimit = DefaultSoulTimeLimit;

        [Tooltip("영혼 이동속도(유닛/초). 기획 수치 미정이라 임시값.")]
        [SerializeField, Min(0f)] private float soulMoveSpeed = 4f;

        /// <summary>영혼 시간 기본값(초). 2026-11-27 회의로 60초에서 30초로 줄였다(#620).</summary>
        public const float DefaultSoulTimeLimit = 30f;

        private PlayerMovement movement;
        private PossessionStacks possessionStacks;
        private float bodyMaxHp;
        private float shopMaxHpBonus;
        private float soulTimeRemaining;
        private bool soulTimeExpired;
        private float invincibleRemaining;
        private bool shielded; // 상점 쉴드(#416). 시간은 ShopShieldEffect가 센다.
        private bool gameOverRequested;
        private Func<bool> soulExpiryInterceptor;

        // GameFlow가 거부한 게임 오버 요청의 사유. PLAY로 돌아오면 다시 요청한다. 보류 중이 아니면 null.
        private string pendingGameOverReason;

        // 피해 필터 조회용 재사용 목록(#363). 피해마다 새로 할당하지 않는다.
        private readonly List<IPlayerDamageFilter> damageFilterBuffer = new List<IPlayerDamageFilter>(4);
        private readonly List<IPlayerDamageFilter> registeredDamageFilters = new List<IPlayerDamageFilter>(4);
        private readonly List<MonoBehaviour> damageFilterComponentBuffer = new List<MonoBehaviour>(4);

        public PlayerForm Form { get; private set; }

        /// <summary>게임 오버 확정 또는 전달 보류 상태. 재시작 시 해제된다.</summary>
        public bool IsGameOverRequested => gameOverRequested;

        /// <summary>Stops player attacks while a cinematic owns the player.</summary>
        public bool IsAttackSuspended { get; set; }

        public bool IsPossessionAnimating { get; internal set; }
        internal bool PossessionProtection { get; set; }

        /// <summary>조작 불가 컷씬 동안 영혼 제한 시간을 정지한다. 호출자가 이전 값을 복구한다.</summary>
        public bool IsSoulTimerSuspended { get; set; }

        /// <summary>
        /// QA용 개발자 창(#393)의 무적 토글. 켜져 있으면 TakeDamage가 HP를 줄이지 않는다.
        /// 피해만 막고 붕괴·영혼 제한 시간·상태이상·빙의 규칙은 그대로 둔다. 새 런(ResetForNewRun)에서 꺼진다.
        /// 릴리스 빌드에서는 항상 false이고 설정해도 무시한다.
        /// </summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool IsDamageBlockedForTesting { get; set; }
#else
        public bool IsDamageBlockedForTesting { get => false; set { } }
#endif

        /// <summary>영혼과 빙의 연출 중에는 피해·넉백·상태 이상을 받지 않는다. 전투 쪽은 피해 전에 이 값을 확인한다.</summary>
        public bool IsInvincible => Form == PlayerForm.Soul || invincibleRemaining > 0f || PossessionProtection || shielded;

        /// <summary>상점 쉴드(#416) 중인지. 켜져 있으면 <see cref="IsInvincible"/>이 true라 피해·기절·둔화·밀쳐내기·끌어당김을 모두 받지 않는다. 영혼 제한 시간 감소는 그대로다.</summary>
        public bool IsShielded => shielded;

        /// <summary>쉴드를 켜거나 끈다(ShopShieldEffect가 호출). 새 런·게임 오버 요청에서는 스스로 꺼진다.</summary>
        public void SetShielded(bool on) => shielded = on;

        /// <summary>
        /// 영혼 사냥꾼(최종 보스) 전투 표지. 평소 1이고 전투 동안 보스 쪽(BossArrivalSequence)이 1보다 크게 정하며, 새 런에서 1로 돌아온다.
        /// 2026-12-03(AD-Q52, #687)부터 값 자체는 소모 속도에 쓰지 않는다. 1보다 크면 IsHunterFight이고,
        /// 붕괴는 사냥꾼 전투용 시간(30초)으로 줄며 영혼 제한 시간(30초)은 그대로다. 음수는 0으로 처리한다.
        /// </summary>
        public float DrainSpeedMultiplier
        {
            get => drainSpeedMultiplier;
            set => drainSpeedMultiplier = PlayerDrainRules.Sanitize(value);
        }

        private float drainSpeedMultiplier = PlayerDrainRules.NormalMultiplier;

        /// <summary>영혼 사냥꾼 전투 중인가(AD-Q52). BossArrivalSequence가 DrainSpeedMultiplier로 알리는 기존 신호를 읽는다.</summary>
        public bool IsHunterFight => PlayerDrainRules.IsHunterFight(drainSpeedMultiplier);

        /// <summary>영혼 상태의 남은 시간(초). 육체 상태에서는 의미 없다.</summary>
        public float SoulTimeRemaining => soulTimeRemaining;

        public float SoulTimeLimit => soulTimeLimit;

        /// <summary>영혼 제한 시간이 이미 끝났는지. 이벤트를 놓친 쪽도 이 값으로 확인할 수 있다.</summary>
        public bool IsSoulTimeExpired => soulTimeExpired;

        /// <summary>현재 육체 데이터. 영혼 상태면 null.</summary>
        public BodyDefinition CurrentBody { get; private set; }

        /// <summary>이번 판에서 마지막으로 진입한 육체(#420 부활권 복귀용). 영혼이 돼도 유지되고 새 판(ResetForNewRun)에서 null로 돌아간다.</summary>
        public BodyDefinition LastBody { get; private set; }

        public float CurrentHp { get; private set; }

        /// <summary>현재 육체의 최대 HP. 빙의 스택 보너스(#424)가 반영된 값이며 육체에 진입할 때 정해진다. 영혼이면 0.</summary>
        public float MaxHp => CurrentBody != null ? bodyMaxHp : 0f;

        /// <summary>상태가 바뀐 뒤 한 번 호출된다.</summary>
        public event Action<PlayerForm> FormChanged;

        /// <summary>영혼 제한 시간이 끝났을 때 한 번만 호출된다.</summary>
        public event Action SoulTimeExpired;

        /// <summary>(현재 HP, 최대 HP). 육체 진입과 피해 후에 호출된다. HUD는 읽기만 한다.</summary>
        public event Action<float, float> HpChanged;

        /// <summary>육체 HP가 0이 되었을 때 한 번 호출된다. 직후 영혼으로 돌아가며(#620) BodyDissolved(Death)가 이어진다.</summary>
        public event Action BodyDied;

        /// <summary>
        /// 피해가 실제로 HP에 반영된 직후 호출된다(#363). Applied &gt; 0. 공격자·원래 피해를 함께 전달한다.
        /// 가시 갑주 반사가 이 이벤트를 쓴다. 영혼·무적·정지로 거부된 피해와 전부 방어된 피해에는 호출되지 않는다.
        /// </summary>
        public event Action<PlayerDamageResult> Damaged;

        /// <summary>필터(불굴의 의지 등)가 피해를 전부 막았을 때 호출된다(#363). HP는 변하지 않는다. 방어 연출용.</summary>
        public event Action<PlayerDamageResult> DamageBlocked;

        /// <summary>
        /// 붕괴 0·자발 이탈로 육체가 소멸해 영혼이 된 직후 한 번 호출된다. 인자는 사라진 육체와 사유.
        /// 스킬 1개 상실 처리(C)는 이 이벤트를 쓴다. 붕괴 0·자발 이탈·HP 0(#620)에서 호출되고 재시작 초기화에서는 호출되지 않는다.
        /// </summary>
        public event Action<BodyDefinition, BodyLeaveReason> BodyDissolved;

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            if (!TryGetComponent<SoulDeathScatter>(out _)) gameObject.AddComponent<SoulDeathScatter>();
            // 상점 연결(최대 체력 증가·체력 포션)은 코드로 붙인다. Player 프리팹과 Main은 수정하지 않는다(#419·#415).
            if (!TryGetComponent<PlayerShopLink>(out _)) gameObject.AddComponent<PlayerShopLink>();
            // 시간 종료 사망 API(#685)도 같은 방식으로 코드에서 붙인다.
            if (!TryGetComponent<PlayerTimeOverDeath>(out _)) gameObject.AddComponent<PlayerTimeOverDeath>();
            // 다른 컴포넌트가 Start에서 Form을 읽어도 올바른 시작 상태가 보이도록 Awake에서 정한다.
            ResetForNewRun();
        }

        private void Update()
        {
            RetryPendingGameOver();
            if (PlayerPauseRule.IsPlayerControlLocked()) return;

            // Time.deltaTime은 timeScale이 0이면 0이므로 일시정지 중에는 무적 시간도 줄지 않는다.
            if (invincibleRemaining > 0f) invincibleRemaining = Mathf.Max(0f, invincibleRemaining - Time.deltaTime);

            if (Form != PlayerForm.Soul || soulTimeExpired || IsSoulTimerSuspended) return;

            // Time.deltaTime은 timeScale이 0이면 0이므로 일시정지 중에는 줄지 않는다. 사냥꾼 전투에서도 속도는 그대로다(#687, #553 1.1배 폐기).
            soulTimeRemaining = Mathf.Max(0f, soulTimeRemaining - Time.deltaTime);

            if (soulTimeRemaining <= 0f)
            {
                // #420: 부활권 같은 쪽이 만료를 가로채면(복귀·연장) 게임 오버를 요청하지 않는다.
                if (TryInterceptSoulExpiry()) return;

                soulTimeExpired = true;
                Debug.Log($"{name}: 영혼 제한 시간 만료", this);
                SoulTimeExpired?.Invoke();
                RequestGameOver("영혼 제한 시간 만료");
            }
        }

        /// <summary>런 시작·재시작 시 영혼 상태로 초기화한다.</summary>
        public void ResetForNewRun()
        {
            gameOverRequested = false;
            pendingGameOverReason = null;
            shielded = false;
            IsDamageBlockedForTesting = false;
            shopMaxHpBonus = 0f; // 상점 구매는 판마다 초기화된다(#419).
            DrainSpeedMultiplier = PlayerDrainRules.NormalMultiplier; // 재시작이면 최종 보스전 배율을 원복한다(#553).

            LastBody = null;
            EnterSoul();
        }

        /// <summary>
        /// 영혼 제한 시간 만료를 가로챌 처리기를 하나 등록한다(#420 부활권). null이면 해제.
        /// 처리기는 만료 순간(영혼, 게임 오버 요청 전)에 호출되며, 복귀(<see cref="EnterBody"/>)나 연장(<see cref="ExtendSoulTime"/>)을
        /// 실제로 수행했으면 true를 돌려준다. false나 예외면 기존대로 게임 오버를 요청한다.
        /// </summary>
        public void SetSoulExpiryInterceptor(Func<bool> interceptor) => soulExpiryInterceptor = interceptor;

        /// <summary>영혼 상태의 남은 시간을 이 값(초)으로 다시 채운다. 영혼이 아니거나 게임 오버 요청 뒤, 0 이하면 false.</summary>
        public bool ExtendSoulTime(float seconds)
        {
            if (Form != PlayerForm.Soul || gameOverRequested || !(seconds > 0f) || float.IsInfinity(seconds)) return false;

            soulTimeRemaining = seconds;
            soulTimeExpired = false;
            return true;
        }

        private bool TryInterceptSoulExpiry()
        {
            if (soulExpiryInterceptor == null || gameOverRequested) return false;

            try
            {
                return soulExpiryInterceptor();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return false;
            }
        }

        /// <summary>
        /// 육체로 전환한다. 영혼에서 빙의하면 HP는 최대치로 시작한다.
        /// 육체→육체 직접 전환은 이전 HP 비율을 새 최대 HP에 적용한다(예: 50/150 → 60/180). 2026-11-10 사용자 확정.
        /// 결과는 정수로 반올림하고, 살아 있는 몸에서 넘어왔으므로 최소 1을 보장한다.
        /// 영혼→육체, 육체→육체 직접 전환 모두 이 함수를 통한다. 시체 유효 검사는 호출하는 쪽(빙의)이 맡는다.
        /// </summary>
        public bool EnterBody(BodyDefinition body)
        {
            if (body == null)
            {
                Debug.LogError($"{name}: EnterBody에 BodyDefinition이 비어 있습니다.", this);
                return false;
            }

            if (gameOverRequested) return false;

            // 스택 보너스는 호출 전에 기록돼 있어야 임계 도달 빙의가 보너스 반영 최대 HP로 시작한다(§18.6).
            var newMaxHp = ResolveMaxHp(body);
            var entryHp = ResolveEntryHp(newMaxHp);
            CurrentBody = body;
            LastBody = body;
            bodyMaxHp = newMaxHp;
            invincibleRemaining = 0f; // 직접 전환에서 이전 몸의 무적이 새 몸에 남지 않게 한다.
            CurrentHp = entryHp;
            Form = PlayerForm.Body;
            movement.SetMoveSpeed(body.MoveSpeed);

            FormChanged?.Invoke(Form);
            HpChanged?.Invoke(CurrentHp, MaxHp);
            return true;
        }

        /// <summary>
        /// 육체 HP를 줄인다. 공격자 정보 없이 받는 기존 진입점이며 <see cref="TakeDamage(float, GameObject)"/>에 source = null로 위임한다.
        /// </summary>
        public bool TakeDamage(float amount) => TakeDamage(amount, null);

        /// <summary>
        /// 육체 HP를 줄인다. 영혼 상태, 일시정지 중, 이미 게임 오버를 요청한 뒤라면 무시하고 false를 반환한다.
        /// 거부 조건을 통과하면 Player에 붙은 <see cref="IPlayerDamageFilter"/>가 피해를 막거나 줄일 수 있다(#363).
        /// 필터가 전부 막으면 HP는 그대로이고 <see cref="DamageBlocked"/>가 호출되며 false를 반환한다. 반환값은 실제 HP 피해 적용 여부다.
        /// <paramref name="source"/>는 공격한 적·보스이며, 공격자가 없는 환경·바닥 피해는 null이다.
        /// HP가 0이 되면 붕괴 0과 같이 영혼으로 돌아간다(#620). 영혼 시간은 새로 시작하고 스킬 상실은 <see cref="BodyDissolved"/>로 한 번만 알린다.
        /// </summary>
        public bool TakeDamage(float amount, GameObject source)
        {
            if (amount <= 0f || Form != PlayerForm.Body || gameOverRequested || IsInvincible) return false;
            if (IsDamageBlockedForTesting) return false;

            // 정지 중에는 전투가 멈춰야 하므로 피해도 받지 않는다.
            if (PlayerPauseRule.IsPlayerControlLocked()) return false;

            float applied = ResolveDamageFilters(amount, source);
            if (!(applied > 0f))
            {
                DamageBlocked?.Invoke(new PlayerDamageResult(amount, 0f, source));
                return false;
            }

            CurrentHp = Mathf.Max(0f, CurrentHp - applied);
            HpChanged?.Invoke(CurrentHp, MaxHp);

            if (CurrentHp <= 0f)
            {
                BodyDied?.Invoke();
                DissolveBody(BodyLeaveReason.Death);
            }

            // HP 반영과 사망 처리를 끝낸 뒤 알린다. 구독자 예외가 피해 처리를 되돌리지 않는다.
            Damaged?.Invoke(new PlayerDamageResult(amount, applied, source));
            return true;
        }

        /// <summary>
        /// 시간 종료 사망(#685, AD-Q53). 육체·영혼(무적) 어느 상태든, 쉴드·무적·피해 필터·부활권 가로채기와 상관없이 즉시 사망으로 확정하고
        /// 기존 게임 오버 흐름(<see cref="RequestGameOver"/>)으로 보낸다. 이미 게임 오버 요청이 있으면 false(한 번만).
        /// 육체는 HP를 0으로 만들되 영혼으로 돌아가지 않고(스킬 상실·<see cref="BodyDied"/> 슬로우 중복 없음) 영혼 시간 만료 이벤트도 내지 않는다.
        /// 일시정지 중이면 GameFlow가 요청을 거부하고 재개 뒤 보류분이 다시 전달된다. 보스 쪽은 <see cref="PlayerTimeOverDeath"/>를 부른다.
        /// </summary>
        internal bool KillByTimeOver(string reason)
        {
            if (gameOverRequested) return false;

            invincibleRemaining = 0f;
            if (Form == PlayerForm.Body && CurrentHp > 0f)
            {
                CurrentHp = 0f;
                HpChanged?.Invoke(CurrentHp, MaxHp);
            }

            RequestGameOver(string.IsNullOrEmpty(reason) ? "시간 종료 사망" : reason);
            return true;
        }

        /// <summary>플레이어의 자식이 아닌 곳에 있는 필터를 명시적으로 등록한다(#292·#298). 중복 등록은 무시한다.</summary>
        public void RegisterDamageFilter(IPlayerDamageFilter filter)
        {
            if (filter != null && !registeredDamageFilters.Contains(filter)) registeredDamageFilters.Add(filter);
        }

        public void UnregisterDamageFilter(IPlayerDamageFilter filter) => registeredDamageFilters.Remove(filter);

        private float ResolveDamageFilters(float amount, GameObject source)
        {
            damageFilterBuffer.Clear();
            damageFilterComponentBuffer.Clear();
            for (int i = 0; i < registeredDamageFilters.Count; i++)
            {
                var registered = registeredDamageFilters[i];
                if (registered is MonoBehaviour behaviour && !behaviour.isActiveAndEnabled) continue;
                damageFilterBuffer.Add(registered);
            }

            GetComponentsInChildren(false, damageFilterComponentBuffer);
            for (int i = 0; i < damageFilterComponentBuffer.Count; i++)
            {
                var component = damageFilterComponentBuffer[i];
                if (component is IPlayerDamageFilter filter && component.isActiveAndEnabled && !damageFilterBuffer.Contains(filter)) damageFilterBuffer.Add(filter);
            }

            damageFilterComponentBuffer.Clear();
            if (damageFilterBuffer.Count == 0) return amount;

            PlayerDamageFilterRules.SortByOrder(damageFilterBuffer);
            float result = PlayerDamageFilterRules.Resolve(damageFilterBuffer, amount, source);
            damageFilterBuffer.Clear();
            return result;
        }

        /// <summary>
        /// 육체 HP를 회복한다. 최대 HP를 넘지 않게 자르고, 실제로 회복되었으면 true를 반환한다.
        /// 영혼 상태, 일시정지 중, 게임 오버 요청 뒤, HP 0 이하, 이미 최대 HP, 0 이하 값(또는 NaN)이면 HP를 바꾸지 않고 false를 반환한다.
        /// 최대 HP에서 물약을 소비하지 않는 정책(2026-11-03 제안)은 이 false로 표현한다.
        /// </summary>
        public bool Heal(float amount) => HealBody(amount, allowRewardSelection: false);

        /// <summary>상자 수령 화면의 선택 정지 중에도 보상 HP를 적용한다.</summary>
        public bool HealFromChestReward(float amount) => HealBody(amount, allowRewardSelection: true);

        private bool HealBody(float amount, bool allowRewardSelection)
        {
            if (!(amount > 0f) || float.IsInfinity(amount)) return false;
            if (Form != PlayerForm.Body || gameOverRequested || CurrentHp <= 0f) return false;
            var controlLocked = allowRewardSelection
                ? PlayerPauseRule.IsGamePaused()
                : PlayerPauseRule.IsPlayerControlLocked();
            var chestSelection = allowRewardSelection && GameFlow.Instance != null
                && GameFlow.Instance.IsOnlyPausedFor(PauseReason.Selection);
            if (controlLocked && !chestSelection) return false;

            var max = MaxHp;
            if (CurrentHp >= max) return false;

            // HP를 먼저 확정한 뒤 알린다. 구독자가 예외를 던져도 회복은 이미 반영돼 있다.
            CurrentHp = Mathf.Min(max, CurrentHp + amount);
            HpChanged?.Invoke(CurrentHp, max);
            return true;
        }

        /// <summary>
        /// 육체를 소멸시키고 영혼으로 전환한다. 붕괴 0·자발 이탈이 이 함수를 통한다.
        /// 정지 중이거나 육체 상태가 아니거나 이미 사망했다면(HP 0 우선) false를 반환한다.
        /// </summary>
        public bool LeaveBody(BodyLeaveReason reason)
        {
            if (Form != PlayerForm.Body || gameOverRequested || CurrentHp <= 0f) return false;
            if (PlayerPauseRule.IsPlayerControlLocked()) return false;

            DissolveBody(reason);
            return true;
        }

        // 육체 소멸의 유일한 확정 지점. 붕괴 0·자발 이탈·HP 0이 모두 여기를 지나므로 영혼 전환과 BodyDissolved는 한 번만 일어난다(#620).
        private void DissolveBody(BodyLeaveReason reason)
        {
            var dissolvedBody = CurrentBody;
            Debug.Log($"{name}: 육체 소멸({reason})", this);
            EnterSoul();
            BodyDissolved?.Invoke(dissolvedBody, reason);
        }

        /// <summary>
        /// 육체 상태에서 이 시간(초) 동안 피해를 받지 않는다. 빙의 연출이 호출한다. 이미 더 긴 무적이 남아 있으면 유지한다.
        /// 영혼 전환·재시작이면 해제된다. 육체가 아니면 무시한다.
        /// </summary>
        public void GrantInvincibility(float seconds)
        {
            if (Form != PlayerForm.Body) return;
            invincibleRemaining = Mathf.Max(invincibleRemaining, seconds);
        }

        /// <summary>연출이 중간에 끊길 때 남은 무적을 즉시 해제한다.</summary>
        public void ClearInvincibility() => invincibleRemaining = 0f;

        /// <summary>새 육체의 시작 HP. 살아 있는 육체에서 넘어오면 이전 HP 비율을 유지하고, 그 외에는 최대치다.</summary>
        private float ResolveEntryHp(float newMaxHp)
        {
            // 이전 몸이 진입할 때의 최대 HP(스택 보너스 포함)를 기준으로 비율을 구한다.
            var previousMax = CurrentBody != null ? bodyMaxHp : 0f;
            if (Form != PlayerForm.Body || previousMax <= 0f || !(CurrentHp > 0f)) return newMaxHp;

            var ratio = Mathf.Clamp01(CurrentHp / previousMax);
            // Mathf.Round는 .5를 짝수로 보내므로 일반 반올림(올림 쪽)을 쓴다.
            var rounded = Mathf.Floor(ratio * newMaxHp + 0.5f);
            return Mathf.Clamp(rounded, 1f, newMaxHp);
        }

        /// <summary>상점 최대 체력 증가 합계(#419). 같은 판의 모든 육체에 고정값으로 더한다(스택 비율은 곱하지 않는다).</summary>
        public float ShopMaxHpBonus => shopMaxHpBonus;

        /// <summary>
        /// 상점 최대 체력 증가 합계를 바꾼다(#419). 육체 상태면 최대 HP만 그만큼 바꾸고 현재 HP는 그대로 둔 채 HP 변경을 알린다.
        /// 영혼 상태면 값만 저장하고 다음 육체 진입(<see cref="EnterBody"/>)에서 반영된다. 새 판은 <see cref="ResetForNewRun"/>이 0으로 되돌린다.
        /// </summary>
        public void SetShopMaxHpBonus(float bonus)
        {
            bonus = float.IsNaN(bonus) || bonus < 0f ? 0f : Mathf.Round(bonus);
            if (Mathf.Approximately(bonus, shopMaxHpBonus)) return;

            var delta = bonus - shopMaxHpBonus;
            shopMaxHpBonus = bonus;
            if (CurrentBody == null) return;

            bodyMaxHp += delta;
            HpChanged?.Invoke(CurrentHp, MaxHp);
        }

        /// <summary>육체의 최대 HP. 빙의 스택 보너스(PossessionStacks)에 상점 최대 체력 증가(#419)를 더한 값이다.</summary>
        private float ResolveMaxHp(BodyDefinition body)
        {
            if (possessionStacks == null) TryGetComponent(out possessionStacks);
            var baseHp = possessionStacks != null ? possessionStacks.GetMaxHp(body) : body.MaxHp;
            return baseHp + shopMaxHpBonus;
        }

        private void EnterSoul()
        {
            CurrentBody = null;
            bodyMaxHp = 0f;
            invincibleRemaining = 0f;
            CurrentHp = 0f;
            Form = PlayerForm.Soul;
            soulTimeRemaining = soulTimeLimit;
            soulTimeExpired = false;
            movement.SetMoveSpeed(soulMoveSpeed);
            FormChanged?.Invoke(Form);
        }

        /// <summary>플레이어 쪽 게임 오버 요청은 이 함수 한 곳에서만 보낸다. 같은 런에서 한 번만 보낸다.</summary>
        private void RequestGameOver(string reason)
        {
            if (gameOverRequested) return;
            gameOverRequested = true;
            shielded = false; // 사망·게임 오버 때 쉴드 정리(#416)

            var flow = GameFlow.Instance;
            if (flow == null)
            {
                Debug.LogWarning($"{name}: 게임 오버 요청({reason}) — GameFlow가 없어 전달하지 못했습니다.", this);
                return;
            }

            Debug.Log($"{name}: 게임 오버 요청({reason})", this);
            // 사망 순간 슬로우(#625) 뒤에 게임 오버가 된다.
            if (!flow.RequestDefeat())
            {
                // 거부된 요청을 완료로 두면 HP 0인 채로 진행이 막히므로, 보류했다가 PLAY로 돌아오면 다시 요청한다.
                pendingGameOverReason = reason;
                Debug.LogWarning($"{name}: GameFlow가 게임 오버 요청을 거부해 보류합니다. 현재 상태: {flow.State}", this);
            }
        }

        private void RetryPendingGameOver()
        {
            if (pendingGameOverReason == null) return;

            var flow = GameFlow.Instance;
            if (flow == null) return;

            switch (flow.State)
            {
                case GameState.Play:
                    if (flow.RequestDefeat())
                    {
                        Debug.Log($"{name}: 보류한 게임 오버 요청({pendingGameOverReason}) 확정", this);
                        pendingGameOverReason = null;
                    }
                    break;
                case GameState.Pause:
                    break; // 재개를 기다린다.
                default:
                    // 타이틀 복귀·클리어 등으로 이 런이 이미 끝났다면 다음 런에 넘기지 않는다.
                    pendingGameOverReason = null;
                    break;
            }
        }
    }
}
