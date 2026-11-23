using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 성공한 질주에 붉은 잔상만 표시한다. 기존 PNG를 Resources 설정에서 참조하며 판정은 만들지 않는다.
    /// 고정 8개 렌더러를 재사용하고 종료·상실·빙의·비활성화 시 즉시 숨긴다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerShadowDashVisual : MonoBehaviour
    {
        private const int Capacity = 8;
        private sealed class Puff
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public float Age;
        }
        private PlayerShadowDashVisualSettings settings;
        private PlayerMovement movement;
        private SpriteRenderer body;
        private Puff[] puffs;
        private object lease;
        private Vector3 previousPosition;
        private float untilNext;
        private int next;
        public bool IsPlaying => lease != null;
        public int ActiveSpriteCount
        {
            get
            {
                var count = 0;
                if (puffs != null) foreach (var puff in puffs)
                    if (puff.Renderer != null && puff.Renderer.enabled) count++;
                return count;
            }
        }

        public static void Begin(GameObject player, object owner)
        {
            if (player == null || owner == null) return;
            var settings = Resources.Load<PlayerShadowDashVisualSettings>(PlayerShadowDashVisualSettings.ResourcePath);
            if (settings == null || settings.Sprite == null) return;
            var visual = player.GetComponent<PlayerShadowDashVisual>();
            if (visual == null) visual = player.AddComponent<PlayerShadowDashVisual>();
            if (!visual.isActiveAndEnabled) return;
            visual.settings = settings;
            visual.movement = player.GetComponent<PlayerMovement>();
            visual.body = player.GetComponent<SpriteRenderer>();
            if (visual.movement == null) return;
            visual.EnsurePool();
            visual.lease = owner;
            visual.previousPosition = player.transform.position;
            visual.untilNext = settings.Interval;
            visual.Emit();
        }

        public static void End(GameObject player, object owner)
        {
            if (player == null) return;
            var visual = player.GetComponent<PlayerShadowDashVisual>();
            if (visual != null && ReferenceEquals(visual.lease, owner)) visual.Clear();
        }

        private void EnsurePool()
        {
            if (puffs != null) return;
            puffs = new Puff[Capacity];
            for (var i = 0; i < Capacity; i++)
            {
                var child = new GameObject("ShadowDashTrail_" + i.ToString("D2"));
                child.transform.SetParent(transform, false);
                var renderer = child.AddComponent<SpriteRenderer>();
                renderer.enabled = false;
                puffs[i] = new Puff { Renderer = renderer };
            }
        }

        private void Emit()
        {
            var puff = puffs[next]; next = (next + 1) % Capacity;
            var direction = movement.FacingDirection.normalized;
            if (direction.sqrMagnitude < 0.001f) direction = Vector2.down;
            var size = settings.WorldSize;
            puff.Position = transform.position - (Vector3)(direction * (size.x * 0.35f)) + Vector3.down * 0.15f;
            puff.Age = 0f;
            var renderer = puff.Renderer;
            renderer.sprite = settings.Sprite;
            renderer.color = Color.white;
            renderer.sortingLayerID = body != null ? body.sortingLayerID : 0;
            renderer.sortingOrder = (body != null ? body.sortingOrder : 0) + settings.SortingOffset;
            renderer.transform.position = puff.Position;
            renderer.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            var bounds = settings.Sprite.bounds.size;
            renderer.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, bounds.x), size.y / Mathf.Max(0.01f, bounds.y), 1f);
            renderer.enabled = true;
        }

        private void LateUpdate() => StepVisual(Time.deltaTime);

        /// <summary>표시만 진행한다. 일시정지 중 잔상 수명과 생성 간격은 멈춘다.</summary>
        public void StepVisual(float deltaTime)
        {
            if (lease == null) return;
            if (movement == null || !movement.isActiveAndEnabled ||
                (lease is Object unityOwner && unityOwner == null)) { Clear(); return; }
            if (Time.timeScale <= 0f || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            foreach (var puff in puffs)
            {
                if (!puff.Renderer.enabled) continue;
                puff.Age += deltaTime;
                puff.Renderer.enabled = puff.Age < settings.Lifetime;
                puff.Renderer.transform.position = puff.Position;
                puff.Renderer.color = new Color(1, 1, 1, Mathf.Clamp01(1f - puff.Age / settings.Lifetime));
            }
            untilNext -= deltaTime;
            if (untilNext <= 0f && (transform.position - previousPosition).sqrMagnitude > 0.0001f)
            {
                Emit(); untilNext = settings.Interval;
            }
            previousPosition = transform.position;
        }

        private void Clear()
        {
            lease = null;
            if (puffs != null) foreach (var puff in puffs)
                if (puff.Renderer != null) puff.Renderer.enabled = false;
        }
        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            Clear();
            if (puffs == null) return;
            foreach (var puff in puffs)
            {
                if (puff.Renderer == null) continue;
                if (Application.isPlaying) Destroy(puff.Renderer.gameObject);
                else DestroyImmediate(puff.Renderer.gameObject);
            }
        }
    }
}
