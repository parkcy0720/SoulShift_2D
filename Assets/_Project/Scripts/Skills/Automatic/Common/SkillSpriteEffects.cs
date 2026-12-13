using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// Presentation-only timed sprites owned by one skill. They never affect damage, advance only
    /// from the skill's AdvanceEffects (so a paused source freezes them) and are removed by Clear.
    /// </summary>
    internal sealed class SkillSpriteEffects
    {
        private readonly List<Entry> entries = new List<Entry>();
        public int Count => entries.Count;

        /// <summary>Moves from start to end (optional upward arc), scaling between sizes, optionally fading out.</summary>
        public void Spawn(Sprite sprite, Transform owner, Vector2 start, Vector2 end, float startSize,
            float endSize, float duration, float angle = 0f, float arcHeight = 0f, bool fadeOut = true,
            int sortingOrder = 10, float heightMultiplier = 1f)
        {
            if (sprite == null || owner == null || !Positive(duration) || !Positive(startSize)
                || !Positive(endSize)) return;
            var obj = new GameObject("Skill Effect " + sprite.name);
            if (owner.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
            obj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            var entry = new Entry
            {
                Renderer = renderer, Start = start, End = end, Z = owner.position.z, StartSize = startSize,
                EndSize = endSize, Duration = duration, ArcHeight = arcHeight, FadeOut = fadeOut,
                Bounds = sprite.bounds.size, HeightMultiplier = heightMultiplier
            };
            Apply(entry);
            entries.Add(entry);
        }

        public void Advance(float deltaTime)
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                entry.Elapsed += deltaTime;
                if (entry.Renderer == null || entry.Elapsed >= entry.Duration)
                {
                    entries.RemoveAt(i);
                    Remove(entry.Renderer);
                    continue;
                }
                entries[i] = entry;
                Apply(entry);
            }
        }

        public void Clear()
        {
            foreach (var entry in entries) Remove(entry.Renderer);
            entries.Clear();
        }

        /// <summary>Sizes a persistent skill-owned sprite to a world diameter.</summary>
        internal static void Fit(Transform target, Sprite sprite, float size)
        {
            if (target == null || sprite == null || !Positive(size)) return;
            var bounds = sprite.bounds.size;
            target.localScale = new Vector3(bounds.x > 0f ? size / bounds.x : 1f,
                bounds.y > 0f ? size / bounds.y : 1f, 1f);
        }

        internal static void Remove(Component component)
        {
            if (component == null) return;
            var obj = component.gameObject;
            obj.SetActive(false);
            if (Application.isPlaying) Object.Destroy(obj); else Object.DestroyImmediate(obj);
        }

        private static void Apply(Entry entry)
        {
            if (entry.Renderer == null) return;
            var t = Mathf.Clamp01(entry.Elapsed / entry.Duration);
            var p = Vector2.Lerp(entry.Start, entry.End, t);
            p.y += entry.ArcHeight * 4f * t * (1f - t);
            var transform = entry.Renderer.transform;
            transform.position = new Vector3(p.x, p.y, entry.Z);
            var size = Mathf.Lerp(entry.StartSize, entry.EndSize, t);
            transform.localScale = new Vector3(entry.Bounds.x > 0f ? size / entry.Bounds.x : 1f,
                entry.Bounds.y > 0f ? size * entry.HeightMultiplier / entry.Bounds.y : 1f, 1f);
            // Hold full opacity for the first 60%, then fade out.
            entry.Renderer.color = new Color(1f, 1f, 1f, !entry.FadeOut || t < .6f ? 1f : 1f - (t - .6f) / .4f);
        }

        private static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private struct Entry
        {
            public SpriteRenderer Renderer;
            public Vector2 Start, End;
            public Vector3 Bounds;
            public float Z, StartSize, EndSize, Duration, ArcHeight, Elapsed, HeightMultiplier;
            public bool FadeOut;
        }
    }
}
