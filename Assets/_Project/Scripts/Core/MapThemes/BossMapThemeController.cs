using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.Core
{
    /// <summary>독립 Prefab에서 맵의 표현만 바꾼다. 조명·후처리·충돌체·보스 행동은 변경하지 않는다.</summary>
    [ExecuteAlways]
    public sealed class BossMapThemeController : MonoBehaviour
    {
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private BossDirector bossDirector;
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private BossMapTheme[] themes = Array.Empty<BossMapTheme>();
        [Tooltip("보스 위치에서 가장 먼 타일까지 뒤집힘이 퍼지는 시간(초). 임시 연출값.")]
        [SerializeField, Min(0.1f)] private float transitionSeconds = 3f;
        [Tooltip("타일 하나가 뒤집히는 데 걸리는 시간(초).")]
        [SerializeField, Min(0.05f)] private float tileSeconds = 0.35f;
        [Tooltip("타일마다 더하는 무작위 지연의 최대값(초). 0이면 완전한 원형으로 퍼진다.")]
        [SerializeField, Min(0f)] private float jitterSeconds = 0.5f;
        [Tooltip("뒤집히는 순간 타일이 얼마나 어두워졌다 돌아오는지(0~1).")]
        [SerializeField, Range(0f, 1f)] private float flipDip = 0.45f;
        [SerializeField, Range(0, 64)] private int detailCount = 24;

        private sealed class GroundCell
        {
            public Tilemap Map;
            public Vector3Int Cell;
            public Vector3 World;
            public TileFlags Flags;
            public Color Original, Start, Target, Applied;
            public float Distance, Delay;
            public bool Unlocked;
        }

        private sealed class Prop
        {
            public SpriteRenderer Original, Themed;
            public bool WasEnabled;
            public int ThemeIndex = -1;
            public float Distance, Delay;
        }

        private sealed class Detail
        {
            public SpriteRenderer Renderer;
            public float Distance, Delay;
            public int ThemeIndex = -1;
            public bool Started;
        }

        private static readonly Dictionary<MapBounds, BossMapThemeController> Owners = new Dictionary<MapBounds, BossMapThemeController>();
        private readonly List<GroundCell> ground = new List<GroundCell>();
        private readonly List<Prop> props = new List<Prop>();
        private readonly List<Detail> details = new List<Detail>();
        private readonly Dictionary<int, Vector2> bossCenters = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, GameObject> bossObjects = new Dictionary<int, GameObject>();
        // 타일을 시작 시각 순서로 훑기 위한 정렬 목록과 현재 진행 중인 타일.
        private readonly List<GroundCell> order = new List<GroundCell>();
        private readonly List<GroundCell> active = new List<GroundCell>();
        private int nextToStart;
        private float totalSeconds;
        private readonly BossMapThemePolicy policy = new BossMapThemePolicy();
        private GameObject detailRoot;
        private bool initialized, subscribed, started, transitioning;
        private float elapsed, maxDistance;
        private BossMapTheme targetTheme;
        public int ActiveThemeIndex { get; private set; } = -1;
        public bool IsTransitioning => transitioning;

        private void Start() { if (Application.isPlaying) { started = true; Bind(); } }
        private void OnEnable() { if (Application.isPlaying && started) Bind(); }

        private void Bind()
        {
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (gameFlow == null) gameFlow = FindFirstObjectByType<GameFlow>();
            if (!Initialize(mapBounds)) return;
            if (bossDirector == null || gameFlow == null)
            {
                Debug.LogWarning("[BossMapTheme] 보스 진행·게임 상태 참조가 없어 자동 전환을 연결하지 못했습니다. Inspector를 확인하세요.", this);
                return;
            }
            bossDirector.BossSpawned += OnBossSpawned;
            bossDirector.BossDefeated += OnBossDefeated;
            gameFlow.RunResetRequested += ResetMap;
            gameFlow.StateChanged += OnStateChanged;
            subscribed = true;
            ResynchronizeLivingBosses();
        }

        // 보스 시스템을 수정하지 않고 공개된 적 정의·생존 상태만 읽는다.
        private void ResynchronizeLivingBosses()
        {
            policy.Reset();
            bossCenters.Clear();
            bossObjects.Clear();
            if (!gameFlow.IsPlaying && gameFlow.State != GameState.Pause) return;
            foreach (var actor in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                if (actor.Health == null || !actor.Health.IsAlive) continue;
                foreach (var theme in themes)
                {
                    if (theme == null || theme.bossEnemy == null || actor.Definition != theme.bossEnemy) continue;
                    policy.Spawn(theme.bossIndex);
                    bossCenters[theme.bossIndex] = actor.transform.position;
                    bossObjects[theme.bossIndex] = actor.gameObject;
                }
            }
            if (policy.ActiveIndex >= 0) ShowTheme(policy.ActiveIndex, bossCenters[policy.ActiveIndex], true);
        }

        /// <summary>맵 안의 원본 상태를 저장한다. 에디터 프리뷰와 테스트도 같은 경로를 쓴다.</summary>
        public bool Initialize(MapBounds map)
        {
            if (initialized) return mapBounds == map;
            if (map == null) return false;
            if (Owners.TryGetValue(map, out var owner) && owner != null && owner != this)
            {
                Debug.LogWarning("[BossMapTheme] 같은 맵에 테마 Prefab이 중복 배치되어 두 번째 연결을 건너뜁니다.", this);
                return false;
            }
            mapBounds = map;
            Owners[map] = this;
            foreach (var tilemap in map.GetComponentsInChildren<Tilemap>(true))
            {
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    if (!tilemap.HasTile(cell)) continue;
                    var color = tilemap.GetColor(cell);
                    ground.Add(new GroundCell { Map = tilemap, Cell = cell, World = tilemap.GetCellCenterWorld(cell),
                        Flags = tilemap.GetTileFlags(cell), Original = color, Applied = color });
                }
            }
            foreach (var renderer in map.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite == null || !HasReplacement(renderer.sprite.name)) continue;
                var child = new GameObject("BossThemeVisual");
                child.transform.SetParent(renderer.transform, false);
                var visual = child.AddComponent<SpriteRenderer>();
                visual.sharedMaterial = renderer.sharedMaterial;
                visual.sortingLayerID = renderer.sortingLayerID;
                visual.sortingOrder = renderer.sortingOrder;
                visual.spriteSortPoint = renderer.spriteSortPoint;
                visual.color = renderer.color;
                visual.flipX = renderer.flipX;
                visual.flipY = renderer.flipY;
                visual.enabled = false;
                props.Add(new Prop { Original = renderer, Themed = visual, WasEnabled = renderer.enabled });
            }
            CreateDetails();
            initialized = true;
            return true;
        }

        private bool HasReplacement(string name)
        {
            foreach (var theme in themes) if (theme != null && theme.ReplacementFor(name) != null) return true;
            return false;
        }

        private void CreateDetails()
        {
            detailRoot = new GameObject("BossThemeGroundDetails");
            detailRoot.transform.SetParent(mapBounds.transform, false);
            var area = mapBounds.PlayableArea;
            var columns = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(detailCount * area.width / Mathf.Max(1f, area.height))));
            var rows = Mathf.Max(1, Mathf.CeilToInt(detailCount / (float)columns));
            var mapRenderer = ground.Count > 0 ? ground[0].Map.GetComponent<TilemapRenderer>() : null;
            for (var i = 0; i < detailCount; i++)
            {
                var obj = new GameObject("GroundDetail_" + i);
                obj.transform.SetParent(detailRoot.transform, false);
                obj.transform.position = new Vector3(Mathf.Lerp(area.xMin, area.xMax, ((i % columns) + 0.5f) / columns),
                    Mathf.Lerp(area.yMin, area.yMax, ((i / columns) + 0.5f) / rows), 0f);
                var renderer = obj.AddComponent<SpriteRenderer>();
                if (mapRenderer != null)
                {
                    renderer.sharedMaterial = mapRenderer.sharedMaterial;
                    renderer.sortingLayerID = mapRenderer.sortingLayerID;
                    renderer.sortingOrder = mapRenderer.sortingOrder + 1;
                }
                renderer.enabled = false;
                details.Add(new Detail { Renderer = renderer });
            }
        }

        private void OnBossSpawned(int index, GameObject boss)
        {
            policy.Spawn(index);
            bossCenters[index] = boss != null ? (Vector2)boss.transform.position : mapBounds.WorldArea.center;
            bossObjects[index] = boss;
            ChangeToLivingBoss(bossCenters[index]);
        }

        // 처치 이벤트는 사망 연출이 시작될 때 오므로 보스 오브젝트가 아직 남아 있다. 그 자리에서 원래 맵으로 돌아간다.
        private void OnBossDefeated(int index, int coin, int hp)
        {
            if (bossObjects.TryGetValue(index, out var body) && body != null) bossCenters[index] = body.transform.position;
            var deathPoint = bossCenters.TryGetValue(index, out var point) ? point : (Vector2)mapBounds.WorldArea.center;
            policy.Defeat(index);
            bossObjects.Remove(index);
            ChangeToLivingBoss(deathPoint);
        }

        private void ChangeToLivingBoss(Vector2 origin)
        {
            if (policy.ActiveIndex == ActiveThemeIndex) return;
            var living = policy.ActiveIndex >= 0 && bossCenters.TryGetValue(policy.ActiveIndex, out var point);
            ShowTheme(policy.ActiveIndex, living ? bossCenters[policy.ActiveIndex] : origin);
        }

        /// <summary>즉시 표시는 확인용이다. 실제 보스 이벤트도 같은 경로로 전환한다.</summary>
        public void ShowTheme(int index, Vector2 origin, bool immediate = false)
        {
            if (!initialized && !Initialize(mapBounds)) return;
            BossMapTheme nextTheme = null;
            if (index >= 0)
            {
                foreach (var theme in themes) if (theme != null && theme.bossIndex == index) { nextTheme = theme; break; }
                if (nextTheme == null) { Debug.LogWarning("[BossMapTheme] 테마 설정이 없습니다: " + index, this); return; }
            }
            targetTheme = nextTheme;
            ActiveThemeIndex = targetTheme != null ? index : -1;
            elapsed = 0f;
            maxDistance = 0.1f;
            foreach (var cell in ground)
            {
                cell.Start = cell.Applied;
                cell.Target = cell.Original * (targetTheme != null ? targetTheme.groundTint : Color.white);
                cell.Distance = Vector2.Distance(origin, cell.World);
                maxDistance = Mathf.Max(maxDistance, cell.Distance);
            }
            foreach (var prop in props)
            {
                prop.Distance = Vector2.Distance(origin, prop.Original.transform.position);
                maxDistance = Mathf.Max(maxDistance, prop.Distance);
            }
            foreach (var detail in details)
            {
                detail.Distance = Vector2.Distance(origin, detail.Renderer.transform.position);
                detail.Started = false;
                maxDistance = Mathf.Max(maxDistance, detail.Distance);
            }
            var spread = Mathf.Max(0.1f, transitionSeconds);
            foreach (var cell in ground)
                cell.Delay = BossMapThemePolicy.StartDelay(cell.Distance, maxDistance, spread, jitterSeconds, cell.Cell.x * 73856093 ^ cell.Cell.y * 19349663);
            for (var i = 0; i < props.Count; i++)
                props[i].Delay = BossMapThemePolicy.StartDelay(props[i].Distance, maxDistance, spread, jitterSeconds * 0.5f, i * 83492791);
            for (var i = 0; i < details.Count; i++)
                details[i].Delay = BossMapThemePolicy.StartDelay(details[i].Distance, maxDistance, spread, jitterSeconds * 0.5f, i * 40503 + 7);
            order.Clear();
            order.AddRange(ground);
            order.Sort((x, y) => x.Delay.CompareTo(y.Delay));
            active.Clear();
            nextToStart = 0;
            totalSeconds = spread + jitterSeconds + Mathf.Max(0.05f, tileSeconds);
            transitioning = true;
            if (immediate) AdvanceTransition(totalSeconds);
        }

        private void Update()
        {
            if (Application.isPlaying && transitioning && gameFlow != null && gameFlow.IsPlaying) AdvanceTransition(Time.deltaTime);
        }

        public void AdvanceTransition(float seconds)
        {
            if (!transitioning) return;
            elapsed += Mathf.Max(0f, seconds);
            var tile = Mathf.Max(0.05f, tileSeconds);
            // 시작 시각이 된 타일만 진행 목록에 넣는다. 전체 타일을 매 프레임 훑지 않는다.
            while (nextToStart < order.Count && order[nextToStart].Delay <= elapsed)
            {
                var cell = order[nextToStart++];
                if (cell.Map == null) continue;
                if (!cell.Unlocked)
                {
                    cell.Map.SetTileFlags(cell.Cell, cell.Flags & ~TileFlags.LockColor);
                    cell.Unlocked = true;
                }
                active.Add(cell);
            }
            for (var i = active.Count - 1; i >= 0; i--)
            {
                var cell = active[i];
                var t = BossMapThemePolicy.TileProgress(elapsed, cell.Delay, tile);
                var blended = Color.Lerp(cell.Start, cell.Target, t);
                var color = t >= 1f ? cell.Target : Color.Lerp(blended, blended * (1f - flipDip), BossMapThemePolicy.FlipPulse(t));
                color.a = blended.a;
                if (color != cell.Applied) { cell.Map.SetColor(cell.Cell, color); cell.Applied = color; }
                if (t >= 1f) active.RemoveAt(i);
            }
            foreach (var prop in props)
                if (prop.Original != null && prop.ThemeIndex != ActiveThemeIndex && elapsed >= prop.Delay)
                    SetPropTheme(prop);
            for (var i = 0; i < details.Count; i++)
            {
                var detail = details[i];
                if (detail.ThemeIndex == ActiveThemeIndex || elapsed < detail.Delay) continue;
                if (!detail.Started)
                {
                    detail.Started = true;
                    detail.Renderer.enabled = targetTheme != null && targetTheme.groundDetails.Length > 0;
                    if (detail.Renderer.enabled)
                    {
                        detail.Renderer.sprite = targetTheme.groundDetails[i % targetTheme.groundDetails.Length];
                        if (detail.Renderer.sprite != null)
                            detail.Renderer.transform.localScale = Vector3.one * targetTheme.detailWidth / detail.Renderer.sprite.bounds.size.x;
                    }
                }
                if (!detail.Renderer.enabled) { detail.ThemeIndex = ActiveThemeIndex; continue; }
                // 장식은 타일이 뒤집힌 뒤 서서히 나타난다.
                var fade = BossMapThemePolicy.TileProgress(elapsed, detail.Delay, tile);
                detail.Renderer.color = new Color(1f, 1f, 1f, targetTheme.detailOpacity * fade);
                if (fade >= 1f) detail.ThemeIndex = ActiveThemeIndex;
            }
            if (elapsed >= totalSeconds)
            {
                transitioning = false;
                active.Clear();
                if (ActiveThemeIndex == -1) RestoreVisuals();
            }
        }

        private void SetPropTheme(Prop prop)
        {
            prop.ThemeIndex = ActiveThemeIndex;
            var replacement = targetTheme != null ? targetTheme.ReplacementFor(prop.Original.sprite.name) : null;
            prop.Original.enabled = replacement == null && prop.WasEnabled;
            prop.Themed.enabled = replacement != null && prop.WasEnabled;
            if (replacement == null) return;
            prop.Themed.sprite = replacement;
            var oldBounds = prop.Original.sprite.bounds;
            var scale = Mathf.Min(oldBounds.size.x / replacement.bounds.size.x, oldBounds.size.y / replacement.bounds.size.y);
            prop.Themed.transform.localScale = Vector3.one * scale;
            var originalX = prop.Original.flipX ? -oldBounds.center.x : oldBounds.center.x;
            var replacementX = prop.Themed.flipX ? -replacement.bounds.center.x : replacement.bounds.center.x;
            var originalBottom = prop.Original.flipY ? -oldBounds.max.y : oldBounds.min.y;
            var replacementBottom = prop.Themed.flipY ? -replacement.bounds.max.y : replacement.bounds.min.y;
            prop.Themed.transform.localPosition = new Vector3(originalX - replacementX * scale, originalBottom - replacementBottom * scale, 0f);
        }

        private void OnStateChanged(GameState before, GameState after)
        {
            if (after == GameState.Start || after == GameState.GameOver || after == GameState.Clear) ResetMap();
        }

        public void ResetMap()
        {
            policy.Reset();
            bossCenters.Clear();
            bossObjects.Clear();
            active.Clear();
            order.Clear();
            transitioning = false;
            ActiveThemeIndex = -1;
            targetTheme = null;
            RestoreVisuals();
        }

        private void RestoreVisuals()
        {
            foreach (var cell in ground)
            {
                if (cell.Map == null) continue;
                cell.Map.SetTileFlags(cell.Cell, cell.Flags & ~TileFlags.LockColor);
                cell.Map.SetColor(cell.Cell, cell.Original);
                cell.Map.SetTileFlags(cell.Cell, cell.Flags);
                cell.Applied = cell.Original;
                cell.Unlocked = false;
            }
            foreach (var prop in props)
            {
                if (prop.Original != null) prop.Original.enabled = prop.WasEnabled;
                if (prop.Themed != null) prop.Themed.enabled = false;
                prop.ThemeIndex = -1;
            }
            foreach (var detail in details) { if (detail.Renderer != null) detail.Renderer.enabled = false; detail.ThemeIndex = -1; }
        }

        private void OnDisable()
        {
            if (subscribed)
            {
                if (bossDirector != null) { bossDirector.BossSpawned -= OnBossSpawned; bossDirector.BossDefeated -= OnBossDefeated; }
                if (gameFlow != null) { gameFlow.RunResetRequested -= ResetMap; gameFlow.StateChanged -= OnStateChanged; }
                subscribed = false;
            }
            ResetMap();
            foreach (var prop in props) if (prop.Themed != null) DestroyOwned(prop.Themed.gameObject);
            if (detailRoot != null) DestroyOwned(detailRoot);
            if (mapBounds != null && Owners.TryGetValue(mapBounds, out var owner) && owner == this) Owners.Remove(mapBounds);
            ground.Clear(); props.Clear(); details.Clear(); initialized = false;
        }

        private static void DestroyOwned(GameObject obj)
        {
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
    }
}
