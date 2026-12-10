using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>
    /// 엘리트 등장 확률·최대 수(#788)의 실제 저장 값. Main 씬이 참조하는 WaveEventSettings 에셋을 읽어
    /// 코드 기본값이 아니라 Inspector에 저장된 값이 0.25·10인지 확인한다. 두 값 모두 임시값(TBD)이다.
    /// </summary>
    public sealed class EliteChanceSettingsTests
    {
        private const string AssetPath = "Assets/_Project/ScriptableObjects/Spawn/WaveEventSettings.asset";
        private const string MainScenePath = "Assets/Scenes/Main.unity";

        [Test]
        public void SavedAsset_HasRaisedChanceAndCap()
        {
            var s = AssetDatabase.LoadAssetAtPath<WaveEventSettings>(AssetPath);
            Assert.IsNotNull(s, "설정 에셋을 읽을 수 있어야 한다");
            Assert.AreEqual(0.25f, s.EliteChance, 1e-6f);
            Assert.AreEqual(10, s.MaxElites);
        }

        [Test]
        public void MainScene_UsesThatAsset_WithoutOverridingElite()
        {
            var guid = AssetDatabase.AssetPathToGUID(AssetPath);
            Assert.IsNotEmpty(guid);
            var text = File.ReadAllText(MainScenePath);
            Assert.IsTrue(text.Contains("settings: {fileID: 11400000, guid: " + guid + ", type: 2}"), "Main의 웨이브 컨트롤러가 이 에셋을 쓴다");
            Assert.IsFalse(text.Contains("eliteChance:") || text.Contains("maxElites:"), "씬에 엘리트 값이 따로 저장돼 에셋을 덮어쓰지 않는다");
        }

        [Test]
        public void CodeDefaults_MatchSavedAsset()
        {
            var s = ScriptableObject.CreateInstance<WaveEventSettings>();
            Assert.AreEqual(0.25f, s.EliteChance, 1e-6f);
            Assert.AreEqual(10, s.MaxElites);
            Object.DestroyImmediate(s);
        }

        [Test]
        public void SavedValues_NeverExceedCap_AndReachItWhenManyBodies()
        {
            var s = AssetDatabase.LoadAssetAtPath<WaveEventSettings>(AssetPath);
            var elites = 0;
            for (var i = 0; i < 60; i++)
            {
                if (WaveEventRules.ShouldBeElite(true, s.EliteChance, 0f, elites, s.MaxElites)) elites++;
            }

            Assert.AreEqual(10, elites, "굴림이 항상 성공해도 상한 10을 넘지 않는다");
            Assert.IsFalse(WaveEventRules.ShouldBeElite(true, s.EliteChance, 0.25f, 0, s.MaxElites), "굴림 0.25 이상이면 실패(경계)");
            Assert.IsTrue(WaveEventRules.ShouldBeElite(true, s.EliteChance, 0.2499f, 0, s.MaxElites));
        }
    }
}
