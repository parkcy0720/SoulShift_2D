#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#688, AD-Q70). 릴리스 빌드에는 컴파일되지 않는다.
using UnityEngine;

namespace SoulShift.Player.DeveloperMode
{
    // 붕괴 디버그 탭: 붕괴 늘리기(+10 등)와 붕괴 고정 ON/OFF. 단축키는 없고 창 안 버튼으로만 쓴다.
    // 코인 추가(C, #689) 등 다른 담당 버튼과 겹치지 않게 이 탭·이 파일에 모았다.
    public sealed partial class DeveloperWindow
    {
        [Header("붕괴 디버그")]
        [Tooltip("붕괴 늘리기 버튼 순서대로 늘어나는 붕괴 값(0~100 기준). 100이면 가득 채운다.")]
        [SerializeField] private float[] collapseAddAmounts = { 10f, 30f, 100f };

        private void WireCollapseDebugButtons()
        {
            for (var i = 0; i < view.collapseAddButtons.Length; i++)
            {
                var index = i;
                if (view.collapseAddButtons[i] != null) view.collapseAddButtons[i].onClick.AddListener(() => AddCollapse(index));
            }

            if (view.collapseFreezeButton != null) view.collapseFreezeButton.onClick.AddListener(ToggleCollapseFreeze);
        }

        /// <summary>현재 육체의 붕괴 값을 collapseAddAmounts[index]만큼 늘린다(최대 100). 영혼 상태에서는 false.</summary>
        public bool AddCollapse(int index)
        {
            ResolveReferences();
            if (collapse == null || index < 0 || index >= collapseAddAmounts.Length) return false;

            var applied = collapse.TryAddValueForTesting(collapseAddAmounts[index]);
            RefreshCollapseDebugPage();
            return applied;
        }

        /// <summary>붕괴 고정을 켜고 끈다. 켜 있는 동안 붕괴가 줄지 않는다. 새 런에서 꺼진다.</summary>
        public void ToggleCollapseFreeze()
        {
            ResolveReferences();
            if (collapse == null) return;
            collapse.IsFrozenForTesting = !collapse.IsFrozenForTesting;
            RefreshCollapseDebugPage();
        }

        private void RefreshCollapseDebugPage()
        {
            var inBody = player != null && collapse != null && player.Form == PlayerForm.Body && !player.IsGameOverRequested;
            foreach (var button in view.collapseAddButtons)
                if (button != null) button.interactable = inBody;
            if (view.collapseFreezeButton != null) view.collapseFreezeButton.interactable = collapse != null;

            var frozen = collapse != null && collapse.IsFrozenForTesting;
            SetText(view.collapseFreezeButtonText, frozen ? "붕괴 고정 ON" : "붕괴 고정 OFF");
            SetText(view.collapseDebugStatusText, collapse == null
                ? "붕괴 시스템을 찾지 못했어요."
                : (inBody ? $"현재 붕괴 {Mathf.CeilToInt(collapse.Value)} / {Mathf.RoundToInt(collapse.Max)}  "
                          : DeveloperWindowRules.SoulCollapseReason + "  ")
                  + (frozen ? "고정 중이라 줄지 않아요." : "평소처럼 줄어요."));
        }
    }
}
#endif
