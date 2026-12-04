using System.Globalization;
using System.Text.RegularExpressions;
using SoulShift.Enemies;
using SoulShift.Mobs;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 엘리트 적의 스킬 사용과 사망 알림(#678, 회의 2026-12-03 §1). 적 프리팹(Enemy_Warrior 및 변형)에 한 번 붙이고,
    /// 이 적이 엘리트(<see cref="MobElite.IsElite"/>)가 되는 순간을 지켜보다가 다음 두 가지를 한다. MobElite와 엘리트 수치 코드는 건드리지 않는다.
    /// 1) 종류별 스킬 1종을 <see cref="EnemySkillSetInstaller.InstallExtraSkill"/>로 설치한다.
    ///    기사 검기 파동, 마법사 떠도는 불씨, 암살자 사방 비수, 골렘 거석 투척(<see cref="EliteEnemyRules"/>). 새 스킬 클래스는 없고
    ///    C가 만든 종류별 스킬 세트와 적 스킬 소스(발동 거리·상태이상 정책·아군 전환 정책)를 그대로 쓴다.
    ///    쿨타임은 스킬 에셋이 아니라 이 개체가 쓰는 런타임 사본의 interval 값만 <see cref="EliteSkillDefinitions"/>으로 바꾼다(에셋은 그대로).
    ///    허용 목록이 비어 기본 공격만 쓰는 일반 적(AD-Q09)은 이 컴포넌트가 있어도 아무 변화가 없다.
    ///    엘리트가 아닌 개체, 그리고 네 종류 밖의 엘리트(일반 잡몹 Mob_ShadowA)는 스킬이 없다.
    /// 2) 엘리트가 죽으면 <see cref="EliteEnemyEvents.Died"/>를 정확히 한 번 발행한다(위치·종류·엘리트 여부). 구독자가 없어도 오류가 없다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyLifecycle2D))]
    public sealed class EliteSkillUser : MonoBehaviour
    {
        [SerializeField, Min(0.1f), Tooltip("엘리트 스킬 쿨타임(초). A(#677)의 수치와 같아야 한다. A의 정의가 아직 없어 임시값(TBD)이다.")]
        private float eliteSkillCooldown = EliteEnemyRules.DefaultSkillCooldown;

        private EnemyLifecycle2D lifecycle;
        private EnemyHealth subscribedHealth;
        private MobElite elite;
        private AutoSkillBehaviour skill;
        private SkillDefinition runtimeDefinition;
        private bool skillResolved;
        private bool deathReported;

        public float EliteSkillCooldown
        {
            get => eliteSkillCooldown;
            set => eliteSkillCooldown = EliteEnemyRules.IsValidCooldown(value) ? value : eliteSkillCooldown;
        }

        /// <summary>엘리트 스킬을 설치했으면 그 스킬. 아직 아니거나 스킬이 없는 개체는 null.</summary>
        public AutoSkillBehaviour EliteSkill => skill;

        /// <summary>종류 판정 결과(정의 ID 기준).</summary>
        public EliteEnemyKind Kind => EliteEnemyRules.KindOf(lifecycle != null && lifecycle.Definition != null ? lifecycle.Definition.Id : null);

        private void Awake() => lifecycle = GetComponent<EnemyLifecycle2D>();

        private void OnEnable()
        {
            if (lifecycle == null) lifecycle = GetComponent<EnemyLifecycle2D>();
            deathReported = false;
            Subscribe();
        }

        private void OnDisable()
        {
            if (subscribedHealth != null)
            {
                subscribedHealth.Died -= OnDied;
                subscribedHealth = null;
            }
        }

        private void OnDestroy()
        {
            if (runtimeDefinition != null) Destroy(runtimeDefinition);
        }

        private void Update()
        {
            // 새 생명(재사용 등)으로 다시 살아나면 사망 알림 기록을 초기화한다.
            if (deathReported && subscribedHealth != null && subscribedHealth.IsAlive) deathReported = false;
            if (!skillResolved) TryApplySkill();
        }

        /// <summary>
        /// 엘리트가 됐으면 스킬을 설치하고 true. 아직 엘리트가 아니면 false(다음 프레임에 다시 본다).
        /// 설치할 스킬이 없는 종류도 "처리 끝"으로 보고 true를 돌려주며 다시 시도하지 않는다.
        /// </summary>
        public bool TryApplySkill()
        {
            if (skillResolved) return true;
            if (elite == null) elite = GetComponent<MobElite>();
            if (elite == null || !elite.IsElite) return false;
            Subscribe();

            skillResolved = true;
            var skillId = EliteEnemyRules.SkillIdOf(Kind);
            var installer = GetComponent<EnemySkillSetInstaller>();
            var source = GetComponent<EnemyStatusAwareSkillSource>();
            if (skillId == null || installer == null || source == null || (subscribedHealth != null && !subscribedHealth.IsAlive)) return true;

            var installed = installer.InstallExtraSkill(skillId);
            if (installed == null) return true;

            runtimeDefinition = EliteSkillDefinitions.WithInterval(installed.ConfiguredDefinition, eliteSkillCooldown);
            if (runtimeDefinition != null)
            {
                installed.Configure(null, source, runtimeDefinition);
            }

            skill = installed;
            return true;
        }

        private void Subscribe()
        {
            if (lifecycle == null) lifecycle = GetComponent<EnemyLifecycle2D>();
            var health = lifecycle != null ? lifecycle.Health : null;
            if (health == null) health = GetComponent<EnemyHealth>();
            if (health == null || subscribedHealth == health || !isActiveAndEnabled) return;

            if (subscribedHealth != null) subscribedHealth.Died -= OnDied;
            subscribedHealth = health;
            subscribedHealth.Died += OnDied;
        }

        private void OnDied(EnemyDeathInfo info)
        {
            if (deathReported) return;
            if (elite == null) elite = GetComponent<MobElite>();
            if (elite == null || !elite.IsElite) return;

            deathReported = true;
            EliteEnemyEvents.RaiseDied(new EliteEnemyDeathInfo(info.Position, EliteEnemyRules.KindOf(info.EnemyId), info.EnemyId, true));
        }
    }

    /// <summary>스킬 정의의 런타임 사본에서 interval만 바꾼다. 원본 에셋은 수정하지 않는다.</summary>
    public static class EliteSkillDefinitions
    {
        private static readonly Regex IntervalValue = new Regex(@"(""effectId"":\s*""interval"",\s*""value"":\s*)[^,}\s]+", RegexOptions.CultureInvariant);

        /// <summary>
        /// 모든 레벨(플레이어 1~10·적 1~3)의 interval 값을 seconds로 바꾼 사본을 돌려준다. 원본이 null이거나 seconds가 유효하지 않으면 null.
        /// 호출한 쪽이 사본의 수명을 책임진다(Destroy).
        /// </summary>
        public static SkillDefinition WithInterval(SkillDefinition source, float seconds)
        {
            if (source == null || !EliteEnemyRules.IsValidCooldown(seconds)) return null;

            var json = JsonUtility.ToJson(source);
            var replaced = IntervalValue.Replace(json, "${1}" + seconds.ToString("R", CultureInfo.InvariantCulture));
            var copy = Object.Instantiate(source);
            JsonUtility.FromJsonOverwrite(replaced, copy);
            copy.name = source.name + " (Elite)";
            return copy;
        }
    }
}
