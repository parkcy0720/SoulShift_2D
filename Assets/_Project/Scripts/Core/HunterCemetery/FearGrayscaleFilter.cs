using System.Collections.Generic;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.HunterCemetery
{
    /// <summary>
    /// #630 공포 묘지 회색 필터. 켜져 있는 동안 플레이어와 모든 적의 몸 스프라이트를 회색조 머티리얼로 바꾸고,
    /// 꺼지면(맵을 나가면) 원래 머티리얼로 되돌린다. 배경이 아니라 캐릭터 스프라이트에만 적용한다.
    /// 머티리얼 방식을 쓴 이유: 피격 점멸은 별도 덧그림 렌더러라 건드리지 않고, 영혼 상태 투명도·색은 정점 색으로 그대로 곱해지며,
    /// 얼리기 필터(FrozenSprite)와 같은 방식이라 구조에 가장 작게 맞는다. 기본 스프라이트 셰이더를 쓰는 렌더러만 바꾸므로
    /// 얼림·윤곽·표식 같은 특수 머티리얼은 그대로 둔다(그 머티리얼이 풀리면 다음 프레임에 다시 회색으로 덮는다).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FearGrayscaleFilter : MonoBehaviour
    {
        public const string ShaderResource = "FearGrayscaleSprite";
        private static readonly int GrayId = Shader.PropertyToID("_Gray");

        [SerializeField, Range(0f, 1f), Tooltip("0=원색, 1=완전한 회색조.")] private float strength = 1f;
        [SerializeField, Min(0.02f), Tooltip("새로 생긴 적을 찾는 간격(초). 이미 잡은 렌더러는 매 프레임 확인한다.")] private float scanInterval = .1f;

        private readonly Dictionary<SpriteRenderer, Material> originals = new Dictionary<SpriteRenderer, Material>();
        private readonly List<SpriteRenderer> dead = new List<SpriteRenderer>(), keys = new List<SpriteRenderer>();
        private PlayerStateController player;
        private Material gray;
        private float nextScan;
        private float fadeSeconds, fadeElapsed;

        public float Strength => strength;
        public int TrackedCount => originals.Count;
        /// <summary>지금 실제로 거는 세기(0~strength). 페이드 인 중에는 0에서 strength로 오른다.</summary>
        public float CurrentStrength => fadeSeconds > 0f ? strength * Mathf.Clamp01(fadeElapsed / fadeSeconds) : strength;
        public bool IsFading => fadeSeconds > 0f && fadeElapsed < fadeSeconds;
        public bool IsGrayed(SpriteRenderer renderer) => renderer != null && gray != null && renderer.sharedMaterial == gray;

        public void Configure(PlayerStateController target, float grayStrength)
        {
            player = target;
            strength = Mathf.Clamp01(grayStrength);
            fadeSeconds = fadeElapsed = 0f;
            if (gray != null) gray.SetFloat(GrayId, strength);
            nextScan = 0f;
        }

        /// <summary>#742: 세기를 0에서 strength까지 seconds(실시간) 동안 올린다. 0 이하면 바로 전체 세기. 켠 직후(<see cref="Configure"/> 뒤)에 부른다.</summary>
        public void BeginFadeIn(float seconds)
        {
            fadeSeconds = Mathf.Max(0f, seconds);
            fadeElapsed = 0f;
            if (gray != null) gray.SetFloat(GrayId, CurrentStrength);
        }

        private void OnEnable() => nextScan = 0f;
        private void OnDisable() => Restore();
        private void OnDestroy() => Restore();

        private void LateUpdate()
        {
            if (!EnsureMaterial()) return;
            if (IsFading)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                gray.SetFloat(GrayId, CurrentStrength);
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + scanInterval;
                Scan();
            }
            Enforce();
        }

        private bool EnsureMaterial()
        {
            if (gray != null) return true;
            var shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null || !shader.isSupported) return false;
            gray = new Material(shader) { name = "FearGrayscale (instance)", hideFlags = HideFlags.HideAndDontSave };
            gray.SetFloat(GrayId, CurrentStrength);
            return true;
        }

        private void Scan()
        {
            if (player == null) player = FindFirstObjectByType<PlayerStateController>();
            if (player != null) TrackRoot(player.transform);
            foreach (var enemy in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) TrackRoot(enemy.transform);
        }

        // 몸 스프라이트: 루트에 SpriteRenderer가 있으면 그것, 하위 "Visual"에 있으면 그것(CombatImpactFeedback.FindBodySprite와 같은 규칙).
        public void TrackRoot(Transform root)
        {
            TrackRenderer(root.GetComponent<SpriteRenderer>());
            var visual = root.Find("Visual");
            if (visual != null) TrackRenderer(visual.GetComponent<SpriteRenderer>());
        }

        private void TrackRenderer(SpriteRenderer renderer)
        {
            if (renderer == null || originals.ContainsKey(renderer)) return;
            originals.Add(renderer, null);
        }

        // 기본 스프라이트 머티리얼일 때만 바꾼다. 다른 효과가 특수 머티리얼을 쓰는 동안은 두고, 되돌려 놓으면 다시 덮는다.
        private void Enforce()
        {
            dead.Clear(); keys.Clear(); keys.AddRange(originals.Keys); // 순회 중 값을 바꾸지 않도록 키를 복사한다
            foreach (var renderer in keys)
            {
                if (renderer == null) { dead.Add(renderer); continue; }
                var current = renderer.sharedMaterial;
                if (current == gray || !IsDefaultSprite(current)) continue;
                originals[renderer] = current;
                renderer.sharedMaterial = gray;
            }
            foreach (var renderer in dead) originals.Remove(renderer);
        }

        private static bool IsDefaultSprite(Material material)
        {
            if (material == null || material.shader == null) return false;
            var name = material.shader.name;
            return name == "Sprites/Default" || name.EndsWith("Sprite-Lit-Default") || name.EndsWith("Sprite-Unlit-Default");
        }

        // 필터가 꺼질 때 다른 효과(얼림)가 덮고 있던 렌더러의 원래 머티리얼. 그 효과가 풀릴 때 한 번 꺼내 쓴다(#659 리뷰).
        private static readonly Dictionary<SpriteRenderer, Material> Retired = new Dictionary<SpriteRenderer, Material>();

        /// <summary>
        /// 삭제된 회색 머티리얼 대신 되돌릴 원래 머티리얼을 한 번 돌려준다. 없으면 null. 얼림 해제(EnemyStatusIndicator)가
        /// 저장해 둔 회색 머티리얼이 이미 지워졌을 때 쓴다.
        /// </summary>
        public static Material TakeRetiredOriginal(SpriteRenderer renderer)
        {
            if (renderer == null || !Retired.TryGetValue(renderer, out var original)) return null;
            Retired.Remove(renderer);
            return original;
        }

        /// <summary>회색으로 바꾼 렌더러를 원래 머티리얼로 되돌린다. 여러 번 불러도 안전하다.</summary>
        public void Restore()
        {
            // 해동 전에 파괴된 적의 보관 항목(누수)을 정리한다.
            dead.Clear();
            foreach (var key in Retired.Keys) if (key == null) dead.Add(key);
            foreach (var key in dead) Retired.Remove(key);
            dead.Clear();
            foreach (var pair in originals)
            {
                if (pair.Key == null || pair.Value == null) continue;
                if (pair.Key.sharedMaterial == gray) pair.Key.sharedMaterial = pair.Value;
                else if (gray != null) Retired[pair.Key] = pair.Value; // 얼림 등 다른 효과가 덮고 있는 중: 그 효과가 풀릴 때 쓸 원본을 남긴다
            }
            originals.Clear();
            if (gray != null)
            {
                if (Application.isPlaying) Destroy(gray); else DestroyImmediate(gray);
                gray = null;
            }
        }
    }
}
