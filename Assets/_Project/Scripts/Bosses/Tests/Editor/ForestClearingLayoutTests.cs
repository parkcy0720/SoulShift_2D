#if UNITY_EDITOR
using System.Linq;
using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.Bosses.Tests
{
    public sealed class ForestClearingLayoutTests
    {
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset";
        private static GameObject Map => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/ForestMap.prefab");

        // 설정·맵 값은 하드코딩하지 않고 에셋에서 읽는다(Inspector 값을 조정해도 시험이 깨지지 않게).
        private static float SettingsFloat(string field)
        {
            var data = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(SettingsPath));
            var property = data.FindProperty(field);
            return property.propertyType == SerializedPropertyType.Integer ? property.intValue : property.floatValue;
        }

        private static Vector2 MapCenter()
        {
            var bounds = Map.GetComponents<MonoBehaviour>().First(c => c != null && c.GetType().Name == "MapBounds");
            var area = (Rect)bounds.GetType().GetProperty("ExplorationPlayableArea").GetValue(bounds);
            return area.center - (Vector2)Map.transform.position;
        }

        [Test]
        public void ApprovedClearing_InteriorHasNoBlockingColliders()
        {
            var interior = Map.transform.Find("Props/Interior");
            Assert.That(interior, Is.Not.Null);
            Assert.That(interior.GetComponentsInChildren<Collider2D>(true), Is.Empty,
                "The approved clearing must allow player and enemies through every interior prop.");
            Assert.That(Map.transform.Find("Modules").GetComponents<Collider2D>(), Is.Empty,
                "The old pond must not leave an invisible blocker.");
        }

        [Test]
        public void ApprovedClearing_ContainsOnlySparseLowPassableGroups()
        {
            var interior = Map.transform.Find("Props/Interior");
            Assert.That(interior.childCount, Is.EqualTo((int)SettingsFloat("clearingGroupCount")), "Sparse groups replace random individual blockers.");
            var allowed = new[] { "tree_stump", "mossy_rock", "flower_grass", "stone_steps" };
            foreach (var group in interior.Cast<Transform>())
            {
                Assert.That(group.name, Does.StartWith("ClearingGroup_"));
                foreach (var renderer in group.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (renderer.name == "Shadow") continue;
                    Assert.That(allowed, Does.Contain(renderer.name));
                    Assert.That(renderer.sortingOrder, Is.LessThan(0), "Characters must render above passable decor.");
                    Assert.That(renderer.bounds.size.y, Is.LessThanOrEqualTo(.7f), "Decor must stay below knee height.");
                }
                Assert.That(Vector2.Distance(group.localPosition, MapCenter()), Is.GreaterThanOrEqualTo(SettingsFloat("spawnClearRadius")));
            }
        }

        [Test]
        public void ApprovedClearing_TreeOnlyPerimeterAndNoRaisedModules()
        {
            var edge = Map.transform.Find("Props/ForestEdge");
            Assert.That(edge.childCount, Is.GreaterThan(100));
            foreach (var child in edge.Cast<Transform>()) Assert.That(child.name, Is.EqualTo("forest_tree"));
            var depth = Map.GetComponentsInChildren<Tilemap>().Single(t => t.name == "Depth Details");
            Assert.That(depth.GetUsedTilesCount(), Is.Zero, "No pond, ledge or wall remains in the approved layout.");
            Assert.That(Map.transform.Find("MapBoundary").GetComponents<BoxCollider2D>().Length, Is.EqualTo(4));
        }

        [Test]
        public void ReapplyingLayout_IsSeedStable_AndPreservesGroundTreesAndBoundary()
        {
            var instance = UnityEngine.Object.Instantiate(Map);
            var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset"));
            try
            {
                var ground = instance.GetComponentsInChildren<Tilemap>().Single(t => t.name == "Ground");
                var groundTiles = ground.GetTilesBlock(ground.cellBounds);
                var edge = instance.transform.Find("Props/ForestEdge");
                var treeCount = edge.childCount;
                var walls = instance.transform.Find("MapBoundary").GetComponents<BoxCollider2D>();
                var wallIds = walls.Select(w => w.GetInstanceID()).ToArray();
                var method = Type.GetType("SoulShift.Core.EditorTools.ForestClearingLayout, Assembly-CSharp-Editor", true).GetMethod("Apply");
                method.Invoke(null, new[] { instance, settings });
                Vector3[] Positions() => instance.transform.Find("Props/Interior").Cast<Transform>().Select(g => g.localPosition).ToArray();
                var first = Positions();
                method.Invoke(null, new[] { instance, settings });
                Assert.That(Positions(), Is.EqualTo(first));
                for (var i = 0; i < first.Length; i++) for (var j = i + 1; j < first.Length; j++)
                    Assert.That(Vector2.Distance(first[i], first[j]), Is.GreaterThanOrEqualTo(SettingsFloat("clearingGroupSpacing")));
                Assert.That(ground.GetTilesBlock(ground.cellBounds), Is.EqualTo(groundTiles));
                Assert.That(edge.childCount, Is.EqualTo(treeCount));
                Assert.That(walls.Select(w => w.GetInstanceID()).ToArray(), Is.EqualTo(wallIds));
                var data = new SerializedObject(settings); data.FindProperty("seed").intValue++; data.ApplyModifiedPropertiesWithoutUndo();
                method.Invoke(null, new[] { instance, settings });
                Assert.That(Positions(), Is.Not.EqualTo(first));
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); UnityEngine.Object.DestroyImmediate(settings); }
        }

        [Test]
        public void ApplyFailure_LeavesExistingInteriorModulesAndDepthUntouched()
        {
            var instance = UnityEngine.Object.Instantiate(Map);
            var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadMainAssetAtPath(SettingsPath));
            try
            {
                var interior = instance.transform.Find("Props/Interior");
                var names = interior.Cast<Transform>().Select(g => g.name + g.localPosition).ToArray();
                var modules = instance.transform.Find("Modules").childCount;
                var depth = instance.GetComponentsInChildren<Tilemap>().Single(t => t.name == "Depth Details").GetUsedTilesCount();
                var data = new SerializedObject(settings); data.FindProperty("clearingGroupSpacing").floatValue = 100f; data.ApplyModifiedPropertiesWithoutUndo();
                var method = Type.GetType("SoulShift.Core.EditorTools.ForestClearingLayout, Assembly-CSharp-Editor", true).GetMethod("Apply");
                Assert.Throws<System.Reflection.TargetInvocationException>(() => method.Invoke(null, new[] { instance, settings }));
                Assert.That(interior.Cast<Transform>().Select(g => g.name + g.localPosition).ToArray(), Is.EqualTo(names),
                    "A failed placement must not erase the existing groups.");
                Assert.That(instance.transform.Find("Modules").childCount, Is.EqualTo(modules));
                Assert.That(instance.GetComponentsInChildren<Tilemap>().Single(t => t.name == "Depth Details").GetUsedTilesCount(), Is.EqualTo(depth));
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}
#endif
