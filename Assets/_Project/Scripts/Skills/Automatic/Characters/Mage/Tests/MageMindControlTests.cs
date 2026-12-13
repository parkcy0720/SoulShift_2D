using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    /// <summary>B의 아군 전환 연결 지점(#332)을 흉내 내는 시험용 적.</summary>
    public sealed class AllyTestEnemy : MonoBehaviour, IDamageable, IEnemyAllyConversion
    {
        public float Health = 100f;
        public bool Immune;
        public readonly Dictionary<int, float> Sources = new Dictionary<int, float>();
        public bool IsAlive => Health > 0f;
        public float CurrentHealth => Health;
        public float MaxHealth => 100f;
        public bool IsAlly => Sources.Count > 0;
        public bool TryTakeDamage(DamageInfo info) => false;
        public bool ConvertToAlly(int sourceId, float seconds)
        {
            if (Immune || !IsAlive || seconds <= 0f) return false;
            Sources[sourceId] = seconds;
            return true;
        }
        public bool ReleaseAlly(int sourceId) => Sources.Remove(sourceId);
    }

    public sealed class MindControlTestSource : AutoSkillSource
    {
        public bool Running = true, External, Enemy, HasView = true;
        public int Level = 1;
        public Rect View = new Rect(-10f, -6f, 20f, 12f);
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool IsEnemyCaster => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return level >= 1 && level <= 3; }
        public override bool TryGetVisibleArea(out Rect area) { area = View; return HasView; }
        public override bool CanMindControl(Component target) => !(target is AllyTestEnemy enemy) || !enemy.Immune;
    }

    // #295 정신 지배: 화면 안 잡몹 무작위 비율 전환·수명·정리 (§16 확정 규칙, 아군 행동은 B/A 후속).
    public sealed class MageMindControlTests
    {
        private const string AssetPath =
            "Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageMindControl.asset";
        private readonly List<Object> created = new List<Object>();
        private GameObject owner;
        private SkillInventory inventory;
        private MindControlTestSource source;
        private MageMindControlSkill skill;
        private SkillDefinition definition;

        [SetUp] public void SetUp()
        {
            owner = New("MindControlOwner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<MindControlTestSource>();
            skill = owner.AddComponent<MageMindControlSkill>();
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

        [TestCase(1, .1f)] [TestCase(5, .5f)] [TestCase(10, 1f)]
        public void AssetFollowsSection16Profile(int level, float ratio)
        {
            Assert.That(definition.Id, Is.EqualTo("mage.mind_control"));
            Assert.That(definition.Icon, Is.Not.Null);
            Assert.That(Read(level, "interval"), Is.EqualTo(20f));
            Assert.That(Read(level, "duration"), Is.EqualTo(5f));
            Assert.That(Read(level, "ratio"), Is.EqualTo(ratio).Within(.0001));
        }

        [Test] public void RatioGrowsEvenlyAndNoDamageKeyExists()
        {
            for (var level = 2; level <= SkillDefinition.MaxLevel; level++)
                Assert.That(Read(level, "ratio") - Read(level - 1, "ratio"), Is.EqualTo(.1f).Within(.0001));
            for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
            {
                Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
                foreach (var effect in data.Effects) Assert.That(effect.EffectId, Is.Not.EqualTo("damage"));
            }
        }

        [TestCase(.1f, 1, 1)] [TestCase(.1f, 7, 1)] [TestCase(.1f, 11, 2)] [TestCase(.5f, 5, 3)]
        [TestCase(1f, 9, 9)] [TestCase(.1f, 0, 0)] [TestCase(0f, 5, 0)]
        public void CountRoundsUpWithMinimumOne(float ratio, int eligible, int expected)
            => Assert.That(MageMindControlSkill.CountFor(ratio, eligible), Is.EqualTo(expected));

        [Test] public void FirstCastWaitsFullIntervalThenConvertsRoundedUpShareOnScreen()
        {
            var mobs = Mobs(5, new Vector2(0f, 0f));
            Own(5); // 50% of 5 → 3
            skill.Step(19.9f);
            Assert.That(skill.IsActive, Is.False);
            skill.Step(.1f);
            Assert.That(skill.IsActive, Is.True);
            Assert.That(skill.ConvertedCount, Is.EqualTo(3));
            Assert.That(mobs.FindAll(m => m.IsAlly).Count, Is.EqualTo(3));
            Assert.That(mobs.Find(m => m.IsAlly).Sources[skill.GetInstanceID()], Is.EqualTo(5f).Within(.0001));
        }

        [Test] public void LevelOneStillConvertsOneWhenThereIsAtLeastOneMob()
        {
            var mobs = Mobs(3, Vector2.zero);
            Own(1);
            skill.Step(20f);
            Assert.That(mobs.FindAll(m => m.IsAlly).Count, Is.EqualTo(1));
        }

        [Test] public void LevelTenConvertsEveryEligibleMobOnScreen()
        {
            var mobs = Mobs(6, Vector2.zero);
            Own(10);
            skill.Step(20f);
            Assert.That(mobs.TrueForAll(m => m.IsAlly), Is.True);
        }

        [Test] public void OffScreenAndImmuneEnemiesAreNeverConverted()
        {
            var onScreen = Mobs(2, Vector2.zero);
            var farAway = Mobs(2, new Vector2(40f, 0f));
            var normalEnemy = Mobs(1, new Vector2(1f, 1f))[0];
            normalEnemy.Immune = true; // 일반 적·보스
            Own(10);
            skill.Step(20f);
            Assert.That(onScreen.TrueForAll(m => m.IsAlly), Is.True);
            Assert.That(farAway.TrueForAll(m => !m.IsAlly), Is.True);
            Assert.That(normalEnemy.IsAlly, Is.False);
        }

        [Test] public void SelectionIsRandomAcrossCasts()
        {
            var mobs = Mobs(10, Vector2.zero);
            Own(1); // 10% of 10 → 1
            var chosen = new HashSet<AllyTestEnemy>();
            for (var i = 0; i < 40; i++)
            {
                skill.ResetRuntime();
                skill.Step(20f);
                chosen.Add(mobs.Find(m => m.IsAlly));
            }
            Assert.That(chosen.Count, Is.GreaterThan(2), "무작위 선택이면 같은 한 마리만 고르지 않는다");
        }

        [Test] public void ExpiresAfterFiveSecondsAndReleasesOnlyThisSource()
        {
            var mob = Mobs(1, Vector2.zero)[0];
            mob.Sources[999] = 9f; // 다른 출처의 전환은 유지된다.
            Own(10);
            skill.Step(20f);
            skill.Step(4.9f);
            Assert.That(skill.IsActive, Is.True);
            skill.Step(.1f);
            Assert.That(skill.IsActive, Is.False);
            Assert.That(mob.Sources.ContainsKey(skill.GetInstanceID()), Is.False);
            Assert.That(mob.Sources.ContainsKey(999), Is.True);
        }

        [Test] public void RecastReleasesThePreviousPickInsteadOfStacking()
        {
            var shortCycle = Custom(interval: 2f, duration: 5f);
            skill.Configure(inventory, source, shortCycle);
            Assert.That(inventory.TryStore(shortCycle, 1, out _), Is.True);
            var mobs = Mobs(10, Vector2.zero);
            skill.Step(2f);
            skill.Step(1f); skill.Step(1f); // 두 번째 발동
            Assert.That(skill.Remaining, Is.EqualTo(5f).Within(.0001));
            Assert.That(skill.ConvertedCount, Is.EqualTo(1));
            Assert.That(mobs.FindAll(m => m.IsAlly).Count, Is.EqualTo(1), "이전 선택은 풀리고 새로 하나만");
        }

        [Test] public void PauseFreezesTimerAndKeepsAllies()
        {
            var mob = Mobs(1, Vector2.zero)[0];
            Own(10);
            skill.Step(20f);
            source.Running = false;
            skill.Step(100f);
            Assert.That(skill.Remaining, Is.EqualTo(5f).Within(.0001));
            Assert.That(mob.IsAlly, Is.True);
            source.Running = true;
            skill.Step(5f);
            Assert.That(mob.IsAlly, Is.False);
        }

        [Test] public void NewRunAndLossReleaseEveryAllyAndRemoveMarks()
        {
            var mobs = Mobs(3, Vector2.zero);
            UseMarkSprite();
            Own(10);
            skill.Step(20f);
            Assert.That(Marks(), Is.EqualTo(3));
            source.RequestReset();
            Assert.That(skill.IsActive, Is.False);
            Assert.That(mobs.TrueForAll(m => !m.IsAlly), Is.True);
            Assert.That(Marks(), Is.Zero);

            skill.Step(20f);
            Assert.That(mobs.TrueForAll(m => m.IsAlly), Is.True);
            inventory.ResetInventory();
            Assert.That(mobs.TrueForAll(m => !m.IsAlly), Is.True);
            Assert.That(Marks(), Is.Zero);
        }

        [Test] public void DeadOrDestroyedAllyLeavesNoMarkAndCleanupStillWorks()
        {
            var mobs = Mobs(3, Vector2.zero);
            UseMarkSprite();
            Own(10);
            skill.Step(20f);
            mobs[0].Health = 0f;
            Object.DestroyImmediate(mobs[1].gameObject);
            skill.Step(.1f);
            Assert.That(Marks(), Is.EqualTo(1));
            Assert.DoesNotThrow(() => skill.Step(5f));
            Assert.That(mobs[2].IsAlly, Is.False);
        }

        [Test] public void NoMobsOrNoViewMeansNoCastEffect()
        {
            Own(10);
            skill.Step(20f);
            Assert.That(skill.IsActive, Is.False);
            var mob = Mobs(1, Vector2.zero)[0];
            source.HasView = false;
            skill.Step(20f);
            Assert.That(skill.IsActive, Is.False);
            Assert.That(mob.IsAlly, Is.False);
        }

        // #284: 실제로 전환된 뒤에만 발동음 1회와 명중·효과음 1회를 알린다. 대상이 없으면 소리가 없다.
        [Test] public void ReportsCuesOnlyWhenAMobIsActuallyConverted()
        {
            var cues = new List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Own(10);
                skill.Step(20f);
                Assert.That(cues, Is.Empty, "화면에 잡몹이 없으면 소리가 없다");
                Mobs(6, Vector2.zero);
                skill.Step(20f);
                Assert.That(cues, Is.EqualTo(new[] { "mage.mind_control", "mage.mind_control.impact" }),
                    "여러 마리를 전환해도 소리는 발동 1회·효과 1회");
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        [Test] public void EnemyCasterNeverConverts()
        {
            var mob = Mobs(1, Vector2.zero)[0];
            source.External = true; source.Enemy = true; source.Level = 1;
            skill.Configure(null, source, definition);
            skill.Step(20f); skill.Step(1f);
            Assert.That(skill.IsActive, Is.False);
            Assert.That(mob.IsAlly, Is.False);
        }

        private List<AllyTestEnemy> Mobs(int count, Vector2 center)
        {
            var result = new List<AllyTestEnemy>();
            for (var i = 0; i < count; i++)
            {
                var go = New("Mob");
                go.transform.position = center + new Vector2(-4f + i * .8f, (i % 3) * .6f);
                go.AddComponent<CircleCollider2D>().radius = .2f;
                result.Add(go.AddComponent<AllyTestEnemy>());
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
                if (renderer.gameObject.name == "Skill Mind Control Mark") count++;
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
            so.FindProperty("id").stringValue = "test.mind_control_short";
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

        private float Read(int level, string key)
        {
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail(key); return 0f;
        }
    }
}
