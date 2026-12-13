using System;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>사망한 일반 적을 설정된 시간 동안 빙의 가능한 Trigger로 제공한다.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyCorpse : MonoBehaviour
    {
        [SerializeField] private Collider2D interactionTrigger;

        [Header("소멸 직전 깜빡임 (#562, 승인된 시험값 — 플레이테스트 후 조정)")]
        [SerializeField, Min(0f), Tooltip("남은 수명이 이 값 이하이면 깜빡인다. 수명 자체(EnemyDefinition.CorpseLifetime)는 바꾸지 않는다.")]
        private float blinkWindowSeconds = CorpseExpiryBlink.DefaultWindowSeconds;
        [SerializeField, Min(0f), Tooltip("마지막 이 시간 동안은 더 빠르게 깜빡인다.")]
        private float fastBlinkSeconds = CorpseExpiryBlink.DefaultFastSeconds;
        [SerializeField, Min(0f)] private float slowBlinksPerSecond = CorpseExpiryBlink.DefaultSlowBlinksPerSecond;
        [SerializeField, Min(0f)] private float fastBlinksPerSecond = CorpseExpiryBlink.DefaultFastBlinksPerSecond;
        [SerializeField, Range(0f, 1f), Tooltip("깜빡임 최저 불투명도(최고는 원래 불투명도).")]
        private float blinkMinOpacity = CorpseExpiryBlink.DefaultMinOpacity;

        private EnemyDefinition definition;
        private float remainingLifetime;
        private SpriteRenderer[] blinkRenderers = System.Array.Empty<SpriteRenderer>();
        private Color[] blinkBaseColors = System.Array.Empty<Color>();
        private bool blinkApplied;

        public string BodyId => definition == null ? string.Empty : definition.Id;
        public EnemyDefinition Definition => definition;
        public bool IsAvailable { get; private set; }
        public float RemainingLifetime => Mathf.Max(0f, remainingLifetime);

        /// <summary>
        /// 깜빡임으로 시체 스프라이트에 곱해진 불투명도 배율(1 = 깜빡임 없음).
        /// 빙의 안내 외곽선과 빙의 연출이 깜빡임에 영향받지 않도록 원래 색을 되찾을 때 쓴다.
        /// </summary>
        public float ExpiryBlinkOpacity { get; private set; } = 1f;

        /// <summary>깜빡임 배율을 빼고 원래 불투명도로 되돌린 색.</summary>
        public Color WithoutBlink(Color color)
        {
            if (ExpiryBlinkOpacity > 0f && ExpiryBlinkOpacity < 1f)
            {
                color.a = Mathf.Min(1f, color.a / ExpiryBlinkOpacity);
            }

            return color;
        }

        public event Action<bool> AvailabilityChanged;

        private void Awake()
        {
            if (interactionTrigger == null)
            {
                interactionTrigger = GetComponent<Collider2D>();
            }
        }

        private void Update()
        {
            if (!IsAvailable)
            {
                return;
            }

            remainingLifetime -= Time.deltaTime;
            if (remainingLifetime <= 0f)
            {
                Expire();
                return;
            }

            ApplyExpiryBlink();
        }

        // 남은 수명 → 불투명도 배율. 시각 스프라이트에만 곱하고 판정(Trigger)·수명은 건드리지 않는다.
        private void ApplyExpiryBlink()
        {
            var opacity = CorpseExpiryBlink.Opacity(remainingLifetime, blinkWindowSeconds, fastBlinkSeconds,
                slowBlinksPerSecond, fastBlinksPerSecond, blinkMinOpacity);
            if (!blinkApplied && opacity >= 1f)
            {
                return;
            }

            if (!blinkApplied)
            {
                // 깜빡임이 시작되는 순간의 색을 기준으로 삼는다(사망 연출 색 포함).
                blinkBaseColors = new Color[blinkRenderers.Length];
                for (var i = 0; i < blinkRenderers.Length; i++)
                {
                    if (blinkRenderers[i] != null) blinkBaseColors[i] = blinkRenderers[i].color;
                }

                blinkApplied = true;
            }

            ExpiryBlinkOpacity = opacity;
            for (var i = 0; i < blinkRenderers.Length; i++)
            {
                var renderer = blinkRenderers[i];
                if (renderer == null) continue;
                var color = blinkBaseColors[i];
                color.a *= opacity;
                renderer.color = color;
            }
        }

        private void ClearExpiryBlink()
        {
            if (blinkApplied)
            {
                for (var i = 0; i < blinkRenderers.Length && i < blinkBaseColors.Length; i++)
                {
                    if (blinkRenderers[i] != null) blinkRenderers[i].color = blinkBaseColors[i];
                }
            }

            blinkApplied = false;
            ExpiryBlinkOpacity = 1f;
        }

        public bool Activate(EnemyDefinition value)
        {
            if (interactionTrigger == null)
            {
                interactionTrigger = GetComponent<Collider2D>();
            }

            if (value == null || !value.IsValid || !value.LeavesPossessableCorpse
                || interactionTrigger == null)
            {
                return false;
            }

            // 다시 활성화돼도 이전 깜빡임이 남지 않게 원래 색으로 돌리고, 지금의 시각 스프라이트를 잡는다.
            // 빙의 안내 외곽선은 시체가 선택된 뒤에야 생기므로 이 목록에 들지 않는다.
            ClearExpiryBlink();
            blinkRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            definition = value;
            remainingLifetime = value.CorpseLifetime;
            interactionTrigger.enabled = true;
            interactionTrigger.isTrigger = true;
            IsAvailable = true;
            AvailabilityChanged?.Invoke(true);
            return true;
        }

        public bool TryConsume()
        {
            if (!IsAvailable)
            {
                return false;
            }

            MakeUnavailable();
            RemoveOwner();
            return true;
        }

        private void Expire()
        {
            MakeUnavailable();
            RemoveOwner();
        }

        private void MakeUnavailable()
        {
            IsAvailable = false;
            remainingLifetime = 0f;
            ClearExpiryBlink();
            if (interactionTrigger != null)
            {
                interactionTrigger.enabled = false;
            }

            AvailabilityChanged?.Invoke(false);
        }

        private void RemoveOwner()
        {
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }
    }
}
