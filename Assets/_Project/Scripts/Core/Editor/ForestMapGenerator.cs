using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > Map 메뉴로 숲 맵을 만든다.
    /// 1) Art/Map의 PNG를 32 PPU 픽셀 아트 규격으로 가져오고 타일로 자른다.
    /// 2) 바닥 타일과 소품 Prefab을 만든다.
    /// 3) ForestMap.prefab과 확인용 ForestMapTest Scene을 만든다.
    /// 다시 실행하면 같은 경로의 결과물을 덮어쓴다. 직접 수정한 내용은 Settings 에셋에 남겨야 유지된다.
    /// </summary>
    public static class ForestMapGenerator
    {
        private const string ArtRoot = "Assets/_Project/Art/Map";
        private const string PropArtRoot = ArtRoot + "/Props";
        private const string TileSetPath = ArtRoot + "/Tiles/ForestGroundTiles.asset";
        private const string PrefabRoot = "Assets/_Project/Prefabs/Map";
        private const string PropPrefabRoot = PrefabRoot + "/Props";
        private const string MapPrefabPath = PrefabRoot + "/ForestMap.prefab";
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset";
        private const string TestScenePath = "Assets/Scenes/Test/ForestMapTest.unity";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string TestMarkerPath = ArtRoot + "/Test_SoulMarker.png";

        private const int TilePixels = 32;
        private const int Period = 3; // 바닥 텍스처는 3x3 타일마다 반복된다.
        private const int Positions = Period * Period;
        private const int Combos = 16; // 4개 코너의 바닥 종류 조합

        private const string ObstacleLayer = "Obstacle";
        private const string BoundaryLayer = "MapBoundary";

        // 아래에서 위로 그려지는 순서. 흙이 가장 위에 온다.
        private static readonly string[] OverlayNames = { "DarkGrass", "FlowerGrass", "Dirt" };

        // ---------------------------------------------------------------- 메뉴

        [MenuItem("Tools/SoulShift/Map/Create Forest Map Scene", priority = 0)]
        public static void CreateForestMapScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var settings = LoadOrCreateSettings();
            try
            {
                // 새 Scene을 먼저 열어, Prefab을 만들 때 쓰는 임시 오브젝트가 기존 Scene에 남지 않게 한다.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                ShowProgress("이미지 가져오기", 0.1f);
                ImportArt(settings);

                ShowProgress("바닥 타일 만들기", 0.3f);
                var tiles = CreateGroundTiles();

                ShowProgress("소품 Prefab 만들기", 0.45f);
                var propPrefabs = CreatePropPrefabs(settings);

                ShowProgress("맵 배치", 0.6f);
                var map = BuildMap(settings, tiles, propPrefabs);
                EnsureFolder(PrefabRoot);
                PrefabUtility.SaveAsPrefabAssetAndConnect(map, MapPrefabPath, InteractionMode.AutomatedAction);

                ShowProgress("확인용 Scene 구성", 0.85f);
                var start = new Vector2(settings.width * 0.5f, settings.height * 0.5f);
                var player = CreateTestPlayer(start);
                CreateCamera(map.GetComponent<MapBounds>(), player.transform, start);

                EnsureFolder(Path.GetDirectoryName(TestScenePath));
                EditorSceneManager.SaveScene(scene, TestScenePath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"[ForestMap] 생성 완료: {MapPrefabPath}, {TestScenePath}. Play를 누르고 WASD로 이동해 확인한다.");
            WarnIfProjectSettingsMissing();
        }

        [MenuItem("Tools/SoulShift/Map/Select Map Settings", priority = 1)]
        public static void SelectSettings()
        {
            Selection.activeObject = LoadOrCreateSettings();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        /// <summary>
        /// 팀 공용 설정을 바꾸므로 생성과 분리했다. 실행 전 확인 창을 띄운다.
        /// - 레이어: Obstacle(소품 충돌), MapBoundary(맵 경계). 영혼 통과 처리 때 A 담당이 이 레이어를 쓴다.
        /// - Renderer2D 투명 정렬: Custom Axis (0,1,0). 아래쪽에 있는 오브젝트가 앞에 그려진다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Map/Apply Map Project Settings (Layers, Y-Sort)", priority = 20)]
        public static void ApplyProjectSettings()
        {
            const string message =
                "다음 팀 공용 설정을 바꿉니다.\n\n" +
                "1. 레이어 추가: Obstacle, MapBoundary\n" +
                "2. Renderer2D 투명 정렬: Custom Axis (0, 1, 0)\n\n" +
                "ProjectSettings/TagManager.asset과 Renderer2D.asset이 바뀌므로 PR에 적어 주세요.";
            if (!EditorUtility.DisplayDialog("맵 프로젝트 설정", message, "적용", "취소")) return;

            ApplyProjectSettingsWithoutPrompt();
        }

        /// <summary>
        /// 확인 창 없이 같은 설정을 적용한다. 배치모드(-executeMethod)는 창이 자동 취소되어 이 메서드를 쓴다.
        /// </summary>
        public static void ApplyProjectSettingsWithoutPrompt()
        {
            AddLayer(ObstacleLayer);
            AddLayer(BoundaryLayer);

            foreach (var guid in AssetDatabase.FindAssets("t:Renderer2DData"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path));
                var mode = so.FindProperty("m_TransparencySortMode");
                var axis = so.FindProperty("m_TransparencySortAxis");
                if (mode == null || axis == null)
                {
                    Debug.LogWarning($"[ForestMap] {path}에서 정렬 설정을 찾지 못했습니다. Inspector에서 직접 Custom Axis (0,1,0)으로 바꿔 주세요.");
                    continue;
                }

                mode.intValue = (int)TransparencySortMode.CustomAxis;
                axis.vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[ForestMap] {path}: Transparency Sort = Custom Axis (0,1,0)");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ForestMap] 프로젝트 설정 적용 완료. 맵을 다시 생성하면 소품에 레이어가 들어갑니다.");
        }

        // ---------------------------------------------------------------- 설정

        private static ForestMapSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ForestMapSettings>(SettingsPath);
            if (settings != null) return settings;

            EnsureFolder(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<ForestMapSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static void WarnIfProjectSettingsMissing()
        {
            if (LayerMask.NameToLayer(ObstacleLayer) < 0 || LayerMask.NameToLayer(BoundaryLayer) < 0)
            {
                Debug.LogWarning("[ForestMap] Obstacle/MapBoundary 레이어가 없어 Default 레이어로 만들었습니다. " +
                                 "Tools > SoulShift > Map > Apply Map Project Settings 실행 후 다시 생성하세요.");
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Renderer2DData"))
            {
                var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
                var mode = so.FindProperty("m_TransparencySortMode");
                if (mode != null && mode.intValue != (int)TransparencySortMode.CustomAxis)
                {
                    Debug.LogWarning("[ForestMap] Renderer2D 정렬이 Custom Axis가 아니라 나무·플레이어 앞뒤가 어긋날 수 있습니다. " +
                                     "Tools > SoulShift > Map > Apply Map Project Settings로 맞추세요.");
                }
            }
        }

        // ---------------------------------------------------------------- 이미지 가져오기

        private static void ImportArt(ForestMapSettings settings)
        {
            // 바닥: 96x96 텍스처를 32px 타일 9장으로 자른다. 이름의 숫자는 (x, y) 위치.
            SliceGrid($"{ArtRoot}/Ground_Grass.png", Period, Period, (col, row) => $"Ground_Grass_{col}_{row}");

            // 덮개 바닥: 열 = 코너 조합(0~15), 행 = 텍스처 위치(0~8)
            foreach (var name in OverlayNames)
            {
                var overlay = name;
                SliceGrid($"{ArtRoot}/Ground_{overlay}.png", Combos, Positions, (col, row) => OverlayTileName(overlay, col, row));
            }

            foreach (var prop in settings.props)
            {
                ImportSingleSprite($"{PropArtRoot}/{prop.id}.png", SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            }

            ImportSingleSprite(TestMarkerPath, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        }

        private static string OverlayTileName(string overlay, int combo, int position) => $"Ground_{overlay}_{combo:00}_{position}";

        /// <summary>NFR-03: 32 PPU, Point, 압축 없음, Mip Map 끔, Clamp, Full Rect.</summary>
        private static TextureImporter ApplyPixelArtSettings(string path, SpriteImportMode mode, SpriteAlignment alignment, Vector2 pivot)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                throw new FileNotFoundException($"[ForestMap] 이미지를 찾을 수 없습니다: {path}");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = TilePixels;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            textureSettings.spriteAlignment = (int)alignment;
            textureSettings.spritePivot = pivot;
            importer.SetTextureSettings(textureSettings);
            return importer;
        }

        private static void ImportSingleSprite(string path, SpriteAlignment alignment, Vector2 pivot)
        {
            var importer = ApplyPixelArtSettings(path, SpriteImportMode.Single, alignment, pivot);
            importer.SaveAndReimport();
        }

        /// <summary>
        /// 32px 격자로 자른다. 이미 있는 스프라이트는 ID를 유지해서, 다시 잘라도 타일 참조가 끊기지 않는다.
        /// </summary>
        private static void SliceGrid(string path, int columns, int rows, Func<int, int, string> nameOf)
        {
            var importer = ApplyPixelArtSettings(path, SpriteImportMode.Multiple, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            var existingIds = new Dictionary<string, GUID>();
            foreach (var rect in provider.GetSpriteRects())
            {
                existingIds[rect.name] = rect.spriteID;
            }

            var rects = new List<SpriteRect>();
            for (var row = 0; row < rows; row++)
            {
                for (var col = 0; col < columns; col++)
                {
                    var name = nameOf(col, row);
                    rects.Add(new SpriteRect
                    {
                        name = name,
                        rect = new Rect(col * TilePixels, row * TilePixels, TilePixels, TilePixels),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        spriteID = existingIds.TryGetValue(name, out var id) ? id : GUID.Generate(),
                    });
                }
            }

            provider.SetSpriteRects(rects.ToArray());
            var nameIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameIds?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- 바닥 타일

        private sealed class GroundTiles
        {
            public readonly TileBase[] Grass = new TileBase[Positions];

            // [덮개 종류][코너 조합 * 9 + 위치]. 조합 0(덮개 없음)은 비어 있다.
            public readonly TileBase[][] Overlays = new TileBase[OverlayNames.Length][];
        }

        /// <summary>
        /// 타일 수백 개가 파일 수백 개로 흩어지지 않도록 하나의 .asset 안에 하위 에셋으로 모은다.
        /// </summary>
        private static GroundTiles CreateGroundTiles()
        {
            EnsureFolder(Path.GetDirectoryName(TileSetPath));
            var existing = new Dictionary<string, Tile>();
            foreach (var tile in AssetDatabase.LoadAllAssetsAtPath(TileSetPath).OfType<Tile>())
            {
                existing[tile.name] = tile;
            }

            Tile mainAsset = AssetDatabase.LoadMainAssetAtPath(TileSetPath) as Tile;
            var result = new GroundTiles();

            Tile GetOrCreate(string name, Sprite sprite)
            {
                if (sprite == null) throw new InvalidOperationException($"[ForestMap] 스프라이트가 없습니다: {name}");

                if (!existing.TryGetValue(name, out var tile))
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.name = name;
                    if (mainAsset == null)
                    {
                        AssetDatabase.CreateAsset(tile, TileSetPath);
                        mainAsset = tile;
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(tile, mainAsset);
                    }

                    existing[name] = tile;
                }

                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.None; // 바닥은 이동을 막지 않는다.
                EditorUtility.SetDirty(tile);
                return tile;
            }

            var grassSprites = LoadSprites($"{ArtRoot}/Ground_Grass.png");
            for (var y = 0; y < Period; y++)
            {
                for (var x = 0; x < Period; x++)
                {
                    var name = $"Ground_Grass_{x}_{y}";
                    result.Grass[y * Period + x] = GetOrCreate(name, Find(grassSprites, name));
                }
            }

            for (var layer = 0; layer < OverlayNames.Length; layer++)
            {
                var overlay = OverlayNames[layer];
                var sprites = LoadSprites($"{ArtRoot}/Ground_{overlay}.png");
                var tiles = new TileBase[Combos * Positions];
                for (var combo = 1; combo < Combos; combo++)
                {
                    for (var position = 0; position < Positions; position++)
                    {
                        var name = OverlayTileName(overlay, combo, position);
                        tiles[combo * Positions + position] = GetOrCreate(name, Find(sprites, name));
                    }
                }

                result.Overlays[layer] = tiles;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(TileSetPath);
            return result;
        }

        private static Sprite Find(Dictionary<string, Sprite> sprites, string name) =>
            sprites.TryGetValue(name, out var sprite) ? sprite : null;

        private static Dictionary<string, Sprite> LoadSprites(string path)
        {
            var sprites = new Dictionary<string, Sprite>();
            foreach (var sprite in AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Sprite>())
            {
                sprites[sprite.name] = sprite;
            }

            return sprites;
        }

        // ---------------------------------------------------------------- 소품 Prefab

        private static Dictionary<string, GameObject> CreatePropPrefabs(ForestMapSettings settings)
        {
            EnsureFolder(PropPrefabRoot);
            var obstacleLayer = LayerOrDefault(ObstacleLayer);
            var result = new Dictionary<string, GameObject>();

            foreach (var def in settings.props)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropArtRoot}/{def.id}.png");
                if (sprite == null)
                {
                    Debug.LogWarning($"[ForestMap] 소품 이미지가 없어 건너뜁니다: {def.id}");
                    continue;
                }

                var go = new GameObject(def.id);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.spriteSortPoint = SpriteSortPoint.Pivot; // 바닥에 닿는 지점 기준으로 앞뒤를 정한다.

                if (def.colliders != null && def.colliders.Length > 0)
                {
                    go.layer = obstacleLayer;
                    foreach (var shape in def.colliders)
                    {
                        var box = go.AddComponent<BoxCollider2D>();
                        box.offset = shape.offset;
                        box.size = shape.size;
                    }
                }

                if (def.hasLight)
                {
                    var lightGo = new GameObject("Light");
                    lightGo.transform.SetParent(go.transform, false);
                    lightGo.transform.localPosition = def.lightOffset;
                    var light = AddLight(lightGo, Light2D.LightType.Point, def.lightColor, def.lightIntensity);
                    light.pointLightOuterRadius = def.lightRadius;
                    light.pointLightInnerRadius = 0.2f;
                    light.falloffIntensity = 0.6f;
                }

                var path = $"{PropPrefabRoot}/{def.id}.prefab";
                result[def.id] = PrefabUtility.SaveAsPrefabAsset(go, path);
                UnityEngine.Object.DestroyImmediate(go);
            }

            return result;
        }

        // ---------------------------------------------------------------- 맵 배치

        private static GameObject BuildMap(ForestMapSettings s, GroundTiles tiles, Dictionary<string, GameObject> prefabs)
        {
            var root = new GameObject("ForestMap");
            var world = new Rect(0f, 0f, s.width, s.height);
            var playable = new Rect(s.forestBorder, s.forestBorder, s.width - 2 * s.forestBorder, s.height - 2 * s.forestBorder);
            root.AddComponent<MapBounds>().Configure(world, playable);

            var grid = new GameObject("Grid", typeof(Grid));
            grid.transform.SetParent(root.transform, false);

            PaintGround(s, tiles, grid.transform);
            PlaceProps(s, prefabs, root.transform, playable);
            CreateBoundary(root.transform, playable);

            // 맵 분위기 조명. 메인 Scene에 Global Light 2D를 따로 두지 않는다(같은 정렬 레이어에 두 개면 경고).
            var lighting = new GameObject("Global Light 2D");
            lighting.transform.SetParent(root.transform, false);
            AddLight(lighting, Light2D.LightType.Global, s.globalLightColor, s.globalLightIntensity);

            return root;
        }

        private static void PaintGround(ForestMapSettings s, GroundTiles tiles, Transform grid)
        {
            var cells = new List<Vector3Int>(s.width * s.height);
            var grass = new List<TileBase>(s.width * s.height);
            for (var y = 0; y < s.height; y++)
            {
                for (var x = 0; x < s.width; x++)
                {
                    cells.Add(new Vector3Int(x, y, 0));
                    grass.Add(tiles.Grass[PositionIndex(x, y)]);
                }
            }

            CreateTilemap(grid, "Ground_Grass", -100).SetTiles(cells.ToArray(), grass.ToArray());

            var fields = BuildGroundFields(s);
            for (var layer = 0; layer < OverlayNames.Length; layer++)
            {
                var field = fields[layer];
                var overlayCells = new List<Vector3Int>();
                var overlayTiles = new List<TileBase>();
                for (var y = 0; y < s.height; y++)
                {
                    for (var x = 0; x < s.width; x++)
                    {
                        // 타일 네 모서리의 바닥 종류로 경계 모양을 고른다(코너 오토타일).
                        var combo = (field[x, y] ? 1 : 0)
                                    | (field[x + 1, y] ? 2 : 0)
                                    | (field[x, y + 1] ? 4 : 0)
                                    | (field[x + 1, y + 1] ? 8 : 0);
                        if (combo == 0) continue;

                        overlayCells.Add(new Vector3Int(x, y, 0));
                        overlayTiles.Add(tiles.Overlays[layer][combo * Positions + PositionIndex(x, y)]);
                    }
                }

                var tilemap = CreateTilemap(grid, $"Ground_{OverlayNames[layer]}", -99 + layer);
                tilemap.SetTiles(overlayCells.ToArray(), overlayTiles.ToArray());
            }
        }

        private static int PositionIndex(int x, int y) => (y % Period) * Period + x % Period;

        private static Tilemap CreateTilemap(Transform grid, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(grid, false);
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            renderer.mode = TilemapRenderer.Mode.Chunk; // 같은 텍스처 타일을 묶어 그려 가볍다.
            return go.GetComponent<Tilemap>();
        }

        /// <summary>
        /// 꼭짓점((width+1) x (height+1))마다 덮개 바닥 여부를 정한다. 순서는 OverlayNames와 같다.
        /// </summary>
        private static bool[][,] BuildGroundFields(ForestMapSettings s)
        {
            var dark = new bool[s.width + 1, s.height + 1];
            var flower = new bool[s.width + 1, s.height + 1];
            var dirt = new bool[s.width + 1, s.height + 1];
            float border = s.forestBorder;

            for (var x = 0; x <= s.width; x++)
            {
                for (var y = 0; y <= s.height; y++)
                {
                    var edge = EdgeDistance(x, y, s.width, s.height);
                    dark[x, y] = edge < border + s.darkEdgeWidth + Fbm(x / s.darkNoiseScale, y / s.darkNoiseScale, s.seed + 1) * s.darkEdgeNoise
                                 || Fbm(x / s.darkPatchScale, y / s.darkPatchScale, s.seed + 2) > s.darkPatchThreshold;
                    flower[x, y] = edge > border + s.flowerEdgeMargin
                                   && Fbm(x / s.flowerNoiseScale, y / s.flowerNoiseScale, s.seed + 4) > s.flowerThreshold;
                    dirt[x, y] = edge > border + s.dirtEdgeMargin
                                 && Fbm(x / s.dirtNoiseScale, y / s.dirtNoiseScale, s.seed + 3) > s.dirtThreshold;
                }
            }

            return new[] { dark, flower, dirt };
        }

        private static float EdgeDistance(float x, float y, float width, float height) =>
            Mathf.Min(Mathf.Min(x, y), Mathf.Min(width - x, height - y));

        // 위치와 seed만으로 결정되는 노이즈. Unity 버전이나 실행 순서가 달라도 같은 바닥이 나온다.
        private static float Hash(int ix, int iy, int seed)
        {
            unchecked
            {
                var n = (uint)ix * 374761393u + (uint)iy * 668265263u + (uint)seed * 2147483647u;
                n = (n ^ (n >> 13)) * 1274126177u;
                return ((n ^ (n >> 16)) & 0xFFFFu) / 65535f;
            }
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            var ix = Mathf.FloorToInt(x);
            var iy = Mathf.FloorToInt(y);
            var fx = x - ix;
            var fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var bottom = Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
            var top = Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
            return Mathf.Lerp(bottom, top, fy);
        }

        private static float Fbm(float x, float y, int seed) =>
            0.6f * ValueNoise(x, y, seed)
            + 0.3f * ValueNoise(x * 2.1f, y * 2.1f, seed + 17)
            + 0.1f * ValueNoise(x * 4.3f, y * 4.3f, seed + 31);

        private static void PlaceProps(ForestMapSettings s, Dictionary<string, GameObject> prefabs, Transform root, Rect playable)
        {
            var rng = new System.Random(s.seed);
            var placed = new List<Vector3>(); // (x, y, 반지름)
            var edgeParent = CreateChild(root, "Props/ForestEdge");
            var interiorParent = CreateChild(root, "Props/Interior");

            float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            bool IsFree(float x, float y, float radius)
            {
                foreach (var p in placed)
                {
                    var minDistance = radius + p.z;
                    if ((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y) < minDistance * minDistance) return false;
                }

                return true;
            }

            void Spawn(string id, float x, float y, float radius, Transform parent)
            {
                placed.Add(new Vector3(x, y, radius));
                if (!prefabs.TryGetValue(id, out var prefab)) return;

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                // 픽셀 격자(1/32유닛)에 맞춰 놓아 흐릿하게 걸치지 않게 한다.
                instance.transform.localPosition = new Vector3(Mathf.Round(x * TilePixels) / TilePixels, Mathf.Round(y * TilePixels) / TilePixels, 0f);
            }

            // 1. 가장자리 숲: 맵 밖 1타일까지 빽빽하게 채워 FR-W01의 "나무로 막힌 가장자리"를 만든다.
            var bandArea = 2f * (s.width + s.height) * s.forestBorder;
            var attempts = Mathf.RoundToInt(bandArea * s.borderTreeAttemptsPerTile);
            for (var i = 0; i < attempts; i++)
            {
                var x = Range(-1f, s.width + 1f);
                var y = Range(-1.5f, s.height + 0.5f);
                if (EdgeDistance(x, y, s.width, s.height) > s.forestBorder - 0.5f) continue;
                if (!IsFree(x, y, s.borderTreeRadius)) continue;

                var id = rng.NextDouble() < s.twistedTreeRatio ? "Tree_Twisted" : "Tree_Oak";
                Spawn(id, x, y, s.borderTreeRadius, edgeParent);
            }

            // 2. 고정 랜드마크
            foreach (var landmark in s.landmarks)
            {
                var def = s.FindProp(landmark.propId);
                var pos = playable.min + Vector2.Scale(landmark.normalizedPosition, playable.size);
                Spawn(landmark.propId, pos.x, pos.y, def != null ? def.radius : 1f, interiorParent);
            }

            // 3. 이동 가능 범위 안 무작위 소품. 시작 위치 주변은 비워 둔다.
            var center = new Vector2(s.width * 0.5f, s.height * 0.5f);
            var area = playable.width * playable.height;
            foreach (var def in s.props)
            {
                if (def.tilesPerProp <= 0) continue;

                var remaining = Mathf.FloorToInt(area / def.tilesPerProp);
                for (var tries = 0; remaining > 0 && tries < 4000; tries++)
                {
                    var x = Range(playable.xMin + 1f, playable.xMax - 1f);
                    var y = Range(playable.yMin + 1f, playable.yMax - 1f);
                    if ((new Vector2(x, y) - center).sqrMagnitude < s.spawnClearRadius * s.spawnClearRadius) continue;
                    if (!IsFree(x, y, def.radius)) continue;

                    Spawn(def.id, x, y, def.radius, interiorParent);
                    remaining--;
                }
            }
        }

        /// <summary>이동 가능 범위 바깥을 두께 2유닛 벽 4개로 막는다. 영혼도 통과하지 못하는 경계다.</summary>
        private static void CreateBoundary(Transform root, Rect playable)
        {
            const float thickness = 2f;
            var go = new GameObject("MapBoundary");
            go.transform.SetParent(root, false);
            go.layer = LayerOrDefault(BoundaryLayer);

            void Wall(float cx, float cy, float w, float h)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.offset = new Vector2(cx, cy);
                box.size = new Vector2(w, h);
            }

            var c = playable.center;
            Wall(c.x, playable.yMin - thickness / 2f, playable.width + thickness * 2f, thickness);
            Wall(c.x, playable.yMax + thickness / 2f, playable.width + thickness * 2f, thickness);
            Wall(playable.xMin - thickness / 2f, c.y, thickness, playable.height + thickness * 2f);
            Wall(playable.xMax + thickness / 2f, c.y, thickness, playable.height + thickness * 2f);
        }

        // ---------------------------------------------------------------- 확인용 Scene

        /// <summary>
        /// 맵 확인용 임시 플레이어. A 담당의 PlayerMovement를 그대로 붙여 쓰고 코드는 고치지 않는다.
        /// 육체처럼 장애물에 막히는지 확인하는 용도라 영혼 통과는 적용하지 않는다.
        /// </summary>
        private static GameObject CreateTestPlayer(Vector2 position)
        {
            var go = new GameObject("TestPlayer (맵 확인용)");
            go.transform.position = position;

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TestMarkerPath);
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            go.AddComponent<CircleCollider2D>().radius = 0.25f;

            var movement = go.AddComponent<PlayerMovement>();
            var move = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath)
                .OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && r.action.name == "Move"
                                     && r.action.actionMap != null && r.action.actionMap.name == "Player");
            if (move != null)
            {
                SetSerialized(movement, "moveAction", move);
            }
            else
            {
                Debug.LogWarning("[ForestMap] InputSystem_Actions의 Player/Move를 찾지 못했습니다. TestPlayer의 Move Action을 직접 연결하세요.");
            }

            return go;
        }

        private static void CreateCamera(MapBounds bounds, Transform target, Vector2 start)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(start.x, start.y, -10f);

            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 360f / 2f / TilePixels; // Pixel Perfect Camera가 실행 중 다시 맞춘다.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.08f, 0.06f);
            go.AddComponent<AudioListener>();

            // NFR-02: 내부 640x360, 32 PPU. 저해상도로 그린 뒤 확대해 픽셀이 흐려지지 않는다.
            var pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = TilePixels;
            pixelPerfect.refResolutionX = 640;
            pixelPerfect.refResolutionY = 360;
            var so = new SerializedObject(pixelPerfect);
            SetEnumByName(so, "m_GridSnapping", "UpscaleRenderTexture");
            SetEnumByName(so, "m_CropFrame", "None");
            so.ApplyModifiedPropertiesWithoutUndo();

            var follow = go.AddComponent<CameraFollow2D>();
            SetSerialized(follow, "target", target);
            SetSerialized(follow, "bounds", bounds);
        }

        // ---------------------------------------------------------------- 도우미

        private static Light2D AddLight(GameObject go, Light2D.LightType type, Color color, float intensity)
        {
            var light = go.AddComponent<Light2D>();
            light.lightType = type;
            light.color = color;
            light.intensity = intensity;

            // 스크립트로 추가한 조명은 적용 정렬 레이어가 비어 있을 수 있어 모든 레이어를 명시한다.
            var so = new SerializedObject(light);
            var layers = so.FindProperty("m_ApplyToSortingLayers");
            if (layers != null)
            {
                var all = SortingLayer.layers;
                layers.arraySize = all.Length;
                for (var i = 0; i < all.Length; i++)
                {
                    layers.GetArrayElementAtIndex(i).intValue = all[i].id;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return light;
        }

        private static void SetSerialized(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[ForestMap] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnumByName(SerializedObject so, string field, string valueName)
        {
            var property = so.FindProperty(field);
            var index = property != null ? Array.IndexOf(property.enumNames, valueName) : -1;
            if (index < 0)
            {
                Debug.LogWarning($"[ForestMap] {field}={valueName} 설정 실패. Inspector에서 직접 확인하세요.");
                return;
            }

            property.enumValueIndex = index;
        }

        private static int LayerOrDefault(string layerName)
        {
            var layer = LayerMask.NameToLayer(layerName);
            return layer >= 0 ? layer : 0;
        }

        private static void AddLayer(string layerName)
        {
            if (LayerMask.NameToLayer(layerName) >= 0) return;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (var i = 8; i < layers.arraySize; i++) // 0~7은 Unity 기본 레이어
            {
                var element = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(element.stringValue)) continue;

                element.stringValue = layerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[ForestMap] 레이어 추가: {i} = {layerName}");
                return;
            }

            Debug.LogError($"[ForestMap] 빈 레이어 칸이 없어 {layerName}을 추가하지 못했습니다.");
        }

        private static Transform CreateChild(Transform root, string path)
        {
            var current = root;
            foreach (var part in path.Split('/'))
            {
                var child = current.Find(part);
                if (child == null)
                {
                    child = new GameObject(part).transform;
                    child.SetParent(current, false);
                }

                current = child;
            }

            return current;
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void ShowProgress(string step, float t) =>
            EditorUtility.DisplayProgressBar("Forest Map", step, t);
    }
}
