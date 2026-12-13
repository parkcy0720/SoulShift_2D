using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    /// <summary>Presentation-only skill sprites: Prefab wiring, spawn/clear lifecycle and visual size.</summary>
    public sealed class SkillVisualEffectTests
    {
        private const string Characters = "Assets/_Project/Scripts/Skills/Automatic/Characters/";
        private const string Sprites = "Assets/_Project/Art/EnemySkillVfx/v1/Sprites/";
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<AutoSkillBehaviour> skills = new List<AutoSkillBehaviour>();
        private VisualSource source;
        private SkillInventory inventory;

        // 전체 실행에서는 앞선 시험이 연 Scene의 그림이 남아 있다. 이 시험이 만든 것만 본다(열린 Scene은 바꾸지 않는다).
        private readonly HashSet<SpriteRenderer> existing = new HashSet<SpriteRenderer>();

        private SpriteRenderer[] SkillRenderers() =>
            System.Array.FindAll(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None), r => !existing.Contains(r));

        [SetUp]
        public void Setup()
        {
            existing.Clear();
            existing.UnionWith(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None));
            var owner = Make("Visual owner", Vector2.zero);
            source = owner.AddComponent<VisualSource>();
            inventory = owner.AddComponent<SkillInventory>();
        }

        [TearDown]
        public void Cleanup()
        {
            // Edit mode never calls OnDestroy for these components, so clear their scene objects explicitly.
            foreach (var skill in skills) if (skill != null) skill.ResetRuntime();
            skills.Clear();
            for (var i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
        }

        [TestCase("Knight/KnightAutomaticSkills", typeof(KnightWaveSkill), "projectileSprite", "Knight_SwordWave")]
        [TestCase("Knight/KnightAutomaticSkills", typeof(OrbitingSwordsSkill), "swordSprite", "Knight_GhostSwords")]
        [TestCase("Knight/KnightAutomaticSkills", typeof(FallingSwordsSkill), "swordSprite", "Knight_SwordRain")]
        [TestCase("Mage/MageAutomaticSkills", typeof(MageChainLightningSkill), "boltSprite", "Mage_ChainLightning")]
        [TestCase("Mage/MageAutomaticSkills", typeof(MageWanderingEmbersSkill), "emberSprite", "Mage_WanderingEmber")]
        [TestCase("Mage/MageAutomaticSkills", typeof(MageFrostFieldSkill), "fieldSprite", "Mage_FrostField")]
        [TestCase("Assassin/AssassinAutomaticSkills", typeof(FanDaggersSkill), "projectileSprite", "Assassin_FourWayDaggers")]
        [TestCase("Assassin/AssassinAutomaticSkills", typeof(ShadowPursuitSkill), "cloneSprite", "Assassin_ShadowPursuit")]
        [TestCase("Assassin/AssassinAutomaticSkills", typeof(DeathMarkSkill), "shardSprite", "Assassin_DeathMark")]
        [TestCase("Golem/GolemAutomaticSkills", typeof(GolemPulseSkill), "pulseSprite", "Golem_EarthPulse")]
        [TestCase("Golem/GolemAutomaticSkills", typeof(SeismicDiveSkill), "landingSprite", "Golem_SeismicDrop")]
        [TestCase("Golem/GolemAutomaticSkills", typeof(BoulderThrowSkill), "boulderSprite", "Golem_BoulderThrow")]
        public void CharacterPrefabsUseSkillEffectSprites(string prefab, System.Type type, string field, string sprite)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Characters + prefab + ".prefab");
            var expected = AssetDatabase.LoadAssetAtPath<Sprite>(Sprites + sprite + ".png");
            Assert.That(asset, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            var component = asset.GetComponent(type);
            Assert.That(component, Is.Not.Null);
            var property = new SerializedObject(component).FindProperty(field);
            Assert.That(property, Is.Not.Null, field);
            Assert.That(property.objectReferenceValue, Is.SameAs(expected));
        }

        [Test]
        public void OrbitingSwords_FollowOrbitCount_FreezeOnPause_AndClearOnResetOrLoss()
        {
            var skill = FromPrefab<OrbitingSwordsSkill>("Knight/KnightAutomaticSkills", "Knight/Skill_Knight_OrbitingSwords", 1);
            skill.Step(.1f);
            Assert.That(skill.SwordVisualCount, Is.EqualTo(1));
            var sword = SkillRenderers()[0].transform;
            Assert.That(Vector2.Distance(sword.position, source.transform.position), Is.EqualTo(1.5f).Within(.001f));
            var before = sword.position;
            source.Allowed = false;
            skill.Step(1f);
            Assert.That(sword.position, Is.EqualTo(before));
            source.Allowed = true;
            source.RequestReset();
            Assert.That(skill.SwordVisualCount, Is.Zero);
            skill.Step(.1f);
            Assert.That(skill.SwordVisualCount, Is.EqualTo(1));
            inventory.ResetInventory();
            skill.Step(.1f);
            Assert.That(skill.SwordVisualCount, Is.Zero);
            Assert.That(SkillRenderers(), Is.Empty);
        }

        [Test]
        public void FallingSwords_ImpactAtTargetOnDamageFrame_KeepDamage_AndExpire()
        {
            var skill = FromPrefab<FallingSwordsSkill>("Knight/KnightAutomaticSkills", "Knight/Skill_Knight_FallingSwords", 1);
            var target = Target(new Vector2(2f, 0f));
            skill.Step(4f);
            Assert.That(target.Hits, Is.EqualTo(1));
            Assert.That(target.Damage, Is.EqualTo(35f).Within(.001f));
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            AssertImpactAt(new Vector2(2f, 0f), 1.2f);
            source.Allowed = false;
            skill.Step(1f);
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1), "Paused effects are frozen, not expired.");
            source.Allowed = true;
            skill.Step(.3f);
            Assert.That(skill.EffectVisualCount, Is.Zero);
            Assert.That(SkillRenderers(), Is.Empty);
        }

        [Test]
        public void ChainLightning_DrawsOneBoltPerStrike_AndResetClears()
        {
            var skill = FromPrefab<MageChainLightningSkill>("Mage/MageAutomaticSkills", "Mage/Skill_MageChainLightning", 1);
            var a = Target(new Vector2(1f, 0f));
            var b = Target(new Vector2(2.5f, 0f));
            skill.Step(3f);
            Assert.That(a.Hits + b.Hits, Is.EqualTo(2));
            Assert.That(skill.EffectVisualCount, Is.EqualTo(2));
            source.RequestReset();
            Assert.That(skill.EffectVisualCount, Is.Zero);
        }

        [Test]
        public void PlayerEmberExplosion_UsesProductionSpriteOnDamageFrame_AndClears()
        {
            var skill = FromPrefab<MageWanderingEmbersSkill>("PlayerAutomaticSkills", "Mage/Skill_MageWanderingEmbers", 1);
            var target = Target(Vector2.right);
            skill.Step(5f);
            Assert.That(target.Hits, Is.Zero);

            skill.Step(.5f);
            Assert.That(target.Hits, Is.EqualTo(1));
            var explosion = GameObject.Find("Skill Effect Mage_EmberExplosion_v1");
            Assert.That(explosion, Is.Not.Null);
            var renderer = explosion.GetComponent<SpriteRenderer>();
            var startWidth = renderer.bounds.size.x;
            source.Allowed = false;
            skill.Step(1f);
            Assert.That(renderer.bounds.size.x, Is.EqualTo(startWidth));
            source.Allowed = true;
            skill.Step(.1f);
            Assert.That(renderer.bounds.size.x, Is.GreaterThan(startWidth));
            skill.Step(.3f);
            Assert.That(explosion == null, Is.True);
            Assert.That(target.Hits, Is.EqualTo(1));

            skill.Step(5f);
            skill.Step(.5f);
            Assert.That(GameObject.Find("Skill Effect Mage_EmberExplosion_v1"), Is.Not.Null);
            source.RequestReset();
            Assert.That(GameObject.Find("Skill Effect Mage_EmberExplosion_v1"), Is.Null);
        }

        [Test]
        public void EarthPulse_ShockwaveFollowsEachPulse_AndExpires()
        {
            var skill = FromPrefab<GolemPulseSkill>("Golem/GolemAutomaticSkills", "Golem/Skill_GolemEarthPulse", 1);
            skill.Step(5f);
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            skill.Step(.4f);
            Assert.That(skill.EffectVisualCount, Is.Zero);
        }

        [TestCase(1, 1.2f)]
        [TestCase(2, 1.35f)]
        [TestCase(3, 1.5f)]
        [TestCase(4, 1.65f)]
        [TestCase(5, 1.8f)]
        public void BoulderThrow_PlayerBoulderFliesUntilImpact_AndResetClears(int level, float radius)
        {
            var skill = FromPrefab<BoulderThrowSkill>("Golem/GolemAutomaticSkills", "Golem/Skill_GolemBoulderThrow", level);
            var target = Target(new Vector2(3f, 0f));
            skill.Step(4f);
            Assert.That(skill.ActiveBoulderCount, Is.EqualTo(1));
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            skill.Step(.2f);
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            Assert.That(target.Hits, Is.Zero);
            skill.Step(.21f);
            Assert.That(target.Hits, Is.EqualTo(1));
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1), "Flight sprite is replaced by the impact burst.");
            AssertImpactAt(new Vector2(3f, 0f), radius);
            skill.Step(.1f);
            AssertImpactAt(new Vector2(3f, 0f), radius * 1.5f);
            skill.Step(.25f);
            Assert.That(skill.EffectVisualCount, Is.Zero);
            skill.Step(4f);
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            source.RequestReset();
            Assert.That(skill.EffectVisualCount, Is.Zero);
            Assert.That(skill.ActiveBoulderCount, Is.Zero);
        }

        [TestCase(1, 1.2f)]
        [TestCase(2, 1.35f)]
        [TestCase(3, 1.5f)]
        public void BoulderThrow_EnemyImpactShownAtTargetOnDamageFrame(int level, float radius)
        {
            source.Enemy = true;
            var skill = FromPrefab<BoulderThrowSkill>("Golem/GolemAutomaticSkills", "Golem/Skill_GolemBoulderThrow", level);
            var target = Target(new Vector2(3f, 0f));
            skill.Step(4f);
            Assert.That(skill.PendingAttackCount, Is.EqualTo(1));
            Assert.That(skill.EffectVisualCount, Is.Zero, "No boulder before the warning ends.");
            skill.Step(.81f);
            Assert.That(target.Hits, Is.EqualTo(1));
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            AssertImpactAt(new Vector2(3f, 0f), radius);
            skill.Step(.1f);
            AssertImpactAt(new Vector2(3f, 0f), radius * 1.5f);
            skill.Step(.25f);
            Assert.That(skill.EffectVisualCount, Is.Zero);
        }

        [Test]
        public void SeismicDive_LandingBurstOnlyAfterActualLanding()
        {
            var skill = FromPrefab<SeismicDiveSkill>("Golem/GolemAutomaticSkills", "Golem/Skill_GolemSeismicDive", 1);
            var receiver = source.gameObject.AddComponent<VisualLeapReceiver>();
            skill.SetLeapReceiver(receiver);
            var target = Target(new Vector2(2f, 0f));
            skill.Step(8f);
            Assert.That(skill.IsLeaping, Is.True);
            Assert.That(skill.EffectVisualCount, Is.Zero);
            skill.Step(.1f);
            Assert.That(target.Hits, Is.EqualTo(1));
            Assert.That(skill.EffectVisualCount, Is.EqualTo(1));
            source.RequestReset();
            Assert.That(skill.EffectVisualCount, Is.Zero);
        }

        [Test]
        public void ProjectileVisualSize_ChangesOnlyTheSprite()
        {
            var skill = FromPrefab<KnightWaveSkill>("Knight/KnightAutomaticSkills", "Knight/Skill_Knight_SwordWave", 1);
            Target(new Vector2(3f, 0f));
            skill.Step(3f);
            Assert.That(skill.ActiveProjectileCount, Is.EqualTo(1));
            var renderer = SkillRenderers()[0];
            Assert.That(renderer.bounds.size.x, Is.EqualTo(1.25f).Within(.01f));
            Assert.That(renderer.color, Is.EqualTo(Color.white));
        }

        [Test]
        public void ShadowClone_UsesConfiguredVisualSize()
        {
            var skill = FromPrefab<ShadowPursuitSkill>("Assassin/AssassinAutomaticSkills", "Assassin/Skill_Assassin_ShadowPursuit", 1);
            // More targets than one wave keeps the clone alive after its first strike.
            Target(new Vector2(1f, 0f));
            Target(new Vector2(1.5f, 0f));
            Target(new Vector2(2f, 0f));
            skill.Step(5f);
            Assert.That(skill.CloneCount, Is.EqualTo(1));
            var renderer = SkillRenderers()[0];
            Assert.That(renderer.bounds.size.x, Is.EqualTo(3.2f).Within(.01f));
        }

        // The effect spawned on the damage frame sits on the hit center at its base size, not above it.
        private void AssertImpactAt(Vector2 center, float size)
        {
            SpriteRenderer effect = null;
            foreach (var renderer in SkillRenderers())
                if (renderer.name.StartsWith("Skill Effect ")) { Assert.That(effect, Is.Null); effect = renderer; }
            Assert.That(effect, Is.Not.Null);
            Assert.That(Vector2.Distance(effect.transform.position, center), Is.LessThan(.001f));
            Assert.That(effect.bounds.size.x, Is.EqualTo(size).Within(.01f));
        }

        private T FromPrefab<T>(string prefab, string definition, int level) where T : AutoSkillBehaviour
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Characters + prefab + ".prefab");
            var instance = (GameObject)Object.Instantiate(asset);
            created.Add(instance);
            var data = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(Characters + definition + ".asset");
            Assert.That(data != null && data.IsValid, Is.True);
            Assert.That(inventory.TryStore(data, level, out _), Is.True);
            var skill = instance.GetComponentInChildren<T>();
            skill.Configure(inventory, source, data);
            skill.SetTargetLayers(~0);
            skills.Add(skill);
            return skill;
        }

        private GameObject Make(string name, Vector2 position)
        {
            var obj = new GameObject(name);
            obj.transform.position = position;
            created.Add(obj);
            return obj;
        }

        private VisualTarget Target(Vector2 position)
        {
            var obj = Make("Visual target", position);
            obj.AddComponent<CircleCollider2D>().radius = .05f;
            var target = obj.AddComponent<VisualTarget>();
            Physics2D.SyncTransforms();
            return target;
        }
    }

    public sealed class VisualSource : AutoSkillSource
    {
        public bool Allowed = true;
        public bool Enemy;
        public override bool CanSimulate => Allowed;
        public override bool IsEnemyCaster => Enemy;
    }

    public sealed class VisualTarget : MonoBehaviour, IDamageable
    {
        public int Hits;
        public float Damage;
        public bool IsAlive => true;
        public float CurrentHealth => 1000f;
        public float MaxHealth => 1000f;
        public bool TryTakeDamage(DamageInfo info)
        {
            Hits++;
            Damage += info.Amount;
            return true;
        }
    }

    public sealed class VisualLeapReceiver : MonoBehaviour, ISkillLeapReceiver
    {
        public bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation)
        {
            operation = new Landing(destination);
            return true;
        }

        private sealed class Landing : ISkillLeapOperation
        {
            private readonly Vector2 destination;
            public Landing(Vector2 destination) => this.destination = destination;
            public SkillLeapProgress Advance(float deltaTime, out Vector2 landingPosition)
            {
                landingPosition = destination;
                return SkillLeapProgress.Landed;
            }
            public void Cancel() { }
        }
    }
}
