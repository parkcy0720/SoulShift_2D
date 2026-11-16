using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 전용 임시 상자(#422). 실제 보스 상자(#421, B)가 나오기 전에 E 판정(상자·시체 거리 우선)을 확인한다.
    /// 열면 로그만 남기고 사라지지 않으며, 같은 상자를 다시 열 수 있다. Open Limit만큼 열면 더 열리지 않는다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class PlayerTestChest : MonoBehaviour, IOpenableChest
    {
        [Tooltip("몇 번까지 열 수 있는지. 0이면 제한 없음. 1이면 실제 상자처럼 한 번 열면 끝난다.")]
        [SerializeField, Min(0)] private int openLimit = 1;

        public int OpenCount { get; private set; }

        public Vector2 Position => transform.position;
        public bool CanOpen => openLimit == 0 || OpenCount < openLimit;

        private void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        public void SetOpenLimit(int limit) => openLimit = Mathf.Max(0, limit);

        public bool TryOpen()
        {
            if (!CanOpen) return false;

            OpenCount++;
            Debug.Log($"{name}: 테스트 상자 열림 ({OpenCount}번째)", this);
            return true;
        }
    }
}
