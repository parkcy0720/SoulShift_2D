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
        [SerializeField] private BodyDefinition body;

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
        }

        private void Update()
        {
            if (consumed) return;

            // Time.deltaTime은 일시정지(timeScale 0) 중에는 0이라 시간이 줄지 않는다.
            remaining -= Time.deltaTime;
            if (remaining <= 0f) Destroy(gameObject);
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
