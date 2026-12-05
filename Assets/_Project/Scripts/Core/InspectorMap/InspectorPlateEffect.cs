using System;
using System.Collections.Generic;
using SoulShift.Enemies;
using SoulShift.MapEffects;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.InspectorMap
{
    /// <summary>Platform lifetime owned by the shared #547 manager. No physics obstacles.</summary>
    public sealed class InspectorPlateEffect : IMapEffect
    {
        private readonly Transform parent;
        private readonly PlayerStateController player;
        private readonly EnemyBrain2D boss;
        private readonly InspectorMapArt art;
        private readonly Rect area;
        private readonly System.Random random;
        private readonly Material material;
        private readonly int sortingLayer, sortingOrder;
        private readonly Func<Vector2, bool> canPlace;
        private readonly List<Vector2> positions = new List<Vector2>();
        private readonly List<SpriteRenderer> plates = new List<SpriteRenderer>();
        private readonly InspectorPlateBoost boost = new InspectorPlateBoost();
        private IMapEffectContext context;
        private GameObject root;
        private bool paused;
        private float originalMultiplier = 1f, appliedMultiplier = 1f;
        private SpriteRenderer flash;
        private float flashRemaining;

        /// <summary>밟은 자리 표시 전체 시간(초). 앞쪽 PressingSeconds는 '눌리는 중', 나머지는 '눌림' 그림이다(#770).
        /// 0.18초(0.06+0.12)는 너무 빨라 잘 안 보여서 2배로 늘렸다(0.12+0.24, D 2026-12-05).</summary>
        public const float FlashSeconds = .36f;
        public const float PressingSeconds = .12f;
        private InspectorPlateStepFx step;

        /// <summary>발판이 작동한 순간. 값은 밟은 자리(#636).</summary>
        public event Action<Vector2> Stepped;

        public IReadOnlyList<Vector2> Positions => positions;
        public float BoostRemaining => boost.Remaining;
        public float SpeedMultiplier => boost.Multiplier;
        public int TriggerCount { get; private set; }

        public InspectorPlateEffect(Transform owner, PlayerStateController target, EnemyBrain2D actor,
            InspectorMapArt settings, Rect bounds, int seed, Material groundMaterial, int layer, int order, Func<Vector2, bool> visibleGround)
        {
            parent = owner; player = target; boss = actor; art = settings; area = bounds;
            random = new System.Random(seed); material = groundMaterial; sortingLayer = layer; sortingOrder = order;
            canPlace = visibleGround;
        }

        public void Apply(IMapEffectContext value)
        {
            Remove(); context = value; paused = false; TriggerCount = 0;
            originalMultiplier = boss != null ? boss.MapMoveSpeedMultiplier : 1f;
            appliedMultiplier = originalMultiplier;
            root = new GameObject("InspectorSensorPlates"); root.transform.SetParent(parent, false);
            for (var i = 0; i < InspectorPlateBoost.PlateCount; i++)
            {
                positions.Add(FindSpawn(-1));
                var renderer = Renderer("Sensor_" + i, art.plateDormant);
                renderer.transform.position = positions[i];
                plates.Add(renderer);
            }
            flash = Renderer("ConsumedSensorFlash", art.plateActive); flash.enabled = false;
            step = new InspectorPlateStepFx(root.transform, player != null ? player.transform : null, art.stepAlert,
                material, sortingLayer, sortingOrder + 2);
        }

        private SpriteRenderer Renderer(string name, Sprite sprite)
        {
            var go = art.sensorPrefab != null && name.StartsWith("Sensor_", StringComparison.Ordinal)
                ? UnityEngine.Object.Instantiate(art.sensorPrefab) : new GameObject(name);
            go.name = name; go.transform.SetParent(root.transform, false);
            var renderer = go.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material; renderer.sortingLayerID = sortingLayer; renderer.sortingOrder = sortingOrder;
            foreach (var child in go.GetComponentsInChildren<SpriteRenderer>())
            {
                if (child == renderer) continue;
                child.sharedMaterial = material; child.sortingLayerID = sortingLayer;
                child.sortingOrder = sortingOrder + (child.name == "Halo" ? -1 : 1);
            }
            // 40px art spans 1.25 units, matching the 1.2-unit trigger diameter.
            renderer.transform.localScale = Vector3.one * (InspectorPlateBoost.Radius * 2f / sprite.bounds.size.x);
            return renderer;
        }

        public void Tick(float seconds)
        {
            if (paused || context == null || seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            boost.Advance(seconds);
            step?.Tick(seconds);
            if (flash != null && flashRemaining > 0f)
            {
                flashRemaining = Mathf.Max(0f, flashRemaining - seconds);
                flash.enabled = flashRemaining > 0f;
                flash.sprite = FlashSprite(flashRemaining);
            }
            if (player != null && !context.IsImmune)
            {
                var point = (Vector2)player.transform.position;
                for (var i = 0; i < positions.Count; i++)
                {
                    if ((point - positions[i]).sqrMagnitude > InspectorPlateBoost.Radius * InspectorPlateBoost.Radius) continue;
                    if (!boost.TryTrigger(context.CurrentBody)) break;
                    var consumed = positions[i];
                    positions[i] = FindSpawn(i);
                    plates[i].transform.position = positions[i];
                    if (flash != null)
                    {
                        flash.transform.position = consumed; flashRemaining = FlashSeconds; flash.enabled = true;
                        flash.sprite = FlashSprite(flashRemaining);
                    }
                    TriggerCount++;
                    step?.Play(consumed);
                    Stepped?.Invoke(consumed);
                    // A single point cannot touch other plates (spawn spacing > trigger diameter).
                    break;
                }
            }
            ApplyMultiplier();
        }

        // 밟은 직후 PressingSeconds 동안은 '눌리는 중', 그 뒤로는 '눌림' 그림. 눌리는 중 그림이 없으면 눌림만 보인다.
        private Sprite FlashSprite(float remaining) =>
            art.platePressing != null && FlashSeconds - remaining < PressingSeconds ? art.platePressing : art.plateActive;

        /// <summary>밟은 자리 표시가 지금 보이는 그림. 보이지 않으면 null. 시험용.</summary>
        public Sprite FlashShown => flash != null && flash.enabled ? flash.sprite : null;

        private void ApplyMultiplier()
        {
            if (boss == null) return;
            appliedMultiplier = originalMultiplier * boost.Multiplier;
            boss.MapMoveSpeedMultiplier = appliedMultiplier;
        }

        private Vector2 FindSpawn(int replacing)
        {
            var margin = InspectorPlateBoost.Radius + .1f;
            if (area.width < margin * 2f || area.height < margin * 2f)
                throw new InvalidOperationException("Platform area is too small.");
            bool Allowed(Vector2 candidate)
            {
                if (canPlace != null && !canPlace(candidate)) return false;
                if (player != null && (candidate - (Vector2)player.transform.position).sqrMagnitude < 4f) return false;
                for (var i = 0; i < positions.Count; i++)
                    if ((candidate - positions[i]).sqrMagnitude < 2.25f) return false;
                var hits = Physics2D.OverlapCircleAll(candidate, InspectorPlateBoost.Radius, LayerMask.GetMask("Obstacle", "MapBoundary"));
                foreach (var hit in hits) if (hit.enabled && !hit.isTrigger) return false;
                return true;
            }
            Vector2 Point(float x, float y) => new Vector2(Mathf.Lerp(area.xMin + margin, area.xMax - margin, x),
                Mathf.Lerp(area.yMin + margin, area.yMax - margin, y));
            for (var i = 0; i < 256; i++)
            {
                var candidate = Point((float)random.NextDouble(), (float)random.NextDouble());
                if (Allowed(candidate)) return candidate;
            }
            // Bounded fallback; no unbounded random loop when props occupy an area.
            for (var y = .05f; y < 1f; y += .05f) for (var x = .05f; x < 1f; x += .05f)
            { var candidate = Point(x, y); if (Allowed(candidate)) return candidate; }
            throw new InvalidOperationException("No safe non-overlapping platform position remains.");
        }

        public void UpdateVisibility(Func<Vector2, bool> visible)
        {
            for (var i = 0; i < plates.Count; i++) if (plates[i] != null)
                foreach (var renderer in plates[i].GetComponentsInChildren<SpriteRenderer>()) renderer.enabled = visible(positions[i]);
            if (flash != null) flash.enabled = flashRemaining > 0f && visible(flash.transform.position);
        }

        public void Pause() => paused = true;
        public void Resume() => paused = false;
        public void Remove()
        {
            boost.Reset();
            // Release only the value this effect owns; don't overwrite a later independent writer.
            if (boss != null && Mathf.Approximately(boss.MapMoveSpeedMultiplier, appliedMultiplier))
                boss.MapMoveSpeedMultiplier = originalMultiplier;
            context = null; positions.Clear(); plates.Clear(); flash = null; flashRemaining = 0f; step = null;
            if (root != null) { root.SetActive(false); Destroy(root); root = null; }
        }

        private static void Destroy(UnityEngine.Object value)
        { if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); }
    }
}
