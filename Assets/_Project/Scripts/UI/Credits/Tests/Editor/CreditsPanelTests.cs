using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// BGM 크레딧(CC BY 4.0, #322)이 ATTRIBUTION.md·실제 음원과 어긋나지 않는지 확인한다.
    /// 크레딧 글자는 CreditsPanel.prefab에 들어 있으므로 Prefab의 Text를 읽어 비교한다.
    /// </summary>
    public sealed class CreditsPanelTests
    {
        private const string AttributionPath = "Assets/_Project/Audio/Bgm/ATTRIBUTION.md";
        private const string PanelPath = "Assets/_Project/Prefabs/UI/CreditsPanel.prefab";
        private const string ClipFolder = "Assets/_Project/Audio/Bgm/Resources/SoulShiftBgm";

        private static string[] AttributionTracks() =>
            File.ReadAllLines(AttributionPath)
                .Select(line => Regex.Match(line, @"^\|\s*(?<name>[^|]+?)\s*\|\s*\[Incompetech\]"))
                .Where(match => match.Success)
                .Select(match => match.Groups["name"].Value)
                .ToArray();

        private static string PanelText()
        {
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
            Assert.That(panel, Is.Not.Null, "CreditsPanel.prefab이 없다. Tools > SoulShift > Main > Create Main Scene으로 만든다.");
            return string.Join("\n", panel.GetComponentsInChildren<Text>(true).Select(text => text.text));
        }

        [Test]
        public void AttributionFile_ListsSevenTracks()
        {
            Assert.That(AttributionTracks().Length, Is.EqualTo(7));
        }

        [Test]
        public void CreditsPanel_ShowsEveryAttributedTrack()
        {
            var text = PanelText();
            foreach (var track in AttributionTracks())
                Assert.That(text, Does.Contain(track), $"크레딧 화면에 '{track}'이 없다.");
        }

        [Test]
        public void CreditsPanel_ShowsArtistLicenseAndAddress()
        {
            var text = PanelText();
            Assert.That(text, Does.Contain("Kevin MacLeod"));
            Assert.That(text, Does.Contain("incompetech.com"));
            Assert.That(text, Does.Contain("CC BY 4.0"));
            Assert.That(text, Does.Contain("creativecommons.org/licenses/by/4.0"));
        }

        [Test]
        public void CreditsPanel_HasNoTrackWithoutAudioFile()
        {
            // 화면에 적은 곡은 모두 실제 음원이 있어야 한다. 곡을 바꾸고 크레딧을 안 바꾸는 실수를 막는다.
            var shown = PanelText().Split('\n')
                .Where(line => !line.Contains("incompetech.com")) // 작곡가 줄은 곡 목록이 아니다.
                .Select(line => Regex.Match(line, @"^(?<name>.+?)\s+\(").Groups["name"])
                .Where(group => group.Success)
                .Select(group => group.Value)
                .ToArray();
            Assert.That(shown.Length, Is.EqualTo(7));
            foreach (var track in shown)
                Assert.That(File.Exists($"{ClipFolder}/{track}.mp3"), Is.True, $"'{track}' 음원 파일이 없다.");
        }

        [Test]
        public void GameScreenController_KeepsCreditsOptional()
        {
            // 크레딧 참조가 없는 Scene(TitleShopTest 등)도 START·SHOP이 그대로 동작해야 한다.
            var type = Type.GetType("SoulShift.UI.GameScreenController, Assembly-CSharp");
            Assert.That(type, Is.Not.Null);
            foreach (var field in new[] { "creditsPanel", "openCreditsButton", "creditsBackButton" })
                Assert.That(type.GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic),
                    Is.Not.Null, field);
        }
    }
}
