using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 상점 열기 키(기본 P, 설정에서 변경, #619)의 입력만 읽어 Pressed 이벤트로 알린다.
    /// 상점을 열고 닫는 일은 하지 않는다. 상점 화면·정지는 D의 InGameShopController가 맡고, 이 이벤트를 받아 Open/Close를 부른다.
    /// 정지 중에도 닫기 키로 쓸 수 있도록 일시정지 여부는 보지 않는다(열 수 있는지는 받는 쪽의 CanOpenNow가 판단한다).
    /// </summary>
    public sealed class ShopKeyInput : MonoBehaviour
    {
        [Tooltip("InputSystem_Actions의 Player/Shop 액션(기본 P 키)을 연결한다.")]
        [SerializeField] private InputActionReference shopAction;

        /// <summary>상점 키를 누른 프레임에 한 번 호출된다.</summary>
        public event Action Pressed;

        private void OnEnable()
        {
            if (shopAction != null) shopAction.action.Enable();
            else Debug.LogError($"{name}: ShopKeyInput의 Shop Action이 비어 있습니다.", this);
        }

        private void Update()
        {
            if (shopAction == null || !shopAction.action.WasPressedThisFrame()) return;
            Pressed?.Invoke();
        }

        /// <summary>시험·다른 코드가 키를 누른 것처럼 알린다.</summary>
        public void RaisePressed() => Pressed?.Invoke();
    }
}
