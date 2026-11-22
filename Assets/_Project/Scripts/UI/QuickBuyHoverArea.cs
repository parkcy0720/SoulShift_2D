using UnityEngine;
using UnityEngine.EventSystems;
namespace SoulShift.UI
{
    /// <summary>아이템창·상품줄·상세 카드 사이의 포인터 이동을 한 상점으로 취급한다.</summary>
    public sealed class QuickBuyHoverArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const int ItemArea = 1; // 하단 아이템 6칸. 클릭하면 연다. 올리기만으로는 열지 않는다(#559).
        [SerializeField] private QuickBuyShopView view;
        [SerializeField] private int areaId;
        [SerializeField] private string productId;
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (view == null) return;
            if (areaId != 0) view.EnterArea(areaId);
            if (!string.IsNullOrEmpty(productId)) view.SelectProduct(productId);
        }
        public void OnPointerExit(PointerEventData eventData) { if (view != null && areaId != 0) view.ExitArea(areaId); }
        // 명시적 클릭으로만 연다(구매 핸들 클릭과 같다). Enter는 영역 기록만 한다.
        public void OnPointerClick(PointerEventData eventData) { if (view != null && areaId == ItemArea) view.Open(); }
    }
}
