using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.HunterMapChange;
using SoulShift.Integration;
using SoulShift.MapEffects;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.Tilemaps;
using SoulShift.HunterMapAssets;

namespace SoulShift.WardenLava
{
    /// <summary>
    /// #548 lava map. Owns its art and lava exposure; does not modify original map geometry or global lighting.
    /// #552: also the Hunter map handle for lava. Activate/Deactivate run the same layout, visuals and damage inside the
    /// current boss arena without the first-boss theme mask; the Hunter map change controller decides when.
    /// </summary>
    public sealed class WardenLavaMap : MonoBehaviour, IHunterMapHandle, IHunterMapRevealable
    {
        [SerializeField] private WardenLavaArt art;
        [SerializeField] private HunterMapArt hunterArt;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private BossMapThemeController theme;
        [SerializeField] private BossDirector bossDirector;
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStateController player;
        [SerializeField, Tooltip("#628 셀룰러 오토마타 용암 설정. 초기 채움 비율·다듬기 횟수·이웃 규칙·발판 간격 등. 같은 시드면 같은 결과.")]
        private LavaCellularSettings cellular = new LavaCellularSettings();
        [SerializeField, Tooltip("비우면 Scene에서 찾는다. 용암을 만들기 전에 보스 영역을 확정하는 데 쓴다.")] private BossCombatArena arena;
        private BossArrivalSequence arrival;
        private GameObject boss, visualRoot;
        private readonly LavaExposure exposure = new LavaExposure();
        private readonly List<VisualCell> cells = new List<VisualCell>();
        private readonly List<SpriteRenderer> landmarks = new List<SpriteRenderer>();
        private readonly Dictionary<Sprite, Tile> tiles = new Dictionary<Sprite, Tile>();
        private readonly List<UnityEngine.Object> generatedArt = new List<UnityEngine.Object>();
        private bool started, subscribed, refreshVisuals, suppressed, resumeRequested, wasTransitioning, hunterMode;
        private int lastStableTheme = int.MinValue, entrySequence;
        private GameFlow subscribedFlow;
        private BossDirector subscribedDirector;
        private Rect playable;

        private struct VisualCell { public Tilemap Map; public Vector3Int Cell; public Vector2 World; public bool Visible; }
        public LavaRiftLayout Layout { get; private set; }
        public bool DamageActive { get; private set; }
        /// <summary>
        /// 지금 켜져 있는 용암 맵. 플레이어 표시(발밑 불꽃·피해 필터)가 매 프레임 씬 전체를 검색하지 않고 맵을 찾도록
        /// OnEnable에 등록하고 OnDisable에 해제한다. 없으면 null. D 확인 요청.
        /// </summary>
        public static WardenLavaMap Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActive() => Active = null; // 도메인 리로드를 끈 에디터에서 지난 플레이의 참조가 남지 않게 한다

        /// <summary>실제 용암 HP 피해 적용 직후의 표시용 알림. D 확인 요청.</summary>
        public event Action<PlayerStateController> PlayerDamagedByLava;
        public bool IsConfigured => mapBounds != null && theme != null && art != null && art.Validate(out _);
        public int LastSeed { get; private set; }

        public MapEffectMap Map => MapEffectMap.Lava;
        /// <summary>True while the Hunter map change owns the lava (layout exists and Hunter mode is on).</summary>
        public bool IsActive => hunterMode && Layout != null;

        /// <summary>Turns lava on for the Hunter fight in the current boss arena. No-op when already active.</summary>
        public void Activate()
        {
            if (IsActive) return;
            Bind();
            if (!IsConfigured) throw new InvalidOperationException("Hunter lava requires art, map bounds and the map theme controller.");
            if (hunterArt == null || hunterArt.ground.Length != 256 || hunterArt.moltenMaterial == null || hunterArt.bankMaterial == null)
                throw new InvalidOperationException("Install the dedicated Hunter lava art before activating Hunter mode.");
            boss = null;
            hunterMode = true;
            try { Apply(NewSeed()); UpdateVisuals(); } // 확산 연출이 같은 프레임에 가릴 수 있게 바로 칠한다.
            catch { ResetMap(); throw; }
        }

        // 같은 오브젝트에 전투 영역(BossCombatArena)의 벽이 있으므로 용암 화면 루트만 연출 대상이다.
        public Transform RevealRoot => visualRoot != null ? visualRoot.transform : null;

