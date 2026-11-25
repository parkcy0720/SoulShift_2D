using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>보스 패턴별 화면 흔들림 강도 표와 CameraShake 반응 시험. 어셈블리 참조 없이 리플렉션으로 쓴다.</summary>
    public sealed class BossPatternShakePlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        private static IEnumerable<object> AllKinds() => Enum.GetValues(FindType("SoulShift.Bosses.BossPatternKind")).Cast<object>();

        private static object Table(string method, object kind) =>
            FindType("SoulShift.Core.BossPatternShakeTable").GetMethod(method).Invoke(null, new[] { kind });

        private static object Kind(string name) => Enum.Parse(FindType("SoulShift.Bosses.BossPatternKind"), name);

        private static object Level(string name) => Enum.Parse(FindType("SoulShift.Core.ShakeLevel"), name);

        private Component CreateShake()
        {
            var go = new GameObject("PatternShakeCamera", typeof(Camera));
            created.Add(go);
            go.SetActive(false);
            go.AddComponent(FindType("SoulShift.Core.CameraFollow2D"));
            var shake = go.AddComponent(FindType("SoulShift.Core.CameraShake"));
            go.SetActive(true);
            return shake;
        }

        private static void Invoke(object instance, string method, params object[] args) =>
            instance.GetType().GetMethod(method, Any).Invoke(instance, args);

        private static float Remaining(object shake) => (float)shake.GetType().GetProperty("Remaining").GetValue(shake);

        private static float Duration(object shake, string level) =>
            (float)shake.GetType().GetMethod("Duration").Invoke(shake, new[] { Level(level) });

        [TearDown]
        public void TearDown()
        {
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void Table_EveryPatternHasAnActivatedLevel_SoNewPatternsCannotBeForgotten()
        {
            foreach (var kind in AllKinds())
                Assert.That(Table("ForActivated", kind), Is.Not.Null, $"{kind}: 발동 흔들림 규칙이 없다(BossPatternShakeTable에 추가)");
        }

        [Test]
        public void Table_GroundImpactsAreStrongest_BarragesAndSummonsAreWeak()
        {
            Assert.That(Table("ForActivated", Kind("Shockwave")), Is.EqualTo(Level("Boss")));
            Assert.That(Table("ForActivated", Kind("GroundSlam")), Is.EqualTo(Level("Boss")));
            Assert.That(Table("ForActivated", Kind("Charge")), Is.EqualTo(Level("Heavy")));
            Assert.That(Table("ForActivated", Kind("ChainMarch")), Is.EqualTo(Level("Heavy")));
            foreach (var weak in new[] { "SpiralBarrage", "HomingBarrage", "WatcherEyes", "ShadowClone", "Teleport" })
                Assert.That(Table("ForActivated", Kind(weak)), Is.EqualTo(Level("Light")), weak);
        }

        [Test]
        public void Table_TelegraphShakesOnlyTheFourBigAttacks()
        {
            var shaking = AllKinds().Where(k => Table("ForTelegraph", k) != null).Select(k => k.ToString()).OrderBy(s => s).ToArray();
            Assert.That(shaking, Is.EqualTo(new[] { "Charge", "ChainMarch", "GroundSlam", "Shockwave" }.OrderBy(s => s).ToArray()));
            foreach (var kind in AllKinds().Where(k => Table("ForTelegraph", k) != null))
                Assert.That(Table("ForTelegraph", kind), Is.EqualTo(Level("Light")), "예고는 약하게만");
        }

        [Test]
        public void CameraShake_Activated_UsesThePatternLevel()
        {
            var shake = CreateShake();
            Invoke(shake, "OnBossPatternActivated", Kind("Shockwave"));
            Assert.That(Remaining(shake), Is.EqualTo(Duration(shake, "Boss")).Within(1e-4f), "충격파 발동은 Boss 단계");

            shake.GetType().GetMethod("Cancel").Invoke(shake, null);
            Invoke(shake, "OnBossPatternActivated", Kind("HomingBarrage"));
            Assert.That(Remaining(shake), Is.EqualTo(Duration(shake, "Light")).Within(1e-4f), "유도탄은 Light 단계");
        }

        [Test]
        public void CameraShake_LeapLanding_ShakesAtImpactNotAtActivation()
        {
            var shake = CreateShake();
            Invoke(shake, "OnBossPatternActivated", Kind("LeapLanding"));
            Assert.That(Remaining(shake), Is.Zero, "도약 시작(0.8초 공중 구간 시작)에는 흔들지 않는다");

            Invoke(shake, "OnBossPatternImpact", Kind("LeapLanding"));
            Assert.That(Remaining(shake), Is.EqualTo(Duration(shake, "Boss")).Within(1e-4f), "착지 순간에 Boss 단계로 흔든다");
        }

        [Test]
        public void CameraShake_Impact_IgnoresPatternsThatShakeAtActivation()
        {
            var shake = CreateShake();
            Invoke(shake, "OnBossPatternImpact", Kind("Shockwave"));
            Assert.That(Remaining(shake), Is.Zero, "충격파는 발동에서 이미 흔들었으니 충격 이벤트로 두 번 흔들지 않는다");
        }

        [Test]
        public void CameraShake_Impact_TableOff_DoesNotShake()
        {
            var shake = CreateShake();
            shake.GetType().GetField("usePatternShakeTable", Any).SetValue(shake, false);
            Invoke(shake, "OnBossPatternImpact", Kind("LeapLanding"));
            Assert.That(Remaining(shake), Is.Zero, "표를 끄면 예전 동작(예고 시작에서만)으로 돌아간다");
        }

        [Test]
        public void CameraShake_Telegraph_OnlyBigAttacksTremble()
        {
            var shake = CreateShake();
            Invoke(shake, "OnBossPattern", Kind("Radial"));
            Assert.That(Remaining(shake), Is.Zero, "방사형 예고는 흔들지 않는다");

            Invoke(shake, "OnBossPattern", Kind("Charge"));
            Assert.That(Remaining(shake), Is.EqualTo(Duration(shake, "Light")).Within(1e-4f), "돌진 예고는 약하게 한 번");
        }

        [Test]
        public void CameraShake_TelegraphLightDoesNotWeakenTheFollowingActivatedShake()
        {
            var shake = CreateShake();
            Invoke(shake, "OnBossPattern", Kind("Shockwave"));
            Invoke(shake, "OnBossPatternActivated", Kind("Shockwave"));
            Assert.That(Remaining(shake), Is.EqualTo(Duration(shake, "Boss")).Within(1e-4f), "예고의 약한 떨림 뒤에도 발동이 Boss로 덮어쓴다");
        }

        [Test]
        public void CameraShake_TableOff_RestoresTheOldBehavior()
        {
            var shake = CreateShake();
            shake.GetType().GetField("usePatternShakeTable", Any).SetValue(shake, false);

            Invoke(shake, "OnBossPattern", Kind("Radial"));
            Assert.That(Remaining(shake), Is.EqualTo(Duration(shake, "Heavy")).Within(1e-4f), "예전처럼 예고 시작에 Heavy");

            shake.GetType().GetMethod("Cancel").Invoke(shake, null);
            Invoke(shake, "OnBossPatternActivated", Kind("Shockwave"));
            Assert.That(Remaining(shake), Is.Zero, "표를 끄면 발동에서는 흔들지 않는다");
        }
    }
}
