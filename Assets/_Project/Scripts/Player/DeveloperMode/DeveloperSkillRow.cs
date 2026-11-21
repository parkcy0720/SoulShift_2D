#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.Player.DeveloperMode
{
    /// <summary>
    /// 개발자 창 스킬 목록의 한 줄. 검색 결과 줄은 아이콘·이름·설명·추가 버튼을, 보유 슬롯 줄은 레벨과 −/+/제거 버튼을 쓴다.
    /// 쓰지 않는 참조는 비워 둔다. 버튼 연결은 DeveloperWindow가 한다.
    /// </summary>
    public sealed class DeveloperSkillRow : MonoBehaviour
    {
        public Image icon;
        public Text nameText;
        public Text detailText;
        public Text levelText;
        public Button actionButton;
        public Text actionText;
        public Button levelMinButton;
        public Button levelDownButton;
        public Button levelUpButton;
        public Button levelMaxButton;
    }
}
#endif
