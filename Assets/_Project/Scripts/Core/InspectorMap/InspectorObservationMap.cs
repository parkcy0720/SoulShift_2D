using System;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.HunterMapChange;
using SoulShift.Integration;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.InspectorMap
{
    /// <summary>
    /// #549 scene adapter. Existing themes own transition geometry, #547 owns effect lifetime.
    /// #552: also the Hunter map handle for platforms. Activate/Deactivate show the whole arena as the platform map and run the same
    /// 28 sensors for the Soul Hunter fight; the boss-theme mask and the Inspector-only lifetime rules do not apply there.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class InspectorObservationMap : MonoBehaviour, IHunterMapHandle, IHunterMapRevealable
    {
        [SerializeField] private InspectorMapArt art;
        [SerializeField] private InspectorMapArt hunterArt;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private BossMapThemeController theme;
        [SerializeField] private BossDirector bossDirector;
        [SerializeField] private GameFlow flow;
        [SerializeField] private PlayerStateController player;
        private BossArrivalSequence arrival;
        private MapEffectHost host;
        private InspectorMapVisuals visuals;
        private InspectorPlateEffect effect;
        private EnemyHealth bossHealth;
        private BossEntrance entrance;
        private GameObject owningBoss;
        private int entrySeed;
        private bool bound, started, transitionHeld, hunterMode;
        private EnemyBrain2D hunterBrain;
        private readonly object transitionHolder = new object();

        public MapEffectMap Map => MapEffectMap.Platform;

        /// <summary>플레이어가 발판을 밟아 작동시킨 순간. 값은 밟은 자리. 효과음을 연결하는 곳이다(#636, 사운드는 C).</summary>
        public event Action<Vector2> PlateStepped;

        // 밟은 순간의 짧은 화면 흔들림(#636). 알림은 효과음 연결 지점이기도 하다.
        private void OnPlateStepped(Vector2 at)
        {
            var shake = FindFirstObjectByType<CameraShake>();
            if (shake != null) shake.Shake(ShakeLevel.Light);
            PlateStepped?.Invoke(at);
        }
        /// <summary>True while the Hunter map change owns the platforms (Hunter mode on and the effect exists).</summary>
        public bool IsActive => hunterMode && effect != null;

        /// <summary>Turns platforms on for the Hunter fight over the whole current arena. No-op when already active.</summary>
        public void Activate()
        {
            if (hunterMode) return;
            Bind();
            if (!IsConfigured || mapBounds == null || theme == null || player == null || host == null)
                throw new InvalidOperationException("Hunter platforms require art, map bounds, the map theme controller, player and the map effect host.");
            ResetMap();
            if (hunterArt == null || !hunterArt.Validate(out _))
                throw new InvalidOperationException("Install the dedicated Hunter platform art before activating Hunter mode.");
            hunterMode = true;
            try
            {
                hunterBrain = FindHunter();
                visuals = new InspectorMapVisuals(transform, mapBounds, theme, hunterArt, new Color(.75f, .75f, .75f, 1));
                visuals.ShowAll();
                entrySeed = Environment.TickCount;
                host.Manager.Register(MapEffectMap.Platform, CreatePlatformEffect);
                if (host.Manager.Map == MapEffectMap.Platform) host.Manager.ClearMap();
                host.Manager.SetMap(MapEffectMap.Platform);
            }
            catch { ResetMap(); throw; }
        }

        /// <summary>Removes the Hunter platforms (effect, speed boost, visuals). Safe when not active.</summary>
        public void Deactivate() { if (hunterMode) ResetMap(); }

        public Transform RevealRoot => transform;

        /// <summary>#552 확산 연출: 지금 바닥·소품 화면의 소유권을 넘긴다. 발판 효과는 Deactivate가 지운다.</summary>
        public HunterMapGhost DetachVisuals()
        {
            if (!hunterMode || visuals == null || visuals.Root == null) return null;
            var detached = visuals;
            visuals = null;
            return new HunterMapGhost(detached.Root, detached.Destroy);
        }

        // The final boss is the Soul Hunter; sensors speed it up. A missing hunter only disables the speed change.
        private static EnemyBrain2D FindHunter()
        {
            foreach (var actor in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
                if (actor.Definition != null && actor.Definition.Id == "boss.final" && actor.Health != null && actor.Health.IsAlive)
                { var brain = actor.GetComponent<EnemyBrain2D>(); if (brain != null) return brain; }
            return null;
        }

        public bool IsConfigured => art != null && art.Validate(out _);
        public int PlateCount => effect != null ? effect.Positions.Count : 0;
        public float BoostRemaining => effect != null ? effect.BoostRemaining : 0f;
        public float SpeedMultiplier => effect != null ? effect.SpeedMultiplier : 1f;
        public int TriggerCount => effect != null ? effect.TriggerCount : 0;
        public Vector2[] PlatePositions
        {
            get
            {
                if (effect == null) return Array.Empty<Vector2>();
                var result = new Vector2[effect.Positions.Count];
                for (var i = 0; i < result.Length; i++) result[i] = effect.Positions[i];
                return result;
            }
        }

        private void Start() { started = true; Bind(); Resynchronize(); }
        private void OnEnable() { if (started) { Bind(); Resynchronize(); } }
        private void Bind()
        {
            if (bound) return;
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (theme == null) theme = FindFirstObjectByType<BossMapThemeController>();
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (flow == null) flow = GameFlow.Instance;
            if (player == null) player = FindFirstObjectByType<PlayerStateController>();
            arrival = FindFirstObjectByType<BossArrivalSequence>();
            host = MapEffectHost.Instance;
            if (bossDirector != null) { bossDirector.BossSpawned += Spawned; bossDirector.BossDefeated += Defeated; }
            if (flow != null) { flow.RunResetRequested += ResetMap; flow.StateChanged += StateChanged; }
            bound = true;
        }

        private void Resynchronize()
        {
            if (!IsConfigured || theme == null || theme.ActiveThemeIndex != 1 || flow == null ||
                (!flow.IsPlaying && flow.State != GameState.Pause)) return;
            foreach (var actor in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
                if (actor.Definition == art.inspectorEnemy && actor.Health != null && actor.Health.IsAlive)
                { ActivateForBoss(actor.gameObject, Environment.TickCount); return; }
        }

        private void Spawned(int index, GameObject boss)
        {
            if (hunterMode) return;
            if (index == 1) ActivateForBoss(boss, Environment.TickCount);
            else { ClearGameplay(); owningBoss = null; bossHealth = null; entrance = null; }
        }
        private void Defeated(int index, int coin, int hp)
        {
            if (hunterMode) { if (index == 2) Deactivate(); return; }
            if (index == 1) { ClearGameplay(); owningBoss = null; bossHealth = null; entrance = null; }
        }
        private void StateChanged(GameState before, GameState after)
        {
            // #781: 게임 오버·클리어 때는 맵을 그대로 두고 그 위에 창만 띄운다. 초기화는 다시 시작(RunResetRequested)과 타이틀(Start)에서 한다.
            if (after == GameState.Start) ResetMap();
        }

        public void ActivateForBoss(GameObject boss, int seed)
        {
            Bind();
            if (!IsConfigured || mapBounds == null || theme == null || player == null || boss == null)
                throw new InvalidOperationException("Inspector map requires art, map bounds, theme, player and boss.");
            ResetMap();
            owningBoss = boss; entrySeed = seed;
            bossHealth = boss.GetComponent<EnemyHealth>();
            entrance = boss.GetComponent<BossEntrance>();
            var brain = boss.GetComponent<EnemyBrain2D>();
            if (brain == null) throw new InvalidOperationException("Inspector map requires the boss movement component.");
            visuals = new InspectorMapVisuals(transform, mapBounds, theme, art);
            host.HoldTransition(transitionHolder); transitionHeld = true;
            host.Manager.Register(MapEffectMap.Platform, CreatePlatformEffect);
            // Clear a stale Platform entry so late reactivation creates this owner's effect.
            if (host.Manager.Map == MapEffectMap.Platform) host.Manager.ClearMap();
            host.Manager.SetMap(MapEffectMap.Platform);
            SyncPause();
            RefreshVisuals();
        }

        // The factory owns a boss binding, not a mutable current-effect variable. It can create
        // a fresh effect when #552 or a tool returns to Platform after another map removed it.
        private IMapEffect CreatePlatformEffect()
        {
            if (hunterMode)
            {
                if (this == null || !isActiveAndEnabled || player == null || mapBounds == null || visuals == null) return null;
                effect = new InspectorPlateEffect(transform, player, hunterBrain, hunterArt, mapBounds.PlayableArea, entrySeed++,
                    visuals.Material, visuals.SortingLayer, visuals.PlateOrder, visuals.CanPlaceSensor);
                effect.Stepped += OnPlateStepped;
                return effect;
            }
            if (this == null || !isActiveAndEnabled || owningBoss == null || !owningBoss.activeInHierarchy ||
                bossHealth == null || !bossHealth.IsAlive || player == null || mapBounds == null || theme == null) return null;
            if (visuals == null) visuals = new InspectorMapVisuals(transform, mapBounds, theme, art);
            effect = new InspectorPlateEffect(transform, player, owningBoss.GetComponent<EnemyBrain2D>(), art,
                mapBounds.PlayableArea, entrySeed++, visuals.Material, visuals.SortingLayer, visuals.PlateOrder, visuals.CanPlaceSensor);
            effect.Stepped += OnPlateStepped;
            return effect;
        }

        private void Update()
        {
            if (effect == null) return;
            if (hunterMode)
            {
                // Another map replaced ours (or the host cleared it): drop the platform art with it.
                if (host == null || !ReferenceEquals(host.Manager.ActiveEffect, effect)) ResetMap();
                else SyncPause();
                return;
            }
            if (owningBoss == null || !owningBoss.activeInHierarchy || bossHealth == null || !bossHealth.IsAlive)
            { ResetMap(); return; }
            if (theme == null || theme.ActiveThemeIndex != 1 || host == null || !ReferenceEquals(host.Manager.ActiveEffect, effect))
            { ClearGameplay(); return; }
            SyncPause();
        }

        private void SyncPause()
        {
            if (effect == null || host == null) return;
            // Hunter mode has no boss-theme transition, arrival cutscene or boss entrance: only the game flow pauses it.
            var paused = !isActiveAndEnabled || flow != null && !flow.IsPlaying || Time.timeScale <= 0f ||
                !hunterMode && (theme == null || theme.IsTransitioning || arrival != null && arrival.IsCinematic || entrance != null && entrance.IsPlaying);
            if (paused && !transitionHeld) { host.HoldTransition(transitionHolder); transitionHeld = true; }
            else if (!paused && transitionHeld) { host.ReleaseTransition(transitionHolder); transitionHeld = false; }
        }

        private void LateUpdate()
        {
            RefreshVisuals();
            if (!hunterMode && effect == null && visuals != null && theme != null && !theme.IsTransitioning && theme.ActiveThemeIndex != 1)
            { visuals.Destroy(); visuals = null; }
        }

        private void RefreshVisuals()
        {
            if (hunterMode)
            {
                visuals?.ShowAll();
                effect?.UpdateVisibility(point => true);
                return;
            }
            visuals?.Refresh();
            if (effect != null && theme != null) effect.UpdateVisibility(point => theme.IsThemeVisibleAt(1, point));
        }

        // Public deterministic entry point for tests/tools; the shared host drives ordinary gameplay.
        public void Advance(float seconds)
        {
            SyncPause();
            if (host != null && !host.Manager.IsPaused) effect?.Tick(seconds);
            RefreshVisuals();
        }

        public void ClearGameplay()
        {
            if (effect != null && host != null && ReferenceEquals(host.Manager.ActiveEffect, effect)) host.Manager.ClearMap();
            else effect?.Remove();
            effect = null;
            if (host != null && transitionHeld) host.ReleaseTransition(transitionHolder);
            transitionHeld = false;
        }

        public void ResetMap()
        { hunterMode = false; hunterBrain = null; ClearGameplay(); visuals?.Destroy(); visuals = null; owningBoss = null; bossHealth = null; entrance = null; }

        private void OnDisable()
        {
            if (bound)
            {
                if (bossDirector != null) { bossDirector.BossSpawned -= Spawned; bossDirector.BossDefeated -= Defeated; }
                if (flow != null) { flow.RunResetRequested -= ResetMap; flow.StateChanged -= StateChanged; }
            }
            bound = false; ResetMap();
        }
    }
}
