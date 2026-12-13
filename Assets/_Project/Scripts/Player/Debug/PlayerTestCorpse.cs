using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 전용 임시 시체. B의 실제 시체가 나오기 전에 빙의를 확인한다.
    /// 지정한 시간이 지나면 사라지고, 소비되면 즉시 사라진다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class PlayerTestCorpse : MonoBehaviour, IPossessableCorpse
    {
        [Serializable]
        public sealed class CorpseVisual
        {
            [Tooltip("BodyDefinition.Id. 예: knight, test_knight, mage")]
            public string bodyId;
            public Sprite sprite;
        }

        [SerializeField] private BodyDefinition body;

        [Tooltip("몸 종류(Body.Id)별 시체 외형. 맞는 항목이 없으면 프리팹의 기본 스프라이트를 그대로 쓴다.")]
        [SerializeField] private CorpseVisual[] visuals = Array.Empty<CorpseVisual>();

        [Tooltip("시체가 유효한 시간(초). 기획은 10초.")]
        [SerializeField, Min(0f)] private float lifetime = 10f;

        private float remaining;
        private bool consumed;

        public Vector2 Position => transform.position;
        public BodyDefinition Body => body;
        public bool IsPossessable => !consumed && remaining > 0f && body != null;

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void Awake()
        {
            remaining = lifetime;
            ApplyVisual();
        }

        private void Update()
        {
            if (consumed) return;

            // Time.deltaTime은 일시정지(timeScale 0) 중에는 0이라 시간이 줄지 않는다.
            remaining -= Time.deltaTime;
            if (remaining <= 0f) Destroy(gameObject);
        }

        /// <summary>코드로 만든 시체의 몸 종류를 정하고 외형을 맞춘다. 씬에 놓인 시체는 Inspector의 Body가 쓰인다.</summary>
        public void SetBody(BodyDefinition newBody)
        {
            body = newBody;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (body == null || !TryGetComponent(out SpriteRenderer spriteRenderer)) return;

            foreach (var visual in visuals)
            {
                if (visual == null || visual.sprite == null || visual.bodyId != body.Id) continue;

                spriteRenderer.sprite = visual.sprite;
                spriteRenderer.color = Color.white; // 기본 외형의 청록 색조를 시체 아트에 입히지 않는다.
                return;
            }
        }

        public bool TryConsume()
        {
            if (!IsPossessable) return false;

            consumed = true;
            Destroy(gameObject);
            return true;
        }
    }
}
