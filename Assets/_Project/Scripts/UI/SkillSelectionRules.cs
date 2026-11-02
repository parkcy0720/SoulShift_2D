using System.Collections.Generic;
using SoulShift.Skills;

namespace SoulShift.UI
{
    /// <summary>선택 화면에 보여 줄 후보 하나. CandidateIndex는 세션 명령(TrySelect)에 넘기는 원래 순서다.</summary>
    public readonly struct SkillOffer
    {
        public SkillOffer(int candidateIndex, SkillDefinition definition, int currentLevel)
        {
            CandidateIndex = candidateIndex;
            Definition = definition;
            CurrentLevel = currentLevel;
        }

        public int CandidateIndex { get; }
        public SkillDefinition Definition { get; }

        /// <summary>지금 보유한 레벨. 0이면 미보유(새 스킬).</summary>
        public int CurrentLevel { get; }

        public int NextLevel => CurrentLevel + 1;
        public bool IsNew => CurrentLevel == 0;
    }

    /// <summary>
    /// 후보 표시 규칙(01 §9, FR-S01·S10). 세션은 카탈로그의 후보를 그대로 주므로 화면에 보일 후보는 여기서 정한다.
    /// 5레벨 제외·후보 0개면 코인 선택지는 확정 규칙이지만 C 세션에 아직 없어 이 정책 함수에 모았다(#129, C와 위치 협의).
    /// </summary>
    public static class SkillSelectionRules
    {
        /// <summary>
        /// 후보를 카탈로그 순서대로 보며 이미 5레벨인 스킬은 뺀다. 최대 maxCount개만 보여 준다.
        /// 잘못된 정의(null·검증 실패)도 고를 수 없으니 뺀다.
        /// </summary>
        public static List<SkillOffer> BuildOffers(IReadOnlyList<SkillDefinition> candidates,
            SkillInventory inventory, int maxCount)
        {
            var offers = new List<SkillOffer>();
            if (candidates == null) return offers;

            for (var index = 0; index < candidates.Count && offers.Count < maxCount; index++)
            {
                var definition = candidates[index];
                if (definition == null || !definition.IsValid) continue;

                var level = CurrentLevel(inventory, definition.Id);
                if (level >= SkillDefinition.MaxLevel) continue;
                offers.Add(new SkillOffer(index, definition, level));
            }

            return offers;
        }

        /// <summary>보유하지 않았으면 0.</summary>
        public static int CurrentLevel(SkillInventory inventory, string skillId)
        {
            if (inventory == null) return 0;
            var slotIndex = inventory.FindSlotIndex(skillId);
            return slotIndex >= 0 && inventory.TryGetSlot(slotIndex, out var slot) ? slot.Level : 0;
        }

        /// <summary>카드에 쓰는 레벨 변화 문구.</summary>
        public static string LevelLabel(SkillOffer offer) =>
            offer.IsNew ? "새 스킬" : $"Lv.{offer.CurrentLevel} → Lv.{offer.NextLevel}";

        /// <summary>얻은 뒤 레벨의 효과 설명. 데이터가 없으면 빈 문자열.</summary>
        public static string Description(SkillDefinition definition, int level) =>
            definition != null && definition.TryGetLevelData(level, out var data) && data.Description != null
                ? data.Description
                : string.Empty;
    }
}
