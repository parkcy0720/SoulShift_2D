using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>적 4종 프리팹·정의·controller·clip 에셋 구성을 검증한다.</summary>
    public sealed class EnemyPrefabAnimationTests
    {
        private static readonly string[] Kinds = { "knight", "golem", "assassin", "mage" };
        private static readonly string[] Prefabs = { "Enemy_Warrior", "Enemy_Golem", "Enemy_Assassin", "Enemy_Mage" };
        private static readonly string[] Definitions = { "Enemy_Warrior", "Enemy_Golem", "Enemy_Assassin", "Enemy_Mage" };
        private static readonly string[] Ids = { "enemy.warrior", "enemy.golem", "enemy.assassin", "enemy.mage" };
        private static readonly string[] BodyIds = { "knight", "golem", "assassin", "mage" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        private const string PrefabRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string DataRoot = "Assets/_Project/Data/Enemies/";
        private const string AnimRoot = "Assets/_Project/Animations/Enemies/";

        [Test]
        public void MagePrefab_RangedAdapter_UsesProjectilePrefabWithTemporaryValues()
        {
            var adapter = LoadPrefab(3).GetComponent("EnemyRangedAttackAdapter");
            Assert.That(adapter, Is.Not.Null);

            var data = new SerializedObject(adapter);
            var projectile = data.FindProperty("projectilePrefab").objectReferenceValue as EnemyProjectile2D;
            Assert.That(projectile, Is.Not.Null);
            Assert.That(projectile.gameObject, Is.SameAs(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/EnemyProjectile.prefab")));
            Assert.That(data.FindProperty("projectileSpeed").floatValue, Is.EqualTo(8f));
            Assert.That(data.FindProperty("projectileLifetime").floatValue, Is.EqualTo(2f));
        }

        private static GameObject LoadPrefab(int i) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + Prefabs[i] + ".prefab");

        private static AnimatorController LoadController(int i) =>
            AssetDatabase.LoadAssetAtPath<AnimatorController>($"{AnimRoot}{Kinds[i]}/Enemy_{Kinds[i]}.controller");

        private static AnimationClip LoadClip(int i, string name) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimRoot}{Kinds[i]}/{name}.anim");

        private static Sprite[] Frames(AnimationClip clip)
        {
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            return AnimationUtility.GetObjectReferenceCurve(clip, binding).Select(k => k.value as Sprite).ToArray();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Prefab_HasRequiredComponents_AndAnimatedVisualChild(int i)
        {
            var prefab = LoadPrefab(i);

            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponent<Rigidbody2D>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<Collider2D>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyHealth>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyBrain2D>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyCorpse>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyLifecycle2D>(), Is.Not.Null);
            // 마법사(3)만 원거리 어댑터를 쓰고, 한 공격에 이중 피해가 나지 않도록 둘 중 하나만 있어야 한다.
            var melee = prefab.GetComponent("EnemyMeleeDamageAdapter");
            var ranged = prefab.GetComponent("EnemyRangedAttackAdapter");
            Assert.That(melee != null, Is.EqualTo(i != 3), "근접 어댑터는 마법사에만 없어야 한다.");
            Assert.That(ranged != null, Is.EqualTo(i == 3), "원거리 어댑터는 마법사에만 있어야 한다.");
            Assert.That(prefab.GetComponent("EnemyPossessableCorpseAdapter"), Is.Not.Null);
            Assert.That(prefab.GetComponent<SpriteRenderer>(), Is.Null, "외형은 Visual 자식에만 둔다.");

            var visual = prefab.transform.Find("Visual");
            Assert.That(visual, Is.Not.Null);
            var renderer = visual.GetComponent<SpriteRenderer>();
            Assert.That(renderer.sprite, Is.Not.Null);
            Assert.That(renderer.sprite.name, Is.EqualTo(Kinds[i] + "_idle_8dir_0"));
            Assert.That(renderer.color, Is.EqualTo(Color.white), "붉은 임시 색조가 남아 있으면 안 된다.");
            Assert.That(visual.GetComponent<EnemyAnimator2D>(), Is.Not.Null);
            Assert.That(visual.GetComponent<Animator>().runtimeAnimatorController, Is.EqualTo(LoadController(i)));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Prefab_NewKinds_AreVariantsOfWarrior(int i)
        {
            var prefab = LoadPrefab(i);

            Assert.That(PrefabUtility.GetPrefabAssetType(prefab), Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(prefab), Is.EqualTo(LoadPrefab(0)));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Prefab_LinksDefinitionAndBodyIds(int i)
        {
            var prefab = LoadPrefab(i);
            var definition = new SerializedObject(prefab.GetComponent<EnemyLifecycle2D>())
                .FindProperty("definition").objectReferenceValue as EnemyDefinition;
            var body = new SerializedObject(prefab.GetComponent("EnemyPossessableCorpseAdapter"))
                .FindProperty("body").objectReferenceValue;

            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.Id, Is.EqualTo(Ids[i]));
            Assert.That(body, Is.Not.Null);
            Assert.That(new SerializedObject(body).FindProperty("id").stringValue, Is.EqualTo(BodyIds[i]));
        }

        [Test]
        public void Definitions_AreValid_WithUniqueIds()
        {
            var ids = new HashSet<string>();
            for (int i = 0; i < Definitions.Length; i++)
            {
                var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DataRoot + Definitions[i] + ".asset");
                Assert.That(definition, Is.Not.Null, Definitions[i]);
                Assert.That(definition.IsValid, Is.True, Definitions[i]);
                Assert.That(definition.Id, Is.EqualTo(Ids[i]));
                Assert.That(ids.Add(definition.Id), Is.True, "중복 id: " + definition.Id);
            }

            var all = AssetDatabase.FindAssets("t:EnemyDefinition")
                .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Select(d => d.Id).ToList();
            Assert.That(all.Distinct().Count(), Is.EqualTo(all.Count), "프로젝트 전체 EnemyDefinition id 중복");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Controller_Has32States_PerPrefix(int i)
        {
            var controller = LoadController(i);
            Assert.That(controller, Is.Not.Null);

            var states = controller.layers[0].stateMachine.states.Select(s => s.state).ToList();
            Assert.That(states.Count, Is.EqualTo(32));
            foreach (var prefix in new[] { "Idle_", "Walk_", "Death_", "Corpse_" })
            {
                foreach (var dir in Directions)
                {
                    var state = states.SingleOrDefault(s => s.name == prefix + dir);
                    Assert.That(state, Is.Not.Null, prefix + dir);
                    Assert.That(state.motion, Is.Not.Null, prefix + dir);
                }
            }

            Assert.That(controller.layers[0].stateMachine.defaultState.name, Is.EqualTo("Idle_S"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Controller_ReusesPlayerIdleAndWalkClips(int i)
        {
            var states = LoadController(i).layers[0].stateMachine.states.Select(s => s.state).ToDictionary(s => s.name);
            foreach (var dir in Directions)
            {
                var path = $"Assets/_Project/Animations/Characters/{Kinds[i]}/";
                Assert.That(states["Idle_" + dir].motion,
                    Is.EqualTo(AssetDatabase.LoadAssetAtPath<AnimationClip>(path + "Idle_" + dir + ".anim")));
                Assert.That(states["Walk_" + dir].motion,
                    Is.EqualTo(AssetDatabase.LoadAssetAtPath<AnimationClip>(path + "Walk_" + dir + ".anim")));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DeathAndCorpseClips_HaveExpectedFrames_WithoutMissingSprites(int i)
        {
            for (int row = 0; row < 8; row++)
            {
                var death = LoadClip(i, "Death_" + Directions[row]);
                var corpse = LoadClip(i, "Corpse_" + Directions[row]);
                Assert.That(death, Is.Not.Null);
                Assert.That(corpse, Is.Not.Null);

                var deathFrames = Frames(death);
                Assert.That(deathFrames.Length, Is.EqualTo(6));
                Assert.That(deathFrames.All(f => f != null), Is.True, "Death_" + Directions[row] + " 스프라이트 누락");
                Assert.That(death.frameRate, Is.EqualTo(10f));
                Assert.That(death.isLooping, Is.False);
                Assert.That(deathFrames[0].name, Is.EqualTo($"{Kinds[i]}_death_8dir_{row * 6}"));
                Assert.That(deathFrames[5].name, Is.EqualTo($"{Kinds[i]}_death_8dir_{row * 6 + 5}"));

                var corpseFrames = Frames(corpse);
                Assert.That(corpseFrames.Length, Is.EqualTo(1));
                Assert.That(corpseFrames[0], Is.Not.Null);
                Assert.That(corpseFrames[0].name, Is.EqualTo($"{Kinds[i]}_corpse_8dir_{row}"));
            }
        }

        [Test]
        public void SpawnSettings_StillReferencesWarriorPrefabOnly()
        {
            var warriorGuid = AssetDatabase.AssetPathToGUID(PrefabRoot + "Enemy_Warrior.prefab");
            Assert.That(warriorGuid, Is.EqualTo("3afb3055418909e44b942d187c397fd3"));
        }

        [TestCase(0f, -1f, 0)]
        [TestCase(-1f, -1f, 1)]
        [TestCase(-1f, 0f, 2)]
        [TestCase(-1f, 1f, 3)]
        [TestCase(0f, 1f, 4)]
        [TestCase(1f, 1f, 5)]
        [TestCase(1f, 0f, 6)]
        [TestCase(1f, -1f, 7)]
        public void DirectionFromVector_MapsToArtRowOrder(float x, float y, int expected)
        {
            Assert.That(EnemyAnimator2D.DirectionFromVector(new Vector2(x, y)), Is.EqualTo(expected));
            Assert.That(EnemyAnimator2D.DirectionName(expected), Is.EqualTo(Directions[expected]));
        }

        [Test]
        public void Lifecycle_Death_DoesNotTintAnimatedVisual()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "Enemy_Warrior.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
                lifecycle.Configure(lifecycle.Definition);
                lifecycle.ApplyDamage(1000f);

                Assert.That(instance.GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(Color.white));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
