#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.Player.DeveloperMode
{
    /// <summary>
    /// 개발자 창 프리팹의 화면 참조 묶음. 프리팹 생성기(DeveloperWindowPrefabBuilder)가 채우고 DeveloperWindow가 읽는다.
    /// 화면 요소만 담고 상태는 담지 않는다.
    /// </summary>
    [Serializable]
    public sealed class DeveloperWindowView
    {
        [Header("공통")]
        public GameObject window;
        public Button closeButton;
        public Button[] tabButtons = Array.Empty<Button>();
        public GameObject[] pages = Array.Empty<GameObject>();
        public Sprite tabNormalSprite;
        public Sprite tabSelectedSprite;
        public GameObject invincibleBadge;

        [Header("보스 시점 이동")]
        public Text runTimeText;
        public Button[] bossButtons = Array.Empty<Button>();
        public Text[] bossTimeTexts = Array.Empty<Text>();
        public Text[] bossStateTexts = Array.Empty<Text>();
        public Text bossReasonText;

        [Header("스킬 관리")]
        public InputField searchField;
        public Button levelDownButton;
        public Button levelUpButton;
        public Text addLevelText;
        public RectTransform resultContent;
        public DeveloperSkillRow resultRowTemplate;
        public Text ownedTitleText;
        public DeveloperSkillRow[] ownedRows = Array.Empty<DeveloperSkillRow>();
        public GameObject replaceBar;
        public Text replaceText;
        public Button replaceCancelButton;
        public Text skillMessageText;

        [Header("플레이어 테스트")]
        public Button[] corpseButtons = Array.Empty<Button>();
        public Text corpseStatusText;
        public Button[] collapseButtons = Array.Empty<Button>();
        public Text collapseStatusText;
        public Button invincibleButton;
        public Text invincibleButtonText;
        public Text invincibleStatusText;
        public Button[] stackButtons = Array.Empty<Button>();
        public Text stackStatusText;
        public Button stackResetButton;
        public Button mouseAimButton;
        public Text mouseAimButtonText;
        public Text mouseAimStatusText;

        [Header("붕괴 디버그(#688)")]
        public Button[] collapseAddButtons = Array.Empty<Button>();
        public Button collapseFreezeButton;
        public Text collapseFreezeButtonText;
        public Text collapseDebugStatusText;
    }
}
#endif
