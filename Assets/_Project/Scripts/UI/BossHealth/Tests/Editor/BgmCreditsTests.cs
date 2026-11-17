using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.UI.Tests
{
    /// <summary>설정 화면(#518)의 BGM 출처 글자, 키 설정 규칙, 열 수 있는 상태.</summary>
    public class BgmCreditsTests
    {
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);

        [Test]
        public void BuildText_ContainsSevenTracksComposerAndLicense()
        {
            var text = (string)Find("UI.BgmCredits").GetMethod("BuildText").Invoke(null, null);
            foreach (var track in new[] { "Mysterioso March", "Comfortable Mystery", "Myst on the Moor", "Chase Pulse", "The Descent", "Volatile Reaction", "Darkling" })
                Assert.That(text, Does.Contain(track));
            Assert.That(text, Does.Contain("Kevin MacLeod"));
            Assert.That(text, Does.Contain("incompetech.com"));
            Assert.That(text, Does.Contain("CC BY 4.0"));
            Assert.That(text, Does.Contain("creativecommons.org/licenses/by/4.0"));
        }

        [Test]
        public void Settings_OpenOnlyOnStartOrMenuPause()
        {
            var stateType = Find("Core.GameState");
            var method = Find("UI.SettingsView").GetMethod("CanOpen");
            foreach (var name in Enum.GetNames(stateType))
            {
                var state = Enum.Parse(stateType, name);
                Assert.That((bool)method.Invoke(null, new[] { state, (object)false }), Is.EqualTo(name == "Start"), name + " 메뉴 없음");
                Assert.That((bool)method.Invoke(null, new[] { state, (object)true }), Is.EqualTo(name == "Start" || name == "Pause"), name + " 메뉴 정지");
            }
        }

        [Test]
        public void KeyRules_RejectReservedDuplicateAndNonKeyboard()
        {
            var check = Find("Core.KeyBindingRules").GetMethod("Check");
            string Verdict(string path, int row, List<string> current) => check.Invoke(null, new object[] { path, row, current }).ToString();
            var current = new List<string> { "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d", "<Keyboard>/e" };

            Assert.That(Verdict("<Keyboard>/i", 0, current), Is.EqualTo("Ok"));
            Assert.That(Verdict("/Keyboard/I", 0, current), Is.EqualTo("Ok"), "컨트롤 경로 꼴도 같은 키로 본다");
            Assert.That(Verdict("<Keyboard>/w", 0, current), Is.EqualTo("Ok"), "같은 줄에 같은 키는 괜찮다");
            Assert.That(Verdict("<Keyboard>/e", 0, current), Is.EqualTo("Duplicate"), "빙의 키와 겹친다");
            Assert.That(Verdict("<Keyboard>/escape", 4, current), Is.EqualTo("Reserved"));
            Assert.That(Verdict("<Keyboard>/3", 4, current), Is.EqualTo("Reserved"), "아이템 1~6");
            Assert.That(Verdict("<Keyboard>/leftArrow", 2, current), Is.EqualTo("Reserved"), "방향키는 보조 이동");
            Assert.That(Verdict("<Mouse>/leftButton", 4, current), Is.EqualTo("NotKeyboard"));
        }

        [Test]
        public void Volume_IsClampedAndShownAsPercent()
        {
            var settings = Find("Core.GameSettings");
            float Clamp(float v) => (float)settings.GetMethod("ClampVolume").Invoke(null, new object[] { v });
            string Percent(float v) => (string)settings.GetMethod("FormatPercent").Invoke(null, new object[] { v });
            Assert.That(Clamp(-1f), Is.EqualTo(0f));
            Assert.That(Clamp(2f), Is.EqualTo(1f));
            Assert.That(Clamp(float.NaN), Is.EqualTo(1f), "NaN이면 기본값");
            Assert.That(Percent(0.456f), Is.EqualTo("46%"));
            Assert.That(Percent(1f), Is.EqualTo("100%"));
        }
    }
}