        /// <summary>#552 확산 연출: 지금 용암 화면과 실행 중에 만든 타일·그림의 소유권을 넘긴다. 피해는 Deactivate가 멈춘다.</summary>
        public HunterMapGhost DetachVisuals()
        {
            if (!hunterMode || visualRoot == null) return null;
            var root = visualRoot;
            var owned = new List<UnityEngine.Object>(generatedArt);
            foreach (var tile in tiles.Values) owned.Add(tile);
            visualRoot = null; tiles.Clear(); generatedArt.Clear(); cells.Clear(); landmarks.Clear();
            return new HunterMapGhost(root, () =>
            {
                if (root != null) DestroyOwned(root);
                foreach (var item in owned) if (item != null) DestroyOwned(item);
            });
        }

        /// <summary>Removes the Hunter lava (damage, visuals, generated art). Safe when not active.</summary>
        public void Deactivate() { if (hunterMode) ResetMap(); }

        private void Start() { started = true; Bind(); Resynchronize(); }
        private void OnEnable()
        {
            Active = this;
            if (started) { Bind(); Resynchronize(); }
        }
        private void LateUpdate() { UpdateVisuals(); Advance(Time.deltaTime); }

        public void Configure(MapBounds bounds, BossMapThemeController themes, PlayerStateController target, GameFlow flow, WardenLavaArt settings)
        {
            Unsubscribe();
            mapBounds = bounds; theme = themes; player = target; gameFlow = flow; art = settings;
            Bind();
        }

