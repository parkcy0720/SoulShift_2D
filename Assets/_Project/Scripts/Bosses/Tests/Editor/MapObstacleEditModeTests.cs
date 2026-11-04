using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 맵 장애물(돌·나무 등 Obstacle 레이어 소품)을 통과 가능하게 바꾼 상태(#259)를 고정한다.
    /// 씬·프리팹 전체를 순회해 Obstacle 레이어에 충돌체가 하나도 없고, 맵 가장자리(MapBoundary)는 그대로 막는지 본다.
    /// 맵 생성 도구의 입력(ForestMapSettings)도 같은 상태인지 확인해, 맵을 다시 생성해도 충돌체가 되살아나지 않게 한다.
    /// </summary>
    public sealed class MapObstacleEditModeTests
    {
        private static readonly string[] Scenes =
        {
            "Assets/Scenes/Main.unity",
            "Assets/Scenes/Test/ForestMapTest.unity",
        };

        private static int Obstacle => LayerMask.NameToLayer("Obstacle");
        private static int Boundary => LayerMask.NameToLayer("MapBoundary");

        [Test]
        public void Layers_Exist()
        {
            Assert.That(Obstacle, Is.GreaterThanOrEqualTo(0));
            Assert.That(Boundary, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void MapPrefabs_HaveNoCollidersOnObstacleLayer_AndKeepSpritesAndBoundary()
        {
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Map" });
            Assert.That(guids.Length, Is.GreaterThanOrEqualTo(12), "ForestMap + 소품 11종");
            var boundaryColliders = 0;
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var collider in prefab.GetComponentsInChildren<Collider2D>(true))
                {
                    Assert.That(collider.gameObject.layer, Is.Not.EqualTo(Obstacle), $"{path}: {collider.name}의 {collider.GetType().Name}이 Obstacle 레이어에 남아 있다");
                    if (collider.gameObject.layer == Boundary) boundaryColliders++;
                }

                if (path.Contains("/Props/"))
                {
                    Assert.That(prefab.GetComponentsInChildren<Collider2D>(true), Is.Empty, path + " 소품은 충돌체가 없다(장식)");
                    Assert.That(prefab.GetComponent<SpriteRenderer>(), Is.Not.Null, path + " 스프라이트는 유지");
                }
            }

            Assert.That(boundaryColliders, Is.EqualTo(4), "맵 가장자리 벽 4면은 그대로");
        }

        [TestCaseSource(nameof(Scenes))]
        public void Scene_HasNoObstacleColliders_AndStillHasFourSolidBoundaryWalls(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var colliders = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Collider2D>(true)).ToArray();
                var obstacle = colliders.Where(c => c.gameObject.layer == Obstacle).ToArray();
                Assert.That(obstacle, Is.Empty, $"{scenePath}: Obstacle 레이어 충돌체 {obstacle.Length}개가 남아 있다");

                var walls = colliders.Where(c => c.gameObject.layer == Boundary).ToArray();
                Assert.That(walls.Length, Is.EqualTo(4), scenePath + " MapBoundary 벽 4면");
                Assert.That(walls.All(w => w.enabled && !w.isTrigger), Is.True, "벽은 켜져 있고 트리거가 아니라 실제로 막는다");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void Main_StillPlacesTheDecorativeProps()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Additive);
            try
            {
                var renderers = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<SpriteRenderer>(true)).ToArray();
                Assert.That(renderers.Count(r => r.name == "forest_tree"), Is.GreaterThan(150), "나무(194그루)는 장식으로 그대로 있다");
                Assert.That(renderers.Count(r => r.name == "mossy_rock"), Is.GreaterThanOrEqualTo(20), "돌 20개도 그대로");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ForestMapSettings_GeneratorInput_ProducesNoObstacleColliders()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset");
            var data = new SerializedObject(settings);
            var props = data.FindProperty("props");
            Assert.That(props.arraySize, Is.GreaterThan(0));
            for (var i = 0; i < props.arraySize; i++)
            {
                var prop = props.GetArrayElementAtIndex(i);
                Assert.That(prop.FindPropertyRelative("colliders").arraySize, Is.EqualTo(0), prop.FindPropertyRelative("id").stringValue + "의 충돌 모양이 비어 있어야 한다");
            }

            var modules = data.FindProperty("modules");
            for (var i = 0; i < modules.arraySize; i++)
            {
                Assert.That(modules.GetArrayElementAtIndex(i).FindPropertyRelative("blocking").boolValue, Is.False, "연못·단차·낮은 벽 모듈도 막지 않는다");
            }
        }
    }
}
