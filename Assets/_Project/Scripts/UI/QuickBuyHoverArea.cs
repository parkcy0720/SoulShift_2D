using UnityEngine;
using UnityEngine.EventSystems;
namespace SoulShift.UI
{
    /// <summary>아이템창·상품줄·상세 카드 사이의 포인터 이동을 한 상점으로 취급한다.</summary>
    public sealed class QuickBuyHoverArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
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
    }
}