        private void Bind()
        {
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (theme == null) theme = FindFirstObjectByType<BossMapThemeController>();
            if (player == null) player = FindFirstObjectByType<PlayerStateController>();
            if (gameFlow == null) gameFlow = GameFlow.Instance;
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (arrival == null) arrival = FindFirstObjectByType<BossArrivalSequence>();
            if (subscribed) return;
            if (bossDirector != null)
            {
                bossDirector.BossSpawned += OnBossSpawned; bossDirector.BossDefeated += OnBossDefeated;
                subscribedDirector = bossDirector;
            }
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested += ResetMap; gameFlow.StateChanged += OnStateChanged;
                subscribedFlow = gameFlow;
            }
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribedDirector != null) { subscribedDirector.BossSpawned -= OnBossSpawned; subscribedDirector.BossDefeated -= OnBossDefeated; }
            if (subscribedFlow != null) { subscribedFlow.RunResetRequested -= ResetMap; subscribedFlow.StateChanged -= OnStateChanged; }
            subscribedDirector = null; subscribedFlow = null; subscribed = false;
        }

        private void Resynchronize()
        {
            if (!IsConfigured || theme.ActiveThemeIndex != 0 || gameFlow == null || (!gameFlow.IsPlaying && gameFlow.State != GameState.Pause)) return;
            foreach (var actor in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                if (actor.Health == null || !actor.Health.IsAlive || actor.Health.Definition != art.wardenEnemy) continue;
                boss = actor.gameObject;
                TryApply(LastSeed != 0 ? LastSeed : NewSeed());
                break;
            }
        }

        private int NewSeed() => unchecked(Environment.TickCount * 397 ^ GetInstanceID() ^ ++entrySequence);
        private void OnBossSpawned(int index, GameObject instance)
        {
            if (hunterMode) return;
            if (index != 0)
            {
                if (Layout != null && boss != null) { suppressed = true; DamageActive = false; exposure.Reset(); refreshVisuals = true; }
                return;
            }
            boss = instance; TryApply(NewSeed());
        }
        private void TryApply(int seed)
        {
            try { Apply(seed); }
            catch (Exception error) { ResetMap(); Debug.LogError("[WardenLava] Map not applied: " + error.Message, this); }
        }
        private void OnBossDefeated(int index, int coin, int hp)
        {
            if (hunterMode) return;
            if (index == 0) Clear();
            else if (suppressed) resumeRequested = true;
        }
        private void OnStateChanged(GameState from, GameState to)
        {
            // #781: 게임 오버·클리어 때는 맵을 그대로 두고 그 위에 창만 띄운다. 초기화는 다시 시작(RunResetRequested)과 타이틀(Start)에서 한다.
            if (to == GameState.Start) { ResetMap(); LastSeed = 0; }
        }

        public void Apply(int seed)
        {
            if (!IsConfigured) throw new InvalidOperationException("Warden lava art, map bounds or theme is missing/invalid.");
            var owningBoss = boss;
            // 보스 영역(50x34)을 먼저 확정한다. BossSpawned 구독 순서(재활성화 포함)와 무관하게 용암이 같은 범위를 쓴다.
            if (owningBoss != null) (arena != null ? arena : FindFirstObjectByType<BossCombatArena>())?.EnsureEncounter();
            ResetVisuals(); boss = owningBoss; LastSeed = seed; playable = mapBounds.PlayableArea;
            var width = Mathf.RoundToInt(playable.width); var height = Mathf.RoundToInt(playable.height);
            if (!Mathf.Approximately(width, playable.width) || !Mathf.Approximately(height, playable.height)) throw new InvalidOperationException("Map bounds must use whole world units.");
            // #628: 용암 맵 두 개(첫 중간보스·영혼 사냥꾼)가 같은 셀룰러 오토마타 생성기와 설정을 쓴다.
            Layout = LavaRiftLayout.GenerateCellular(width, height, seed, CollisionRaster(width, height), cellular);
            if (!Layout.IsCoverageWithinTolerance)
                Debug.LogWarning("[WardenLava] Lava coverage " + Layout.MoltenCoverage.ToString("0.000") + " is outside the configured tolerance of the target fill.", this);
            BuildVisuals(seed);
            DamageActive = true; exposure.Reset(); refreshVisuals = true;
        }

        private bool[] CollisionRaster(int width, int height)
        {
            var blocked = new bool[width * height];
            var boundaryLayer = LayerMask.NameToLayer("MapBoundary");
            foreach (var collider in mapBounds.GetComponentsInChildren<Collider2D>(true))
            {
                if (!collider.enabled || !collider.gameObject.activeInHierarchy || collider.isTrigger || collider.gameObject.layer == boundaryLayer) continue;
                var bounds = collider.bounds;
                // Conservatively include player footprint clearance around existing blocking props.
                var minX = Mathf.Max(0, Mathf.FloorToInt(bounds.min.x - .35f - playable.xMin));
                var maxX = Mathf.Min(width - 1, Mathf.CeilToInt(bounds.max.x + .35f - playable.xMin) - 1);
                var minY = Mathf.Max(0, Mathf.FloorToInt(bounds.min.y - .35f - playable.yMin));
                var maxY = Mathf.Min(height - 1, Mathf.CeilToInt(bounds.max.y + .35f - playable.yMin) - 1);
                for (var y = minY; y <= maxY; y++) for (var x = minX; x <= maxX; x++) blocked[y * width + x] = true;
            }
            return blocked;
        }

        public bool IsHotAt(Vector2 world) => Layout != null && Layout.IsHot(world.x - playable.xMin, world.y - playable.yMin);

        public void Advance(float seconds)
        {
            if (!DamageActive || Layout == null || player == null) return;
            var suspended = IsExposureSuspended();
            var immune = IsPlayerLavaImmune();
            if (exposure.Step(seconds, IsHotAt(player.transform.position), immune, suspended) && player.TakeDamage(LavaExposure.Damage))
                PlayerDamagedByLava?.Invoke(player);
        }

        /// <summary>
        /// 표시 전용 읽기 질의. 기존 노출 판정과 정지·면역 조건을 공유하며 피해 타이머를 진행시키지 않는다.
        /// 쉴드는 기존 TakeDamage가 막지만 표시에서는 즉시 숨긴다. D 확인 요청: 이 조회와 아래 판정 추출만 추가.
        /// </summary>
        public bool IsExposing(PlayerStateController target)
        {
            if (!DamageActive || Layout == null || player == null || target != player ||
                player.IsGameOverRequested || player.IsInvincible) return false; // 쉴드·빙의 직후 보호·개발자 무적: 피해가 안 들어가는 동안 불꽃도 숨긴다
            return !IsExposureSuspended() && !IsPlayerLavaImmune() && IsHotAt(player.transform.position);
        }

        private bool IsExposureSuspended()
        {
            var entrance = boss != null ? boss.GetComponent<BossEntrance>() : null;
            return !isActiveAndEnabled || Time.timeScale <= 0 || gameFlow != null && !gameFlow.IsPlaying ||
                theme == null || theme.IsTransitioning || !hunterMode && theme.ActiveThemeIndex != 0 ||
                arrival != null && arrival.IsCinematic || entrance != null && entrance.IsPlaying;
        }

        private bool IsPlayerLavaImmune() => MapImmunity.IsImmune(MapEffectMap.Lava,
                MapImmunity.BodyFromId(player.CurrentBody != null ? player.CurrentBody.Id : null, player.Form == PlayerForm.Soul));

        /// <summary>Stop damage immediately; existing theme restoration still controls when the art disappears.</summary>
        public void Clear() { DamageActive = false; suppressed = false; resumeRequested = false; exposure.Reset(); boss = null; refreshVisuals = true; }

        public void ResetMap() { hunterMode = false; ResetVisuals(); }

        private void ResetVisuals()
        {
            Clear(); Layout = null;
            if (visualRoot != null) { visualRoot.SetActive(false); DestroyOwned(visualRoot); }
            visualRoot = null; cells.Clear(); landmarks.Clear();
            foreach (var tile in tiles.Values) if (tile != null) DestroyOwned(tile);
            tiles.Clear(); lastStableTheme = int.MinValue;
            wasTransitioning = false;
            foreach (var item in generatedArt) if (item != null) DestroyOwned(item);
            generatedArt.Clear();
        }

        private void OnDisable()
        {
            if (Active == this) Active = null;
            Unsubscribe();
            ResetMap();
        }
        private static void DestroyOwned(UnityEngine.Object obj) { if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }

        private Tile TileFor(Sprite sprite)
        {
            if (tiles.TryGetValue(sprite, out var tile)) return tile;
            tile = ScriptableObject.CreateInstance<Tile>(); tile.hideFlags = HideFlags.DontSave;
            tile.sprite = sprite; tile.flags = TileFlags.None; tile.colliderType = Tile.ColliderType.None;
            tiles.Add(sprite, tile); return tile;
        }

        private Tilemap Layer(string name, Vector2 origin, TilemapRenderer reference, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)); go.transform.SetParent(visualRoot.transform, false);
            go.transform.position = origin;
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = hunterMode ? hunterArt.spriteMaterial : reference != null ? reference.sharedMaterial : null;
            renderer.sortingLayerID = reference != null ? reference.sortingLayerID : 0; renderer.sortingOrder = order;
            return go.GetComponent<Tilemap>();
        }

        private void Put(Tilemap map, int x, int y, Sprite sprite)
        {
            var cell = new Vector3Int(x, y, 0); map.SetTile(cell, TileFor(sprite)); map.SetColor(cell, Color.clear);
            cells.Add(new VisualCell { Map = map, Cell = cell, World = map.GetCellCenterWorld(cell), Visible = false });
        }

        private void BuildVisuals(int seed)
        {
            visualRoot = new GameObject("WardenLavaVisuals", typeof(Grid)); visualRoot.transform.SetParent(transform, false);
            var reference = mapBounds.GetComponentInChildren<TilemapRenderer>();
            var baseOrder = reference != null ? reference.sortingOrder : -100;
            var world = mapBounds.WorldArea;
            var floor = Layer("AshGround", world.min, reference, baseOrder + 2);
            var moss = Layer("DeadMoss", world.min, reference, baseOrder + 3);
            var slate = Layer("BrokenSlate", world.min, reference, baseOrder + 4);
            var molten = Layer("Lava", playable.min, reference, baseOrder + 12); // 보스 필드의 어두운 덮개(+11) 위(#636)
            var random = new System.Random(seed);
            var width = Mathf.CeilToInt(world.width); var height = Mathf.CeilToInt(world.height);
            var offset = (seed & 65535) * .017f;
            bool HasMoss(int x, int y) => Mathf.PerlinNoise(x * .13f + offset, y * .13f + 31) > .65f;
            bool HasSlate(int x, int y) => Mathf.PerlinNoise(x * .22f + 83, y * .22f + offset) > .72f;
            for (var y = 0; y < height; y++) for (var x = 0; x < width; x++)
            {
                if (hunterMode)
                {
                    Put(floor, x, y, hunterArt.ground[(15 - y % 16) * 16 + x % 16]);
                    continue;
                }
                Put(floor, x, y, art.ground[random.Next(4)]);
                if (HasMoss(x, y)) Put(moss, x, y, art.mossByMask[Mask(x, y, HasMoss)]);
                if (HasSlate(x, y)) Put(slate, x, y, art.slateByMask[Mask(x, y, HasSlate)]);
            }
            if (art.moltenMaterial == null || art.basaltMaterial == null) throw new InvalidOperationException("Organic lava materials are missing. Install Warden v2 materials.");
            var atlas = hunterMode ? LavaRiftRasterizer.BakeHunter(Layout, hunterArt.moltenMaterial, hunterArt.bankMaterial)
                : LavaRiftRasterizer.Bake(Layout, art.moltenMaterial, art.basaltMaterial);
            generatedArt.Add(atlas);
            var pixels = atlas.GetPixels32();
            for (var y = 0; y < Layout.Height; y++) for (var x = 0; x < Layout.Width; x++)
            {
                var painted = false;
                for (var py = 0; py < 32 && !painted; py++) for (var px = 0; px < 32; px++)
                    if (pixels[(y * 32 + py) * atlas.width + x * 32 + px].a > 0) { painted = true; break; }
                if (!painted) continue;
                var sprite = Sprite.Create(atlas, new Rect(x * 32, y * 32, 32, 32), new Vector2(.5f, .5f), 32, 0, SpriteMeshType.FullRect);
                sprite.name = "Rift_" + x + "_" + y; sprite.hideFlags = HideFlags.DontSave; generatedArt.Add(sprite);
                Put(molten, x, y, sprite);
            }
            var selectedLandmarks = art.landmarks;
            if (hunterMode)
            {
                var items = new List<WardenLavaArt.Landmark>();
                void Add(string key, float x, float y)
                {
                    var sprite = hunterArt.Find(key);
                    if (sprite != null) items.Add(new WardenLavaArt.Landmark { sprite = sprite, normalizedPosition = new Vector2(x, y) });
                }
                Add("furnace", .92f, .86f); Add("cage", .90f, .08f);
                foreach (var x in new[] { .025f, .975f }) foreach (var y in new[] { .015f, .91f }) Add("scythe_pillar", x, y);
                for (var x = .06f; x < .96f; x += .04f) { Add("boundary_rock_a", x, .015f); Add("boundary_rock_b", x, .97f); }
                for (var y = .06f; y < .94f; y += .05f) { Add("boundary_rock_b", .01f, y); Add("boundary_rock_a", .99f, y); }
                Add("chain", .10f, .85f); Add("charred_log", .10f, .12f);
                selectedLandmarks = items.ToArray();
            }
            foreach (var item in selectedLandmarks)
            {
                var go = new GameObject(item.sprite.name); go.transform.SetParent(visualRoot.transform, false);
                go.transform.position = new Vector3(Mathf.Lerp(playable.xMin, playable.xMax, item.normalizedPosition.x), Mathf.Lerp(playable.yMin, playable.yMax, item.normalizedPosition.y));
                var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = item.sprite;
                renderer.sharedMaterial = hunterMode ? hunterArt.spriteMaterial : reference != null ? reference.sharedMaterial : null;
                renderer.sortingLayerID = reference != null ? reference.sortingLayerID : 0; renderer.sortingOrder = -70;
                renderer.spriteSortPoint = SpriteSortPoint.Pivot; renderer.enabled = false; landmarks.Add(renderer);
            }
        }

        private static int Mask(int x, int y, Func<int, int, bool> contains)
        {
            var m = 0;
            if (contains(x, y + 1)) m |= 1; if (contains(x + 1, y + 1)) m |= 2;
            if (contains(x + 1, y)) m |= 4; if (contains(x + 1, y - 1)) m |= 8;
            if (contains(x, y - 1)) m |= 16; if (contains(x - 1, y - 1)) m |= 32;
            if (contains(x - 1, y)) m |= 64; if (contains(x - 1, y + 1)) m |= 128;
            return LavaTileGeometry.NormalizeMask(m);
        }

        private void UpdateVisuals()
        {
            if (visualRoot == null || theme == null) return;
            if (hunterMode)
            {
                // Hunter lava is shown over the whole arena; the first-boss theme mask does not apply.
                if (!refreshVisuals) return;
                for (var i = 0; i < cells.Count; i++)
                {
                    var cell = cells[i]; if (cell.Visible) continue;
                    cell.Map.SetColor(cell.Cell, cell.Map.name == "AshGround" ? new Color(.5f, .5f, .5f, 1) : Color.white);
                    cell.Visible = true; cells[i] = cell;
                }
                foreach (var renderer in landmarks) renderer.enabled = true;
                refreshVisuals = false; return;
            }
            var completing = wasTransitioning && !theme.IsTransitioning;
            wasTransitioning = theme.IsTransitioning;
            if (suppressed && resumeRequested && theme.ActiveThemeIndex == 0 && boss != null)
            {
                var health = boss.GetComponent<EnemyHealth>();
                if (health != null && health.IsAlive) { suppressed = false; DamageActive = true; exposure.Reset(); refreshVisuals = true; }
            }
            if (!DamageActive && !suppressed && !theme.IsTransitioning && theme.ActiveThemeIndex != 0) { ResetMap(); return; }
            if (!refreshVisuals && !completing && !theme.IsTransitioning && lastStableTheme == theme.ActiveThemeIndex) return;
            for (var i = 0; i < cells.Count; i++)
            {
                var cell = cells[i]; var visible = theme.IsThemeVisibleAt(0, cell.World);
                if (visible == cell.Visible) continue;
                cell.Map.SetColor(cell.Cell, visible ? Color.white : Color.clear); cell.Visible = visible; cells[i] = cell;
            }
            foreach (var renderer in landmarks) renderer.enabled = theme.IsThemeVisibleAt(0, renderer.transform.position);
            refreshVisuals = false; lastStableTheme = theme.ActiveThemeIndex;
        }
    }
}
