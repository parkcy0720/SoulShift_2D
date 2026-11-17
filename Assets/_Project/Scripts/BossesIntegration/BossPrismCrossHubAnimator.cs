using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 교차 광선 중심의 프리즘(#504) 6프레임을 돌린다. 예고 구간에는 모듈 Tick이 불리지 않아 스스로 시간(Time.time)으로 프레임을 정한다.
    /// 일시정지(timeScale 0) 중에는 시간이 멈추므로 같이 멈춘다. 표시만 하고 판정은 모른다.
    /// </summary>
    internal sealed class BossPrismCrossHubAnimator : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private float startTime;

        public SpriteRenderer Renderer => spriteRenderer;

        public static BossPrismCrossHubAnimator Create(Transform parent, int sortingLayerId, int sortingOrder, float alpha)
        {
            var frames = BossPrismCrossArt.LoadHubFrames();
            if (frames == null)
            {
                return null;
            }

            var go = new GameObject("PrismCrossHub");
            go.transform.SetParent(parent, false);
            var animator = go.AddComponent<BossPrismCrossHubAnimator>();
            animator.frames = frames;
            animator.startTime = Time.time;
            animator.spriteRenderer = go.AddComponent<SpriteRenderer>();
            animator.spriteRenderer.sprite = frames[0];
            animator.spriteRenderer.sortingLayerID = sortingLayerId;
            animator.spriteRenderer.sortingOrder = sortingOrder;
            animator.spriteRenderer.color = new Color(1f, 1f, 1f, alpha);
            return animator;
        }

        private void Update()
        {
            if (spriteRenderer == null || frames == null)
            {
                return;
            }

            int index = Mathf.FloorToInt((Time.time - startTime) * BossPrismCrossArt.HubFps) % frames.Length;
            spriteRenderer.sprite = frames[Mathf.Max(0, index)];
        }
    }
}
