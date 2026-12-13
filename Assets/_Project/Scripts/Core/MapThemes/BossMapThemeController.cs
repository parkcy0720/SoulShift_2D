using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.Core
{
    /// <summary>
    /// 독립 Prefab에서 맵의 표현만 바꾼다. 조명·후처리·충돌체·보스 행동은 변경하지 않는다.
    /// 보스 등장 연출(B의 BossEntrance, 포탈 FX 포함)이 끝나면 보스 자리에서 들쭉날쭉한 테두리 원이 가속하며 퍼지고,
    /// 원 안쪽이 보스 테마(바닥색·소품·바닥 장식)로 바뀐다. 처치하면 죽은 자리에서 같은 방식으로 숲이 돌아온다.
    /// </summary>
    [ExecuteAlways]
    public sealed class BossMapThemeController : MonoBehaviour
    {
        // 숲 바닥(-100)·바닥 장식(-99) 위, 깊이 장식(-90)·소품(-81) 아래.
        private const int RimShadowSortingOffset = 14;
        private const int RimGlowSortingOffset = 15;
        private const int SparkleSortingOffset = 16;
        // 깊이 장식(-90) 위, 테두리 그림자(-86)·소품(-81) 아래.
        private const int OverlaySortingOffset = 11;
        private const int RimShadowLayers = 3;
        // 이 반지름(유닛)부터 경계가 최대로 들쭉날쭉하다. 그보다 작은 원은 덜 깨진다.
        private const float JaggedFullRadius = 6f;

        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private BossDirector bossDirector;
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private BossMapTheme[] themes = Array.Empty<BossMapTheme>();

        [Header("필드 확장 (임시 연출값)")]
        [Tooltip("보스 등장 연출이 끝난 뒤 필드가 퍼지기 시작할 때까지 더 기다리는 시간(초).")]
        [SerializeField, Min(0f)] private float fieldStartDelay = 0.15f;
        [Tooltip("확장 시작 순간의 반지름(유닛). 보스 발밑 크기.")]
        [SerializeField, Min(0f)] private float startRadius = 1.2f;
        [Tooltip("확장 시작 속도(유닛/초).")]
        [SerializeField, Min(0.1f)] private float frontSpeed = 4f;
        [Tooltip("확장 가속도(유닛/초²). 클수록 뒤로 갈수록 빨리 덮는다.")]
        [SerializeField, Min(0f)] private float frontAcceleration = 8f;
        [Tooltip("경계가 들쭉날쭉한 정도(유닛). 0이면 완전한 원.")]
        [SerializeField, Min(0f)] private float edgeJaggedness = 1.1f;
        [Tooltip("경계 안쪽이 어둡게 남는 폭(유닛).")]
        [SerializeField, Min(0.1f)] private float edgeBand = 2f;
        [Tooltip("경계 바로 안쪽 바닥 밝기 배율(0~1). 안으로 들어갈수록 목표색으로 밝아진다.")]
        [SerializeField, Range(0f, 1f)] private float edgeShade = 0.75f;

        [Header("경계 테두리")]
        [Tooltip("빛 테두리 머티리얼(픽셀 부스러기 띠 텍스처). 비우면 실행 중 기본 Sprite-Unlit으로 만든다.")]
        [SerializeField] private Material rimMaterial;
        [Tooltip("필드 색 층 머티리얼(Sprite-Lit, 바닥과 같은 조명). 비우면 실행 중 만든다.")]
        [SerializeField] private Material fieldTintMaterial;
        [Tooltip("그림자 띠·반짝이용 텍스처 없는 Sprite-Unlit 머티리얼. 비우면 실행 중 만든다.")]
        [SerializeField] private Material rimShadowMaterial;
        [Tooltip("빛 테두리 폭(유닛). 띠 텍스처 12px이 32 PPU로 1:1이 되는 0.375가 기본.")]
        [SerializeField, Min(0.02f)] private float rimWidth = 0.375f;
        [SerializeField, Min(0f)] private float rimShadowWidth = 1.5f;
        [SerializeField] private Color rimShadowColor = new Color(0.04f, 0.01f, 0.07f, 0.85f);
        [SerializeField] private bool usePortalRimColor;
        [SerializeField] private Color portalRimColor = new Color(.66f, .28f, .90f, .80f);
        [SerializeField] private bool usePortalEmbers;
        [SerializeField, Range(32, 256)] private int rimSegments = 128;

        [Header("필드 반짝이 (임시 연출값)")]
        [Tooltip("점 → 십자 → 큰 별 순서의 프레임. 비우면 반짝이 없음.")]
        [SerializeField] private Sprite[] sparkleFrames = Array.Empty<Sprite>();
        [SerializeField, Range(0, 128)] private int sparkleCount = 40;
        [SerializeField, Min(0.2f)] private float sparkleLifetime = 1.2f;
        [Tooltip("반짝이가 떠오르는 속도(유닛/초).")]
        [SerializeField] private float sparkleDrift = 0.25f;

        [SerializeField, Range(0, 64)] private int detailCount = 24;

        private sealed class GroundCell
        {
            public Tilemap Map;
            public Vector3Int Cell;
            public Vector3 World;
            public TileFlags Flags;
            public Color Original, Target, Applied;
            public float Distance;
            public bool Unlocked;
        }

        private sealed class Prop
        {
            public SpriteRenderer Original, Themed;
            public bool WasEnabled;
            public int ThemeIndex = -1;
            public float Distance;
        }

        private sealed class Detail
        {
            public SpriteRenderer Renderer;
            public float Distance;
            public int ThemeIndex = -1;
            public bool Started;
        }

        private static readonly Dictionary<MapBounds, BossMapThemeController> Owners = new Dictionary<MapBounds, BossMapThemeController>();
        private readonly List<GroundCell> ground = new List<GroundCell>();
        private readonly List<Prop> props = new List<Prop>();
        private readonly List<Detail> details = new List<Detail>();
        private readonly Dictionary<int, Vector2> bossCenters = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, GameObject> bossObjects = new Dictionary<int, GameObject>();
        // 경계에 닿는 순서(유효 거리)로 정렬한 타일과, 경계 안쪽 어두운 띠에 있는 타일.
        private readonly List<GroundCell> order = new List<GroundCell>();
        private readonly List<GroundCell> active = new List<GroundCell>();
        private readonly BossMapThemePolicy policy = new BossMapThemePolicy();
        private int nextToStart;
        private GameObject detailRoot;
        private GameObject rimRoot;
        private LineRenderer rimGlow;
        private LineRenderer[] rimShadows = Array.Empty<LineRenderer>();
        private Material runtimeRimMaterial;
        private BossFieldSparkles sparkles;
        private Func<float, Vector2> portalEdgePoint;
        private BossFieldOverlay overlay;
        private Material runtimeTintMaterial;
        private BossMapTheme previousFieldTheme;
        private Func<Vector2, bool> insideField;
        private bool initialized, subscribed, started, transitioning;
        private float elapsed, maxDistance;
        private int edgeSeed;
        private Vector2 origin;
        private BossMapTheme targetTheme, rimTheme;
        public int ActiveThemeIndex { get; private set; } = -1;
        public bool IsTransitioning => transitioning;
        /// <summary>Read-only world query for map effects that follow the exact existing field front.</summary>
        public bool IsThemeVisibleAt(int index, Vector2 world)
        {
            if (!initialized) return false;
            if (!transitioning) return ActiveThemeIndex == index;
            var radius = FrontRadius;
            var reached = radius >= 0f && EffectiveDistance(world) <= radius - 0.3f;
            return reached ? ActiveThemeIndex == index : previousFieldTheme != null && previousFieldTheme.bossIndex == index;
        }
        /// <summary>해당 보스 필드의 경계 모습. 사냥꾼 맵 확산(#552)이 같은 경계 모양·윤곽선 색을 쓴다. 테두리·불티는 그리지 않는다(#638).</summary>
        public BossFieldFrontStyle FrontStyle(int bossIndex)
        {
            var glow = portalRimColor;
            if (!usePortalRimColor)
                foreach (var theme in themes) if (theme != null && theme.bossIndex == bossIndex) { glow = theme.rimColor; break; }
            return new BossFieldFrontStyle
            {
                ShadowMaterial = rimShadowMaterial, GlowColor = glow, Jaggedness = edgeJaggedness, JaggedFullRadius = JaggedFullRadius,
                Segments = rimSegments,
            };
        }
        /// <summary>지금(또는 마지막) 필드 확장의 중심.</summary>
        public Vector2 FrontOrigin => origin;
        /// <summary>경계의 들쭉날쭉함을 반영한 중심까지의 거리. 이 값이 <see cref="FrontRadius"/>보다 작으면 경계가 지난 자리다.</summary>
        public float FrontDistance(Vector2 world) => EffectiveDistance(world);
        /// <summary>현재 경계 반지름. 확장 대기 중이면 음수. 확인·테스트용.</summary>
        public float FrontRadius => BossMapThemePolicy.FrontRadius(elapsed, startRadius, frontSpeed, frontAcceleration);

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
                        Flags = tilemap.GetTileFlags(cell), Original = color, Target = color, Applied = color });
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

        private TilemapRenderer GroundRenderer => ground.Count > 0 && ground[0].Map != null ? ground[0].Map.GetComponent<TilemapRenderer>() : null;

        private void CreateDetails()
        {
            detailRoot = new GameObject("BossThemeGroundDetails");
            detailRoot.transform.SetParent(mapBounds.transform, false);
            var area = mapBounds.PlayableArea;
            var columns = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(detailCount * area.width / Mathf.Max(1f, area.height))));
            var rows = Mathf.Max(1, Mathf.CeilToInt(detailCount / (float)columns));
            var mapRenderer = GroundRenderer;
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
            // 포탈·등장 연출이 진행 중이면 끝난 뒤 퍼진다. 등장과 같은 deltaTime을 써서 Pause에도 함께 멈춘다.
            var entrance = boss != null ? boss.GetComponent<BossEntrance>() : null;
            var delay = fieldStartDelay + (entrance != null && entrance.IsPlaying ? entrance.RemainingPresentationSeconds : 0f);
            // 컷씬(#565, AD-BS05): 포탈 상승 → 컷씬 대사 → 필드 확장 순서라 컷씬 길이만큼 더 기다린다. 등장 규칙이 없으면 0이다.
            if (entrance != null && entrance.IsPlaying)
            {
                var arrival = FindFirstObjectByType<BossArrivalSequence>();
                if (arrival != null && arrival.gameObject.scene == gameObject.scene) delay += arrival.CutsceneSecondsFor(index);
            }
            ChangeToLivingBoss(bossCenters[index], delay);
        }

        // 처치 이벤트는 사망 연출이 시작될 때 오므로 보스 오브젝트가 아직 남아 있다. 그 자리에서 원래 맵으로 돌아간다.
        private void OnBossDefeated(int index, int coin, int hp)
        {
            if (bossObjects.TryGetValue(index, out var body) && body != null) bossCenters[index] = body.transform.position;
            var deathPoint = bossCenters.TryGetValue(index, out var point) ? point : (Vector2)mapBounds.WorldArea.center;
            policy.Defeat(index);
            bossObjects.Remove(index);
            // 처치 대사(#693)가 있는 보스는 쓰러져 눕는 순간 대사가 먼저 뜨므로, 바닥 확장은 그 뒤에 시작한다.
            // 지연은 게임 시간이라 대사 동안의 정지(BossDefeat)에서는 흐르지 않고, 대사가 끝나면 이어서 흐른다.
            var delay = fieldStartDelay;
            if (body != null && GameSettings.StoryPlaybackAllowed && BossArrivalDialogue.DefeatTotalSeconds(index) > 0f)
            {
                var death = body.GetComponent<BossDeathSequence>();
                if (death != null) delay += Mathf.Max(0f, death.ClipSeconds - death.ElapsedSeconds);
            }
            ChangeToLivingBoss(deathPoint, delay);
        }

        private void ChangeToLivingBoss(Vector2 fallbackOrigin, float delay)
        {
            if (policy.ActiveIndex == ActiveThemeIndex) return;
            var next = policy.ActiveIndex;
            var from = fallbackOrigin;
            // 남은 보스 테마로 돌아갈 때는 그 보스의 현재 위치에서 퍼진다.
            if (next >= 0 && bossObjects.TryGetValue(next, out var living) && living != null) from = living.transform.position;
            else if (next >= 0 && bossCenters.TryGetValue(next, out var center)) from = center;
            ShowThemeAfter(next, from, delay);
        }

        /// <summary>즉시 표시는 확인용이다. 실제 보스 이벤트도 같은 경로로 전환한다.</summary>
        public void ShowTheme(int index, Vector2 center, bool immediate = false) => BeginTheme(index, center, immediate, 0f);

        /// <summary>startDelay초 뒤(Pause 중에는 멈춤) center에서 필드를 퍼뜨린다. 보스 등장 연출을 기다릴 때 쓴다.</summary>
        public void ShowThemeAfter(int index, Vector2 center, float startDelay) => BeginTheme(index, center, false, startDelay);

        private void BeginTheme(int index, Vector2 center, bool immediate, float startDelay)
        {
            if (!initialized && !Initialize(mapBounds)) return;
            BossMapTheme nextTheme = null;
            if (index >= 0)
            {
                foreach (var theme in themes) if (theme != null && theme.bossIndex == index) { nextTheme = theme; break; }
                if (nextTheme == null) { Debug.LogWarning("[BossMapTheme] 테마 설정이 없습니다: " + index, this); return; }
            }
            // 이전 전환의 어두운 띠에 남은 타일은 그 전환의 목표색으로 마무리한다.
            foreach (var cell in active) SetCellColor(cell, cell.Target);
            active.Clear();

            // 숲으로 돌아갈 때는 떠나는 테마의 테두리 색을 쓴다.
            rimTheme = nextTheme != null ? nextTheme : targetTheme;
            // 경계 바깥에 아직 보이는 테마. 색 층의 고리 부분을 이 색으로 그린다.
            previousFieldTheme = targetTheme;
            targetTheme = nextTheme;
            ActiveThemeIndex = targetTheme != null ? index : -1;
            origin = center;
            edgeSeed++;
            elapsed = -Mathf.Max(0f, startDelay);
            maxDistance = 0.1f;
            var tint = targetTheme != null ? targetTheme.groundTint : Color.white;
            foreach (var cell in ground)
            {
                cell.Target = cell.Original * tint;
                cell.Target.a = cell.Original.a;
                cell.Distance = EffectiveDistance(cell.World);
                maxDistance = Mathf.Max(maxDistance, cell.Distance);
            }
            foreach (var prop in props)
            {
                prop.Distance = prop.Original != null ? EffectiveDistance(prop.Original.transform.position) : 0f;
                maxDistance = Mathf.Max(maxDistance, prop.Distance);
            }
            foreach (var detail in details)
            {
                detail.Distance = EffectiveDistance(detail.Renderer.transform.position);
                detail.Started = false;
                maxDistance = Mathf.Max(maxDistance, detail.Distance);
            }
            order.Clear();
            order.AddRange(ground);
            order.Sort((x, y) => x.Distance.CompareTo(y.Distance));
            nextToStart = 0;
            transitioning = true;
            if (immediate) Complete();
            else UpdateRim(-1f);
        }

        // 경계 모양을 반영한 거리. 이 값이 경계 반지름보다 작아지면 그 칸이 바뀐다.
        private float EffectiveDistance(Vector2 world)
        {
            var delta = world - origin;
            var angle = Mathf.Atan2(delta.y, delta.x);
            var distance = delta.magnitude;
            return distance - BossMapThemePolicy.EdgeOffset(angle, edgeSeed, BossMapThemePolicy.JaggednessAt(distance, edgeJaggedness, JaggedFullRadius));
        }

        private void Update()
        {
            if (!Application.isPlaying || gameFlow == null) return;
            // #781: 최종 보스 처치 뒤 숲으로 접히는 연출이 클리어 창 뒤에서 반쯤 멈춘 채 남지 않게, 클리어 중에는 실제 시간으로 끝까지 진행한다.
            if (gameFlow.State == GameState.Clear) { if (transitioning) AdvanceTransition(Time.unscaledDeltaTime); return; }
            if (!gameFlow.IsPlaying) return;
            if (transitioning) AdvanceTransition(Time.deltaTime);
            TickSparkles(Time.deltaTime);
        }

        private void TickSparkles(float deltaTime)
        {
            var theme = targetTheme != null ? targetTheme : rimTheme;
            if (ActiveThemeIndex < 0 && !transitioning || theme == null) { sparkles?.HideAll(); return; }
            var camera = Camera.main;
            if (camera == null || !camera.orthographic) return;
            if (sparkles == null)
            {
                var mapRenderer = GroundRenderer;
                sparkles = new BossFieldSparkles(transform, sparkleCount, sparkleFrames, rimShadowMaterial != null ? rimShadowMaterial : PlainMaterial(),
                    mapRenderer != null ? mapRenderer.sortingLayerID : 0, (mapRenderer != null ? mapRenderer.sortingOrder : -100) + SparkleSortingOffset);
            }
            var height = camera.orthographicSize * 2f;
            var width = height * camera.aspect;
            var center = (Vector2)camera.transform.position;
            insideField ??= InsideField;
            // 테두리 색보다 밝게 해서 어두운 필드에서 점처럼 보이게 한다.
            var color = Color.Lerp(transitioning && usePortalRimColor ? portalRimColor : theme.rimColor,
                Color.white, 0.25f);
            var burning = usePortalEmbers && transitioning && targetTheme != null && targetTheme.showFieldRim && FrontRadius >= 0f;
            if (burning) portalEdgePoint ??= PortalEmberPosition;
            sparkles.Tick(deltaTime, new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height),
                insideField, color, burning ? .34f : sparkleLifetime, burning ? 1.4f : sparkleDrift,
                burning ? portalEdgePoint : null);
        }

        private Vector2 PortalEmberPosition(float angle)
        {
            var radius = FrontRadius;
            var amplitude = BossMapThemePolicy.JaggednessAt(radius, edgeJaggedness, JaggedFullRadius);
            var edge = radius + BossMapThemePolicy.EdgeOffset(angle, edgeSeed, amplitude);
            return origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Max(0f, edge - .17f);
        }

        // 지금 이 위치가 보스 필드인지. 숲으로 돌아가는 중에는 아직 경계가 오지 않은 바깥쪽이 필드다.
        private bool InsideField(Vector2 position)
        {
            if (!transitioning) return ActiveThemeIndex >= 0;
            var radius = FrontRadius;
            var reached = radius >= 0f && EffectiveDistance(position) <= radius - 0.3f;
            return targetTheme != null ? reached : !reached;
        }

        public void AdvanceTransition(float seconds)
        {
            if (!transitioning) return;
            elapsed += Mathf.Max(0f, seconds);
            var radius = FrontRadius;
            // 경계에 닿은 타일만 진행 목록에 넣는다. 전체 타일을 매 프레임 훑지 않는다.
            while (nextToStart < order.Count && order[nextToStart].Distance <= radius)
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
                var shade = BossMapThemePolicy.EdgeShade(radius, cell.Distance, edgeBand, edgeShade);
                var color = shade >= 1f ? cell.Target : new Color(cell.Target.r * shade, cell.Target.g * shade, cell.Target.b * shade, cell.Target.a);
                SetCellColor(cell, color);
                if (shade >= 1f) active.RemoveAt(i);
            }
            foreach (var prop in props)
                if (prop.Original != null && prop.ThemeIndex != ActiveThemeIndex && prop.Distance <= radius)
                    SetPropTheme(prop);
            for (var i = 0; i < details.Count; i++)
                AdvanceDetail(details[i], i, radius);
            UpdateRim(radius);
            UpdateOverlay(radius);
            if (nextToStart >= order.Count && active.Count == 0 && radius >= maxDistance + edgeBand)
                FinishTransition();
        }

        private void AdvanceDetail(Detail detail, int index, float radius)
        {
            if (detail.ThemeIndex == ActiveThemeIndex || detail.Distance > radius) return;
            if (!detail.Started)
            {
                detail.Started = true;
                detail.Renderer.enabled = targetTheme != null && targetTheme.groundDetails.Length > 0;
                if (detail.Renderer.enabled)
                {
                    detail.Renderer.sprite = targetTheme.groundDetails[index % targetTheme.groundDetails.Length];
                    if (detail.Renderer.sprite != null)
                        detail.Renderer.transform.localScale = Vector3.one * targetTheme.detailWidth / detail.Renderer.sprite.bounds.size.x;
                }
            }
            if (!detail.Renderer.enabled) { detail.ThemeIndex = ActiveThemeIndex; return; }
            // 장식은 경계가 지나간 뒤 어두운 띠를 벗어나며 서서히 나타난다.
            var fade = Mathf.Clamp01((radius - detail.Distance) / edgeBand);
            detail.Renderer.color = new Color(1f, 1f, 1f, targetTheme.detailOpacity * fade);
            if (fade >= 1f) detail.ThemeIndex = ActiveThemeIndex;
        }

        // 즉시 표시: 모든 칸·소품·장식을 목표 상태로 둔다.
        private void Complete()
        {
            var radius = maxDistance + edgeBand + 1f;
            for (; nextToStart < order.Count; nextToStart++)
            {
                var cell = order[nextToStart];
                if (cell.Map == null) continue;
                if (!cell.Unlocked) { cell.Map.SetTileFlags(cell.Cell, cell.Flags & ~TileFlags.LockColor); cell.Unlocked = true; }
                SetCellColor(cell, cell.Target);
            }
            active.Clear();
            foreach (var prop in props) if (prop.Original != null && prop.ThemeIndex != ActiveThemeIndex) SetPropTheme(prop);
            for (var i = 0; i < details.Count; i++) AdvanceDetail(details[i], i, radius);
            FinishTransition();
        }

        private void FinishTransition()
        {
            transitioning = false;
            active.Clear();
            HideRim();
            UpdateOverlay(0f);
            if (ActiveThemeIndex == -1) RestoreVisuals();
        }

        private static void SetCellColor(GroundCell cell, Color color)
        {
            if (cell.Map == null || color == cell.Applied) return;
            cell.Map.SetColor(cell.Cell, color);
            cell.Applied = color;
        }

        private void UpdateOverlay(float radius)
        {
            if (!transitioning && targetTheme == null) { overlay?.Hide(); return; }
            if (!EnsureOverlay()) return;
            var far = maxDistance + 20f;
            if (!transitioning) { overlay.Draw(origin, far, _ => 0f, rimSegments, targetTheme.fieldColor, Color.clear, far); return; }
            var inner = targetTheme != null ? targetTheme.fieldColor : Color.clear;
            var outer = previousFieldTheme != null ? previousFieldTheme.fieldColor : Color.clear;
            var amplitude = BossMapThemePolicy.JaggednessAt(radius, edgeJaggedness, JaggedFullRadius);
            // 색 층 끝은 빛 테두리 가운데쯤에 둬서 테두리가 경계를 덮게 한다.
            overlay.Draw(origin, radius < 0f ? 0f : radius - (RimShown ? rimWidth * 0.25f : 0f),
                angle => BossMapThemePolicy.EdgeOffset(angle, edgeSeed, amplitude), rimSegments, inner, outer, far);
        }

        private bool EnsureOverlay()
        {
            if (overlay != null) return true;
            var material = fieldTintMaterial;
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
                if (shader == null) return false;
                runtimeTintMaterial = new Material(shader) { name = "BossFieldTint (Runtime)", hideFlags = HideFlags.DontSave };
                material = runtimeTintMaterial;
            }
            var mapRenderer = GroundRenderer;
            overlay = new BossFieldOverlay(transform, material, mapRenderer != null ? mapRenderer.sortingLayerID : 0,
                (mapRenderer != null ? mapRenderer.sortingOrder : -100) + OverlaySortingOffset);
            return true;
        }

        // 이번 전환의 경계에 빛 테두리를 그릴지. 최종 보스는 테마에서 꺼서 포탈 외곽선 없이 바닥이 바뀌는 모습만 남긴다(#638).
        private bool RimShown => rimTheme == null || rimTheme.showFieldRim;

        private void UpdateRim(float radius)
        {
            if (radius < 0f || !transitioning || !RimShown) { HideRim(); return; }
            if (!EnsureRim()) return;
            var glow = usePortalRimColor ? portalRimColor : rimTheme != null ? rimTheme.rimColor : Color.white;
            var amplitude = BossMapThemePolicy.JaggednessAt(radius, edgeJaggedness, JaggedFullRadius);
            rimGlow.startColor = rimGlow.endColor = glow;
            rimGlow.startWidth = rimGlow.endWidth = rimWidth;
            rimGlow.positionCount = rimSegments;
            var layerWidth = rimShadowWidth / RimShadowLayers;
            for (var k = 0; k < RimShadowLayers; k++)
            {
                // 그림자를 여러 겹으로 나눠, 테두리 바로 안쪽이 가장 어둡고 안으로 갈수록 옅어지게 한다(타일 격자를 가린다).
                var shadow = rimShadows[k];
                var color = rimShadowColor;
                color.a *= 1f - k / (float)RimShadowLayers;
                shadow.startColor = shadow.endColor = color;
                shadow.startWidth = shadow.endWidth = layerWidth;
                shadow.positionCount = rimSegments;
            }
            for (var i = 0; i < rimSegments; i++)
            {
                var angle = i * Mathf.PI * 2f / rimSegments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var r = Mathf.Max(0f, radius + BossMapThemePolicy.EdgeOffset(angle, edgeSeed, amplitude));
                rimGlow.SetPosition(i, origin + direction * r);
                for (var k = 0; k < RimShadowLayers; k++)
                    rimShadows[k].SetPosition(i, origin + direction * Mathf.Max(0f, r - layerWidth * (k + 0.5f)));
            }
            rimGlow.enabled = true;
            foreach (var shadow in rimShadows) shadow.enabled = rimShadowWidth > 0f;
        }

        private bool EnsureRim()
        {
            if (rimRoot != null) return true;
            var glowMaterial = rimMaterial != null ? rimMaterial : PlainMaterial();
            var shadowMaterial = rimShadowMaterial != null ? rimShadowMaterial : PlainMaterial();
            if (glowMaterial == null || shadowMaterial == null) { Debug.LogWarning("[BossMapTheme] 테두리 셰이더를 찾지 못해 테두리 없이 전환합니다.", this); return false; }
            rimRoot = new GameObject("BossFieldRim") { hideFlags = HideFlags.DontSave };
            rimRoot.transform.SetParent(transform, false);
            var mapRenderer = GroundRenderer;
            rimShadows = new LineRenderer[RimShadowLayers];
            for (var k = 0; k < RimShadowLayers; k++)
                rimShadows[k] = CreateLine("Shadow" + k, shadowMaterial, mapRenderer, RimShadowSortingOffset);
            rimGlow = CreateLine("Glow", glowMaterial, mapRenderer, RimGlowSortingOffset);
            // 띠 텍스처를 길이 방향으로 반복한다. Tile 모드는 폭 1개 길이마다 u가 1 늘어나므로 텍스처 비율로 나눠 정사각 픽셀을 맞춘다.
            var texture = glowMaterial.mainTexture;
            if (texture != null && texture.width > 0)
            {
                rimGlow.textureMode = LineTextureMode.Tile;
                rimGlow.textureScale = new Vector2(texture.height / (float)texture.width, 1f);
            }
            return true;
        }

        // 에셋이 비었을 때만 쓰는 대체 머티리얼. Inspector 필드에 넣지 않아 Scene·Prefab에 저장되지 않는다.
        private Material PlainMaterial()
        {
            if (runtimeRimMaterial != null) return runtimeRimMaterial;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            runtimeRimMaterial = new Material(shader) { name = "BossFieldRim (Runtime)", hideFlags = HideFlags.DontSave };
            return runtimeRimMaterial;
        }

        private LineRenderer CreateLine(string name, Material material, TilemapRenderer mapRenderer, int sortingOffset)
        {
            var obj = new GameObject(name) { hideFlags = HideFlags.DontSave };
            obj.transform.SetParent(rimRoot.transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.loop = true;
            line.numCornerVertices = 0;
            line.numCapVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingLayerID = mapRenderer != null ? mapRenderer.sortingLayerID : 0;
            line.sortingOrder = (mapRenderer != null ? mapRenderer.sortingOrder : -100) + sortingOffset;
            line.enabled = false;
            return line;
        }

        private void HideRim()
        {
            if (rimGlow != null) rimGlow.enabled = false;
            foreach (var shadow in rimShadows) if (shadow != null) shadow.enabled = false;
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
            // #781: 게임 오버·클리어 때는 맵을 그대로 두고 그 위에 창만 띄운다. 초기화는 다시 시작(RunResetRequested)과 타이틀(Start)에서 한다.
            if (after == GameState.Start) ResetMap();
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
            rimTheme = null;
            HideRim();
            sparkles?.HideAll();
            overlay?.Hide();
            previousFieldTheme = null;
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
                cell.Target = cell.Original;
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
            if (rimRoot != null) DestroyOwned(rimRoot);
            rimRoot = null; rimGlow = null; rimShadows = Array.Empty<LineRenderer>();
            sparkles?.Destroy();
            sparkles = null;
            overlay?.Destroy();
            overlay = null;
            if (runtimeTintMaterial != null) { if (Application.isPlaying) Destroy(runtimeTintMaterial); else DestroyImmediate(runtimeTintMaterial); }
            runtimeTintMaterial = null;
            if (runtimeRimMaterial != null) { if (Application.isPlaying) Destroy(runtimeRimMaterial); else DestroyImmediate(runtimeRimMaterial); }
            runtimeRimMaterial = null;
            if (mapBounds != null && Owners.TryGetValue(mapBounds, out var owner) && owner == this) Owners.Remove(mapBounds);
            ground.Clear(); props.Clear(); details.Clear(); initialized = false;
        }

        private static void DestroyOwned(GameObject obj)
        {
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
    }
}
