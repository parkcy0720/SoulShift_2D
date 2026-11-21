#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.Player.DeveloperMode
{
    // 스킬 관리: 검색·추가·교체·제거·레벨 조절. 실제 값은 SkillInventory가 가지며, HUD 아이콘과 자동 발동은
    // SkillInventory.Changed를 통해 기존 경로로 갱신된다. 제거·교체된 스킬의 진행 중 효과도 같은 이벤트로 정리된다.
    public sealed partial class DeveloperWindow
    {
        [Header("스킬 관리")]
        [Tooltip("스킬 검색에서 육체 이름을 보여 주고, 플레이어 자동 스킬 세트를 찾지 못했을 때 목록으로 쓰는 후보 카탈로그. 비워도 된다.")]
        [SerializeField] private BodySkillCandidateCatalog skillCatalog;

        private readonly List<SkillDefinition> allSkills = new List<SkillDefinition>();
        private readonly Dictionary<string, string> bodyNameBySkillId = new Dictionary<string, string>();
        private readonly List<DeveloperSkillRow> resultRows = new List<DeveloperSkillRow>();
        private SkillInventory subscribedInventory;
        private int addLevel = 1;
        private SkillDefinition pendingReplace;
        private int pendingReplaceLevel;

        private void WireSkillButtons()
        {
            if (view.searchField != null) view.searchField.onValueChanged.AddListener(_ => RefreshSkills());
            if (view.levelMinButton != null) view.levelMinButton.onClick.AddListener(() => SetAddLevel(1));
            if (view.levelDownButton != null) view.levelDownButton.onClick.AddListener(() => ChangeAddLevel(-1));
            if (view.levelUpButton != null) view.levelUpButton.onClick.AddListener(() => ChangeAddLevel(1));
            if (view.levelMaxButton != null) view.levelMaxButton.onClick.AddListener(() => SetAddLevel(SkillDefinition.MaxLevel));
            if (view.replaceCancelButton != null) view.replaceCancelButton.onClick.AddListener(() =>
            {
                CancelPendingReplacement();
                SetSkillMessage("교체를 취소했어요.");
                RefreshSkills();
            });

            for (var i = 0; i < view.ownedRows.Length; i++)
            {
                var row = view.ownedRows[i];
                if (row == null) continue;
                var slot = i;
                if (row.actionButton != null) row.actionButton.onClick.AddListener(() => OnOwnedAction(slot));
                if (row.levelMinButton != null) row.levelMinButton.onClick.AddListener(() => SetOwnedLevel(slot, 1));
                if (row.levelDownButton != null) row.levelDownButton.onClick.AddListener(() => ChangeOwnedLevel(slot, -1));
                if (row.levelUpButton != null) row.levelUpButton.onClick.AddListener(() => ChangeOwnedLevel(slot, 1));
                if (row.levelMaxButton != null) row.levelMaxButton.onClick.AddListener(() => SetOwnedLevel(slot, SkillDefinition.MaxLevel));
            }

            if (view.resultRowTemplate != null) view.resultRowTemplate.gameObject.SetActive(false);
        }

        private void SubscribeInventory()
        {
            if (inventory == subscribedInventory) return;
            UnsubscribeInventory();
            subscribedInventory = inventory;
            if (subscribedInventory != null) subscribedInventory.Changed += OnInventoryChanged;
        }

        private void UnsubscribeInventory()
        {
            if (subscribedInventory != null) subscribedInventory.Changed -= OnInventoryChanged;
            subscribedInventory = null;
        }

        private void OnInventoryChanged()
        {
            if (IsOpen) RefreshSkills();
        }

        /// <summary>
        /// 현재 게임의 플레이어 스킬 목록. 플레이어 자동 스킬 세트(PlayerAutomaticSkills)에 실제로 붙은 스킬을 쓴다.
        /// 여기 있는 스킬만 자동 발동하므로, 추가한 스킬이 바로 발동하는지 확인할 수 있다.
        /// </summary>
        private void CollectSkills()
        {
            allSkills.Clear();
            bodyNameBySkillId.Clear();
            var ids = new HashSet<string>();

            if (skillSet != null)
                foreach (var behaviour in skillSet.GetComponentsInChildren<AutoSkillBehaviour>(true))
                    AddSkill(behaviour != null ? behaviour.ConfiguredDefinition : null, ids);

            if (skillCatalog == null) return;
            foreach (var body in corpseBodies)
            {
                if (body == null || skillCatalog.GetCandidates(body.Id, out var candidates) != SkillCandidateLookupResult.Success)
                    continue;
                foreach (var skill in candidates)
                {
                    if (skill == null) continue;
                    if (!bodyNameBySkillId.ContainsKey(skill.Id)) bodyNameBySkillId[skill.Id] = body.DisplayName;
                    if (skillSet == null) AddSkill(skill, ids);
                }
            }

            // 육체 순서(기사·마법사·암살자·골렘)로 묶고 그 안에서는 원래 순서를 유지한다.
            var order = new Dictionary<SkillDefinition, int>();
            for (var i = 0; i < allSkills.Count; i++) order[allSkills[i]] = i;
            allSkills.Sort((a, b) =>
            {
                var byBody = BodyOrder(a).CompareTo(BodyOrder(b));
                return byBody != 0 ? byBody : order[a].CompareTo(order[b]);
            });
        }

        private void AddSkill(SkillDefinition skill, HashSet<string> ids)
        {
            if (skill != null && skill.IsValid && ids.Add(skill.Id)) allSkills.Add(skill);
        }

        private int BodyOrder(SkillDefinition skill)
        {
            if (!bodyNameBySkillId.TryGetValue(skill.Id, out var bodyName)) return int.MaxValue;
            for (var i = 0; i < corpseBodies.Length; i++)
                if (corpseBodies[i] != null && corpseBodies[i].DisplayName == bodyName) return i;
            return int.MaxValue;
        }

        private string BodyNameOf(SkillDefinition skill)
        {
            return skill != null && bodyNameBySkillId.TryGetValue(skill.Id, out var name) ? name : null;
        }

        private static string NameOf(SkillDefinition skill)
        {
            if (skill == null) return "(없는 스킬)";
            return string.IsNullOrWhiteSpace(skill.DisplayName) ? skill.Id : skill.DisplayName;
        }

        /// <summary>스킬을 바꿀 수 없는 이유. 진행 중인 스킬 선택·교체 화면의 대기 상태를 깨지 않도록 그동안은 막는다.</summary>
        private string GetSkillEditBlockReason()
        {
            if (inventory == null) return "스킬 인벤토리를 찾지 못했어요.";
            if ((flow != null && flow.IsPausedFor(PauseReason.Selection)) || inventory.PendingReplacement != null)
                return DeveloperWindowRules.SelectionOpenReason;
            return null;
        }

        private void ChangeAddLevel(int delta) => SetAddLevel(addLevel + delta);

        /// <summary>새로 추가할 스킬의 시작 레벨을 정한다(1~최대로 자른다). 최소·최대 버튼이 쓴다.</summary>
        private void SetAddLevel(int level)
        {
            addLevel = DeveloperWindowRules.ClampSkillLevel(level);
            RefreshSkills();
        }

        private void AddSkillFromSearch(SkillDefinition skill)
        {
            var blocked = GetSkillEditBlockReason();
            if (blocked != null || skill == null)
            {
                SetSkillMessage(blocked);
                RefreshSkills();
                return;
            }

            if (inventory.IsFull)
            {
                // 슬롯이 가득 차면 보유 목록에서 교체할 스킬을 직접 고르게 한다.
                pendingReplace = skill;
                pendingReplaceLevel = addLevel;
                SetSkillMessage(null);
                RefreshSkills();
                return;
            }

            SetSkillMessage(inventory.TryStore(skill, addLevel, out _)
                ? $"{NameOf(skill)} Lv{addLevel}을(를) 추가했어요."
                : $"{NameOf(skill)}을(를) 추가하지 못했어요.");
            RefreshSkills();
        }

        private void OnOwnedAction(int slotIndex)
        {
            if (pendingReplace != null) ReplaceSlot(slotIndex);
            else RemoveSlot(slotIndex);
        }

        private void RemoveSlot(int slotIndex)
        {
            var blocked = GetSkillEditBlockReason();
            if (blocked == null && inventory.TryRemoveAt(slotIndex, out var removed))
                SetSkillMessage($"{NameOf(removed.Definition)}을(를) 제거했어요.");
            else
                SetSkillMessage(blocked ?? "제거하지 못했어요.");
            RefreshSkills();
        }

        // 고른 슬롯을 비운 뒤 새 스킬을 넣는다. 슬롯이 가득 찬 상태에서 하나를 비우므로 같은 칸에 들어간다.
        // 실패하면 비운 스킬을 같은 레벨로 되돌린다.
        private void ReplaceSlot(int slotIndex)
        {
            var blocked = GetSkillEditBlockReason();
            var skill = pendingReplace;
            var level = pendingReplaceLevel;
            CancelPendingReplacement();
            if (blocked != null || skill == null)
            {
                SetSkillMessage(blocked);
                RefreshSkills();
                return;
            }

            if (!inventory.TryRemoveAt(slotIndex, out var removed))
            {
                SetSkillMessage("교체할 스킬을 찾지 못했어요.");
            }
            else if (inventory.TryStore(skill, level, out _))
            {
                SetSkillMessage($"{NameOf(removed.Definition)} → {NameOf(skill)} Lv{level}(으)로 교체했어요.");
            }
            else
            {
                inventory.TryStore(removed.Definition, removed.Level, out _);
                SetSkillMessage("교체하지 못해 원래 스킬로 되돌렸어요.");
            }

            RefreshSkills();
        }

        private void ChangeOwnedLevel(int slotIndex, int delta) => ApplyOwnedLevel(slotIndex, level => level + delta);

        /// <summary>보유 슬롯의 레벨을 바로 정한다(1~최대로 자른다). 최소·최대 버튼이 쓴다.</summary>
        private void SetOwnedLevel(int slotIndex, int level) => ApplyOwnedLevel(slotIndex, _ => level);

        private void ApplyOwnedLevel(int slotIndex, System.Func<int, int> nextLevel)
        {
            var blocked = GetSkillEditBlockReason();
            if (blocked != null || !inventory.TryGetSlot(slotIndex, out var slot) || slot.IsEmpty)
            {
                SetSkillMessage(blocked);
                RefreshSkills();
                return;
            }

            var level = DeveloperWindowRules.ClampSkillLevel(nextLevel(slot.Level));
            if (level != slot.Level && inventory.TrySetLevel(slotIndex, level))
                SetSkillMessage($"{NameOf(slot.Definition)} Lv{slot.Level} → Lv{level}");
            RefreshSkills();
        }

        private void CancelPendingReplacement()
        {
            pendingReplace = null;
            pendingReplaceLevel = 0;
        }

        private void SetSkillMessage(string message)
        {
            if (view.skillMessageText != null) view.skillMessageText.text = message ?? string.Empty;
        }

        private void RefreshSkills()
        {
            var blocked = GetSkillEditBlockReason();
            if (blocked != null && pendingReplace != null) CancelPendingReplacement();

            if (view.addLevelText != null) view.addLevelText.text = $"시작 Lv {addLevel}";
            if (view.levelMinButton != null) view.levelMinButton.interactable = addLevel > 1;
            if (view.levelDownButton != null) view.levelDownButton.interactable = addLevel > 1;
            if (view.levelUpButton != null) view.levelUpButton.interactable = addLevel < SkillDefinition.MaxLevel;
            if (view.levelMaxButton != null) view.levelMaxButton.interactable = addLevel < SkillDefinition.MaxLevel;

            RefreshResults(blocked);
            RefreshOwned(blocked);

            if (view.replaceBar != null) view.replaceBar.SetActive(pendingReplace != null);
            if (view.replaceText != null && pendingReplace != null)
                view.replaceText.text = $"슬롯이 가득 찼어요. {NameOf(pendingReplace)} Lv{pendingReplaceLevel}과(와) 바꿀 스킬의 [교체]를 누르세요.";
            if (blocked != null) SetSkillMessage(blocked);
        }

        private void RefreshResults(string blocked)
        {
            if (view.resultContent == null || view.resultRowTemplate == null) return;

            var query = view.searchField != null ? view.searchField.text : string.Empty;
            var matches = DeveloperWindowRules.FilterSkills(allSkills, query, BodyNameOf);
            while (resultRows.Count < matches.Count)
            {
                var row = Instantiate(view.resultRowTemplate, view.resultContent);
                row.name = $"Result_{resultRows.Count}";
                var index = resultRows.Count;
                if (row.actionButton != null) row.actionButton.onClick.AddListener(() => OnResultAction(index));
                resultRows.Add(row);
            }

            for (var i = 0; i < resultRows.Count; i++)
            {
                var row = resultRows[i];
                var visible = i < matches.Count;
                row.gameObject.SetActive(visible);
                if (!visible) continue;

                var skill = matches[i];
                var owned = inventory != null ? inventory.FindSlotIndex(skill.Id) : -1;
                var ownedLevel = owned >= 0 && inventory.TryGetSlot(owned, out var slot) ? slot.Level : 0;
                SetIcon(row, skill.Icon);
                if (row.nameText != null) row.nameText.text = NameOf(skill);
                if (row.detailText != null)
                {
                    var body = BodyNameOf(skill);
                    var detail = string.IsNullOrEmpty(body) ? string.Empty : body;
                    if (ownedLevel > 0) detail += (detail.Length > 0 ? " · " : string.Empty) + $"보유 Lv{ownedLevel}";
                    row.detailText.text = detail;
                }

                if (row.actionText != null)
                    row.actionText.text = ownedLevel > 0 ? "보유" : inventory != null && inventory.IsFull ? "교체" : "추가";
                if (row.actionButton != null)
                    row.actionButton.interactable = blocked == null && ownedLevel == 0 && pendingReplace != skill;
            }

            if (view.resultRowTemplate != null) view.resultRowTemplate.gameObject.SetActive(false);
            resultSkills = matches;
        }

        private List<SkillDefinition> resultSkills = new List<SkillDefinition>();

        private void OnResultAction(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= resultSkills.Count) return;
            AddSkillFromSearch(resultSkills[rowIndex]);
        }

        private void RefreshOwned(string blocked)
        {
            if (view.ownedTitleText != null)
                view.ownedTitleText.text = inventory != null
                    ? $"보유 스킬 {inventory.Count}/{SkillInventory.Capacity}"
                    : "보유 스킬 -";

            var replacing = pendingReplace != null;
            for (var i = 0; i < view.ownedRows.Length; i++)
            {
                var row = view.ownedRows[i];
                if (row == null) continue;

                SkillSlot slot = default;
                var hasSlot = inventory != null && inventory.TryGetSlot(i, out slot) && !slot.IsEmpty;
                SetIcon(row, hasSlot ? slot.Definition.Icon : null);
                if (row.nameText != null) row.nameText.text = hasSlot ? NameOf(slot.Definition) : "빈 슬롯";
                if (row.nameText != null) row.nameText.color = hasSlot ? Color.white : EmptySlotColor;
                if (row.levelText != null) row.levelText.text = hasSlot ? $"Lv{slot.Level}" : string.Empty;

                SetButton(row.levelMinButton, hasSlot && !replacing, blocked == null && slot.Level > 1);
                SetButton(row.levelDownButton, hasSlot && !replacing, blocked == null && slot.Level > 1);
                SetButton(row.levelUpButton, hasSlot && !replacing, blocked == null && slot.Level < SkillDefinition.MaxLevel);
                SetButton(row.levelMaxButton, hasSlot && !replacing, blocked == null && slot.Level < SkillDefinition.MaxLevel);
                SetButton(row.actionButton, hasSlot, blocked == null);
                if (row.actionText != null) row.actionText.text = replacing ? "교체" : "제거";
            }
        }

        private static readonly Color EmptySlotColor = new Color(0.6f, 0.65f, 0.72f, 1f);

        private static void SetButton(UnityEngine.UI.Button button, bool visible, bool interactable)
        {
            if (button == null) return;
            if (button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
            button.interactable = interactable;
        }

        private static void SetIcon(DeveloperSkillRow row, Sprite sprite)
        {
            if (row.icon == null) return;
            row.icon.sprite = sprite;
            row.icon.enabled = sprite != null;
        }
    }
}
#endif
