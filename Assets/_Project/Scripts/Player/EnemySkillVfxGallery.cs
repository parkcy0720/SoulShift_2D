using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>전용 시연 씬에서만 쓰는 무피해 연출 재생기. 전투·AI·플레이어 상태와 연결하지 않는다.</summary>
    public sealed class EnemySkillVfxGallery : MonoBehaviour
    {
        [SerializeField] private EnemySkillVfx[] effects;
        [SerializeField] private SpriteRenderer[] casters;
        [SerializeField] private SpriteRenderer[] targets;
        [SerializeField] private Sprite[] casterIdle;
        [SerializeField] private Sprite[] targetIdle;
        [SerializeField] private Vector3[] casterOrigins;
        [SerializeField, Min(0.1f)] private float cycleSeconds = 4;
        private float elapsed;
        private MaterialPropertyBlock properties;

        public void Configure(EnemySkillVfx[] vfx, SpriteRenderer[] actors, SpriteRenderer[] recipients, Sprite[] idle, Sprite[] playerIdle)
        {
            effects = vfx; casters = actors; targets = recipients; casterIdle = idle; targetIdle = playerIdle;
            casterOrigins = new Vector3[actors.Length];
            for (int i = 0; i < actors.Length; i++) casterOrigins[i] = actors[i].transform.position;
            foreach (var effect in effects) effect.enabled = false;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            Sample(Mathf.Repeat(elapsed / Mathf.Max(0.1f, cycleSeconds), 1));
        }

        public void Sample(float t)
        {
            if (effects == null) return;
            if (properties == null) properties = new MaterialPropertyBlock();
            int frame = Mathf.FloorToInt(t * 16) % 4;
            for (int i = 0; i < effects.Length; i++)
            {
                effects[i].Sample(t);
                casters[i].transform.position = casterOrigins[i] + (Vector3)effects[i].PreviewCasterOffset(t);
                SetFrame(casters[i], casterIdle[frame % casterIdle.Length]);
                SetFrame(targets[i], targetIdle[frame % targetIdle.Length]);
                // 표식 시연에서 대상 사망을 표현한다. 게임의 실제 사망 판정은 수행하지 않는다.
                targets[i].color = new Color(1, 1, 1,
                    effects[i].Kind == EnemySkillVfxKind.DeathMark && t > 0.61f ? Mathf.Lerp(1, 0.2f, Mathf.InverseLerp(0.61f, 0.78f, t)) : 1);
            }
        }

        private void SetFrame(SpriteRenderer renderer, Sprite sprite)
        {
            renderer.sprite = sprite;
            properties.SetTexture("_MainTex", sprite.texture);
            renderer.SetPropertyBlock(properties);
        }
    }
}
