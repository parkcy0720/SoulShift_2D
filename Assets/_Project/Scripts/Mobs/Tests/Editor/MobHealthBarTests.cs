using System;
using System.Reflection;
using NUnit.Framework;

namespace SoulShift.Mobs.Tests
{
    /// <summary>#647: 보스는 머리 위 체력바를 숨기고 일반 적·잡몹·엘리트는 그대로 표시한다. Mobs 코드는 기본 어셈블리라 리플렉션으로 부른다.</summary>
    public sealed class MobHealthBarTests
    {
        private static bool IsBossId(string id)
        {
            var type = Type.GetType("SoulShift.Mobs.MobHealthBar, Assembly-CSharp", true);
            var method = type.GetMethod("IsBossId", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "MobHealthBar.IsBossId가 있어야 한다");
            return (bool)method.Invoke(null, new object[] { id });
        }

        [TestCase("boss.final")]
        [TestCase("boss.mid1")]
        [TestCase("boss.mid2")]
        public void IsBossId_True_ForBosses(string id)
        {
            Assert.IsTrue(IsBossId(id));
        }

        [TestCase("enemy.warrior")]
        [TestCase("mob.shadow_a")]
        [TestCase("")]
        [TestCase(null)]
        public void IsBossId_False_ForOthers(string id)
        {
            Assert.IsFalse(IsBossId(id));
        }
    }
}
