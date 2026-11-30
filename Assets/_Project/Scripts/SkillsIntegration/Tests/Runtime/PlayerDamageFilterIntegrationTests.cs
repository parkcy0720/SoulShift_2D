#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // #363 PlayerStateController.TakeDamage의 방어·감소 연결 지점. HP·거부 조건은 A 코드가 판단하고 필터는 그 뒤에 끼어든다.
    public sealed class PlayerDamageFilterIntegrationTests
    {
        private sealed class TestFilter : MonoBehaviour, IPlayerDamageFilter
        {
            public int OrderValue;
            public Func<PlayerDamageContext, float> Handler = c => c.CurrentAmount;
            public int Calls;
            public PlayerDamageContext Last;
            public int Order => OrderValue;
            public float Filter(in PlayerDamageContext context) { Calls++; Last = context; return Handler(context); }
        }

        private GameObject owner, flowObject, attacker;
        private Component flow, player;
        private ScriptableObject body;
        private readonly System.Collections.Generic.List<PlayerDamageResult> damaged = new System.Collections.Generic.List<PlayerDamageResult>();
        private readonly System.Collections.Generic.List<PlayerDamageResult> blocked = new System.Collections.Generic.List<PlayerDamageResult>();

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("DamageFilterFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("DamageFilterPlayer");
            LogAssert.Expect(LogType.Error, "DamageFilterPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            player = owner.AddComponent(GameType("SoulShift.Player.PlayerStateController"));
            attacker = new GameObject("DamageFilterAttacker");
            body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            damaged.Clear();
            blocked.Clear();
            Subscribe("Damaged", damaged);
            Subscribe("DamageBlocked", blocked);
            Call(flow, "StartGame");
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(flowObject);
            Object.DestroyImmediate(attacker);
            Object.DestroyImmediate(body);
            Time.timeScale = 1f;
        }

        private void Subscribe(string eventName, System.Collections.Generic.List<PlayerDamageResult> sink)
        {
            var evt = player.GetType().GetEvent(eventName);
            Action<PlayerDamageResult> handler = sink.Add;
            evt.AddEventHandler(player, handler);
        }

        private TestFilter AddFilter(int order, Func<PlayerDamageContext, float> handler)
        {
            var filter = owner.AddComponent<TestFilter>();
            filter.OrderValue = order;
            filter.Handler = handler;
            return filter;
        }

        private float Hp => (float)player.GetType().GetProperty("CurrentHp").GetValue(player);

        private void EnterBody() => Assert.That((bool)Call(player, "EnterBody", body), Is.True);

        [Test] public void NoFilterKeepsExistingBehaviourAndReportsDamaged()
        {
            EnterBody();
            var max = Hp;
            Assert.That((bool)Call(player, "TakeDamage", 4f), Is.True);
            Assert.That(Hp, Is.EqualTo(max - 4f).Within(.0001));
            Assert.That(damaged, Has.Count.EqualTo(1));
            Assert.That(damaged[0].OriginalAmount, Is.EqualTo(4f));
            Assert.That(damaged[0].AppliedAmount, Is.EqualTo(4f));
            Assert.That(damaged[0].Source, Is.Null, "legacy overload has no attacker");
            Assert.That(blocked, Is.Empty);
        }

        [Test] public void SourceOverloadForwardsAttacker()
        {
            EnterBody();
            Assert.That((bool)Call(player, "TakeDamage", 3f, attacker), Is.True);
            Assert.That(damaged[0].Source, Is.SameAs(attacker));
        }

        [Test] public void FullBlockKeepsHpAndFiresBlockedOnly()
        {
            EnterBody();
            var max = Hp;
            var filter = AddFilter(-100, c => 0f);
            Assert.That((bool)Call(player, "TakeDamage", 9f, attacker), Is.False);
            Assert.That(Hp, Is.EqualTo(max));
            Assert.That(damaged, Is.Empty);
            Assert.That(blocked, Has.Count.EqualTo(1));
            Assert.That(blocked[0].OriginalAmount, Is.EqualTo(9f));
            Assert.That(blocked[0].IsFullyBlocked, Is.True);
            Assert.That(blocked[0].Source, Is.SameAs(attacker));
            Assert.That(filter.Calls, Is.EqualTo(1), "one filter call per damage");
        }

        [Test] public void EnvironmentDamageCanBeBlockedWithoutAnAttacker()
        {
            EnterBody();
            var before = Hp;
            AddFilter(-100, c => 0f);
            Assert.That((bool)Call(player, "TakeDamage", 9f), Is.False);
            Assert.That(Hp, Is.EqualTo(before));
            Assert.That(blocked, Has.Count.EqualTo(1));
            Assert.That(blocked[0].Source, Is.Null);
            Assert.That(damaged, Is.Empty);
        }

        [Test] public void ReductionAppliesReducedAmountAndKeepsOriginalForReflection()
        {
            EnterBody();
            var max = Hp;
            AddFilter(0, c => c.CurrentAmount * 0.8f);
            Assert.That((bool)Call(player, "TakeDamage", 10f, attacker), Is.True);
            Assert.That(Hp, Is.EqualTo(max - 8f).Within(.0001));
            Assert.That(damaged[0].OriginalAmount, Is.EqualTo(10f));
            Assert.That(damaged[0].AppliedAmount, Is.EqualTo(8f).Within(.0001));
        }

        [Test] public void BlockRunsBeforeReductionByOrderAndSkipsIt()
        {
            EnterBody();
            var reduce = AddFilter(0, c => c.CurrentAmount * 0.5f);
            var block = AddFilter(-100, c => 0f);
            Call(player, "TakeDamage", 10f, attacker);
            Assert.That(block.Calls, Is.EqualTo(1));
            Assert.That(reduce.Calls, Is.EqualTo(0));
            Assert.That(damaged, Is.Empty);
        }

        [Test] public void RejectedDamageNeverReachesFilters()
        {
            var filter = AddFilter(0, c => 0f);
            Assert.That((bool)Call(player, "TakeDamage", 5f, attacker), Is.False, "soul form");
            EnterBody();
            Call(player, "GrantInvincibility", 1f);
            Assert.That((bool)Call(player, "TakeDamage", 5f, attacker), Is.False, "invincible");
            Call(player, "ClearInvincibility");
            Call(flow, "Pause");
            Assert.That((bool)Call(player, "TakeDamage", 5f, attacker), Is.False, "paused");
            Call(flow, "Resume");
            Assert.That((bool)Call(player, "TakeDamage", 0f, attacker), Is.False, "zero damage");
            Assert.That(filter.Calls, Is.EqualTo(0));
            Assert.That(damaged, Is.Empty);
            Assert.That(blocked, Is.Empty);
        }

        [Test] public void DisabledFilterIsIgnored()
        {
            EnterBody();
            var filter = AddFilter(0, c => 0f);
            filter.enabled = false;
            var max = Hp;
            Call(player, "TakeDamage", 2f);
            Assert.That(Hp, Is.EqualTo(max - 2f).Within(.0001));
            Assert.That(filter.Calls, Is.EqualTo(0));
        }

        [Test] public void FilterOnChildObjectIsFound()
        {
            EnterBody();
            var child = new GameObject("SkillChild");
            child.transform.SetParent(owner.transform);
            var filter = child.AddComponent<TestFilter>();
            filter.Handler = c => 0f;
            var max = Hp;
            Call(player, "TakeDamage", 2f);
            Assert.That(Hp, Is.EqualTo(max));
            Assert.That(filter.Calls, Is.EqualTo(1));
        }

        [Test] public void LethalDamageStillReturnsToSoulAfterFilters()
        {
            EnterBody();
            AddFilter(0, c => c.CurrentAmount * 0.5f);
            var max = Hp;
            Call(player, "TakeDamage", max * 2f, attacker);
            Assert.That(Hp, Is.EqualTo(0f).Within(.0001));
            Assert.That((bool)player.GetType().GetProperty("IsGameOverRequested").GetValue(player), Is.False, "HP 0은 게임 오버가 아니라 영혼 복귀다(#620)");
            Assert.That(damaged, Has.Count.EqualTo(1));
        }

        [Test] public void DamageReceiverForwardsDamageInfoSource()
        {
            EnterBody();
            var receiver = (IDamageable)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillDamageReceiver"));
            Assert.That(receiver.TryTakeDamage(new DamageInfo(6f, attacker)), Is.True);
            Assert.That(damaged[0].Source, Is.SameAs(attacker));
        }

        private static object Call(Component target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods())
                if (candidate.Name == method && candidate.GetParameters().Length == args.Length)
                    return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }

        private static Type GameType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(name);
                if (type != null) return type;
            }
            throw new InvalidOperationException("Missing gameplay type: " + name);
        }
    }
}
#endif
