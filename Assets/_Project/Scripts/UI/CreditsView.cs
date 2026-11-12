using SoulShift.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 시작 화면의 CREDITS 버튼으로 여는 크레딧 화면(#322). 곡명·작곡가·CC BY 4.0 표기를 보여 준다.
    /// 시작 화면(START)에서만 열리고, BACK 버튼이나 ESC로 닫는다. 게임 상태·일시정지는 바꾸지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreditsView : MonoBehaviour
    {
        public const string Composer = "Kevin MacLeod (incompetech.com)";
        public const string LicenseName = "CC BY 4.0";
        public const string LicenseUrl = "creativecommons.org/licenses/by/4.0";

        // 곡 목록과 출처는 Audio/Bgm/ATTRIBUTION.md(#316)의 7곡과 같다.
        public static readonly string[] Tracks =
        {
            "Mysterioso March", "Comfortable Mystery", "Myst on the Moor", "Chase Pulse",
            "The Descent", "Volatile Reaction", "Darkling",
        };

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private UIPanel panel;
        [SerializeField] private Button openButton;
        [SerializeField] private Button backButton;

        public bool IsOpen => panel != null && panel.IsVisible;

        /// <summary>크레딧 화면에 그릴 글자. 곡마다 한 줄, 아래에 작곡가·라이선스.</summary>
        public static string BuildText()
        {
            return "BGM  -  " + Composer + "\n\n" + string.Join("\n", Tracks)
                + "\n\nLicensed under " + LicenseName + "\n" + LicenseUrl;
        }

        /// <summary>크레딧은 시작 화면에서만 연다(게임 중·결과·상점에서는 열지 않는다).</summary>
        public static bool CanOpen(GameState state) => state == GameState.Start;

        private void OnEnable()
        {
            if (openButton != null) openButton.onClick.AddListener(Open);
            if (backButton != null) backButton.onClick.AddListener(Close);
            if (gameFlow != null) gameFlow.StateChanged += OnStateChanged;
            if (panel != null) panel.SetVisible(false);
        }

        private void OnDisable()
        {
            if (openButton != null) openButton.onClick.RemoveListener(Open);
            if (backButton != null) backButton.onClick.RemoveListener(Close);
            if (gameFlow != null) gameFlow.StateChanged -= OnStateChanged;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (IsOpen && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        public void Open()
        {
            if (panel == null || gameFlow == null || !CanOpen(gameFlow.State)) return;
            panel.SetVisible(true);
            Select(backButton);
        }

        public void Close()
        {
            if (panel == null || !panel.IsVisible) return;
            panel.SetVisible(false);
            Select(openButton);
        }

        private void OnStateChanged(GameState before, GameState after)
        {
            if (!CanOpen(after)) panel.SetVisible(false);
        }

        private static void Select(Button button)
        {
            if (button != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
