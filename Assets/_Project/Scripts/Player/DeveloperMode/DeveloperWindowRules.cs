#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using System;
using System.Collections.Generic;
using SoulShift.Skills;

namespace SoulShift.Player.DeveloperMode
{
    /// <summary>
    /// 개발자 창(#393)의 판정 규칙. 화면·Scene 없이 시험할 수 있게 순수 함수로 분리했다.
    /// 반환한 문자열은 창에 그대로 보여 주는 안내 문구다. null이면 허용이다.
    /// </summary>
    public static class DeveloperWindowRules
    {
        public const string MissingRunReason = "런 시간이나 보스 진행을 찾지 못했어요.";
        public const string EncounterReason = "보스 등장 연출·전투가 끝난 뒤에 이동할 수 있어요.";
        public const string EntranceReason = "보스 등장 연출이 끝난 뒤에 이동할 수 있어요.";
        public const string AlreadySpawnedReason = "이번 런에서 이미 등장한 보스예요. 새 런에서 다시 시험해 주세요.";
        public const string SelectionOpenReason = "스킬 선택 화면이 열려 있는 동안에는 바꿀 수 없어요.";
        public const string SoulCollapseReason = "영혼 상태에서는 붕괴 수치를 바꿀 수 없어요.";

        /// <summary>
        /// 보스 시점 이동 버튼을 막는 이유. 기존 보스 연출과 새 연출이 겹치지 않게 연출·전투 중에는 막는다.
        /// 등장 규칙(BossArrivalSequence)이 없는 Scene에서는 보스 등장 연출(BossEntrance)이 재생되는 동안만 막는다.
        /// 등장이 끝난 보스와 다음 보스가 겹쳐 존재하는 것은 정식 규칙(FR-B05)이라 막지 않는다.
        /// </summary>
        public static string GetBossJumpBlockReason(bool hasRunAndBosses, bool encounterActive, bool entrancePlaying,
            bool alreadySpawned)
        {
            if (!hasRunAndBosses) return MissingRunReason;
            if (encounterActive) return EncounterReason;
            if (entrancePlaying) return EntranceReason;
            if (alreadySpawned) return AlreadySpawnedReason;
            return null;
        }

        public const string TimeOverNoBossReason = "시간 종료 테스트는 필드에 살아 있는 보스에게만 쓸 수 있어요.";
        public const string TimeOverRunningReason = "시간 종료 연출이 이미 진행 중이에요.";

        /// <summary>
        /// 시간 종료 테스트(#686) 버튼을 막는 이유. 보스가 필드에 살아 있고 등장 연출이 끝났으며 점프 연출이 돌지 않을 때만 허용(null)한다.
        /// </summary>
        public static string GetTimeOverTestBlockReason(bool hasRun, bool bossAlive, bool entrancePlaying, bool strikeRunning)
        {
            if (!hasRun) return MissingRunReason;
            if (strikeRunning) return TimeOverRunningReason;
            if (!bossAlive) return TimeOverNoBossReason;
            if (entrancePlaying) return EntranceReason;
            return null;
        }

        /// <summary>스킬 레벨을 기존 데이터 범위(1~SkillDefinition.MaxLevel)로 자른다.</summary>
        public static int ClampSkillLevel(int level)
        {
            return Math.Max(1, Math.Min(SkillDefinition.MaxLevel, level));
        }

        /// <summary>
        /// 이름·ID·육체 이름에 검색어가 들어 있는 스킬만 고른다(대소문자·앞뒤 공백 무시). 검색어가 비면 모두 돌려준다.
        /// 순서는 입력 순서를 유지한다. bodyNameOf는 비워도 된다.
        /// </summary>
        public static List<SkillDefinition> FilterSkills(IEnumerable<SkillDefinition> skills, string query,
            Func<SkillDefinition, string> bodyNameOf = null)
        {
            var result = new List<SkillDefinition>();
            if (skills == null) return result;

            var needle = (query ?? string.Empty).Trim();
            foreach (var skill in skills)
            {
                if (skill == null) continue;
                if (needle.Length == 0
                    || Contains(skill.DisplayName, needle)
                    || Contains(skill.Id, needle)
                    || Contains(bodyNameOf?.Invoke(skill), needle))
                    result.Add(skill);
            }

            return result;
        }

        private static bool Contains(string text, string needle)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
#endif
