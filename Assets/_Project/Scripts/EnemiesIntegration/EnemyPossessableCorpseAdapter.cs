using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적 모듈의 시체 상태를 플레이어 빙의 계약에 연결한다.
    /// Enemy 쪽 어셈블리가 Player 구현에 의존하지 않도록 기본 어셈블리에 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyCorpse))]
    public sealed class EnemyPossessableCorpseAdapter : MonoBehaviour, IPossessableCorpse
    {
        [SerializeField] private BodyDefinition body;

        private EnemyCorpse corpse;

        public Vector2 Position => transform.position;
        public bool IsPossessable => corpse != null && corpse.IsAvailable && body != null;
        public BodyDefinition Body => body;

        private void Awake()
        {
            corpse = GetComponent<EnemyCorpse>();
        }

        public bool TryConsume()
        {
            return IsPossessable && corpse.TryConsume();
        }
    }
}
