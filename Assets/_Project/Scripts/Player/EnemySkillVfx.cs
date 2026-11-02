using System;
using UnityEngine;

namespace SoulShift.Player
{
    public enum EnemySkillVfxKind
    {
        GhostSwords, SwordWave, SwordRain, ChainLightning, WanderingEmber, FrostField,
        FourWayDaggers, ShadowPursuit, DeathMark, EarthPulse, SeismicDrop, BoulderThrow
    }

    /// <summary>피해·충돌·AI를 포함하지 않는 재사용 가능한 스킬 연출 시퀀스.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemySkillVfx : MonoBehaviour
    {
        [SerializeField] private EnemySkillVfxKind kind;
        [SerializeField] private Sprite primary;
        [SerializeField] private Sprite secondary;
        [SerializeField] private Sprite warning;
        [SerializeField] private Material material;
        [SerializeField, Min(0.1f)] private float duration = 4f;
        [SerializeField] private bool loop;
        [SerializeField] private bool playOnEnable = true;
        [SerializeField] private int sortingOrder = -10;
        [SerializeField] private Vector2[] targetOffsets = { new Vector2(2, 0), new Vector2(2.3f, 0.7f), new Vector2(1.5f, -0.65f) };
        [SerializeField, HideInInspector] private SpriteRenderer[] particles = Array.Empty<SpriteRenderer>();
        private MaterialPropertyBlock[] properties;
        private float elapsed;
        private bool playing;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Vector2 Feet = new Vector2(0, -0.4f);
        public EnemySkillVfxKind Kind => kind;
        public int ActiveSpriteCount { get; private set; }
        public bool IsPlaying => playing;
        public float Duration => duration;
        public Sprite Primary => primary;

        public void Configure(EnemySkillVfxKind value, Sprite main, Sprite extra, Sprite telegraph, Material shared)
        {
            kind = value; primary = main; secondary = extra; warning = telegraph; material = shared;
            loop = kind == EnemySkillVfxKind.GhostSwords;
        }

        public void SetTargetWorld(int index, Vector2 position)
        {
            if (index < 0 || index >= targetOffsets.Length) throw new ArgumentOutOfRangeException(nameof(index));
            targetOffsets[index] = transform.InverseTransformPoint(position);
        }

        public void Play() { elapsed = 0; playing = true; Sample(0); }
        public void Stop() { playing = false; Hide(); }
        private void OnEnable() { if (playOnEnable) Play(); }
        private void OnDisable() => Stop();
        private void Update()
        {
            if (!playing || Time.timeScale <= 0) return;
            elapsed += Time.deltaTime;
            float t = elapsed / Mathf.Max(0.1f, duration);
            if (!loop && t >= 1) { Stop(); return; }
            Sample(loop ? Mathf.Repeat(t, 1) : t);
        }

        private void EnsurePool()
        {
            if (particles == null || particles.Length != 32) particles = new SpriteRenderer[32];
            if (properties == null || properties.Length != 32) properties = new MaterialPropertyBlock[32];
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] == null)
                {
                    string childName = "VfxSprite_" + i.ToString("00");
                    var existing = transform.Find(childName);
                    var child = existing != null ? existing.gameObject : new GameObject(childName);
                    child.transform.SetParent(transform, false);
                    var renderer = child.GetComponent<SpriteRenderer>();
                    if (renderer == null) renderer = child.AddComponent<SpriteRenderer>();
                    particles[i] = renderer;
                }
                if (properties[i] == null) properties[i] = new MaterialPropertyBlock();
            }
        }

        private void Hide()
        {
            if (particles != null) foreach (var particle in particles) if (particle != null) particle.enabled = false;
            ActiveSpriteCount = 0;
        }

        private void Draw(int index, Sprite sprite, Vector2 position, Vector2 size, float angle, float alpha, int orderOffset = 0, bool shadow = false)
        {
            if (sprite == null || alpha <= 0.005f) return;
            var renderer = particles[index];
            renderer.enabled = true;
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.color = shadow ? new Color(0, 0, 0, Mathf.Clamp01(alpha)) : new Color(1, 1, 1, Mathf.Clamp01(alpha));
            renderer.sortingOrder = sortingOrder + orderOffset;
            renderer.transform.localPosition = position;
            renderer.transform.localRotation = Quaternion.Euler(0, 0, angle);
            var bounds = sprite.bounds.size;
            renderer.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, bounds.x), size.y / Mathf.Max(0.01f, bounds.y), 1);
            properties[index].SetTexture(MainTexId, sprite.texture);
            renderer.SetPropertyBlock(properties[index]);
            ActiveSpriteCount++;
        }

        private Vector2 Target(int index) => targetOffsets[index % targetOffsets.Length];
        private static Vector2 Direction(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        private static float Phase(float t, float start, float end) => t < start || t > end ? -1 : Mathf.InverseLerp(start, end, t);
        private static float Fade(float phase) => phase < 0 ? 0 : Mathf.Sin(phase * Mathf.PI);

        public void Sample(float normalizedTime)
        {
            EnsurePool();
            Hide();
            float t = Mathf.Clamp01(normalizedTime);
            switch (kind)
            {
                case EnemySkillVfxKind.GhostSwords:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = t * Mathf.PI * 4 + i * Mathf.PI * 2 / 3;
                        Draw(i, primary, Feet + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.65f), Vector2.one * 1.1f, a * Mathf.Rad2Deg, 0.95f);
                    }
                    break;
                case EnemySkillVfxKind.SwordWave:
                    for (int i = 0; i < 3; i++)
                    {
                        float p = Phase(t, 0.12f + i * 0.14f, 0.52f + i * 0.14f);
                        if (p < 0) continue;
                        var pos = new Vector2(Mathf.Lerp(0.15f, 2.5f, p), (i - 1) * 0.17f);
                        Draw(i, primary, pos, new Vector2(1.25f, 1.25f), 0, Fade(p));
                        Draw(i + 3, primary, pos - Vector2.right * 0.2f, Vector2.one * 1.1f, 0, Fade(p) * 0.25f, -1);
                    }
                    break;
                case EnemySkillVfxKind.SwordRain:
                    for (int i = 0; i < 3; i++)
                    {
                        float start = 0.16f + i * 0.2f;
                        var target = Target(i) + Feet;
                        float w = Phase(t, start - 0.1f, start + 0.1f);
                        Draw(i * 4, warning, target, Vector2.one * 0.85f, 0, Fade(w) * 0.6f, -20);
                        float p = Phase(t, start, start + 0.23f);
                        if (p >= 0) Draw(i * 4 + 1, primary, target + Vector2.up * Mathf.Lerp(1.15f, 0.48f, p), Vector2.one * 1.2f, 0, Mathf.Min(1, p * 6));
                        float hit = Phase(t, start + 0.21f, start + 0.38f);
                        Draw(i * 4 + 2, secondary, target, Vector2.one * (0.5f + Mathf.Max(0, hit)), 90, Fade(hit) * 0.85f);
                        Draw(i * 4 + 3, secondary, target, Vector2.one * (0.4f + Mathf.Max(0, hit) * 0.8f), -90, Fade(hit) * 0.7f);
                    }
                    break;
                case EnemySkillVfxKind.ChainLightning:
                    for (int i = 0; i < 3; i++)
                    {
                        float p = Phase(t, 0.12f + i * 0.16f, 0.33f + i * 0.16f);
                        if (p < 0) continue;
                        var a = i == 0 ? new Vector2(0, 0.2f) : Target(i - 1);
                        var b = Target(i);
                        var d = b - a;
                        float alpha = Fade(p) * (0.8f + 0.2f * Mathf.Sin(t * 180));
                        Draw(i, primary, (a + b) * 0.5f, new Vector2(d.magnitude * 1.08f, 0.8f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, alpha);
                        Draw(i + 3, primary, b, Vector2.one * 0.35f, t * 1000, Fade(p) * 0.8f);
                    }
                    break;
                case EnemySkillVfxKind.WanderingEmber:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = t * 8 + i * 2.094f;
                        var drift = new Vector2(0.35f + Mathf.Cos(a) * 0.55f, 0.3f + Mathf.Sin(a) * 0.35f);
                        float seek = Mathf.InverseLerp(0.48f, 0.72f, t);
                        var pos = Vector2.Lerp(drift, Target(0), seek);
                        float alive = Fade(Phase(t, 0.06f, 0.75f));
                        Draw(i, primary, pos, Vector2.one * (0.65f + 0.04f * Mathf.Sin(t * 70 + i)), 0, alive);
                        float burst = Phase(t, 0.7f, 0.94f);
                        Draw(i + 3, primary, Target(0) + Direction(i * 2.094f) * 0.15f, Vector2.one * (0.6f + Mathf.Max(0, burst) * 1.6f), i * 120, Fade(burst) * 0.65f);
                    }
                    break;
                case EnemySkillVfxKind.FrostField:
                    for (int i = 0; i < 3; i++)
                    {
                        float p = Phase(t, 0.1f + i * 0.08f, 0.95f);
                        if (p < 0) continue;
                        float size = Mathf.Lerp(0.4f, 2.1f, Mathf.Min(1, p * 5));
                        Draw(i, primary, Target(i) + Feet, Vector2.one * size, 0, Fade(p) * (0.65f + 0.08f * Mathf.Sin(t * 45)), -10);
                    }
                    break;
                case EnemySkillVfxKind.FourWayDaggers:
                    for (int i = 0; i < 4; i++)
                    {
                        float p = Phase(t, 0.18f, 0.72f);
                        if (p < 0) continue;
                        float a = i * Mathf.PI * 0.5f;
                        var d = Direction(a);
                        var pos = Feet + d * Mathf.Lerp(0.25f, 1.45f, p);
                        Draw(i, primary, pos, Vector2.one * 0.9f, a * Mathf.Rad2Deg, Fade(p));
                        Draw(i + 4, primary, pos - d * 0.18f, Vector2.one * 0.8f, a * Mathf.Rad2Deg, Fade(p) * 0.25f, -1);
                    }
                    break;
                case EnemySkillVfxKind.ShadowPursuit:
                    for (int i = 0; i < 3; i++)
                    {
                        float p = Phase(t, 0.12f + i * 0.24f, 0.35f + i * 0.24f);
                        if (p < 0) continue;
                        var from = i == 0 ? Vector2.zero : Target(i - 1);
                        var target = Target(i);
                        var pos = Vector2.Lerp(from, target, Mathf.Min(1, p * 3));
                        Draw(i * 3, primary, pos, Vector2.one * 1.3f, 0, Fade(p) * 0.9f);
                        Draw(i * 3 + 1, primary, pos - (target - from).normalized * 0.2f, Vector2.one * 1.25f, 0, Fade(p) * 0.22f, -1);
                        Draw(i * 3 + 2, secondary, target + Vector2.right * 0.1f, Vector2.one * 0.8f, -20, Fade(p));
                    }
                    break;
                case EnemySkillVfxKind.DeathMark:
                    for (int i = 0; i < 3; i++)
                    {
                        float mark = Phase(t, 0.08f + i * 0.06f, 0.61f);
                        Draw(i * 7, primary, Target(i) + Vector2.up * 0.58f, Vector2.one * (0.6f + 0.04f * Mathf.Sin(t * 35)), 0, Fade(mark));
                        float p = Phase(t, 0.61f, 0.95f);
                        if (p < 0) continue;
                        for (int j = 0; j < 6; j++)
                        {
                            float a = j * Mathf.PI / 3;
                            Draw(i * 7 + j + 1, secondary, Target(i) + Direction(a) * Mathf.Lerp(0.1f, 0.95f, p), Vector2.one * 0.65f, a * Mathf.Rad2Deg, Fade(p));
                        }
                    }
                    break;
                case EnemySkillVfxKind.EarthPulse:
                    for (int i = 0; i < 3; i++)
                    {
                        float p = Phase(t, 0.08f + i * 0.2f, 0.48f + i * 0.2f);
                        if (p < 0) continue;
                        Draw(i, primary, Feet, Vector2.one * Mathf.Lerp(0.35f, 3.1f, p), 0, Fade(p) * 0.8f, -10);
                    }
                    break;
                case EnemySkillVfxKind.SeismicDrop:
                    {
                        var center = Target(0) + Feet;
                        Draw(0, warning, center, Vector2.one * 1.5f, 0, Fade(Phase(t, 0.06f, 0.4f)) * 0.5f, -20);
                        float p = Phase(t, 0.4f, 0.76f);
                        Draw(1, primary, center, Vector2.one * (1.5f + Mathf.Max(0, p) * 1.3f), 0, Fade(p));
                        float ring = Phase(t, 0.42f, 0.94f);
                        Draw(2, secondary, center, Vector2.one * (0.4f + Mathf.Max(0, ring) * 2.7f), 0, Fade(ring) * 0.8f, -1);
                    }
                    break;
                case EnemySkillVfxKind.BoulderThrow:
                    for (int i = 0; i < 3; i++)
                    {
                        float start = 0.08f + i * 0.16f;
                        float p = Phase(t, start, start + 0.38f);
                        if (p >= 0)
                        {
                            var ground = Vector2.Lerp(Vector2.zero, Target(i), p);
                            Draw(i * 3, primary, ground + Feet, new Vector2(0.7f, 0.18f), 0, Fade(p) * 0.2f, -20, true);
                            var pos = ground + Vector2.up * (0.15f + Mathf.Sin(p * Mathf.PI) * 1.2f);
                            Draw(i * 3 + 1, primary, pos, Vector2.one * 0.85f, p * 280, Mathf.Min(1, p * 8));
                        }
                        float impact = Phase(t, start + 0.37f, start + 0.56f);
                        Draw(i * 3 + 2, secondary, Target(i) + Feet, Vector2.one * (0.7f + Mathf.Max(0, impact) * 1.3f), 0, Fade(impact) * 0.9f);
                    }
                    break;
            }
        }

        public Vector2 PreviewCasterOffset(float t)
        {
            if (kind != EnemySkillVfxKind.SeismicDrop || t < 0.08f) return Vector2.zero;
            if (t >= 0.4f) return Target(0);
            float p = Mathf.InverseLerp(0.08f, 0.4f, t);
            return Vector2.Lerp(Vector2.zero, Target(0), p) + Vector2.up * (Mathf.Sin(p * Mathf.PI) * 1.1f);
        }
    }
}
