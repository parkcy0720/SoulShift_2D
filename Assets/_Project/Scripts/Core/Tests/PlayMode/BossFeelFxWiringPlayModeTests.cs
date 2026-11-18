using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>보스 등장·처치, 일반 적 처치 연출 연결 시험(PR #538 에셋). 어셈블리 참조 없이 리플렉션으로 쓴다.</summary>
    public sealed class BossFeelFxWiringPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();

        private static Type T(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);

        private static int Count(string typeName) => Object.FindObjectsByType(T(typeName), FindObjectsSortMode.None).Length;

        private static void CleanScene()
        {
            foreach (var type in new[] { "SoulShift.Integration.BossSpriteFx", "SoulShift.Player.DeathDebris" })
                foreach (var o in Object.FindObjectsByType(T(type), FindObjectsSortMode.None)) Object.DestroyImmediate(((Component)o).gameObject);
        }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            CleanScene();
            // 동기 시험은 같은 프레임에서 이어질 수 있어, 한 프레임 처치 상한 카운터가 앞 시험에서 넘어오지 않게 비운다.
            T("SoulShift.Player.EnemyDeathFx").GetMethod("ResetState", Any).Invoke(null, null);
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            CleanScene();
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        private GameObject Make(string name, Vector3? at = null)
        {
            var go = new GameObject(name);
            created.Add(go);
            if (at.HasValue) go.transform.position = at.Value;
            return go;
        }

        [TestCase("BossEntrance_Shockwave_v1", 8)]
        [TestCase("BossEntrance_Dust_v1", 8)]
        [TestCase("BossDefeat_Burst_v1", 10)]
        [TestCase("EnemyDeath_Puff_v1", 6)]
        [TestCase("EnemyDeath_Debris_v1", 4)]
        public void Sprites_LoadInOrder_At32Ppu(string sheet, int expected)
        {
            var sprites = (Sprite[])T("SoulShift.Player.BossFeelFxSprites").GetMethod("Load").Invoke(null, new object[] { sheet });
            Assert.That(sprites.Length, Is.EqualTo(expected));
            Assert.That(sprites.Select(s => s.name).ToArray(), Is.EqualTo(sprites.Select(s => s.name).OrderBy(n => n, StringComparer.Ordinal).ToArray()));
            Assert.That(sprites.All(s => Mathf.Approximately(s.pixelsPerUnit, 32f)), Is.True);
        }

        [Test]
        public void MissingSheet_ReturnsEmpty_AndNothingPlays()
        {
            var sprites = (Sprite[])T("SoulShift.Player.BossFeelFxSprites").GetMethod("Load").Invoke(null, new object[] { "No_Such_Sheet" });
            Assert.That(sprites, Is.Empty);
        }

        [Test]
        public void BossSpawned_PlaysShockwaveAndDust_AtTheBossFeet()
        {
            var fx = Make("Fx").AddComponent(T("SoulShift.Player.BossFeelFx"));
            var boss = Make("Boss", new Vector3(3f, 2f, 0f));
            fx.GetType().GetMethod("OnBossSpawned", Any).Invoke(fx, new object[] { 0, boss });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(2), "충격파 + 먼지");
            foreach (var o in Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None))
                Assert.That(((Component)o).transform.position, Is.EqualTo(new Vector3(3f, 2f, 0f)));
            Assert.That((int)fx.GetType().GetProperty("EntranceCount").GetValue(fx), Is.EqualTo(1));
        }

        [Test]
        public void BossKilled_PlaysBurstOnce_AndDisabledPlaysNothing()
        {
            var fx = Make("Fx").AddComponent(T("SoulShift.Player.BossFeelFx"));
            fx.GetType().GetField("fxEnabled", Any).SetValue(fx, false);
            fx.GetType().GetMethod("OnBossKilled", Any).Invoke(fx, new object[] { 0, new Vector2(1f, 1f), true });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero);

            fx.GetType().GetField("fxEnabled", Any).SetValue(fx, true);
            fx.GetType().GetMethod("OnBossKilled", Any).Invoke(fx, new object[] { 0, new Vector2(1f, 1f), true });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1));
            Assert.That((int)fx.GetType().GetProperty("DefeatCount").GetValue(fx), Is.EqualTo(1));
        }

        [Test]
        public void EnemyDeath_PlaysPuffAndFourDebris_AndCapsKillsPerFrame()
        {
            var tryPlay = T("SoulShift.Player.EnemyDeathFx").GetMethod("TryPlay");
            var enemy = Make("Enemy");
            Assert.That(tryPlay.Invoke(null, new object[] { enemy, null, Vector2.zero }), Is.EqualTo(true));
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1), "연기");
            Assert.That(Count("SoulShift.Player.DeathDebris"), Is.EqualTo(4), "파편 4개");

            int played = 1;
            for (int i = 0; i < 10; i++)
                if ((bool)tryPlay.Invoke(null, new object[] { Make("E" + i), null, Vector2.zero })) played++;
            Assert.That(played, Is.EqualTo(6), "한 프레임에 최대 6마리");
            Assert.That(Count("SoulShift.Player.DeathDebris"), Is.LessThanOrEqualTo(60));
        }

        [Test]
        public void EnemyDeath_SkipsThePlayer()
        {
            var tryPlay = T("SoulShift.Player.EnemyDeathFx").GetMethod("TryPlay");
            LogAssert.ignoreFailingMessages = true; // 입력 액션 없는 PlayerMovement가 오류 로그를 남긴다(이 시험과 무관).
            var go = Make("PlayerLike");
            go.SetActive(false);
            go.AddComponent(T("SoulShift.Player.PlayerStateController"));
            go.SetActive(true);
            Assert.That(tryPlay.Invoke(null, new object[] { go, null, Vector2.zero }), Is.EqualTo(false));
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator Debris_ExpiresOnItsOwn()
        {
            var tryPlay = T("SoulShift.Player.EnemyDeathFx").GetMethod("TryPlay");
            tryPlay.Invoke(null, new object[] { Make("Enemy"), null, Vector2.zero });
            Assert.That(Count("SoulShift.Player.DeathDebris"), Is.EqualTo(4));
            yield return new WaitForSeconds(0.7f);
            Assert.That(Count("SoulShift.Player.DeathDebris"), Is.Zero);
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero, "연기도 재생 후 사라진다");
        }

        [Test]
        public void LethalImpact_ThroughCombatImpactFeedback_PlaysDeathFx_ButNonLethalDoesNot()
        {
            var flow = Make("Flow").AddComponent(T("SoulShift.Core.GameFlow"));
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);
            var feedback = Make("Feedback").AddComponent(T("SoulShift.Player.CombatImpactFeedback"));
            feedback.GetType().GetField("soundVolume", Any).SetValue(feedback, 0f);
            var enemy = Make("Enemy");

            var damageType = T("SoulShift.Combat.DamageInfo");
            var style = Enum.ToObject(T("SoulShift.Combat.ImpactStyle"), 0);
            var damage = Activator.CreateInstance(damageType, new object[] { 10f, null, style });
            var raise = T("SoulShift.Combat.ImpactEvents").GetMethod("Raise");

            raise.Invoke(null, new object[] { enemy, damage, false });
            Assert.That(Count("SoulShift.Player.DeathDebris"), Is.Zero, "치명타가 아니면 없음");

            raise.Invoke(null, new object[] { enemy, damage, true });
            Assert.That(Count("SoulShift.Player.DeathDebris"), Is.EqualTo(4));
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1));
        }
    }
}
