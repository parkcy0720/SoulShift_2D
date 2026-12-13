using System;
using SoulShift.Enemies;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적이 생성될 때 자기 종류(EnemyDefinition)의 스킬 중 "허용 목록"에 있는 것만 자식으로 만들고 소스에 연결한다(FR-S11, AD-E01).
    /// 허용 목록(Entry.allowedSkillIds)의 기본값은 빈 목록이며, 비어 있으면 스킬을 설치하지 않고 기본 공격만 쓴다
    /// (AD-Q09 임시안, 제안·팀 합의 대기). 나중에 "지정 스킬 1종"으로 바꾸려면 목록에 스킬 정의 ID를 넣기만 하면 된다.
    /// 허용되지 않은 스킬은 만든 뒤 끄지 않고, 활성화 전에 제거해 Awake·OnEnable이 한 번도 돌지 않게 한다.
    /// Enemy_Warrior에 한 번만 붙이면 기사·마법사·암살자·골렘 변형이 상속받고, 정의가 표에 없는 보스·잡몹은 아무것도 만들지 않는다.
    /// 그래서 A 소유 잡몹 프리팹이나 보스 프리팹에 제거 오버라이드를 두지 않아도 된다.
    /// 스킬 세트는 C가 만든 *AutomaticSkills 프리팹을 그대로 쓴다(수치·시각 설정이 한 곳에 있다). 적 소스는 외부 레벨(EnemySkillLevel)을 쓰므로
    /// AutoSkillSetBinding이 아니라 스킬마다 Configure(null, source, definition)로 직접 연결한다.
    /// 대상 레이어는 플레이어만 맞아야 한다. Player 레이어가 없어 Default를 임시로 쓴다(TBD, Default에는 플레이어 외 IDamageable이 없다).
    /// 적 스킬 피해에는 시간별 피해 배율(EnemyLifecycle2D.DamageMultiplier)을 적용하지 않는다(플레이어와 같은 수치, TBD).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyLifecycle2D), typeof(EnemyStatusAwareSkillSource))]
    public sealed class EnemySkillSetInstaller : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public EnemyDefinition definition;
            [Tooltip("C가 만든 종류별 스킬 세트 프리팹(스킬 3개)")] public GameObject skillSet;
            [Tooltip("이 종류가 쓸 수 있는 스킬 정의 ID(SkillDefinition.Id). 비어 있으면 스킬을 설치하지 않고 기본 공격만 쓴다. 임시안(AD-Q09, 제안·팀 합의 대기)")]
            public string[] allowedSkillIds = Array.Empty<string>();
            [Min(0f), Tooltip("플레이어가 이 거리 안일 때만 시전한다. 해당 스킬 정의의 사거리·반경 최대 + 1유닛. 임시값(TBD)")]
            public float activationDistance = EnemyStatusAwareSkillSource.DefaultActivationDistance;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField, Tooltip("스킬이 맞힐 레이어. 플레이어만 맞아야 한다. 임시로 Default(TBD)")]
        private LayerMask targetLayers = 1;

        private EnemyStatusAwareSkillSource source;
        private GameObject installed;

        /// <summary>이 적에게 연결된 스킬 세트 오브젝트(해당 종류가 없으면 null).</summary>
        public GameObject InstalledSkillSet => installed;

        private void Awake() => Install();

        public void SetEntries(Entry[] value) => entries = value ?? Array.Empty<Entry>();

        private void Install()
        {
            if (installed != null)
            {
                return;
            }

            source = GetComponent<EnemyStatusAwareSkillSource>();
            var definition = GetComponent<EnemyLifecycle2D>().Definition;
            var entry = Find(definition);
            if (entry == null || entry.skillSet == null || entry.allowedSkillIds == null || entry.allowedSkillIds.Length == 0)
            {
                // 이 정의(보스·잡몹 등)이거나 허용된 스킬이 없다. 기본 공격만 쓰며, 소스가 매 프레임 일하지 않게 끈다.
                source.enabled = false;
                return;
            }

            if (!InstallSkills(entry, entry.allowedSkillIds))
            {
                source.enabled = false;
            }
        }

        /// <summary>
        /// 엘리트(#678)처럼 허용 목록이 비어 있는 종류에 스킬 하나를 나중에 설치한다. 이미 설치돼 있으면 그 스킬을 돌려주고,
        /// 이 종류의 항목이 없거나 스킬 세트에 그 ID가 없으면 null이다. 설치하면 Awake에서 꺼 둔 소스를 다시 켠다.
        /// 허용 목록을 쓰는 기존 경로(Awake)의 동작은 바뀌지 않는다.
        /// </summary>
        public AutoSkillBehaviour InstallExtraSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId))
            {
                return null;
            }

            source = source != null ? source : GetComponent<EnemyStatusAwareSkillSource>();
            if (installed == null)
            {
                var entry = Find(GetComponent<EnemyLifecycle2D>().Definition);
                if (entry == null || entry.skillSet == null || !InstallSkills(entry, new[] { skillId }))
                {
                    return null;
                }

                source.enabled = true;
            }

            foreach (var skill in installed.GetComponentsInChildren<AutoSkillBehaviour>(true))
            {
                if (skill.ConfiguredDefinition != null && skill.ConfiguredDefinition.Id == skillId)
                {
                    return skill;
                }
            }

            return null;
        }

        // 비활성 보관소 아래에서 만들어 허용되지 않은 스킬을 활성화 전에 제거한다(Awake가 돌지 않는다).
        private bool InstallSkills(Entry entry, string[] allowedIds)
        {
            var holder = new GameObject("SkillInstallHolder");
            holder.SetActive(false);
            var root = Instantiate(entry.skillSet, holder.transform);
            int kept = 0;
            foreach (var skill in root.GetComponentsInChildren<AutoSkillBehaviour>(true))
            {
                var id = skill.ConfiguredDefinition != null ? skill.ConfiguredDefinition.Id : null;
                if (id != null && Array.IndexOf(allowedIds, id) >= 0)
                {
                    kept++;
                }
                else
                {
                    DestroyImmediate(skill);
                }
            }

            if (kept == 0)
            {
                Destroy(holder);
                return false;
            }

            installed = root;
            installed.name = "Skills";
            installed.transform.SetParent(transform, false);
            Destroy(holder);
            source.ActivationDistance = entry.activationDistance;
            foreach (var skill in installed.GetComponentsInChildren<AutoSkillBehaviour>(true))
            {
                skill.Configure(null, source, skill.ConfiguredDefinition);
                skill.SetTargetLayers(targetLayers);
            }

            return true;
        }

        private Entry Find(EnemyDefinition definition)
        {
            if (definition == null || entries == null)
            {
                return null;
            }

            foreach (var entry in entries)
            {
                if (entry != null && entry.definition == definition)
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
