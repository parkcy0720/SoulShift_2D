using System.Collections.Generic;
using SoulShift.Skills;

namespace SoulShift.UI
{
    /// <summary>선택 화면에 보여 줄 후보 하나. CandidateIndex는 세션 명령(TrySelect)에 넘기는 필터 후 Candidates 안의 순서다.</summary>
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
    /// C가 만렙을 제외한 후보를 제공한다. UI는 그 순서와 세션 인덱스를 보존한다.
    /// 코인 지급 가능 여부는 Session.HasCoinReward만 사용한다.
    /// </summary>
    public static class SkillSelectionRules
    {
        /// <summary>
        /// 후보를 카탈로그 순서대로 보며 이미 만렙인 스킬은 뺀다. 최대 maxCount개만 보여 준다.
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
