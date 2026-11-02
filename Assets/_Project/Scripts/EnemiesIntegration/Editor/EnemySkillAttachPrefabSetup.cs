using System;
using System.Collections.Generic;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Skills.Automatic;
using SoulShift.SkillsIntegration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// Enemy_Warrior에 스킬 소스·스킬 세트 설치 컴포넌트·상태이상 수신부 3개를 붙이고, 종류별 스킬 세트 표와 발동 거리를 채운다.
    /// 마법사·암살자·골렘은 Warrior 변형이라 상속받고, 정의가 표에 없는 보스·잡몹은 설치 컴포넌트가 아무것도 만들지 않는다(그 프리팹은 수정하지 않는다).
    /// 수신부는 플레이어 스킬이 적에게 거는 기절·둔화·밀쳐내기를 받는다. 여러 번 실행해도 결과가 같다.
    /// </summary>
    public static class EnemySkillAttachPrefabSetup
    {
        private const string WarriorPath = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";
        private const string DataRoot = "Assets/_Project/Data/Enemies/";
        private const string SkillRoot = "Assets/_Project/Scripts/Skills/Automatic/Characters/";

        private static readonly string[] RangeKeys = { "range", "radius", "search_radius", "jump_distance" };

        private static readonly (string definition, string skillSet)[] Kinds =
        {
            ("Enemy_Warrior", "Knight/KnightAutomaticSkills"),
            ("Enemy_Mage", "Mage/MageAutomaticSkills"),
            ("Enemy_Assassin", "Assassin/AssassinAutomaticSkills"),
            ("Enemy_Golem", "Golem/GolemAutomaticSkills"),
        };

        [MenuItem("Tools/SoulShift/Enemies/Setup Skill Attach")]
        public static void Setup()
        {
            var root = PrefabUtility.LoadPrefabContents(WarriorPath);
            try
            {
                var installer = GetOrAdd<EnemySkillSetInstaller>(root);
                GetOrAdd<EnemyStunSkillReceiver>(root);
                GetOrAdd<EnemySlowSkillReceiver>(root);
                GetOrAdd<EnemyKnockbackSkillReceiver>(root);

                var entries = new List<EnemySkillSetInstaller.Entry>();
                foreach (var (definitionName, skillSetName) in Kinds)
                {
                    var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DataRoot + definitionName + ".asset");
                    var skillSet = AssetDatabase.LoadAssetAtPath<GameObject>(SkillRoot + skillSetName + ".prefab");
                    if (definition == null || skillSet == null)
                    {
                        throw new InvalidOperationException($"{definitionName} 또는 {skillSetName}을 찾을 수 없습니다.");
                    }

                    entries.Add(new EnemySkillSetInstaller.Entry
                    {
                        definition = definition,
                        skillSet = skillSet,
                        activationDistance = ComputeActivationDistance(skillSet)
                    });
                }

                installer.SetEntries(entries.ToArray());
                var data = new SerializedObject(installer);
                data.FindProperty("targetLayers").intValue = 1; // Default 레이어(임시, TBD)
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(installer);
                PrefabUtility.SaveAsPrefabAsset(root, WarriorPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>스킬 세트의 모든 스킬·레벨 1~3에서 사거리·반경 계열 값의 최댓값 + 1유닛. 그런 값이 없으면 기본 12유닛.</summary>
        public static float ComputeActivationDistance(GameObject skillSet)
        {
            float max = 0f;
            foreach (var skill in skillSet.GetComponentsInChildren<AutoSkillBehaviour>(true))
            {
                var definition = skill.ConfiguredDefinition;
                if (definition == null) continue;
                for (int level = 1; level <= 3; level++)
                {
                    if (!definition.TryGetLevelData(level, out var data)) continue;
                    foreach (var effect in data.Effects)
                    {
                        if (Array.IndexOf(RangeKeys, effect.EffectId) >= 0 && effect.Value > max) max = effect.Value;
                    }
                }
            }

            return max > 0f ? max + 1f : EnemyStatusAwareSkillSource.DefaultActivationDistance;
        }

        private static T GetOrAdd<T>(GameObject root) where T : Component
        {
            var component = root.GetComponent<T>();
            return component != null ? component : root.AddComponent<T>();
        }
    }
}
