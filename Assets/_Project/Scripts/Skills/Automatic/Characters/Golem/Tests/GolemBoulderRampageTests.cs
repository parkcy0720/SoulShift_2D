using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    // #299 거석 폭주: 30초 주기/3초 지속, 속도 x1.5→x3, 접촉 피해 10→30, 같은 적 0.5초 간격. 2026-11-10 결정.
    public sealed class GolemBoulderRampageTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/Skill_Golem_BoulderRampage.asset";
        private static readonly Vector2 Origin = new Vector2(1800f, 1800f);
        private readonly List<GameObject> objects = new List<GameObject>();
        private SkillInventory inventory;
        private RampageTestSource source;
        private GolemBoulderRampageSkill rampage;
        private SkillDefinition definition;

        [SetUp] public void SetUp()
        {
            var owner = Create("RampageGolem");
            owner.transform.position = Origin;
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<RampageTestSource>();
            rampage = owner.AddComponent<GolemBoulderRampageSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            rampage.Configure(inventory, source, definition);
            rampage.SetTargetLayers(1 << 30);
        }

        [TearDown] public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [TestCase(1, 1.5f, 10f)] [TestCase(10, 3f, 30f)]
        public void AssetUsesDecidedProfile(int level, float speed, float damage)
        {
            Assert.That(definition.Id, Is.EqualTo("golem.boulder_rampage"));
            Assert.That(definition.Icon, Is.Not.Null);
            Assert.That(Read(level, "interval"), Is.EqualTo(30f));
            Assert.That(Read(level, "duration"), Is.EqualTo(3f));
            Assert.That(Read(level, "speed_multiplier"), Is.EqualTo(speed).Within(.001f));
            Assert.That(Read(level, "contact_damage"), Is.EqualTo(damage).Within(.001f));
            Assert.That(Read(level, "hit_interval"), Is.EqualTo(.5f));
        }

        [Test] public void FirstCastWaitsFullIntervalThenRollsForThreeSeconds()
        {
            Own(1);
            rampage.Step(29.9f);
            Assert.That(rampage.IsRolling, Is.False);
            rampage.Step(.1f);
            Assert.That(rampage.IsRolling && source.Rolling, Is.True);
            Assert.That(source.Multiplier, Is.EqualTo(1.5f).Within(.001f));
            rampage.Step(2.9f);
            Assert.That(rampage.IsRolling, Is.True);
            rampage.Step(.1f);
            Assert.That(rampage.IsRolling || source.Rolling, Is.False);
        }

        [Test] public void ContactDamagesOnceUntilHitIntervalThenAgainAndKnocksBack()
        {
            Own(1);
            var target = Target(Vector2.right * .3f);
            var receiver = target.gameObject.AddComponent<GolemKnockbackTestReceiver>();
            rampage.Step(30f);
            rampage.Step(.1f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(target.Hits[0].Amount, Is.EqualTo(10f));
            Assert.That(receiver.Requests, Is.EqualTo(1));
            Assert.That(receiver.Direction, Is.EqualTo(Vector2.right).Within(.001f));
            rampage.Step(.3f);
            Assert.That(target.Hits.Count, Is.EqualTo(1), "같은 적은 0.5초 안에 다시 맞지 않는다");
            rampage.Step(.2f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
        }

        // #284: 구르기가 시작될 때 발동음, 접촉 피해가 실제로 들어간 때만 명중·효과음을 알린다.
        [Test] public void ReportsStartCueAndContactCueOnlyForAcceptedHits()
        {
            var cues = new List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Own(1);
                Target(Vector2.right * 5f);
                rampage.Step(30f);
                Assert.That(cues, Is.EqualTo(new[] { "golem.boulder_rampage" }), "닿은 적이 없으면 시작음만");
                var near = Target(Vector2.right * .3f);
                rampage.Step(.1f);
                Assert.That(cues, Is.EqualTo(new[] { "golem.boulder_rampage", "golem.boulder_rampage.impact" }));
                rampage.Step(.3f);
                Assert.That(cues.Count, Is.EqualTo(2), "같은 적은 hit_interval 안에 다시 맞지 않아 소리도 없다");
                Assert.That(near.Hits.Count, Is.EqualTo(1));
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        // 연출 연결용 ContactHit: 피해가 들어간 때마다 맞은 적 위치를 한 번씩 알린다.
        [Test] public void ContactHitReportsTargetPositionOncePerAcceptedHit()
        {
            var positions = new List<Vector2>();
            rampage.ContactHit += positions.Add;
            Own(1);
            Target(Vector2.right * 5f);
            var near = Target(Vector2.right * .3f);
            rampage.Step(30f);
            Assert.That(positions, Is.Empty, "닿은 적이 없으면 알리지 않는다");
            rampage.Step(.1f);
            Assert.That(positions.Count, Is.EqualTo(1));
            Assert.That(positions[0], Is.EqualTo((Vector2)near.transform.position).Within(.001f));
            rampage.Step(.3f);
            Assert.That(positions.Count, Is.EqualTo(1), "hit_interval 안에는 다시 알리지 않는다");
            rampage.Step(.2f);
            Assert.That(positions.Count, Is.EqualTo(2));
            Assert.That(near.Hits.Count, Is.EqualTo(2));
        }

        [Test] public void FarTargetIsNotHitAndRollEndStopsDamage()
        {
            Own(1);
            var far = Target(Vector2.right * 5f);
            var near = Target(Vector2.right * .3f);
            rampage.Step(30f);
            rampage.Step(2.9f);
            Assert.That(far.Hits.Count, Is.Zero);
            var hits = near.Hits.Count;
            rampage.Step(.2f);
            rampage.Step(2f);
            Assert.That(near.Hits.Count, Is.EqualTo(hits), "종료 후에는 접촉 피해가 없다");
        }

        [Test] public void StunnedFlowKeepsDurationRunning()
        {
            // 기절 중 이동 정지는 소유자(PlayerMovement) 몫이며, 스킬 지속시간은 계속 흐른다.
            Own(1); rampage.Step(30f);
            rampage.Step(1f);
            Assert.That(rampage.RollRemaining, Is.EqualTo(2f).Within(.0001f));
        }

        [Test] public void PauseFreezesDuration()
        {
            Own(1); rampage.Step(30f);
            source.Running = false; rampage.Step(100f);
            Assert.That(rampage.RollRemaining, Is.EqualTo(3f).Within(.0001f));
        }

        [Test] public void FormChangeResetAndInventoryResetEndRollImmediately()
        {
            Own(1); rampage.Step(30f);
            source.ChangeForm();
            Assert.That(rampage.IsRolling || source.Rolling, Is.False);
            rampage.Step(30f); Assert.That(source.Rolling, Is.True);
            source.RequestReset();
            Assert.That(source.Rolling, Is.False);
            rampage.Step(30f); Assert.That(source.Rolling, Is.True);
            inventory.ResetInventory();
            Assert.That(rampage.IsRolling || source.Rolling, Is.False);
        }

        [Test] public void RejectedRollAndEnemyCasterDoNotStart()
        {
            Own(1); source.Accept = false;
            rampage.Step(30f);
            Assert.That(rampage.IsRolling, Is.False);
            source.Accept = true; source.Enemy = true; source.External = true; source.Level = 1;
            rampage.Configure(null, source, definition);
            rampage.Step(30f); rampage.Step(1f);
            Assert.That(rampage.IsRolling, Is.False);
        }

        private GameObject Create(string name) { var o = new GameObject(name); objects.Add(o); return o; }
        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);
        private GolemPulseTestTarget Target(Vector2 offset)
        {
            var obj = Create("RampageTarget"); obj.layer = 30;
            obj.transform.position = Origin + offset;
            obj.AddComponent<CircleCollider2D>().radius = 0.05f;
            return obj.AddComponent<GolemPulseTestTarget>();
        }
        private float Read(int level, string key)
        {
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail(key); return 0f;
        }
    }

    public sealed class RampageTestSource : AutoSkillSource
    {
        public bool Running = true, External, Enemy, Accept = true, Rolling;
        public int Level = 1;
        public float Multiplier = 1f;
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool IsEnemyCaster => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return true; }
        public override bool TryBeginRoll(object owner, float speedMultiplier)
        { if (!Accept) return false; Rolling = true; Multiplier = speedMultiplier; return true; }
        public override void EndRoll(object owner) { Rolling = false; }
        public void ChangeForm() => RaiseOwnerFormChanged();
    }
}
