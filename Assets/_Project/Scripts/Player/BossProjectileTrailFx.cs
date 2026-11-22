using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>탄의 과거 위치에 남는 짧은 표시 전용 잔상. 판정·속도·수명에는 관여하지 않는다.</summary>
    [DisallowMultipleComponent]
    public sealed class BossProjectileTrailFx : MonoBehaviour
    {
        private SpriteRenderer body;
        private readonly SpriteRenderer[] ghosts = new SpriteRenderer[2];
        private readonly Vector3[] positions = new Vector3[6];
        private float elapsed;

        public static void Attach(SpriteRenderer source)
        {
            if (source == null || source.GetComponent<BossProjectileTrailFx>() != null) return;
            var fx = source.gameObject.AddComponent<BossProjectileTrailFx>();
            fx.body = source;
            for (int i = 0; i < fx.positions.Length; i++) fx.positions[i] = source.transform.position;
            for (int i = 0; i < fx.ghosts.Length; i++)
            {
                var child = new GameObject("ProjectileTrail_" + i);
                child.transform.SetParent(source.transform, false);
                child.transform.localScale = Vector3.one * (i == 0 ? .85f : .65f);
                var ghost = child.AddComponent<SpriteRenderer>();
                ghost.sortingLayerID = source.sortingLayerID;
                ghost.sortingOrder = source.sortingOrder - 1 - i;
                ghost.color = new Color(1, 1, 1, i == 0 ? .32f : .15f);
                fx.ghosts[i] = ghost;
            }
        }

        private void LateUpdate()
        {
            if (body == null || Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
            elapsed += Time.deltaTime;
            if (elapsed >= .04f)
            {
                elapsed = 0f;
                for (int i = positions.Length - 1; i > 0; i--) positions[i] = positions[i - 1];
                positions[0] = body.transform.position;
            }
            for (int i = 0; i < ghosts.Length; i++)
            {
                ghosts[i].sprite = body.sprite;
                ghosts[i].transform.position = positions[i == 0 ? 2 : 5];
            }
        }

        private void OnDisable() { foreach (var ghost in ghosts) if (ghost != null) ghost.enabled = false; }
        private void OnEnable() { foreach (var ghost in ghosts) if (ghost != null) ghost.enabled = true; }
    }
}
