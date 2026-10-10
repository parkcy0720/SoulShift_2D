using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 모든 화면 패널이 공유하는 표시/숨김 구조.
    /// CanvasGroup으로 제어하므로 디자인(이미지·폰트)을 바꿔도 로직은 그대로 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class UIPanel : MonoBehaviour
    {
        private CanvasGroup canvasGroup;

        public bool IsVisible { get; private set; }

        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        public void SetVisible(bool visible)
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            IsVisible = visible;
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }
    }
}
