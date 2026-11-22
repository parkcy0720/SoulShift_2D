using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > Map 메뉴로 숲 맵을 만든다. 아트는 Forest Kit v6를 쓴다.
    /// 1) 키트에서 소품·고정 모듈 PNG와, 이번 맵에 실제로 쓰는 바닥 타일만 Art/Map/Forest로 복사해 픽셀 아트 규격으로 가져온다.
    /// 2) 바닥·모듈 타일과 소품 Prefab을 만든다.
    /// 3) ForestMap.prefab과 확인용 ForestMapTest Scene을 만든다.
    /// 다시 실행하면 같은 경로의 결과물을 덮어쓴다. 직접 수정한 내용은 Settings 에셋에 남겨야 유지된다.
    /// </summary>
    public static class ForestMapGenerator
    {
        private const string ArtRoot = "Assets/_Project/Art/Map";
        private const string ForestArtRoot = ArtRoot + "/Forest";
        private const string GroundArtRoot = ForestArtRoot + "/Ground";
        private const string DepthArtRoot = ForestArtRoot + "/Depth";
        private const string PropArtRoot = ForestArtRoot + "/Props";
        private const string GroundTileSetPath = ArtRoot + "/Tiles/ForestGroundTiles.asset";
        private const string DepthTileSetPath = ArtRoot + "/Tiles/ForestDepthTiles.asset";
        private const string PrefabRoot = "Assets/_Project/Prefabs/Map";
        private const string PropPrefabRoot = PrefabRoot + "/Props";
        private const string MapPrefabPath = PrefabRoot + "/ForestMap.prefab";
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Map/ForestMapSettings.asset";
        private const string TestScenePath = "Assets/Scenes/Test/ForestMapTest.unity";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string TestMarkerPath = ArtRoot + "/Test_SoulMarker.png";

        private const int TilePixels = 32;
        private const int GroundPeriod = 16; // 키트 바닥은 16x16칸마다 이어지는 한 장의 무늬다.
        private const string ShadowSmall = "contact_shadow_small";
        private const string ShadowTree = "contact_shadow_tree";

        // 그리는 순서: 바닥 < 고정 모듈 < 접지 그림자 < 소품(0, Y 정렬)
        private const int GroundOrder = -100;
        private const int DepthOrder = -90;
        private const int ShadowOrder = -80;

        /// <summary>
        /// 지나가는(충돌 없는) 소품의 정렬 순서. 그림자(-80)보다 위, 플레이어·적(0)보다 아래라 캐릭터가 항상 그 위에 그려진다(#524).
        /// 막는 소품은 0으로 두어 캐릭터와 발밑 높이(Custom Axis)로 앞뒤를 정한다(수관·기둥 뒤로 지나가면 가려짐).
        /// </summary>
        public const int PassablePropOrder = -50;

        /// <summary>막는 소품은 0(캐릭터와 같은 순서), 지나가는 소품은 PassablePropOrder.</summary>
        public static int PropOrder(bool blocks) => blocks ? 0 : PassablePropOrder;

        private const string ObstacleLayer = "Obstacle";
        private const string BoundaryLayer = "MapBoundary";

        // ---------------------------------------------------------------- 메뉴

        [MenuItem("Tools/SoulShift/Map/Create Forest Map Scene", priority = 0)]
        public static void CreateForestMapScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ForestMap] Play 중에는 실행할 수 없습니다. Play를 끄고 다시 실행하세요.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var settings = LoadOrCreateSettings();
            if (!Directory.Exists(settings.kitRoot))
            {
                Debug.LogError($"[ForestMap] 아트 키트 폴더가 없습니다: {settings.kitRoot}. ForestMapSettings의 kitRoot를 확인하세요.");
                return;
            }

            if (!Directory.Exists($"{settings.kitRoot}/Tiles/Ground"))
            {
                // 바닥 원본은 저장소에 없으므로, 바닥 모양(크기·seed·흙 값)을 바꾸려면 키트 바닥 폴더를 따로 받아야 한다.
                Debug.LogWarning($"[ForestMap] {settings.kitRoot}/Tiles/Ground가 없어 이미 복사된 바닥 타일만 씁니다. " +
                                 "바닥 모양을 바꿔서 새 타일이 필요하면 Forest Kit v6의 Tiles/Ground 폴더를 그 위치에 넣으세요.");
            }

            // 바닥 계획은 계산만 하므로 먼저 해 두고, 필요한 그림이 하나라도 없으면 아무것도 지우거나 저장하지 않고 멈춘다.
            // 키트 바닥 폴더는 저장소에 없어서, 이 검사 없이 바닥 설정을 바꾸면 기존 PNG를 지운 뒤 빈 바닥 맵을 저장하게 된다.
            var dirt = BuildDirtField(settings);
            var groundCells = PlanGround(settings, dirt);
            var missing = RequiredArt(settings, groundCells.Values.Distinct())
                .Where(a => !File.Exists(a.source) && !File.Exists(a.destination))
                .Select(a => a.source)
                .ToList();
            if (missing.Count > 0)
            {
                Debug.LogError($"[ForestMap] 필요한 그림 {missing.Count}개가 키트에도 기존 복사본에도 없어 생성을 중단했습니다. 기존 에셋·Prefab·Scene은 바꾸지 않았습니다. " +
                               $"바닥 설정을 바꿨다면 Forest Kit v6의 Tiles/Ground 폴더를 {settings.kitRoot}/Tiles/Ground에 넣으세요. " +
                               $"예: {string.Join(", ", missing.Take(5))}");
                return;
            }

            try
            {
                // 새 Scene을 먼저 열어, Prefab을 만들 때 쓰는 임시 오브젝트가 기존 Scene에 남지 않게 한다.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                ShowProgress("이미지 가져오기", 0.15f);
                ImportArt(settings, groundCells.Values.Distinct());

                ShowProgress("타일 만들기", 0.4f);
                var groundTiles = CreateTileSet(GroundTileSetPath, GroundArtRoot, groundCells.Values.Distinct());
                var depthTiles = CreateTileSet(DepthTileSetPath, DepthArtRoot, ModuleTileNames(settings));

                ShowProgress("소품 Prefab 만들기", 0.55f);
                var propPrefabs = CreatePropPrefabs(settings);

                ShowProgress("맵 배치", 0.7f);
                var map = BuildMap(settings, groundCells, groundTiles, depthTiles, propPrefabs);
                EnsureFolder(PrefabRoot);
                PrefabUtility.SaveAsPrefabAssetAndConnect(map, MapPrefabPath, InteractionMode.AutomatedAction);

                ShowProgress("확인용 Scene 구성", 0.9f);
                var start = new Vector2(settings.width * 0.5f, settings.height * 0.5f);
                var player = CreateTestPlayer(start);
                CreateCamera(map.GetComponent<MapBounds>(), player.transform, start);

                EnsureFolder(Path.GetDirectoryName(TestScenePath));
                EditorSceneManager.SaveScene(scene, TestScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[ForestMap] 생성 완료: {MapPrefabPath}, {TestScenePath}. 바닥 타일 {groundCells.Values.Distinct().Count()}종 사용. " +
                          "Play를 누르고 WASD로 이동해 확인한다.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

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
            if (settings == null)
            {
                EnsureFolder(Path.GetDirectoryName(SettingsPath));
                settings = ScriptableObject.CreateInstance<ForestMapSettings>();
                settings.artVersion = ForestMapSettings.CurrentArtVersion;
                AssetDatabase.CreateAsset(settings, SettingsPath);
                AssetDatabase.SaveAssets();
                return settings;
            }

            // 이전 아트(v1)의 소품 이름이 저장돼 있으면 새 키트 기본값으로 바꾼다. 크기·seed는 유지한다.
            if (settings.artVersion < ForestMapSettings.CurrentArtVersion)
            {
                settings.ResetArtDefaults();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[ForestMap] 설정 에셋을 Forest Kit v6 기본값으로 갱신했습니다(소품·모듈·조명).");
            }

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

        // ---------------------------------------------------------------- 바닥 계획

        /// <summary>
        /// 꼭짓점((width+1) x (height+1))마다 흙인지 정한다. 이웃 칸이 같은 꼭짓점을 공유해야 경계에 틈이 없다.
        /// 인덱스는 Unity 셀 좌표(아래쪽 원점)를 따른다.
        /// </summary>
        private static bool[,] BuildDirtField(ForestMapSettings s)
        {
            var dirt = new bool[s.width + 1, s.height + 1];
            float border = s.forestBorder;
            var playable = new Rect(border, border, s.width - 2 * border, s.height - 2 * border);
            var segments = PathSegments(s, playable);

            for (var x = 0; x <= s.width; x++)
            {
                for (var y = 0; y <= s.height; y++)
                {
                    var edge = EdgeDistance(x, y, s.width, s.height);
                    if (edge <= border + s.dirtEdgeMargin) continue;

                    // 흩어진 흙 반점(드물게)
                    if (Fbm(x / s.dirtNoiseScale, y / s.dirtNoiseScale, s.seed + 3) > s.dirtThreshold)
                    {
                        dirt[x, y] = true;
                        continue;
                    }

                    // 랜드마크를 잇는 흙길. 위치를 노이즈로 밀어 굽이치게 하고, 폭도 노이즈로 들쭉날쭉하게 한다.
                    var q = new Vector2(
                        x + (Fbm(x / 9f, y / 9f, s.seed + 41) - 0.5f) * 2f * s.pathMeander,
                        y + (Fbm(x / 9f, y / 9f, s.seed + 43) - 0.5f) * 2f * s.pathMeander);
                    var halfWidth = s.pathWidth * 0.5f + (Fbm(x / 3f, y / 3f, s.seed + 47) - 0.5f) * s.pathWobble;
                    foreach (var (a, b) in segments)
                    {
                        if (DistanceToSegment(q, a, b) < halfWidth)
                        {
                            dirt[x, y] = true;
                            break;
                        }
                    }
                }
            }

            return dirt;
        }

        private static List<(Vector2 a, Vector2 b)> PathSegments(ForestMapSettings s, Rect playable)
        {
            var result = new List<(Vector2, Vector2)>();
            foreach (var path in s.dirtPaths)
            {
                for (var i = 1; i < path.points.Length; i++)
                {
                    result.Add((playable.min + Vector2.Scale(path.points[i - 1], playable.size),
                                playable.min + Vector2.Scale(path.points[i], playable.size)));
                }
            }

            return result;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>
        /// 셀마다 쓸 바닥 타일 이름(ground_pPPP_mMM)을 정한다.
        /// 키트 규칙: 위상 = (위쪽 원점 y % 16) * 16 + (x % 16), 흙 모서리 비트 NW=1 NE=2 SE=4 SW=8.
        /// </summary>
        private static Dictionary<Vector3Int, string> PlanGround(ForestMapSettings s, bool[,] dirt)
        {
            var cells = new Dictionary<Vector3Int, string>(s.width * s.height);
            for (var y = 0; y < s.height; y++)
            {
                // 키트는 위쪽 원점이고 Unity Tilemap은 아래쪽 원점이다.
                var topY = s.height - 1 - y;
                for (var x = 0; x < s.width; x++)
                {
                    var mask = (dirt[x, y + 1] ? 1 : 0)       // NW
                               | (dirt[x + 1, y + 1] ? 2 : 0) // NE
                               | (dirt[x + 1, y] ? 4 : 0)     // SE
                               | (dirt[x, y] ? 8 : 0);        // SW
                    var phase = (topY % GroundPeriod) * GroundPeriod + x % GroundPeriod;
                    cells[new Vector3Int(x, y, 0)] = $"ground_p{phase:000}_m{mask:00}";
                }
            }

            return cells;
        }

        private static IEnumerable<string> ModuleTileNames(ForestMapSettings s) =>
            s.modules.SelectMany(m => Enumerable.Range(0, m.rows)
                .SelectMany(r => Enumerable.Range(0, m.columns).Select(c => $"{m.prefix}_{r:00}_{c:00}")));

        // ---------------------------------------------------------------- 이미지 가져오기

        /// <summary>
        /// 키트에서 필요한 PNG만 Art/Map/Forest로 복사하고 규격에 맞게 가져온다.
        /// 바닥은 4096장 중 이번 맵에 쓰는 것만 복사하고, 더 이상 쓰지 않는 바닥 파일은 지운다.
        /// </summary>
        private static void ImportArt(ForestMapSettings settings, IEnumerable<string> groundNames)
        {
            var kit = settings.kitRoot.TrimEnd('/', '\\');
            var ground = new HashSet<string>(groundNames);
            var copied = new List<(string path, bool prop, Vector2 pivot)>();

            EnsureFolder(GroundArtRoot);
            EnsureFolder(DepthArtRoot);
            EnsureFolder(PropArtRoot);

            foreach (var existing in Directory.GetFiles(GroundArtRoot, "*.png"))
            {
                if (!ground.Contains(Path.GetFileNameWithoutExtension(existing)))
                {
                    AssetDatabase.DeleteAsset(existing.Replace('\\', '/'));
                }
            }

            var pivots = LoadPropPivots(kit);
            foreach (var art in RequiredArt(settings, ground))
            {
                var pivot = !art.prop ? new Vector2(0.5f, 0.5f) : pivots.TryGetValue(art.id, out var p) ? p : new Vector2(0.5f, 0f);
                copied.Add((CopyFromKit(art.source, art.destination), art.prop, pivot));
            }

            AssetDatabase.Refresh();

            // 수백 장을 하나씩 다시 가져오면 오래 걸리므로 한 번에 묶어서 가져온다.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var (path, prop, pivot) in copied)
                {
                    if (path == null) continue;
                    var importer = ApplyPixelArtSettings(path, prop ? SpriteAlignment.Custom : SpriteAlignment.Center, pivot);
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        /// <summary>
        /// 맵 하나에 필요한 그림 목록(바닥·고정 모듈·소품·그림자). 생성 전 누락 검사와 ImportArt가 같은 목록을 쓴다.
        /// </summary>
        private static IEnumerable<(string id, string source, string destination, bool prop)> RequiredArt(ForestMapSettings settings, IEnumerable<string> groundNames)
        {
            var kit = settings.kitRoot.TrimEnd('/', '\\');
            foreach (var name in groundNames)
            {
                yield return (name, $"{kit}/Tiles/Ground/{name}.png", $"{GroundArtRoot}/{name}.png", false);
            }

            foreach (var name in ModuleTileNames(settings))
            {
                yield return (name, $"{kit}/Tiles/Depth/{name}.png", $"{DepthArtRoot}/{name}.png", false);
            }

            foreach (var id in settings.props.Select(p => p.id).Concat(new[] { ShadowSmall, ShadowTree }).Distinct())
            {
                yield return (id, $"{kit}/Props/{id}.png", $"{PropArtRoot}/{id}.png", true);
            }
        }

        private static string CopyFromKit(string source, string destination)
        {
            if (!File.Exists(source))
            {
                // 바닥 4096장은 저장소에 올리지 않는다. 이미 복사된 타일이 있으면 그대로 쓴다.
                if (File.Exists(destination)) return destination;

                Debug.LogError($"[ForestMap] 키트에 파일이 없습니다: {source}");
                return null;
            }

            // 내용이 같으면 다시 쓰지 않아 불필요한 재가져오기와 git 변경을 줄인다.
            if (!File.Exists(destination) || !File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(destination)))
            {
                File.Copy(source, destination, true);
            }

            return destination;
        }

        /// <summary>키트의 prop_import_metadata.json에서 발밑 pivot을 읽는다. 그림자는 가운데 pivot이다.</summary>
        private static Dictionary<string, Vector2> LoadPropPivots(string kit)
        {
            var result = new Dictionary<string, Vector2>();
            var metaPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(kit)) ?? "", "prop_import_metadata.json");
            if (!File.Exists(metaPath))
            {
                Debug.LogWarning($"[ForestMap] {metaPath}가 없어 소품 pivot을 발밑 중앙(0.5, 0)으로 둡니다.");
                return result;
            }

            var data = JsonUtility.FromJson<PropMetadataFile>(File.ReadAllText(metaPath));
            foreach (var prop in data.props)
            {
                result[prop.name] = new Vector2(prop.pivotX, prop.pivotY);
            }

            return result;
        }

        [Serializable]
        private class PropMetadataFile
        {
            public PropMetadata[] props = Array.Empty<PropMetadata>();
        }

        [Serializable]
        private class PropMetadata
        {
            public string name;
            public float pivotX;
            public float pivotY;
        }

        /// <summary>NFR-03: 32 PPU, Point, 압축 없음, Mip Map 끔, Clamp, Full Rect.</summary>
        private static TextureImporter ApplyPixelArtSettings(string path, SpriteAlignment alignment, Vector2 pivot)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                throw new FileNotFoundException($"[ForestMap] 이미지를 찾을 수 없습니다: {path}");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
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

        // ---------------------------------------------------------------- 타일

        /// <summary>
        /// 타일 수백 개가 파일 수백 개로 흩어지지 않도록 하나의 .asset 안에 하위 에셋으로 모은다.
        /// 이름이 같은 타일은 다시 쓰고, 더 이상 쓰지 않는 타일은 지운다.
        /// </summary>
        private static Dictionary<string, TileBase> CreateTileSet(string assetPath, string spriteFolder, IEnumerable<string> names)
        {
            EnsureFolder(Path.GetDirectoryName(assetPath));
            var wanted = new HashSet<string>(names);
            var existing = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Tile>().ToDictionary(t => t.name);
            var mainAsset = AssetDatabase.LoadMainAssetAtPath(assetPath) as Tile;

            // 대표 에셋이 지워질 타일이면 파일째 다시 만든다(하위 에셋만 남는 상태를 피한다).
            if (mainAsset != null && !wanted.Contains(mainAsset.name))
            {
                AssetDatabase.DeleteAsset(assetPath);
                existing.Clear();
                mainAsset = null;
            }

            foreach (var stale in existing.Where(kv => !wanted.Contains(kv.Key)).ToList())
            {
                AssetDatabase.RemoveObjectFromAsset(stale.Value);
                UnityEngine.Object.DestroyImmediate(stale.Value, true);
                existing.Remove(stale.Key);
            }

            var result = new Dictionary<string, TileBase>();
            foreach (var name in wanted.OrderBy(n => n, StringComparer.Ordinal))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{spriteFolder}/{name}.png");
                if (sprite == null)
                {
                    Debug.LogError($"[ForestMap] 스프라이트가 없습니다: {spriteFolder}/{name}.png");
                    continue;
                }

                if (!existing.TryGetValue(name, out var tile))
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.name = name;
                    if (mainAsset == null)
                    {
                        AssetDatabase.CreateAsset(tile, assetPath);
                        mainAsset = tile;
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(tile, mainAsset);
                    }
                }

                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.None; // 바닥·모듈 충돌은 별도 박스로 둔다.
                EditorUtility.SetDirty(tile);
                result[name] = tile;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath);
            return result;
        }

        // ---------------------------------------------------------------- 소품 Prefab

        private static Dictionary<string, GameObject> CreatePropPrefabs(ForestMapSettings settings)
        {
            EnsureFolder(PropPrefabRoot);

            // 이전 아트의 소품 Prefab이 남아 있으면 헷갈리므로, 설정에 없는 Prefab은 지운다.
            var ids = new HashSet<string>(settings.props.Select(p => p.id));
            foreach (var file in Directory.GetFiles(PropPrefabRoot, "*.prefab"))
            {
                if (!ids.Contains(Path.GetFileNameWithoutExtension(file)))
                {
                    AssetDatabase.DeleteAsset(file.Replace('\\', '/'));
                }
            }

            var obstacleLayer = LayerOrDefault(ObstacleLayer);
            var shadows = new Dictionary<ForestMapSettings.ShadowKind, Sprite>
            {
                [ForestMapSettings.ShadowKind.Small] = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropArtRoot}/{ShadowSmall}.png"),
                [ForestMapSettings.ShadowKind.Tree] = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropArtRoot}/{ShadowTree}.png"),
            };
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
                renderer.sortingOrder = PropOrder(def.colliders != null && def.colliders.Length > 0);

                if (def.shadow != ForestMapSettings.ShadowKind.None && shadows[def.shadow] != null)
                {
                    // 발밑 그림자는 바닥 위·소품 아래에 따로 그려 떠 보이지 않게 한다.
                    // 빛이 왼쪽 위에서 오므로 모든 그림자를 오른쪽 아래로 민다. 키 큰 구조물은 더 길게 늘인다.
                    var offset = settings.shadowDirection + def.shadowExtraOffset;
                    AddShadow(go.transform, "Shadow", shadows[def.shadow], offset, def.shadowScale, ShadowOrder);

                    if (def.shadow == ForestMapSettings.ShadowKind.Tree)
                    {
                        // 나무·큰 구조물은 가운데에 작은 그림자를 한 겹 더 겹쳐 발밑을 진하게 만든다.
                        AddShadow(go.transform, "Shadow Core", shadows[def.shadow], offset * 0.5f, def.shadowScale * 0.6f, ShadowOrder + 1);
                    }
                }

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

        private static SpriteRenderer AddShadow(Transform parent, string name, Sprite sprite, Vector2 offset, Vector2 scale, int order)
        {
            var shadow = new GameObject(name).AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(parent, false);
            shadow.transform.localPosition = offset;
            shadow.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            shadow.sprite = sprite;
            shadow.sortingOrder = order;
            return shadow;
        }

        // ---------------------------------------------------------------- 맵 배치

        private static GameObject BuildMap(ForestMapSettings s, Dictionary<Vector3Int, string> groundCells,
            Dictionary<string, TileBase> groundTiles, Dictionary<string, TileBase> depthTiles, Dictionary<string, GameObject> prefabs)
        {
            var root = new GameObject("ForestMap");
            var world = new Rect(0f, 0f, s.width, s.height);
            var playable = new Rect(s.forestBorder, s.forestBorder, s.width - 2 * s.forestBorder, s.height - 2 * s.forestBorder);
            root.AddComponent<MapBounds>().Configure(world, playable);

            var grid = new GameObject("Grid", typeof(Grid));
            grid.transform.SetParent(root.transform, false);

            var cells = groundCells.Keys.ToArray();
            var tiles = cells.Select(c => groundTiles.TryGetValue(groundCells[c], out var t) ? t : null).ToArray();
            CreateTilemap(grid.transform, "Ground", GroundOrder).SetTiles(cells, tiles);

            var placed = new List<Vector3>(); // (x, y, 반지름). 소품끼리·모듈과 겹치지 않게 한다.
            PlaceModules(s, depthTiles, CreateTilemap(grid.transform, "Depth Details", DepthOrder), root.transform, playable, placed);
            PlaceProps(s, prefabs, root.transform, playable, placed);
            CreateBoundary(root.transform, playable);

            // 맵 분위기 조명. 메인 Scene에 Global Light 2D를 따로 두지 않는다(같은 정렬 레이어에 두 개면 경고).
            var lighting = new GameObject("Global Light 2D");
            lighting.transform.SetParent(root.transform, false);
            AddLight(lighting, Light2D.LightType.Global, s.globalLightColor, s.globalLightIntensity);

            return root;
        }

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
        /// 연못·흙 단차·낮은 벽 모듈을 바닥 위 별도 Tilemap에 얹는다. 모듈 바깥은 투명해서 아래 잔디가 보인다.
        /// 파일 이름은 행_열이고 행은 위에서 아래다. 막는 모듈은 영역 전체에 충돌 박스를 둔다.
        /// </summary>
        private static void PlaceModules(ForestMapSettings s, Dictionary<string, TileBase> tiles, Tilemap tilemap,
            Transform root, Rect playable, List<Vector3> placed)
        {
            var parent = CreateChild(root, "Modules");
            parent.gameObject.layer = LayerOrDefault(ObstacleLayer);
            if (s.openClearing) return;

            foreach (var module in s.modules)
            {
                ModuleCells(module, playable, out var left, out var top);

                for (var r = 0; r < module.rows; r++)
                {
                    for (var c = 0; c < module.columns; c++)
                    {
                        var name = $"{module.prefix}_{r:00}_{c:00}";
                        if (tiles.TryGetValue(name, out var tile))
                        {
                            tilemap.SetTile(new Vector3Int(left + c, top - r, 0), tile);
                        }
                    }
                }

                var center = new Vector2(left + module.columns * 0.5f, top + 1 - module.rows * 0.5f);
                placed.Add(new Vector3(center.x, center.y, Mathf.Max(module.columns, module.rows) * 0.5f + 0.5f));

                if (module.blocking) AddModuleBlocker(parent.gameObject, module, playable);
            }
        }

        /// <summary>모듈이 놓이는 칸(왼쪽 열, 맨 위 행). PlaceModules와 기존 프리팹 고치기가 같은 식을 쓴다.</summary>
        private static void ModuleCells(ForestMapSettings.DepthModule module, Rect playable, out int left, out int top)
        {
            var anchor = playable.min + Vector2.Scale(module.normalizedPosition, playable.size);
            left = Mathf.Clamp(Mathf.RoundToInt(anchor.x), Mathf.CeilToInt(playable.xMin), Mathf.FloorToInt(playable.xMax) - module.columns);
            top = Mathf.Clamp(Mathf.RoundToInt(anchor.y) - 1, Mathf.CeilToInt(playable.yMin) + module.rows - 1, Mathf.FloorToInt(playable.yMax) - 1);
        }

        private static void AddModuleBlocker(GameObject modules, ForestMapSettings.DepthModule module, Rect playable) =>
            SetModuleBlocker(modules.AddComponent<BoxCollider2D>(), module, playable);

        // 그림 가장자리의 잔디·투명 여백은 밟을 수 있게 반 칸씩 안쪽만 막는다.
        private static void SetModuleBlocker(BoxCollider2D box, ForestMapSettings.DepthModule module, Rect playable)
        {
            ModuleCells(module, playable, out var left, out var top);
            box.offset = new Vector2(left + module.columns * 0.5f, top + 1 - module.rows * 0.5f);
            box.size = new Vector2(Mathf.Max(0.5f, module.columns - 0.5f), Mathf.Max(0.5f, module.rows - 0.5f));
        }

        // 있는 충돌 박스를 다시 써서 개수만 맞춘다(지우고 새로 붙이면 내부 ID가 바뀌어 실행할 때마다 파일이 달라진다).
        private static BoxCollider2D[] MatchBoxCount(GameObject target, int count)
        {
            var boxes = target.GetComponents<BoxCollider2D>().ToList();
            while (boxes.Count > count)
            {
                UnityEngine.Object.DestroyImmediate(boxes[boxes.Count - 1]);
                boxes.RemoveAt(boxes.Count - 1);
            }

            while (boxes.Count < count) boxes.Add(target.AddComponent<BoxCollider2D>());
            return boxes.ToArray();
        }

        /// <summary>
        /// 맵을 다시 만들지 않고 막는/지나가는 규칙(#524)만 기존 소품 프리팹과 ForestMap 프리팹에 적용한다(소품 위치는 그대로).
        /// 설정의 충돌 모양이 있는 소품은 Obstacle 레이어·발밑 충돌·순서 0, 없는 소품은 충돌을 지우고 순서 PassablePropOrder.
        /// ForestMap의 Modules는 막는 모듈(연못)만 충돌을 다시 만든다. 여러 번 실행해도 같다.
        /// </summary>
        [MenuItem("Tools/SoulShift/Map/Apply Map Obstacles (existing prefabs)", priority = 21)]
        public static void ApplyObstaclesToExistingPrefabs()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ForestMapSettings>(SettingsPath);
            if (settings == null) throw new InvalidOperationException($"맵 설정이 없습니다: {SettingsPath}");
            var obstacleLayer = LayerOrDefault(ObstacleLayer);

            foreach (var def in settings.props)
            {
                var path = $"{PropPrefabRoot}/{def.id}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                var blocks = def.colliders != null && def.colliders.Length > 0;
                using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
                {
                    var root = scope.prefabContentsRoot;
                    root.layer = blocks ? obstacleLayer : 0;
                    var boxes = MatchBoxCount(root, blocks ? def.colliders.Length : 0);
                    for (var i = 0; i < boxes.Length; i++)
                    {
                        boxes[i].offset = def.colliders[i].offset;
                        boxes[i].size = def.colliders[i].size;
                    }

                    var renderer = root.GetComponent<SpriteRenderer>();
                    if (renderer != null) renderer.sortingOrder = PropOrder(blocks);
                }
            }

            using (var scope = new PrefabUtility.EditPrefabContentsScope(MapPrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var bounds = root.GetComponent<MapBounds>();
                var modules = root.transform.Find("Modules");
                if (bounds == null || modules == null) throw new InvalidOperationException("ForestMap에 MapBounds·Modules가 없습니다.");
                var playable = bounds.PlayableArea;
                playable.position -= (Vector2)root.transform.position;
                modules.gameObject.layer = obstacleLayer;
                var blocking = settings.openClearing ? Array.Empty<ForestMapSettings.DepthModule>() : settings.modules.Where(module => module.blocking).ToArray();
                var boxes = MatchBoxCount(modules.gameObject, blocking.Length);
                for (var i = 0; i < blocking.Length; i++) SetModuleBlocker(boxes[i], blocking[i], playable);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ForestMap] 막는/지나가는 규칙을 기존 프리팹에 적용했습니다(#524).");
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

        private static void PlaceProps(ForestMapSettings s, Dictionary<string, GameObject> prefabs, Transform root, Rect playable, List<Vector3> placed)
        {
            var rng = new System.Random(s.seed);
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

            GameObject Spawn(string id, float x, float y, float radius, Transform parent)
            {
                placed.Add(new Vector3(x, y, radius));
                if (!prefabs.TryGetValue(id, out var prefab)) return null;

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                // 픽셀 격자(1/32유닛)에 맞춰 놓아 흐릿하게 걸치지 않게 한다.
                instance.transform.localPosition = new Vector3(Mathf.Round(x * TilePixels) / TilePixels, Mathf.Round(y * TilePixels) / TilePixels, 0f);
                return instance;
            }

            // 1. 가장자리 숲: 맵 밖 1타일까지 빽빽하게 채워 FR-W01의 "나무로 막힌 가장자리"를 만든다.
            //    나무 사이를 좁혀 수관이 2~3겹으로 겹치게 하고, 크기·좌우·밝기를 섞어 벽지처럼 반복돼 보이지 않게 한다.
            //    안쪽 경계는 노이즈로 들쭉날쭉하게 해서 숲이 공터로 조금씩 밀려 나온 것처럼 보이게 한다.
            var floorShade = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropArtRoot}/{ShadowTree}.png");
            var treeSprite = prefabs.TryGetValue("forest_tree", out var treePrefab) ? treePrefab.GetComponent<SpriteRenderer>().sprite : null;
            var treeCanopy = treeSprite != null ? (Vector2)treeSprite.bounds.size : new Vector2(5.5f, 5f);
            // 가장자리 나무는 수관이 위로 높게 솟아 바로 위쪽 소품을 덮는다. 그 범위를 아래 랜드마크·무작위 소품 배치에서 피한다.
            var borderTrees = new List<Vector3>(); // (x, y, 크기 배수). 소품이 수관 뒤에 묻히지 않게 확인한다.
            var shadeParent = CreateChild(root, "Props/ForestFloorShade");
            var bandArea = 2f * (s.width + s.height) * (s.forestBorder + s.borderRaggedness);
            var attempts = Mathf.RoundToInt(bandArea * s.borderTreeAttemptsPerTile);
            for (var i = 0; i < attempts; i++)
            {
                var x = Range(-1f, s.width + 1f);
                var y = Range(-1.5f, s.height + 0.5f);
                var edge = EdgeDistance(x, y, s.width, s.height);
                var limit = s.forestBorder - 0.5f + Fbm(x / 5f, y / 5f, s.seed + 53) * s.borderRaggedness;
                if (edge > limit) continue;

                var scale = Range(s.borderTreeScale.x, s.borderTreeScale.y);

                // 아래·옆 숲의 수관이 이동 범위 안으로 들어오면 그 끝을 걷는 플레이어가 수관에 통째로 가려진다.
                // 아래쪽은 수관 높이, 옆쪽은 수관 가로 절반만큼 바깥에 둔다. 위쪽은 플레이어 뒤에 그려지므로 그대로 둔다.
                var halfCanopy = treeCanopy.x * 0.5f * scale;
                if (y < x && y < s.width - x && y + treeCanopy.y * scale > playable.yMin + s.edgeCanopyOverlap) continue;
                if (x < y && x < s.height - y && x + halfCanopy > playable.xMin + s.edgeCanopyOverlap) continue;
                if (s.width - x < y && s.width - x < s.height - y && x - halfCanopy < playable.xMax - s.edgeCanopyOverlap) continue;

                var radius = s.borderTreeRadius * scale;
                if (!IsFree(x, y, radius)) continue;

                var tree = Spawn("forest_tree", x, y, radius, edgeParent);
                if (tree == null) continue;

                tree.transform.localScale = new Vector3(scale, scale, 1f);
                borderTrees.Add(new Vector3(tree.transform.position.x, tree.transform.position.y, scale));
                var renderer = tree.GetComponent<SpriteRenderer>();
                renderer.flipX = rng.NextDouble() < 0.5;
                var depth = Mathf.Clamp01(1f - edge / s.forestBorder); // 맵 바깥일수록 1
                renderer.color = Color.Lerp(Color.white, s.borderOuterTint, depth * Range(0.8f, 1f));

                if (floorShade != null && s.borderFloorShade > 0f)
                {
                    // 나무 밑 바닥을 넓게 어둡게 깔아 숲 안쪽이 그늘져 보이게 한다. 겹칠수록 바깥이 더 어두워진다.
                    var shade = AddShadow(shadeParent, "Shade", floorShade, Vector2.zero, Vector2.one * s.borderFloorShade * scale, ShadowOrder - 1);
                    shade.transform.position = tree.transform.position;
                }
            }

            if (s.openClearing)
            {
                ForestClearingLayout.Populate(interiorParent, playable, s);
                return;
            }

            // 2. 고정 랜드마크. 수관에 가려지면 보일 때까지 맵 안쪽(위)으로 조금씩 옮긴다.
            var landmarkSpots = new List<(string id, Vector2 pos)>();
            foreach (var landmark in s.landmarks)
            {
                var def = s.FindProp(landmark.propId);
                var pos = playable.min + Vector2.Scale(landmark.normalizedPosition, playable.size);
                for (var step = 0; step < 20 && IsUnderCanopy(borderTrees, treeCanopy, pos.x, pos.y); step++)
                {
                    pos.y += 0.5f;
                }

                Spawn(landmark.propId, pos.x, pos.y, def != null ? def.radius : 1f, interiorParent);
                landmarkSpots.Add((landmark.propId, pos));
            }

            // 같은 종류의 랜드마크 근처면 무작위 소품을 두지 않는다(랜턴 두 개가 붙어 보이는 문제).
            bool IsNearSameLandmark(string id, float x, float y)
            {
                foreach (var spot in landmarkSpots)
                {
                    if (spot.id == id && (spot.pos - new Vector2(x, y)).sqrMagnitude < s.landmarkKindSpacing * s.landmarkKindSpacing) return true;
                }

                return false;
            }

            // 3. 이동 가능 범위 안 무작위 소품. 시작 위치 주변과 수관 뒤 자리는 비워 둔다.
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

                    // 장식(충돌 없는 덤불·꽃·버섯)은 군데군데 몰리게 해서 빽빽한 곳과 탁 트인 잔디를 나눈다.
                    if (def.colliders.Length == 0 && rng.NextDouble() > DecorDensity(s, playable, x, y)) continue;

                    if (!IsFree(x, y, def.radius)) continue;
                    if (IsUnderCanopy(borderTrees, treeCanopy, x, y)) continue;
                    if (IsNearSameLandmark(def.id, x, y)) continue;

                    var prop = Spawn(def.id, x, y, def.radius, interiorParent);
                    if (prop != null && def.colliders.Length == 0)
                    {
                        // 장식은 좌우를 섞어 반복을 줄인다(충돌이 있는 소품은 박스 위치가 어긋나지 않게 그대로 둔다).
                        prop.GetComponent<SpriteRenderer>().flipX = rng.NextDouble() < 0.5;
                    }

                    remaining--;
                }
            }
        }

        /// <summary>
        /// 이 자리가 아래쪽(앞쪽) 가장자리 나무의 수관에 가려지는지. 발밑이 앞에 있는 나무가 뒤 소품을 덮어 그리므로
        /// 나무 발밑보다 위이고, 수관 너비·높이 안이면 묻힌 것으로 본다.
        /// </summary>
        private static bool IsUnderCanopy(List<Vector3> trees, Vector2 canopy, float x, float y)
        {
            foreach (var t in trees)
            {
                var dy = y - t.y;
                if (dy <= 0f) continue; // 나무보다 앞(아래)이면 소품이 앞에 그려진다.
                if (dy < canopy.y * t.z && Mathf.Abs(x - t.x) < canopy.x * 0.5f * t.z) return true;
            }

            return false;
        }

        /// <summary>
        /// 장식이 놓일 확률(0~1). 노이즈 덩어리 안과 숲 가장자리 근처는 높고, 그 밖은 낮아 탁 트인 잔디가 된다.
        /// </summary>
        private static float DecorDensity(ForestMapSettings s, Rect playable, float x, float y)
        {
            var cluster = Mathf.InverseLerp(0.45f, 0.7f, Fbm(x / s.decorClusterScale, y / s.decorClusterScale, s.seed + 61));
            var toEdge = Mathf.Min(Mathf.Min(x - playable.xMin, playable.xMax - x), Mathf.Min(y - playable.yMin, playable.yMax - y));
            var edgeBoost = s.decorEdgeBand > 0f ? Mathf.Clamp01(1f - toEdge / s.decorEdgeBand) : 0f;
            return Mathf.Clamp01(0.08f + cluster * 0.9f + edgeBoost * 0.6f);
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
