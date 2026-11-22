#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoulShift.WardenLava;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace SoulShift.HunterMapAssets.Editor
{
    /// <summary>Builds art packages only. Never opens/saves Main or registers gameplay.</summary>
    public static class HunterMapAssetBuilder
    {
        private const string Art = "Assets/_Project/Art/Map/";
        private const string Docs = "Docs/HunterMapAssets/";
        private static string Root(string kind) => Art + "Hunter_Final_" + kind + "_v1";
        private static string CatalogPath(string kind) => Root(kind) + "/Hunter" + kind + "Art.asset";

        [MenuItem("Tools/SoulShift/Map/Hunter/Build Approved Lava and Platform Art")]
        public static void BuildAndValidate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before importing Hunter art.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Build("Lava"); Build("Platform");
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode)
            {
                BuildArtPreview("Lava"); BuildArtPreview("Platform");
                AssetDatabase.SaveAssets();
            }
            Validate();
        }

        private static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing PNG: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.isReadable = path.Contains("/Materials/");
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            var key = Path.GetFileNameWithoutExtension(path);
            var center = !path.Contains("/Sprites/") || key.EndsWith("_leaves") || key.EndsWith("_paving_arc") ||
                key.EndsWith("_moss") || key.Contains("_plate_") || key.EndsWith("_track_three") ||
                key.EndsWith("_coal") || key.EndsWith("_chain") || key.Contains("_slate_");
            settings.spritePivot = new Vector2(.5f, key.Contains("_wisp_") ? 2f / 64f : center ? .5f : 0f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void Build(string kind)
        {
            var root = Root(kind);
            foreach (var path in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories)) Import(path.Replace('\\', '/'));
            var catalog = AssetDatabase.LoadAssetAtPath<HunterMapArt>(CatalogPath(kind));
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<HunterMapArt>(); AssetDatabase.CreateAsset(catalog, CatalogPath(kind)); }
            catalog.mapKind = kind;
            catalog.ground = LoadSprites(root + "/Ground");
            catalog.groundTiles = Tiles(catalog.ground, root + "/Tiles/Ground");
            var materialPath = root + "/Materials/Hunter" + kind + "Sprite.mat";
            Directory.CreateDirectory(Path.GetDirectoryName(materialPath)); AssetDatabase.Refresh();
            catalog.spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (catalog.spriteMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) throw new InvalidOperationException("URP Sprite-Unlit shader is required.");
                catalog.spriteMaterial = new Material(shader);
                AssetDatabase.CreateAsset(catalog.spriteMaterial, materialPath);
            }
            catalog.props = LoadSprites(root + "/Sprites").Select(sprite => new HunterMapArt.NamedSprite
            {
                key = sprite.name.Substring(("Hunter" + kind + "_").Length), sprite = sprite,
                prefab = PropPrefab(root, sprite, catalog.spriteMaterial)
            }).ToArray();
            if (kind == "Lava")
            {
                catalog.moltenMaterial = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Materials/HunterLava_Molten_128.png");
                catalog.bankMaterial = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Materials/HunterLava_Bank_128.png");
                catalog.molten = LoadSprites(root + "/Molten");
                catalog.moltenTiles = Tiles(catalog.molten, root + "/Tiles/Molten");
                BakeShoreTiles(catalog, root);
            }
            else
            {
                catalog.haloFrames = LoadSprites(root + "/FX").Where(s => s.name.Contains("_halo_")).ToArray();
                catalog.wispFrames = LoadSprites(root + "/FX").Where(s => s.name.Contains("_wisp_")).ToArray();
                catalog.haloLoop = Clip(catalog.haloFrames, root + "/Animations/HunterPlatform_HaloLoop.anim");
                catalog.wispLoop = Clip(catalog.wispFrames, root + "/Animations/HunterPlatform_WispLoop.anim");
                EffectPrefab(catalog, "HaloLoop", catalog.haloFrames[0], catalog.haloLoop, false);
                EffectPrefab(catalog, "WispLoop", catalog.wispFrames[0], catalog.wispLoop, false);
                EffectPrefab(catalog, "SensorAnimated", catalog.Find("plate_dormant"), null, true);
            }
            EditorUtility.SetDirty(catalog);
        }

        private static Sprite[] LoadSprites(string folder) => Directory.GetFiles(folder, "*.png")
            .OrderBy(p => p, StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\', '/'))).ToArray();

        private static Tile[] Tiles(Sprite[] sprites, string folder)
        {
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            return sprites.Select(sprite =>
            {
                var path = folder + "/" + sprite.name + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, path); }
                tile.sprite = sprite; tile.colliderType = Tile.ColliderType.None; tile.flags = TileFlags.None;
                EditorUtility.SetDirty(tile); return tile;
            }).ToArray();
        }

        private static GameObject PropPrefab(string root, Sprite sprite, Material material)
        {
            var go = new GameObject(sprite.name);
            try
            {
                var view = go.AddComponent<SpriteRenderer>(); view.sprite = sprite; view.sharedMaterial = material;
                view.spriteSortPoint = SpriteSortPoint.Pivot;
                var folder = root + "/Prefabs"; Directory.CreateDirectory(folder); AssetDatabase.Refresh();
                return PrefabUtility.SaveAsPrefabAsset(go, folder + "/" + sprite.name + ".prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static AnimationClip Clip(Sprite[] frames, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)); AssetDatabase.Refresh();
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.legacy = true; clip.frameRate = 8; clip.wrapMode = WrapMode.Loop;
            var keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (var i = 0; i < keys.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / 8f, value = frames[i % frames.Length] };
            AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
            EditorUtility.SetDirty(clip); return clip;
        }

        private static void EffectPrefab(HunterMapArt catalog, string name, Sprite sprite, AnimationClip clip, bool combined)
        {
            var go = new GameObject("HunterPlatform_" + name);
            void Layer(GameObject node, Sprite s, AnimationClip c, int order)
            {
                var view = node.AddComponent<SpriteRenderer>(); view.sprite = s; view.sharedMaterial = catalog.spriteMaterial;
                view.sortingOrder = order;
                if (node.name == "Wisp" || name == "WispLoop") view.color = new Color(1, 1, 1, .28f);
                if (c == null) return;
                var animation = node.AddComponent<Animation>(); animation.AddClip(c, c.name); animation.clip = c;
                animation.wrapMode = WrapMode.Loop; animation.playAutomatically = true;
            }
            try
            {
                Layer(go, sprite, clip, 2);
                if (combined)
                {
                    var halo = new GameObject("Halo"); halo.transform.SetParent(go.transform, false);
                    Layer(halo, catalog.haloFrames[0], catalog.haloLoop, 1);
                    var wisp = new GameObject("Wisp"); wisp.transform.SetParent(go.transform, false);
                    Layer(wisp, catalog.wispFrames[0], catalog.wispLoop, 3);
                }
                PrefabUtility.SaveAsPrefabAsset(go, Root("Platform") + "/Prefabs/" + go.name + ".prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static void BakeShoreTiles(HunterMapArt catalog, string root)
        {
            var folder = root + "/Shore47"; Directory.CreateDirectory(folder);
            var molten = catalog.moltenMaterial.GetPixels32(); var bank = catalog.bankMaterial.GetPixels32();
            for (var mask = 0; mask < 256; mask++)
            {
                if (LavaTileGeometry.NormalizeMask(mask) != mask) continue;
                var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var pixels = new Color32[1024];
                for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++)
                {
                    var d = LavaTileGeometry.ShoreDistance(mask, x, 31 - y);
                    if (d <= 0) continue;
                    var color = d >= 2 ? molten[y * 128 + x] : bank[y * 128 + x];
                    if (d < 2) color.a = (byte)(255 * Mathf.Clamp01((float)d / 2));
                    pixels[y * 32 + x] = color;
                }
                texture.SetPixels32(pixels); texture.Apply();
                var path = folder + "/HunterLava_Shore_" + mask.ToString("X2") + ".png";
                File.WriteAllBytes(path, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var path in Directory.GetFiles(folder, "*.png")) Import(path.Replace('\\', '/'));
            catalog.shoreByMask = new Sprite[256];
            for (var mask = 0; mask < 256; mask++) if (LavaTileGeometry.NormalizeMask(mask) == mask)
                catalog.shoreByMask[mask] = AssetDatabase.LoadAssetAtPath<Sprite>(folder + "/HunterLava_Shore_" + mask.ToString("X2") + ".png");
            Tiles(catalog.shoreByMask.Where(s => s != null).ToArray(), root + "/Tiles/Shore47");
        }

        private static void BuildArtPreview(string kind)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<HunterMapArt>(CatalogPath(kind));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Hunter" + kind + "ArtPreview_NoGameplay", typeof(Grid));
            var ground = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer)); ground.transform.SetParent(root.transform, false);
            var map = ground.GetComponent<Tilemap>(); var renderer = ground.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = catalog.spriteMaterial; renderer.sortingOrder = -100;
            // Paint after all asset imports below: Refresh can reload native Tile instances.
            GameObject Place(string key, float x, float y, int order = 0)
            {
                var entry = catalog.props.Single(p => p.key == key);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab, scene);
                go.transform.SetParent(root.transform, true); go.transform.position = new Vector3(x, y, 0);
                go.GetComponent<SpriteRenderer>().sortingOrder = order;
                return go;
            }
            if (kind == "Lava")
            {
                var layout = LavaRiftLayout.Generate(40, 28, 548, null);
                var baked = HunterLavaArtRasterizer.Bake(layout, catalog.moltenMaterial, catalog.bankMaterial);
                var folder = Root(kind) + "/Samples"; Directory.CreateDirectory(folder);
                var path = folder + "/HunterLava_RiftSample_548.png";
                File.WriteAllBytes(path, baked.EncodeToPNG()); Object.DestroyImmediate(baked);
                AssetDatabase.Refresh(); Import(path);
                var surface = new GameObject("LavaArtSample_NoDamage").AddComponent<SpriteRenderer>();
                surface.transform.SetParent(root.transform, false); surface.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                surface.sharedMaterial = catalog.spriteMaterial; surface.sortingOrder = -90;
                Place("furnace", 17, 10); Place("cage", 16, -11);
                foreach (var x in new[] { -19f, 19f }) foreach (var y in new[] { -13.5f, 11.5f }) Place("scythe_pillar", x, y);
                for (var x = -18f; x <= 18; x += 1.5f) { Place("boundary_rock_a", x, -13.5f); Place("boundary_rock_b", x, 13f); }
                for (var y = -12f; y < 13; y += 1.5f) { Place("boundary_rock_b", -19.5f, y); Place("boundary_rock_a", 19.5f, y); }
                Place("chain", -16, 10); Place("charred_log", -16, -10); Place("slate_a", -5, 2, -80); Place("slate_b", 6, -3, -80);
            }
            else
            {
                Place("tree_a", -17.5f, 8); Place("tree_b", 17.5f, 8);
                Place("tree_b", -17.5f, -12.5f); Place("tree_a", 17.5f, -12.5f);
                Place("crescent_arch", -17.5f, .5f); Place("eye_shrine", 17.5f, 1);
                Place("paving_arc", -3.9f, 1.4f, -80); Place("paving_arc", 3.3f, -1.2f, -80);
                Place("fern", -16, 1); Place("moss", 16, -1);
                var random = new System.Random(549); var plates = new List<Vector2>();
                var sensor = AssetDatabase.LoadAssetAtPath<GameObject>(Root(kind) + "/Prefabs/HunterPlatform_SensorAnimated.prefab");
                for (var attempt = 0; plates.Count < 28 && attempt < 10000; attempt++)
                {
                    var point = new Vector2(-14 + (float)random.NextDouble() * 28, -11 + (float)random.NextDouble() * 22);
                    if (point.magnitude < 3 || plates.Any(p => Vector2.Distance(point, p) < 1.5f)) continue;
                    plates.Add(point); var go = (GameObject)PrefabUtility.InstantiatePrefab(sensor, scene);
                    go.transform.SetParent(root.transform, true); go.transform.position = point;
                }
            }
            // Existing boss sprite is a size reference only; no gameplay components.
            var actor = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Characters/Generated/BossLocomotion_v7/Sheets/hunter_idle_8dir.png").OfType<Sprite>().FirstOrDefault();
            if (actor != null)
            {
                var view = new GameObject("ExistingHunter_SizeReference").AddComponent<SpriteRenderer>(); view.transform.SetParent(root.transform, false);
                view.sprite = actor; view.sharedMaterial = catalog.spriteMaterial; view.transform.localScale = Vector3.one * .6f;
                view.transform.position = new Vector3(0, 1, 0); view.sortingOrder = 5;
            }
            var soul = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Characters/Generated/Walk8Direction_v1/soul_idle_8dir.png").OfType<Sprite>().FirstOrDefault();
            if (soul != null)
            {
                var view = new GameObject("ExistingSoul_SizeReference").AddComponent<SpriteRenderer>(); view.transform.SetParent(root.transform, false);
                view.sprite = soul; view.sharedMaterial = catalog.spriteMaterial;
                view.transform.position = new Vector3(-1, -2, 0); view.sortingOrder = 6;
            }
            var camera = new GameObject("ArtPreviewCamera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 15.75f;
            camera.transform.position = new Vector3(0, 0, -10); camera.backgroundColor = new Color(.12f, .13f, .15f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var cells = new TileBase[40 * 28];
            for (var y = 0; y < 28; y++) for (var x = 0; x < 40; x++)
                cells[y * 40 + x] = catalog.groundTiles[(15 - y % 16) * 16 + x % 16];
            map.SetTilesBlock(new BoundsInt(-20, -14, 0, 40, 28, 1), cells);
            map.RefreshAllTiles(); EditorUtility.SetDirty(map); EditorSceneManager.MarkSceneDirty(scene);
            if (map.GetUsedTilesCount() != 256) throw new InvalidOperationException("Preview must retain 256 distinct ground tiles: " + kind + " got " + map.GetUsedTilesCount());
            EditorSceneManager.SaveScene(scene, Root(kind) + "/Hunter_" + kind + "_ArtPreview.unity");
            Debug.Log("[HunterArt] Saved " + kind + " art preview with " + map.GetUsedTilesCount() + " ground tile references.");
        }

        // Separate batch entry point: no -quit argument. Let the editor/player loop update
        // Tilemap chunks after scene load before rendering; exit explicitly when done.
        public static void CaptureVerifiedPreviews()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("CaptureVerifiedPreviews is for the isolated batch validation project.");
            var kinds = new[] { "Lava", "Platform" }; var index = 0; var frames = 0; double ready = 0;
            Camera camera = null; EditorApplication.CallbackFunction update = null;
            update = () =>
            {
                try
                {
                    if (camera == null)
                    {
                        EditorSceneManager.OpenScene(Root(kinds[index]) + "/Hunter_" + kinds[index] + "_ArtPreview.unity");
                        camera = Object.FindFirstObjectByType<Camera>(); frames = 0; ready = EditorApplication.timeSinceStartup + 1;
                    }
                    EditorApplication.QueuePlayerLoopUpdate();
                    if (++frames < 8 || EditorApplication.timeSinceStartup < ready) return;
                    var map = Object.FindFirstObjectByType<Tilemap>();
                    if (map == null || map.GetUsedTilesCount() != 256) throw new InvalidOperationException("Saved preview lost ground tiles.");
                    Directory.CreateDirectory(Docs + "Previews");
                    Capture(camera, Docs + "Previews/Hunter_" + kinds[index] + "_UnityOverview.png", 1792, 1008, 15.75f);
                    Capture(camera, Docs + "Previews/Hunter_" + kinds[index] + "_Unity640.png", 640, 360, 5.625f);
                    if (++index < kinds.Length) { camera = null; return; }
                    EditorApplication.update -= update; Validate(); EditorApplication.Exit(0);
                }
                catch (Exception error) { EditorApplication.update -= update; Debug.LogException(error); EditorApplication.Exit(1); }
            };
            EditorApplication.update += update;
        }

        private static void Capture(Camera camera, string path, int width, int height, float size)
        {
            camera.orthographicSize = size; camera.aspect = (float)width / height;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false); var previous = RenderTexture.active;
            try
            {
                target.Create(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture); }
        }

        [MenuItem("Tools/SoulShift/Map/Hunter/Validate Art Packages")]
        public static void Validate()
        {
            var records = new List<string>();
            foreach (var kind in new[] { "Lava", "Platform" })
            {
                var catalog = AssetDatabase.LoadAssetAtPath<HunterMapArt>(CatalogPath(kind));
                if (catalog == null || catalog.ground.Length != 256 || catalog.groundTiles.Length != 256 || catalog.props.Length != 16)
                    throw new InvalidOperationException("Incomplete Hunter " + kind + " catalog.");
                var paths = Directory.GetFiles(Root(kind), "*.png", SearchOption.AllDirectories);
                foreach (var raw in paths)
                {
                    var path = raw.Replace('\\', '/'); var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    if (sprite == null || sprite.pixelsPerUnit != 32 || importer.filterMode != FilterMode.Point || importer.mipmapEnabled ||
                        importer.textureCompression != TextureImporterCompression.Uncompressed || importer.npotScale != TextureImporterNPOTScale.None)
                        throw new InvalidOperationException("Import settings mismatch: " + path);
                    if ((path.Contains("/Ground/") || path.Contains("/Molten/") || path.Contains("/Shore47/")) && sprite.rect.size != new Vector2(32, 32))
                        throw new InvalidOperationException("Non-32px tile: " + path);
                }
                foreach (var prop in catalog.props)
                    if (prop.sprite == null || prop.prefab == null || prop.prefab.GetComponentsInChildren<Collider2D>().Length != 0)
                        throw new InvalidOperationException("Invalid art-only prop: " + prop.key);
                foreach (var tile in catalog.groundTiles.Concat(catalog.moltenTiles))
                    if (tile == null || tile.sprite == null || tile.colliderType != Tile.ColliderType.None)
                        throw new InvalidOperationException("Invalid paint tile.");
                if (kind == "Lava")
                {
                    if (catalog.molten.Length != 64 || catalog.shoreByMask.Count(s => s != null) != 47 ||
                        !catalog.moltenMaterial.isReadable || !catalog.bankMaterial.isReadable)
                        throw new InvalidOperationException("Lava materials/shore tiles missing.");
                }
                else if (catalog.haloFrames.Length != 4 || catalog.wispFrames.Length != 4 || catalog.haloLoop == null || catalog.wispLoop == null)
                    throw new InvalidOperationException("Sensor animation frames missing.");
                if (kind == "Platform")
                {
                    var sensor = AssetDatabase.LoadAssetAtPath<GameObject>(Root(kind) + "/Prefabs/HunterPlatform_SensorAnimated.prefab");
                    var wisp = sensor.transform.Find("Wisp").GetComponent<SpriteRenderer>();
                    var halo = sensor.transform.Find("Halo").GetComponent<SpriteRenderer>();
                    var standalone = AssetDatabase.LoadAssetAtPath<GameObject>(Root(kind) + "/Prefabs/HunterPlatform_WispLoop.prefab");
                    if (!Mathf.Approximately(wisp.color.a, .28f) || !Mathf.Approximately(standalone.GetComponent<SpriteRenderer>().color.a, .28f) ||
                        halo.color.a != 1 || sensor.GetComponent<SpriteRenderer>().color.a != 1)
                        throw new InvalidOperationException("Only wisp opacity may be reduced, to 28%.");
                }
                var scenePath = Root(kind) + "/Hunter_" + kind + "_ArtPreview.unity";
                if (File.Exists(scenePath) && AssetDatabase.GetDependencies(scenePath).Count(p => p.StartsWith(Root(kind) + "/Tiles/Ground/", StringComparison.Ordinal)) != 256)
                    throw new InvalidOperationException("Preview scene must serialize all 256 ground Tile references.");
                records.Add("{\"kind\":\"" + kind + "\",\"pngCount\":" + paths.Length + ",\"groundTiles\":256,\"props\":16}");
            }
            Directory.CreateDirectory(Docs + "Reports");
            File.WriteAllText(Docs + "Reports/unity-validation.json", "{\"result\":\"PASS\",\"unity\":\"" + Application.unityVersion + "\",\"ppu\":32,\"maps\":[" + string.Join(",", records) + "]}");
            Debug.Log("[HunterArt] PASS: both art catalogs, 32PPU PNGs, tiles, prop prefabs and FX clips validated. Gameplay not registered.");
        }
    }
}
#endif
