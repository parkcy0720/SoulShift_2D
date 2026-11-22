using System;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.InspectorMap
{
    /// <summary>#549 scene adapter. Existing themes own transition geometry, #547 owns effect lifetime.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class InspectorObservationMap : MonoBehaviour
    {
        [SerializeField] private InspectorMapArt art;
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
        private bool bound, started, transitionHeld;
        private readonly object transitionHolder = new object();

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
            if (index == 1) ActivateForBoss(boss, Environment.TickCount);
            else { ClearGameplay(); owningBoss = null; bossHealth = null; entrance = null; }
        }
        private void Defeated(int index, int coin, int hp)
        { if (index == 1) { ClearGameplay(); owningBoss = null; bossHealth = null; entrance = null; } }
        private void StateChanged(GameState before, GameState after)
        { if (after == GameState.Start || after == GameState.GameOver || after == GameState.Clear) ResetMap(); }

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
            if (this == null || !isActiveAndEnabled || owningBoss == null || !owningBoss.activeInHierarchy ||
                bossHealth == null || !bossHealth.IsAlive || player == null || mapBounds == null || theme == null) return null;
            if (visuals == null) visuals = new InspectorMapVisuals(transform, mapBounds, theme, art);
            effect = new InspectorPlateEffect(transform, player, owningBoss.GetComponent<EnemyBrain2D>(), art,
                mapBounds.PlayableArea, entrySeed++, visuals.Material, visuals.SortingLayer, visuals.PlateOrder, visuals.CanPlaceSensor);
            return effect;
        }

        private void Update()
        {
            if (effect == null) return;
            if (owningBoss == null || !owningBoss.activeInHierarchy || bossHealth == null || !bossHealth.IsAlive)
            { ResetMap(); return; }
            if (theme == null || theme.ActiveThemeIndex != 1 || host == null || !ReferenceEquals(host.Manager.ActiveEffect, effect))
            { ClearGameplay(); return; }
            SyncPause();
        }

        private void SyncPause()
        {
            if (effect == null || host == null) return;
            var paused = !isActiveAndEnabled || flow != null && !flow.IsPlaying || Time.timeScale <= 0f ||
                theme == null || theme.IsTransitioning || arrival != null && arrival.IsCinematic || entrance != null && entrance.IsPlaying;
            if (paused && !transitionHeld) { host.HoldTransition(transitionHolder); transitionHeld = true; }
            else if (!paused && transitionHeld) { host.ReleaseTransition(transitionHolder); transitionHeld = false; }
        }

        private void LateUpdate()
        {
            RefreshVisuals();
            if (effect == null && visuals != null && theme != null && !theme.IsTransitioning && theme.ActiveThemeIndex != 1)
            { visuals.Destroy(); visuals = null; }
        }

        private void RefreshVisuals()
        {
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
        { ClearGameplay(); visuals?.Destroy(); visuals = null; owningBoss = null; bossHealth = null; entrance = null; }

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
