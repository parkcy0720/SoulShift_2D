using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    /// <summary>
    /// Frozen pre-#289 inputs for timing/geometry/lifecycle regression scenarios.
    /// Production balance and enemy preservation are checked separately by SkillGrowthTests.
    /// Never mutates a production asset.
    /// </summary>
    public static class SkillMechanicsFixture
    {
        internal const string Folder = "Assets/_Project/Scripts/Skills/Automatic/Tests/Editor/";
        private static readonly List<SkillDefinition> instances = new List<SkillDefinition>();
        public static SkillDefinition Load(string path)
        {
            var profiles = JsonUtility.FromJson<GrowthProfiles>(AssetDatabase.LoadAssetAtPath<TextAsset>(
                Folder + "LegacySkillMechanicsProfiles.json").text);
            foreach (var profile in profiles.profiles)
            {
                if (profile.path != path) continue;
                var result = ScriptableObject.Instantiate(AssetDatabase.LoadAssetAtPath<SkillDefinition>(path));
                var expanded = new GrowthLevel[SkillDefinition.MaxLevel];
                for (var i = 0; i < expanded.Length; i++) expanded[i] = profile.levels[Math.Min(i, 4)];
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new GrowthProfile
                    { id = profile.id, levels = expanded, enemyLevels = Array.Empty<GrowthLevel>() }), result);
                instances.Add(result);
                return result;
            }
            throw new ArgumentException("Missing frozen mechanics profile: " + path);
        }

        public static void Cleanup()
        {
            foreach (var instance in instances)
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
            instances.Clear();
        }
    }

    [Serializable] public sealed class GrowthProfiles { public GrowthProfile[] profiles; }
    [Serializable] public sealed class GrowthProfile
    {
        public string path, id;
        public GrowthLevel[] levels;
        public GrowthLevel[] enemyLevels;
    }
    [Serializable] public sealed class GrowthLevel
    {
        public string description;
        public GrowthEffect[] effects;
    }
    [Serializable] public sealed class GrowthEffect { public string effectId; public float value; }
}
