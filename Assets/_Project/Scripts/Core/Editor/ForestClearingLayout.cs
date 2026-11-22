using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.Core.EditorTools
{
    /// <summary>Approved #586 layout. Changes placements, never the shared prop prefab collision rules.</summary>
#if SOULSHIFT_QA
    [InitializeOnLoad]
#endif
    public static class ForestClearingLayout
    {
        private const string MapPath = "Assets/_Project/Prefabs/Map/ForestMap.prefab";
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset";
        private const string PropPath = "Assets/_Project/Prefabs/Map/Props/";
        private static double nextPoll;

#if SOULSHIFT_QA
        // QA 전용(Scripting Define SOULSHIFT_QA). 일반 개발자 에디터에서는 파일 폴링으로 프리팹이 바뀌지 않는다.
        static ForestClearingLayout() => EditorApplication.update += Poll;

        // A local, single-purpose request lets QA rebuild the already-open project's prefab without recreating Main.
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 2;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../reports/ForestOpenClearing"));
            var request = Path.Combine(folder, "apply-request.txt");
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) return;
            File.Delete(request);
            try { ApplyToExistingPrefab(); File.WriteAllText(Path.Combine(folder, "apply-result.txt"), "PASS"); }
            catch (Exception e) { File.WriteAllText(Path.Combine(folder, "apply-result.txt"), e.ToString()); Debug.LogException(e); }
        }
#endif

        [MenuItem("Tools/SoulShift/Map/Apply Open Forest Clearing (existing map)", priority = 22)]
        public static void ApplyToExistingPrefab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before changing the forest prefab.");
            var settings = AssetDatabase.LoadAssetAtPath<ForestMapSettings>(SettingsPath);
            if (settings == null || !settings.openClearing) throw new InvalidOperationException("Open clearing settings are missing or disabled.");
            // EditPrefabContentsScope는 예외가 나도 저장하므로 쓰지 않는다. 성공했을 때만 저장하고, 실패하면 저장 없이 내려 기존 프리팹을 지킨다.
            var root = PrefabUtility.LoadPrefabContents(MapPath);
            try
            {
                Apply(root, settings);
                PrefabUtility.SaveAsPrefabAsset(root, MapPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ForestClearing] Applied tree-only border and 30 low passable groups. Main and UI were not rebuilt.");
        }

        public static void Apply(GameObject root, ForestMapSettings settings)
        {
            var interior = root.transform.Find("Props/Interior");
            var bounds = root.GetComponent<MapBounds>();
            var modules = root.transform.Find("Modules");
            var depth = root.transform.Find("Grid/Depth Details")?.GetComponent<Tilemap>();
            if (interior == null || bounds == null || modules == null || depth == null)
                throw new InvalidOperationException("ForestMap must contain Interior, MapBounds, Modules and Depth Details.");

            // 지우기 전에 의존성과 배치 적합성(간격·개수)을 임시 오브젝트에서 먼저 검증한다. 같은 시드라 결과는 실제 배치와 같고,
            // 실패하면 기존 Interior·Modules·Depth Details는 그대로 남는다.
            LoadProps();
            var playable = bounds.ExplorationPlayableArea;
            playable.position -= (Vector2)root.transform.position;
            var dryRun = new GameObject("ClearingDryRun").transform;
            try { Populate(dryRun, playable, settings); }
            finally { UnityEngine.Object.DestroyImmediate(dryRun.gameObject); }

            ClearChildren(interior);
            ClearChildren(modules);
            foreach (var collider in modules.GetComponents<Collider2D>()) UnityEngine.Object.DestroyImmediate(collider);
            depth.ClearAllTiles();
            Populate(interior, playable, settings);
        }

        private static void ClearChildren(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }

        private static Dictionary<string, GameObject> LoadProps()
        {
            var props = new Dictionary<string, GameObject>();
            foreach (var id in new[] { "tree_stump", "mossy_rock", "orange_mushrooms", "flower_grass", "stone_steps" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropPath + id + ".prefab");
                if (prefab == null || prefab.GetComponent<SpriteRenderer>()?.sprite == null || prefab.GetComponentsInChildren<Collider2D>(true).Length != 0)
                    throw new InvalidOperationException("Clearing decoration must be a readable, passable existing prop: " + id);
                props.Add(id, prefab);
            }
            return props;
        }

        public static void Populate(Transform interior, Rect playable, ForestMapSettings settings)
        {
            var props = LoadProps();
            var rng = new System.Random(settings.seed ^ 586);
            var centers = new List<Vector2>();
            var count = Mathf.Clamp(settings.clearingGroupCount, 24, 36);
            var inset = 3f;
            for (var attempt = 0; centers.Count < count && attempt < 30000; attempt++)
            {
                var point = new Vector2(Mathf.Lerp(playable.xMin + inset, playable.xMax - inset, (float)rng.NextDouble()),
                    Mathf.Lerp(playable.yMin + inset, playable.yMax - inset, (float)rng.NextDouble()));
                point = Snap(point);
                if (Vector2.Distance(point, playable.center) < settings.spawnClearRadius + .9f) continue;
                if (centers.Exists(p => Vector2.Distance(p, point) < settings.clearingGroupSpacing)) continue;
                var group = new GameObject("ClearingGroup_" + centers.Count.ToString("00")).transform;
                group.SetParent(interior, false); group.localPosition = point;
                var kind = centers.Count % 4;
                if (kind == 0)
                {
                    Spawn("tree_stump", Vector2.zero, .375f, group, props, rng);
                    Spawn("orange_mushrooms", new Vector2(.48f, -.12f), .25f, group, props, rng);
                }
                else if (kind == 1)
                {
                    Spawn("mossy_rock", Vector2.zero, .5f, group, props, rng);
                    Spawn("flower_grass", new Vector2(-.45f, .08f), .25f, group, props, rng);
                    Spawn("flower_grass", new Vector2(.45f, .1f), .25f, group, props, rng);
                }
                else if (kind == 2)
                {
                    Spawn("stone_steps", Vector2.zero, .25f, group, props, rng);
                    Spawn("flower_grass", new Vector2(.45f, -.1f), .25f, group, props, rng);
                }
                else
                {
                    Spawn("orange_mushrooms", new Vector2(-.2f, 0), .3125f, group, props, rng);
                    Spawn("flower_grass", new Vector2(.25f, .1f), .3125f, group, props, rng);
                }
                centers.Add(point);
            }
            if (centers.Count != count) throw new InvalidOperationException("Clearing spacing does not fit requested count; reduce count or spacing.");
        }

        private static Vector2 Snap(Vector2 point) => new Vector2(Mathf.Round(point.x * 32) / 32, Mathf.Round(point.y * 32) / 32);

        private static void Spawn(string id, Vector2 offset, float scale, Transform parent, Dictionary<string, GameObject> props, System.Random rng)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(props[id], parent);
            instance.name = id; instance.transform.localPosition = Snap(offset); instance.transform.localScale = Vector3.one * scale;
            var renderer = instance.GetComponent<SpriteRenderer>();
            renderer.sortingOrder = ForestMapGenerator.PassablePropOrder; renderer.flipX = rng.NextDouble() < .5;
            // These props are ground decoration, not navigational beacons or glowing pickups.
            foreach (var light in instance.GetComponentsInChildren<UnityEngine.Rendering.Universal.Light2D>(true)) UnityEngine.Object.DestroyImmediate(light);
        }
    }
}
