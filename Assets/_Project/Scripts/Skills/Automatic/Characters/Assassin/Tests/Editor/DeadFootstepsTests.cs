using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.AssassinTests
{
    /// <summary>적 쪽 추적 차단 연결 지점(B의 #324)을 흉내 내는 시험용 적.</summary>
    public sealed class ChaseBlockTestEnemy : MonoBehaviour, IDamageable, IEnemyChaseBlock
    {
        public float Health = 100f;
        public bool Immune;
        public readonly Dictionary<int, float> Sources = new Dictionary<int, float>();
        public int Applies, Releases;
        public bool IsAlive => Health > 0f;
        public float CurrentHealth => Health;
        public float MaxHealth => 100f;
        public bool IsChaseBlocked => Sources.Count > 0;
        public bool TryTakeDamage(DamageInfo info) => false;

        public bool ApplyChaseBlock(int sourceId, float seconds)
        {
            if (Immune || !IsAlive || seconds <= 0f) return false;
            Applies++;
            Sources[sourceId] = seconds;
            return true;
        }

        public bool ReleaseChaseBlock(int sourceId)
        {
            Releases++;
            return Sources.Remove(sourceId);
        }
    }

    public sealed class DeadFootstepsTestSource : AutoSkillSource
    {
        public bool Running = true, External, Enemy, Bounded = true;
        public int Level = 1;
        public Rect Area = new Rect(-100f, -100f, 200f, 200f);
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool IsEnemyCaster => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return level >= 1 && level <= 3; }
        public override bool TryGetPlayableArea(out Rect area) { area = Area; return Bounded; }
    }

    // #296 망자의 발걸음: 맵 전체 적 추적 차단·수명·정리 (§16 확정 규칙, 보스·새 공격 중단·배회는 B 후속).
    public sealed class DeadFootstepsTests
    {
        private const string AssetPath =
            "Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/Skill_Assassin_DeadFootsteps.asset";
        private readonly List<Object> created = new List<Object>();
        private GameObject owner;
        private SkillInventory inventory;
        private DeadFootstepsTestSource source;
        private AssassinDeadFootstepsSkill skill;
        private SkillDefinition definition;

        [SetUp] public void SetUp()
        {
            owner = New("DeadFootstepsOwner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<DeadFootstepsTestSource>();
            skill = owner.AddComponent<AssassinDeadFootstepsSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            skill.Configure(inventory, source, definition);
            skill.SetTargetLayers(1);
        }

        [TearDown] public void TearDown()
        {
            skill.ResetRuntime();
            for (var i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [TestCase(1, 20f)] [TestCase(5, 17.778f)] [TestCase(10, 15f)]
        public void AssetFollowsSection16Profile(int level, float interval)
        {
            Assert.That(definition.Id, Is.EqualTo("assassin.dead_footsteps"));
            Assert.That(definition.Icon, Is.Not.Null);
            Assert.That(Read(definition, level, "interval"), Is.EqualTo(interval).Within(.0005));
            Assert.That(Read(definition, level, "duration"), Is.EqualTo(3f));
        }

        [Test] public void IntervalShrinksEveryLevelAndNoDamageKeyExists()
        {
            for (var level = 2; level <= SkillDefinition.MaxLevel; level++)
                Assert.That(Read(definition, level, "interval"), Is.LessThan(Read(definition, level - 1, "interval")));
            for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
            {
                Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
                foreach (var effect in data.Effects) Assert.That(effect.EffectId, Is.Not.EqualTo("damage"));
            }
        }

        [Test] public void FirstCastWaitsFullIntervalThenBlocksEveryEnemyAcrossTheMap()
        {
            var enemies = Enemies(new Vector2(-80f, 60f), new Vector2(0f, 0f), new Vector2(90f, -70f));
            Own(1);
            skill.Step(19.9f);
            Assert.That(skill.IsActive, Is.False);
            Assert.That(enemies.TrueForAll(e => !e.IsChaseBlocked), Is.True);
            skill.Step(.1f);
            Assert.That(skill.IsActive, Is.True);
            Assert.That(skill.BlockedCount, Is.EqualTo(3));
            Assert.That(enemies.TrueForAll(e => e.IsChaseBlocked), Is.True, "맵 어디에 있어도 모두 차단");
            Assert.That(enemies[0].Sources[skill.GetInstanceID()], Is.EqualTo(3f).Within(.0001));
        }

        [Test] public void BlockEndsAfterThreeSecondsAndReleasesOnlyThisSource()
        {
            var enemy = Enemies(Vector2.zero)[0];
            enemy.Sources[999] = 9f; // 다른 출처의 차단은 그대로여야 한다.
            Own(1);
            skill.Step(20f);
            skill.Step(2.9f);
            Assert.That(skill.IsActive, Is.True);
            skill.Step(.1f);
            Assert.That(skill.IsActive, Is.False);
            Assert.That(skill.BlockedCount, Is.Zero);
            Assert.That(enemy.Sources.ContainsKey(skill.GetInstanceID()), Is.False);
            Assert.That(enemy.Sources.ContainsKey(999), Is.True);
        }

        [Test] public void ImmuneEnemyIsNotTrackedAndGetsNoMark()
        {
            var normal = Enemies(Vector2.zero)[0];
            var boss = Enemies(new Vector2(5f, 0f))[0];
            boss.Immune = true;
            UseMarkSprite();
            Own(1);
            skill.Step(20f);
            Assert.That(skill.BlockedCount, Is.EqualTo(1));
            Assert.That(normal.IsChaseBlocked, Is.True);
            Assert.That(boss.IsChaseBlocked, Is.False);
            Assert.That(Marks(), Is.EqualTo(1));
        }

        [Test] public void EnemySpawnedMidEffectIsBlockedAfterNextRescan()
        {
            Enemies(Vector2.zero);
            Own(1);
            skill.Step(20f);
            var late = Enemies(new Vector2(30f, 30f))[0];
            skill.Step(.1f);
            Assert.That(late.IsChaseBlocked, Is.False, "재탐색 간격 전에는 아직 모른다");
            skill.Step(.2f);
            Assert.That(late.IsChaseBlocked, Is.True);
            Assert.That(late.Sources[skill.GetInstanceID()], Is.LessThan(3f), "남은 시간만큼만 건다");
            skill.Step(3f);
            Assert.That(late.IsChaseBlocked, Is.False);
        }

        [Test] public void RecastRefreshesTimeWithoutStacking()
        {
            var shortCycle = Custom(interval: 2f, duration: 5f);
            skill.Configure(inventory, source, shortCycle);
            Assert.That(inventory.TryStore(shortCycle, 1, out _), Is.True);
            var enemy = Enemies(Vector2.zero)[0];
            skill.Step(2f); // 첫 발동
            Assert.That(skill.Remaining, Is.EqualTo(5f).Within(.0001));
            skill.Step(1f);
            Assert.That(skill.Remaining, Is.EqualTo(4f).Within(.0001));
            skill.Step(1f); // 두 번째 발동: 남은 시간을 다시 채운다
            Assert.That(skill.Remaining, Is.EqualTo(5f).Within(.0001));
            Assert.That(skill.BlockedCount, Is.EqualTo(1), "표시·추적이 둘로 늘지 않는다");
            Assert.That(enemy.Sources.Count, Is.EqualTo(1));
        }

        [Test] public void PauseFreezesTimerAndKeepsBlock()
        {
            var enemy = Enemies(Vector2.zero)[0];
            Own(1);
            skill.Step(20f);
            source.Running = false;
            skill.Step(100f);
            Assert.That(skill.Remaining, Is.EqualTo(3f).Within(.0001));
            Assert.That(enemy.IsChaseBlocked, Is.True);
            source.Running = true;
            skill.Step(3f);
            Assert.That(enemy.IsChaseBlocked, Is.False);
        }

        [Test] public void NewRunAndLossReleaseEveryBlockAndRemoveMarks()
        {
            var enemies = Enemies(Vector2.zero, new Vector2(4f, 4f));
            UseMarkSprite();
            Own(1);
            skill.Step(20f);
            Assert.That(Marks(), Is.EqualTo(2));
            source.RequestReset();
            Assert.That(skill.IsActive, Is.False);
            Assert.That(enemies.TrueForAll(e => !e.IsChaseBlocked), Is.True);
            Assert.That(Marks(), Is.Zero);

            skill.Step(20f);
            Assert.That(enemies.TrueForAll(e => e.IsChaseBlocked), Is.True);
            inventory.ResetInventory();
            Assert.That(enemies.TrueForAll(e => !e.IsChaseBlocked), Is.True);
            Assert.That(Marks(), Is.Zero);
        }

        [Test] public void DestroyedOrDeadEnemyDoesNotLeaveAMarkOrBreakCleanup()
        {
            var enemies = Enemies(Vector2.zero, new Vector2(3f, 0f), new Vector2(6f, 0f));
            UseMarkSprite();
            Own(1);
            skill.Step(20f);
            Assert.That(Marks(), Is.EqualTo(3));
            enemies[0].Health = 0f;
            Object.DestroyImmediate(enemies[1].gameObject);
            skill.Step(.1f);
            Assert.That(Marks(), Is.EqualTo(1));
            Assert.DoesNotThrow(() => skill.Step(3f));
            Assert.That(enemies[2].IsChaseBlocked, Is.False);
        }

        [Test] public void MarkFollowsTheEnemyAbovePosition()
        {
            var enemy = Enemies(new Vector2(10f, 5f))[0];
            UseMarkSprite();
            Own(1);
            skill.Step(20f);
            enemy.transform.position = new Vector3(12f, 7f, 0f);
            skill.Step(.1f);
            var mark = GameObject.Find("Skill Dead Footsteps Mark");
            Assert.That(mark, Is.Not.Null);
            created.Add(mark);
            Assert.That(mark.transform.position.x, Is.EqualTo(12f).Within(.001));
            Assert.That(mark.transform.position.y, Is.GreaterThan(7f));
        }

        // #284: 차단이 실제로 걸린 뒤에만 발동·명중 효과음을 알린다. 모두 면역이거나 적이 없으면 소리가 없다.
        [Test] public void ReportsCuesOnlyWhenAnEnemyIsActuallyBlocked()
        {
            var cues = new List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Own(1);
                skill.Step(20f);
                Assert.That(cues, Is.Empty, "적이 없으면 소리가 없다");
                Enemies(Vector2.zero)[0].Immune = true;
                skill.Step(20f);
                Assert.That(cues, Is.Empty, "면역 적만 있으면 소리가 없다");
                Enemies(new Vector2(5f, 0f), new Vector2(-5f, 0f));
                skill.Step(20f);
                Assert.That(cues, Is.EqualTo(new[] { "assassin.dead_footsteps", "assassin.dead_footsteps.impact" }),
                    "여러 마리를 막아도 소리는 발동 1회·효과 1회");
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        [Test] public void EnemyCasterNeverBlocksAnyone()
        {
            var enemy = Enemies(Vector2.zero)[0];
            source.External = true; source.Enemy = true; source.Level = 1;
            skill.Configure(null, source, definition);
            skill.Step(20f); skill.Step(1f);
            Assert.That(skill.IsActive, Is.False);
            Assert.That(enemy.Applies, Is.Zero);
        }

        [Test] public void MissingPlayableAreaStillReachesFarEnemies()
        {
            source.Bounded = false;
            var enemy = Enemies(new Vector2(150f, 0f))[0];
            Own(1);
            skill.Step(20f);
            Assert.That(enemy.IsChaseBlocked, Is.True);
        }

        [Test] public void LevelUpChangesIntervalOnlyAtTheNextCooldown()
        {
            var enemy = Enemies(Vector2.zero)[0];
            Own(1);
            skill.Step(20f);
            for (var i = 0; i < 9; i++)
                Assert.That(inventory.Acquire(definition, out _), Is.EqualTo(SkillAcquisitionResult.LeveledUp));
            skill.Step(3f);
            Assert.That(enemy.IsChaseBlocked, Is.False);
            skill.Step(11.9f);
            Assert.That(skill.IsActive, Is.False);
            skill.Step(.1f);
            Assert.That(skill.IsActive, Is.True, "Lv10 간격 15초(발동 시작부터 다음 시작까지)");
        }

        private List<ChaseBlockTestEnemy> Enemies(params Vector2[] positions)
        {
            var result = new List<ChaseBlockTestEnemy>();
            foreach (var position in positions)
            {
                var go = New("Enemy");
                go.transform.position = position;
                go.AddComponent<CircleCollider2D>().radius = .3f;
                result.Add(go.AddComponent<ChaseBlockTestEnemy>());
            }
            Physics2D.SyncTransforms();
            return result;
        }

        private void UseMarkSprite()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f, 4f);
            created.Add(sprite);
            var so = new SerializedObject(skill);
            so.FindProperty("markSprite").objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int Marks()
        {
            var count = 0;
            foreach (var renderer in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (renderer.gameObject.name == "Skill Dead Footsteps Mark") count++;
            return count;
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);

        private GameObject New(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        private SkillDefinition Custom(float interval, float duration)
        {
            var copy = Object.Instantiate(definition);
            created.Add(copy);
            var so = new SerializedObject(copy);
            so.FindProperty("id").stringValue = "test.dead_footsteps_short";
            var levels = so.FindProperty("levels");
            for (var i = 0; i < levels.arraySize; i++)
            {
                var effects = levels.GetArrayElementAtIndex(i).FindPropertyRelative("effects");
                for (var e = 0; e < effects.arraySize; e++)
                {
                    var effect = effects.GetArrayElementAtIndex(e);
                    var value = effect.FindPropertyRelative("value");
                    switch (effect.FindPropertyRelative("effectId").stringValue)
                    {
                        case "interval": value.floatValue = interval; break;
                        case "duration": value.floatValue = duration; break;
                    }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(copy.IsValid, Is.True);
            return copy;
        }

        private static float Read(SkillDefinition skill, int level, string key)
        {
            Assert.That(skill.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail(key); return 0f;
        }
    }
}
