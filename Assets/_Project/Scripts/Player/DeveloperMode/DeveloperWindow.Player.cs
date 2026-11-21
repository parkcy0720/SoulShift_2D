#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Player.DeveloperMode
{
    // 플레이어 테스트: 빙의용 시체 생성, 붕괴 수치 설정, 무적 토글.
    public sealed partial class DeveloperWindow
    {
        [Header("플레이어 테스트")]
        [Tooltip("빙의용 시체 프리팹. IPossessableCorpse를 구현한 테스트 시체(PlayerTestCorpse)를 쓴다. 처치 수·드롭과 무관하다.")]
        [SerializeField] private PlayerTestCorpse corpsePrefab;

        [Tooltip("시체 버튼 순서대로의 육체: 기사·마법사·암살자·골렘.")]
        [SerializeField] private BodyDefinition[] corpseBodies = Array.Empty<BodyDefinition>();

        [Tooltip("붕괴 버튼 순서대로의 값.")]
        [SerializeField] private float[] collapsePresets = { 100f, 30f, 10f, 1f };

        [Tooltip("시체를 놓을 플레이어와의 거리(유닛). 빙의 범위(PossessionSystem, 기본 2) 안이어야 한다.")]
        [SerializeField, Min(0.3f)] private float corpseDistance = 1.2f;

        [Tooltip("시체 위치가 이보다 멀어지면(맵 가장자리 보정 등) 다른 방향을 찾는다.")]
        [SerializeField, Min(0.5f)] private float corpseMaxDistance = 1.7f;

        [Tooltip("스택 버튼을 한 번 누를 때 올라가는 스택. 보너스 단계는 기획서 기준 10마다 오르므로 5면 두 번 눌러 한 단계다.")]
        [SerializeField, Min(1)] private int stackStep = 5;

        [Tooltip("코인 버튼 순서대로 한 번에 지급하는 코인. 상점·스킬 구매 시험용이다.")]
        [SerializeField] private int[] coinAmounts = { 100, 1000, 10000 };

        private const float CorpseClearance = 0.3f;
        private readonly List<PlayerTestCorpse> spawnedCorpses = new List<PlayerTestCorpse>();

        private void WirePlayerButtons()
        {
            for (var i = 0; i < view.corpseButtons.Length; i++)
            {
                var index = i;
                if (view.corpseButtons[i] != null) view.corpseButtons[i].onClick.AddListener(() => SpawnCorpse(index));
            }

            for (var i = 0; i < view.collapseButtons.Length; i++)
            {
                var index = i;
                if (view.collapseButtons[i] != null) view.collapseButtons[i].onClick.AddListener(() => SetCollapsePreset(index));
            }

            if (view.invincibleButton != null) view.invincibleButton.onClick.AddListener(ToggleInvincible);
            if (view.mouseAimButton != null) view.mouseAimButton.onClick.AddListener(ToggleMouseAim);

            for (var i = 0; i < view.stackButtons.Length; i++)
            {
                var index = i;
                if (view.stackButtons[i] != null) view.stackButtons[i].onClick.AddListener(() => AddStacks(index));
            }

            if (view.stackResetButton != null) view.stackResetButton.onClick.AddListener(() => ResetStacks());

            for (var i = 0; i < view.coinButtons.Length; i++)
            {
                var index = i;
                if (view.coinButtons[i] != null) view.coinButtons[i].onClick.AddListener(() => AddCoins(index));
            }
        }

        /// <summary>코인 버튼과 같은 순서의 금액(coinAmounts)을 지갑에 더한다. 상점 구매·스킬 선택 시험에 쓴다.</summary>
        public bool AddCoins(int buttonIndex)
        {
            ResolveReferences();
            if (wallet == null || buttonIndex < 0 || buttonIndex >= coinAmounts.Length) return false;

            var added = wallet.TryAdd(coinAmounts[buttonIndex]);
            RefreshPlayerPage();
            return added;
        }

        /// <summary>
        /// 4종 빙의 스택을 모두 0으로 되돌린다(새 판 초기화와 같은 경로). 재시작 없이 스택·50스택 스킨 시험을 처음부터 반복할 때 쓴다.
        /// 이미 입고 있는 육체의 최대 HP는 다음 빙의 때 새 스택으로 다시 정해진다.
        /// </summary>
        public bool ResetStacks()
        {
            ResolveReferences();
            var stacks = player != null ? player.GetComponent<PossessionStacks>() : null;
            if (stacks == null) return false;

            stacks.ResetForNewRun();
            RefreshPlayerPage();
            return true;
        }

        /// <summary>시체 버튼과 같은 순서의 육체 종류에 빙의 스택을 stackStep(기본 5)만큼 올린다. 최대 HP 보너스는 다음 빙의 때 반영된다.</summary>
        public bool AddStacks(int bodyIndex)
        {
            ResolveReferences();
            var stacks = player != null ? player.GetComponent<PossessionStacks>() : null;
            if (stacks == null || bodyIndex < 0 || bodyIndex >= corpseBodies.Length || corpseBodies[bodyIndex] == null) return false;

            var applied = stacks.TryAddStacksForTesting(corpseBodies[bodyIndex], stackStep);
            RefreshPlayerPage();
            return applied;
        }

        /// <summary>
        /// 플레이어 근처의 빈 자리에 빙의 가능한 시체를 만든다. 실제 E 입력(PossessionSystem)으로 빙의·직접 전환하고,
        /// 빙의하면 기존 스킬 선택 흐름이 이어진다. 적 사망 이벤트를 거치지 않아 처치 수·드롭에는 영향이 없다.
        /// </summary>
        public PlayerTestCorpse SpawnCorpse(int bodyIndex)
        {
            ResolveReferences();
            if (corpsePrefab == null || player == null || bodyIndex < 0 || bodyIndex >= corpseBodies.Length
                || corpseBodies[bodyIndex] == null)
            {
                SetText(view.corpseStatusText, "시체 프리팹이나 육체 데이터를 찾지 못했어요.");
                return null;
            }

            var body = corpseBodies[bodyIndex];
            var corpse = Instantiate(corpsePrefab, FindCorpsePosition(), Quaternion.identity);
            corpse.name = $"DeveloperCorpse_{body.Id}";
            corpse.SetBody(body);
            spawnedCorpses.RemoveAll(c => c == null);
            spawnedCorpses.Add(corpse);
            SetText(view.corpseStatusText, $"{body.DisplayName} 시체를 만들었어요. 창을 닫고 사라지기 전에 E로 빙의하세요.");
            return corpse;
        }

        // 바라보는 방향부터 45도씩 돌며 맵 안이고 벽·적과 겹치지 않는 자리를 찾는다. 없으면 플레이어 위치에 둔다(빙의는 가능).
        private Vector2 FindCorpsePosition()
        {
            Vector2 origin = player.transform.position;
            var facing = movement != null && movement.FacingDirection.sqrMagnitude > 0.01f
                ? movement.FacingDirection.normalized
                : Vector2.down;
            var playerBody = player.GetComponent<Rigidbody2D>();

            for (var step = 0; step < 8; step++)
            {
                // 0, +45, -45, +90, -90 … 순서로 바라보는 쪽에 가까운 자리부터 본다.
                var angle = (step + 1) / 2 * 45f * (step % 2 == 0 ? -1f : 1f);
                var direction = (Vector2)(Quaternion.Euler(0f, 0f, angle) * facing);
                var candidate = origin + direction * corpseDistance;
                if (mapBounds != null) candidate = mapBounds.ClampToPlayable(candidate, CorpseClearance);
                if ((candidate - origin).magnitude > corpseMaxDistance) continue;
                if (!IsBlocked(candidate, playerBody)) return candidate;
            }

            return origin;
        }

        private bool IsBlocked(Vector2 position, Rigidbody2D playerBody)
        {
            foreach (var hit in Physics2D.OverlapCircleAll(position, CorpseClearance))
            {
                if (hit == null || hit.isTrigger) continue;
                if (playerBody != null && hit.attachedRigidbody == playerBody) continue;
                return true;
            }

            foreach (var corpse in spawnedCorpses)
                if (corpse != null && Vector2.Distance(corpse.transform.position, position) < CorpseClearance * 2f) return true;
            return false;
        }

        private void DestroySpawnedCorpses()
        {
            foreach (var corpse in spawnedCorpses)
                if (corpse != null) Destroy(corpse.gameObject);
            spawnedCorpses.Clear();
        }

        /// <summary>현재 육체의 실제 붕괴 값을 바꾼다. HUD·시야 마스크는 CollapseSystem.Changed로 갱신되고, 닫으면 이 값에서 줄어든다.</summary>
        public bool SetCollapsePreset(int presetIndex)
        {
            ResolveReferences();
            if (collapse == null || presetIndex < 0 || presetIndex >= collapsePresets.Length) return false;

            var applied = collapse.TrySetValueForTesting(collapsePresets[presetIndex]);
            RefreshPlayerPage();
            return applied;
        }

        /// <summary>피해 차단을 켜고 끈다. 켜져 있는 동안 영혼 제한 시간도 줄지 않는다(육체 붕괴는 그대로 줄어든다). 새 런에서 꺼진다.</summary>
        public void ToggleInvincible()
        {
            ResolveReferences();
            if (player == null) return;
            player.IsDamageBlockedForTesting = !player.IsDamageBlockedForTesting;
            RefreshPlayerPage();
        }

        /// <summary>기본 공격을 마우스 조준으로 바꾸는 시험 모드를 켜고 끈다. 새 런에서 꺼진다.</summary>
        public void ToggleMouseAim()
        {
            MouseAimAttack.Enabled = !MouseAimAttack.Enabled;
            RefreshPlayerPage();
        }

        private void RefreshPlayerPage()
        {
            var aimOn = MouseAimAttack.Enabled;
            SetText(view.mouseAimButtonText, aimOn ? "마우스 공격 ON" : "마우스 공격 OFF");
            SetText(view.mouseAimStatusText, aimOn
                ? "왼쪽 버튼(꾹 누르면 연속)으로 커서 방향 공격. 자동 공격은 멈춰요."
                : "원래 자동 공격이에요.");

            var canSpawn = corpsePrefab != null && player != null;
            for (var i = 0; i < view.corpseButtons.Length; i++)
                if (view.corpseButtons[i] != null)
                    view.corpseButtons[i].interactable = canSpawn && i < corpseBodies.Length && corpseBodies[i] != null;

            var inBody = player != null && collapse != null && player.Form == PlayerForm.Body && !player.IsGameOverRequested;
            foreach (var button in view.collapseButtons)
                if (button != null) button.interactable = inBody;
            SetText(view.collapseStatusText, inBody
                ? $"현재 붕괴 {Mathf.CeilToInt(collapse.Value)} / {Mathf.RoundToInt(collapse.Max)}"
                : DeveloperWindowRules.SoulCollapseReason);

            var stacks = player != null ? player.GetComponent<PossessionStacks>() : null;
            for (var i = 0; i < view.stackButtons.Length; i++)
                if (view.stackButtons[i] != null)
                    view.stackButtons[i].interactable = stacks != null && i < corpseBodies.Length && corpseBodies[i] != null
                        && stacks.GetStacks(corpseBodies[i]) < stacks.MaxStacks;
            if (view.stackResetButton != null)
            {
                var anyStack = false;
                foreach (var body in corpseBodies)
                    if (stacks != null && body != null && stacks.GetStacks(body) > 0) anyStack = true;
                view.stackResetButton.interactable = anyStack;
            }

            if (stacks == null) SetText(view.stackStatusText, "빙의 스택을 찾지 못했어요.");
            else
            {
                var line = new System.Text.StringBuilder();
                foreach (var body in corpseBodies)
                {
                    if (body == null) continue;
                    if (line.Length > 0) line.Append("  ");
                    line.Append(body.DisplayName).Append(' ').Append(stacks.GetStacks(body)).Append('/').Append(stacks.MaxStacks);
                }
                line.Append("  (HP 보너스는 다음 빙의부터)");
                SetText(view.stackStatusText, line.ToString());
            }

            for (var i = 0; i < view.coinButtons.Length; i++)
                if (view.coinButtons[i] != null) view.coinButtons[i].interactable = wallet != null && i < coinAmounts.Length;
            SetText(view.coinStatusText, wallet != null ? $"코인 {wallet.Balance:N0}" : "코인 지갑을 찾지 못했어요.");

            var on = player != null && player.IsDamageBlockedForTesting;
            if (view.invincibleButton != null) view.invincibleButton.interactable = player != null;
            SetText(view.invincibleButtonText, on ? "무적 ON" : "무적 OFF");
            SetText(view.invincibleStatusText, on
                ? "피해를 막고 영혼 시간이 줄지 않아요."
                : "피격 피해가 정상 적용돼요.");
        }

        private static void SetText(UnityEngine.UI.Text text, string value)
        {
            if (text != null) text.text = value ?? string.Empty;
        }
    }
}
#endif
