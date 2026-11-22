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
        private static GameObject Map => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/ForestMap.prefab");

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
            Assert.That(interior.childCount, Is.InRange(24, 36), "Sparse groups replace random individual blockers.");
            var allowed = new[] { "tree_stump", "mossy_rock", "orange_mushrooms", "flower_grass", "stone_steps" };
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
                Assert.That(Vector2.Distance(group.localPosition, new Vector2(40, 28)), Is.GreaterThanOrEqualTo(7f));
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
                    Assert.That(Vector2.Distance(first[i], first[j]), Is.GreaterThanOrEqualTo(7f));
                Assert.That(ground.GetTilesBlock(ground.cellBounds), Is.EqualTo(groundTiles));
                Assert.That(edge.childCount, Is.EqualTo(treeCount));
                Assert.That(walls.Select(w => w.GetInstanceID()).ToArray(), Is.EqualTo(wallIds));
                var data = new SerializedObject(settings); data.FindProperty("seed").intValue++; data.ApplyModifiedPropertiesWithoutUndo();
                method.Invoke(null, new[] { instance, settings });
                Assert.That(Positions(), Is.Not.EqualTo(first));
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}
#endif
