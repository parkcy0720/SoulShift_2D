using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 맵의 두 가지 범위를 한곳에서 제공한다.
    /// - WorldArea: 맵 전체. 카메라는 이 밖을 비추지 않는다.
    /// - PlayableArea: 플레이어·적이 다닐 수 있는 안쪽 영역. 경계 충돌체가 이 바깥을 막는다.
    /// 범위는 이 오브젝트 위치 기준 로컬 값으로 저장하므로 맵 Prefab을 옮겨도 함께 따라간다.
    /// </summary>
    public class MapBounds : MonoBehaviour
    {
        [Tooltip("맵 전체 범위(로컬 유닛). 카메라 이동 제한에 쓴다.")]
        [SerializeField] private Rect worldArea = new Rect(0f, 0f, 80f, 56f);

        [Tooltip("이동 가능 범위(로컬 유닛). 적 생성 위치 검사에도 쓴다.")]
        [SerializeField] private Rect playableArea = new Rect(5f, 5f, 70f, 46f);

        public Rect WorldArea => Offset(worldArea);
        public Rect PlayableArea => Offset(playableArea);

        /// <summary>맵 생성 도구가 범위를 기록할 때 호출한다.</summary>
        public void Configure(Rect world, Rect playable)
        {
            worldArea = world;
            playableArea = playable;
        }

        public bool IsInsidePlayable(Vector2 worldPosition) => PlayableArea.Contains(worldPosition);

        /// <summary>점을 이동 가능 범위 안쪽으로 당긴다. margin만큼 경계에서 더 떨어뜨린다.</summary>
        public Vector2 ClampToPlayable(Vector2 worldPosition, float margin = 0f)
        {
            var area = PlayableArea;
            return new Vector2(
                Mathf.Clamp(worldPosition.x, area.xMin + margin, area.xMax - margin),
                Mathf.Clamp(worldPosition.y, area.yMin + margin, area.yMax - margin));
        }

        private Rect Offset(Rect local)
        {
            local.position += (Vector2)transform.position;
            return local;
        }

        private void OnDrawGizmos()
        {
            DrawRect(WorldArea, new Color(0.3f, 0.8f, 1f, 0.8f));
            DrawRect(PlayableArea, new Color(1f, 0.35f, 0.3f, 0.9f));
        }

        private static void DrawRect(Rect r, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(r.center, r.size);
        }
    }
}
