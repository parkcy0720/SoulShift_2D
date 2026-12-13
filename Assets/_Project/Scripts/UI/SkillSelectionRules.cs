using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Skills;
using UnityEngine.InputSystem;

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
        /// 선택 화면이 처리하는 키(Esc·Enter·숫자패드 Enter·Space·방향키·WASD) 중 하나가 이번 입력 갱신에 눌렸는지.
        /// keyboard.anyKey.wasPressedThisFrame은 키보드 전체가 안 눌림→눌림으로 바뀔 때만 true라, W를 누른 채 Esc를 누르면 false가 된다(#497 리뷰).
        /// 그러면 겹친 두 선택 화면이 입력 점유(GameFlow.TryClaimSelectionInput)를 건너뛰어 Esc 한 번에 둘 다 닫혔다. 개별 키로 본다.
        /// </summary>
        public static bool AnySelectionKeyPressed(Keyboard keyboard)
        {
            if (keyboard == null) return false;
            return keyboard.escapeKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame
                || keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                || keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame
                || keyboard.wKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame
                || keyboard.sKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
        }

        /// <summary>
        /// 선택·교체 화면이 열린 동안(PauseReason.Selection) HUD와 보스 체력판을 숨길지(#367).
        /// 선택 패널이 화면 대부분을 덮어 뒤의 HUD 테두리가 걸쳐 보이므로 기본은 숨긴다. option은 각 HUD의 Inspector 값이다.
        /// </summary>
        public static bool HidesHud(GameState state, bool pausedForSelection, bool option)
        {
            return option && state == GameState.Pause && pausedForSelection;
        }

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

        /// <summary>
        /// 한 줄로 놓인 카드에서 키보드 포커스를 옮긴다(AD-U01). 아직 고른 카드가 없으면 방향과 무관하게 첫 카드,
        /// 끝에서는 넘어가지 않고 멈춘다(반대편으로 돌아가는 방식은 정하지 않아 쓰지 않는다). 카드가 없으면 -1.
        /// </summary>
        public static int MoveInRow(int current, int count, int dx)
        {
            if (count <= 0) return -1;
            if (current < 0 || current >= count) return 0;
            return Math.Max(0, Math.Min(count - 1, current + dx));
        }

        /// <summary>
        /// 격자(교체 화면 10칸 = 5열 2줄)에서 키보드 포커스를 옮긴다. dy는 아래가 +1이다.
        /// 아직 고른 칸이 없으면 첫 칸, 격자 밖으로는 나가지 않고 제자리에 멈춘다. 칸이 없으면 -1.
        /// </summary>
        public static int MoveInGrid(int current, int count, int columns, int dx, int dy)
        {
            if (count <= 0 || columns <= 0) return -1;
            if (current < 0 || current >= count) return 0;

            var column = Math.Max(0, Math.Min(columns - 1, current % columns + dx));
            var row = current / columns + dy;
            var next = row * columns + column;
            return row >= 0 && next < count ? next : current;
        }
    }
}
