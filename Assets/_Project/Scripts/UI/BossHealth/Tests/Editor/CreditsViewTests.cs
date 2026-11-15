using System;
using NUnit.Framework;

namespace SoulShift.UI.Tests
{
    public class CreditsViewTests
    {
        private static Type View => Type.GetType("SoulShift.UI.CreditsView, Assembly-CSharp", true);

        [Test]
        public void BuildText_ContainsSevenTracksComposerAndLicense()
        {
            var text = (string)View.GetMethod("BuildText").Invoke(null, null);
            foreach (var track in new[] { "Mysterioso March", "Comfortable Mystery", "Myst on the Moor", "Chase Pulse", "The Descent", "Volatile Reaction", "Darkling" })
                Assert.That(text, Does.Contain(track));
            Assert.That(text, Does.Contain("Kevin MacLeod"));
            Assert.That(text, Does.Contain("incompetech.com"));
            Assert.That(text, Does.Contain("CC BY 4.0"));
            Assert.That(text, Does.Contain("creativecommons.org/licenses/by/4.0"));
        }

        [Test]
        public void CanOpen_OnlyOnStartScreen()
        {
            var stateType = Type.GetType("SoulShift.Core.GameState, Assembly-CSharp", true);
            var method = View.GetMethod("CanOpen");
            foreach (var name in Enum.GetNames(stateType))
                Assert.That((bool)method.Invoke(null, new[] { Enum.Parse(stateType, name) }), Is.EqualTo(name == "Start"), name);
        }
    }
}
