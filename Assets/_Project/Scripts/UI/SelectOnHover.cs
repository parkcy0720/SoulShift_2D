using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 마우스를 올리면 그 버튼을 선택한다. 키보드 선택과 마우스 위치가 같은 버튼을 가리켜
    /// 선택 그림·커서가 하나로 보이게 한다(FR-U08: 마우스로 UI 선택).
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class SelectOnHover : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData eventData)
        {
            var selectable = GetComponent<Selectable>();
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }
    }
}
