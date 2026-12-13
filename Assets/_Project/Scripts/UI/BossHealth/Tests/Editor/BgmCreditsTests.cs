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
            var current = new List<string> { "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d", "<Keyboard>/space", "<Keyboard>/p" };

            Assert.That(Verdict("<Keyboard>/i", 0, current), Is.EqualTo("Ok"));
            Assert.That(Verdict("/Keyboard/I", 0, current), Is.EqualTo("Ok"), "컨트롤 경로 꼴도 같은 키로 본다");
            Assert.That(Verdict("<Keyboard>/w", 0, current), Is.EqualTo("Ok"), "같은 줄에 같은 키는 괜찮다");
            Assert.That(Verdict("<Keyboard>/space", 0, current), Is.EqualTo("Duplicate"), "빙의 키와 겹친다");
            Assert.That(Verdict("<Keyboard>/p", 0, current), Is.EqualTo("Duplicate"), "상점 키와 겹친다");
            Assert.That(Verdict("<Keyboard>/e", 5, current), Is.EqualTo("Ok"), "옛 빙의 키 E는 이제 비어 있다");
            Assert.That(Verdict("<Keyboard>/space", 5, current), Is.EqualTo("Duplicate"), "상점 줄에도 겹침 검사");
            Assert.That(Verdict("<Keyboard>/escape", 4, current), Is.EqualTo("Reserved"));
            Assert.That(Verdict("<Keyboard>/3", 4, current), Is.EqualTo("Reserved"), "아이템 1~6");
            Assert.That(Verdict("<Keyboard>/leftArrow", 2, current), Is.EqualTo("Reserved"), "방향키는 보조 이동");
            Assert.That(Verdict("<Mouse>/leftButton", 4, current), Is.EqualTo("NotKeyboard"));
        }

        [Test]
        public void KeyRules_DefaultsAndSavedOldInteractPolicy()
        {
            var rules = Find("Core.KeyBindingRules");
            var entries = (Array)rules.GetField("Rebindable").GetValue(null);
            Assert.That(entries.Length, Is.EqualTo(6), "이동 4 + 빙의 + 상점");
            string Prop(object entry, string name) => (string)entry.GetType().GetProperty(name).GetValue(entry);
            var interactRow = (int)rules.GetField("InteractRow").GetRawConstantValue();
            Assert.That(Prop(entries.GetValue(interactRow), "Action"), Is.EqualTo("Interact"));
            Assert.That(Prop(entries.GetValue(interactRow), "DefaultPath"), Is.EqualTo("<Keyboard>/space"));
            Assert.That(Prop(entries.GetValue(5), "Action"), Is.EqualTo("Shop"));
            Assert.That(Prop(entries.GetValue(5), "DefaultPath"), Is.EqualTo("<Keyboard>/p"));

            var should = rules.GetMethod("ShouldResetSavedInteract");
            bool Reset(int version, string path) => (bool)should.Invoke(null, new object[] { version, path });
            Assert.That(Reset(0, "<Keyboard>/e"), Is.True, "옛 버전의 E 저장은 한 번 지운다");
            Assert.That(Reset(0, "/Keyboard/E"), Is.True, "컨트롤 경로 꼴도 같다");
            Assert.That(Reset(0, "<Keyboard>/f"), Is.False, "다른 키 저장은 유지");
            Assert.That(Reset(0, null), Is.False, "저장 없음");
            Assert.That(Reset(1, "<Keyboard>/e"), Is.False, "이미 옮긴 뒤 다시 고른 E는 존중");
        }

        [Test]
        public void MouseAimAttack_IsOffByDefault_AutoAttackIsDefault()
        {
            var enabled = (bool)Find("Player.MouseAimAttack").GetProperty("Enabled").GetValue(null);
            Assert.That(enabled, Is.False, "자동공격이 기본값(#619). 마우스 조준은 개발자 창 시험 모드");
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
