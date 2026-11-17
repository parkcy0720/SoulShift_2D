using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    // #284: 스킬 효과음은 SoulSfxBindings가 "skill." + 스킬 ID(+ ".impact")로 클립을 찾는다.
    // ID가 음원 이름과 어긋나면 소리가 조용히 사라지므로(망자의 발걸음 dead_footsteps/dead_mans_steps 불일치 사례)
    // 모든 스킬 정의가 발동·명중 음원을 갖는지 검사한다.
    public sealed class SkillSoundCueTests
    {
        private const string SkillRoot = "Assets/_Project/Scripts/Skills/Automatic/Characters";
        private const string SfxRoot = "Assets/_Project/Audio/Resources/SoulSfx/";

        [Test]
        public void EverySkillDefinitionHasAnActivationAndAnImpactClip()
        {
            var guids = AssetDatabase.FindAssets("t:SkillDefinition", new[] { SkillRoot });
            Assert.That(guids.Length, Is.EqualTo(20), "기존 12종 + 신규 8종");
            var missing = new List<string>();
            foreach (var guid in guids)
            {
                var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(definition, Is.Not.Null);
                foreach (var suffix in new[] { "", ".impact" })
                {
                    var path = SfxRoot + "skill." + definition.Id + suffix + ".wav";
                    if (AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) missing.Add(path);
                }
            }
            Assert.That(missing, Is.Empty, "스킬 ID와 효과음 이름이 어긋난 항목");
        }
    }
}
