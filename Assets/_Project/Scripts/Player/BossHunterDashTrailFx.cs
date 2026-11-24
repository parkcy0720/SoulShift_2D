using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>돌진 중 몸체의 과거 자세를 남긴다. 판정 없이 자식으로 보관해 취소·사망 때 함께 정리한다.</summary>
    [DisallowMultipleComponent]
    public sealed class BossHunterDashTrailFx : MonoBehaviour
    {
        private SpriteRenderer source;
        private readonly SpriteRenderer[] ghosts = new SpriteRenderer[4];
        private readonly float[] ages = new float[4];
        private readonly Vector3[] positions = new Vector3[4];
        private bool emitting;
        private float elapsed;
        private int next;

        public static void Begin(GameObject owner)
        {
            if (owner == null) return;
            var fx = owner.GetComponent<BossHunterDashTrailFx>();
            if (fx == null)
            {
                var source = owner.GetComponentInChildren<SpriteRenderer>();
                if (source == null) return;
                fx = owner.AddComponent<BossHunterDashTrailFx>();
                fx.source = source;
                for (int i = 0; i < fx.ghosts.Length; i++)
                {
                    var child = new GameObject("HunterDashGhost_" + i);
                    child.transform.SetParent(owner.transform, false);
                    var ghost = child.AddComponent<SpriteRenderer>();
                    ghost.sortingLayerID = source.sortingLayerID;
                    ghost.sortingOrder = source.sortingOrder - 1;
                    ghost.enabled = false;
                    fx.ghosts[i] = ghost;
                }
            }
            fx.elapsed = .055f;
            fx.emitting = true;
        }

        public static void End(GameObject owner)
        {
            if (owner == null) return;
            var fx = owner.GetComponent<BossHunterDashTrailFx>();
            if (fx == null) return;
            fx.emitting = false;
            foreach (var ghost in fx.ghosts) if (ghost != null) ghost.enabled = false;
        }

        private void LateUpdate()
        {
            if (source == null || Time.deltaTime <= 0f) return;
            for (int i = 0; i < ghosts.Length; i++)
            {
                ages[i] += Time.deltaTime;
                if (ghosts[i] == null) continue;
                ghosts[i].transform.position = positions[i];
                ghosts[i].enabled = emitting && ages[i] < .22f;
                ghosts[i].color = new Color(.45f, .95f, 1f, .65f * Mathf.Clamp01(1f - ages[i] / .22f));
            }
            elapsed += Time.deltaTime;
            if (!emitting || elapsed < .055f) return;
            elapsed = 0f;
            var ghost = ghosts[next];
            ghost.sprite = source.sprite;
            ghost.flipX = source.flipX;
            ghost.flipY = source.flipY;
            ghost.transform.position = source.transform.position;
            positions[next] = source.transform.position;
            ghost.transform.rotation = source.transform.rotation;
            var parentScale = transform.lossyScale;
            var sourceScale = source.transform.lossyScale;
            ghost.transform.localScale = new Vector3(sourceScale.x / parentScale.x, sourceScale.y / parentScale.y, 1f);
            ghost.color = new Color(.45f, .95f, 1f, .65f);
            ghost.enabled = true;
            ages[next] = 0f;
            next = (next + 1) % ghosts.Length;
        }

        private void OnDisable() { emitting = false; foreach (var ghost in ghosts) if (ghost != null) ghost.enabled = false; }
    }
}
