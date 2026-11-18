using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 맵 장애물 규칙(#524, #259를 대체)을 고정한다.
    /// 막는 것: 숲 나무·쓰러진 통나무·이끼 기둥(Obstacle 레이어 발밑 충돌)과 연못(우물) 모듈.
    /// 나머지 소품은 충돌이 없고, 캐릭터(정렬 0)보다 아래(그림자 -80보다는 위)에 그려 플레이어가 위로 지나간다.
    /// 맵 가장자리(MapBoundary) 4면은 그대로 막고, 맵 생성 도구의 입력(ForestMapSettings)도 같은 규칙이라 다시 만들어도 같다.
    /// </summary>
    public sealed class MapObstacleEditModeTests
    {
        private const string PropFolder = "Assets/_Project/Prefabs/Map/Props/";
        private const int ShadowOrder = -80;
        private const int CharacterOrder = 0;

        /// <summary>막는 소품(2026-11-17 결정). 나머지 소품은 모두 지나간다.</summary>
        public static readonly string[] BlockingProps = { "forest_tree", "fallen_log", "mossy_pillar" };

        public static readonly string[] PassableProps =
        {
            "tree_stump", "mossy_rock", "forest_shrub", "flower_grass", "orange_mushrooms",
            "ruined_arch_torch", "lantern_post", "wooden_fence", "stone_steps",
        };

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

        [TestCaseSource(nameof(BlockingProps))]
        public void BlockingProp_HasSolidObstacleCollider_AndSortsWithCharacters(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropFolder + id + ".prefab");
            Assert.That(prefab, Is.Not.Null, id);
            Assert.That(prefab.layer, Is.EqualTo(Obstacle), id + "는 Obstacle 레이어");
            var boxes = prefab.GetComponents<BoxCollider2D>();
            Assert.That(boxes, Is.Not.Empty, id + "는 발밑 충돌이 있다");
            Assert.That(boxes.All(b => b.enabled && !b.isTrigger), Is.True, "켜져 있고 트리거가 아니라 실제로 막는다");
            Assert.That(prefab.GetComponent<SpriteRenderer>().sortingOrder, Is.EqualTo(CharacterOrder),
                "막는 소품은 캐릭터와 같은 순서(발밑 높이로 앞뒤를 정해 수관 뒤로 지나가면 가려진다)");
        }

        [TestCaseSource(nameof(PassableProps))]
        public void PassableProp_HasNoCollider_AndDrawsUnderCharacters(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropFolder + id + ".prefab");
            Assert.That(prefab, Is.Not.Null, id);
            Assert.That(prefab.GetComponentsInChildren<Collider2D>(true), Is.Empty, id + "는 지나간다(충돌 없음)");
            Assert.That(prefab.layer, Is.Not.EqualTo(Obstacle));
            var order = prefab.GetComponent<SpriteRenderer>().sortingOrder;
            Assert.That(order, Is.LessThan(CharacterOrder), id + "는 플레이어·적보다 아래에 그린다");
            Assert.That(order, Is.GreaterThan(ShadowOrder + 1), id + "는 자기 그림자보다 위에 그린다");
        }

        [Test]
        public void EveryPropPrefab_IsClassified()
        {
            var ids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Map/Props" })
                .Select(guid => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(ids, Is.EquivalentTo(BlockingProps.Concat(PassableProps)), "새 소품이 생기면 막는지·지나가는지 정해서 목록에 넣는다");
        }

        [Test]
        public void ForestMap_BlocksOnlyThePond_AndKeepsFourBoundaryWalls()
        {
            var map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/ForestMap.prefab");
            var modules = map.transform.Find("Modules");
            Assert.That(modules, Is.Not.Null);
            Assert.That(modules.gameObject.layer, Is.EqualTo(Obstacle));
            var moduleBoxes = modules.GetComponents<BoxCollider2D>();
            Assert.That(moduleBoxes.Length, Is.EqualTo(1), "모듈 중 연못(우물)만 막는다(흙 단차·낮은 벽은 지나감)");
            Assert.That(moduleBoxes[0].size.x, Is.EqualTo(4.5f).Within(0.01f), "연못 5칸 - 반 칸 여백");
            Assert.That(moduleBoxes[0].size.y, Is.EqualTo(3.5f).Within(0.01f), "연못 4칸 - 반 칸 여백");
            var walls = map.GetComponentsInChildren<Collider2D>(true).Count(c => c.gameObject.layer == Boundary);
            Assert.That(walls, Is.EqualTo(4), "맵 가장자리 벽 4면은 그대로");
        }

        [TestCaseSource(nameof(Scenes))]
        public void Scene_ObstacleCollidersBelongOnlyToBlockingPropsAndPond(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var colliders = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Collider2D>(true)).ToArray();
                var obstacle = colliders.Where(c => c.gameObject.layer == Obstacle).ToArray();
                Assert.That(obstacle, Is.Not.Empty, scenePath + ": 나무·기둥·연못이 막는다");
                var strangers = obstacle.Where(c => !BlockingProps.Contains(c.name) && c.name != "Modules").Select(c => c.name).Distinct().ToArray();
                Assert.That(strangers, Is.Empty, scenePath + ": 막는 목록 밖의 Obstacle 충돌체");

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
        public void Main_StillPlacesTheProps()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Additive);
            try
            {
                var renderers = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<SpriteRenderer>(true)).ToArray();
                Assert.That(renderers.Count(r => r.name == "forest_tree"), Is.GreaterThan(150), "나무(194그루)는 그대로 있다");
                Assert.That(renderers.Count(r => r.name == "mossy_rock"), Is.GreaterThanOrEqualTo(20), "돌 20개도 그대로");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ForestMapSettings_GeneratorInput_MatchesTheRule()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset");
            var data = new SerializedObject(settings);
            var props = data.FindProperty("props");
            Assert.That(props.arraySize, Is.GreaterThan(0));
            for (var i = 0; i < props.arraySize; i++)
            {
                var prop = props.GetArrayElementAtIndex(i);
                var id = prop.FindPropertyRelative("id").stringValue;
                var shapes = prop.FindPropertyRelative("colliders").arraySize;
                if (BlockingProps.Contains(id)) Assert.That(shapes, Is.GreaterThan(0), id + "는 충돌 모양이 있어야 한다");
                else Assert.That(shapes, Is.EqualTo(0), id + "는 충돌 모양이 비어 있어야 한다");
            }

            var modules = data.FindProperty("modules");
            for (var i = 0; i < modules.arraySize; i++)
            {
                var module = modules.GetArrayElementAtIndex(i);
                var isPond = module.FindPropertyRelative("prefix").stringValue == "depth_pond";
                Assert.That(module.FindPropertyRelative("blocking").boolValue, Is.EqualTo(isPond), "연못만 막고 흙 단차·낮은 벽은 지나간다");
            }
        }
    }
}
