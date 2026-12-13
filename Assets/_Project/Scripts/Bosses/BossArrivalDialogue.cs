using System.Collections.Generic;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 등장 컷씬 대사(#565, AD-BS05·AD-Q32). 순서는 ① 적 느낌표·도주 ② 보스 포탈 상승 ③ 컷씬 ④ 필드 확장 ⑤ 전투이며,
    /// 이 클래스는 ③에서 보여 줄 대사와 길이를 정한다. 화면·Scene 없이 시험할 수 있게 상태 없는 함수로 분리했다.
    /// 원문은 Docs/Soul_Shift_요구사항_명세서.md 20.5.1이고, 2026-11-20 사용자 승인 시험값이라 플레이테스트 후 문구·길이를 조정한다.
    /// 보스 번호는 BossDefinition 순서(0 철쇄 집행관, 1 영혼 감찰관, 2 영혼 사냥꾼)다.
    /// </summary>
    public static class BossArrivalDialogue
    {
        /// <summary>대사 한 줄을 보여 주는 시간(초). 시험값.</summary>
        public const float SecondsPerLine = 2.2f;

        private static readonly string[][] Lines =
        {
            // 철쇄 집행관: 철쇄 집행관 전체 화면 컷(카탈로그 10번)의 보스 대사 두 줄을 가져왔다(컷 마지막 줄 '아직… 돌아갈 수 없어.'는 영혼의 말이라 뺐다).
            new[] { "죽음을 거부하고 육체를 옮겨 다니는 영혼이여.", "사후세계의 질서를 어긴 너를 회수하겠다." },
            new[] { "육체는 달라도, 영혼의 흔적은 같군.", "네가 빼앗은 삶을 하나씩 조사하겠다." },
            new[] { "죽음을 미루려고 남의 몸을 전전했구나.", "어떤 육체에 숨든, 내가 거둘 것은 네 영혼이다." },
        };

        // 처치 대사(#693, AD4-11·AD-Q53, 2026-12-04 A 확정·시험값). 중간 보스 2명만 있고 최종 보스(2번)는 컷씬이 나오므로 새로 만들지 않는다.
        private static readonly string[][] DefeatLines =
        {
            new[] { "사슬이...끊어지다니...", "어리석은 자여...무엇을 위해 그리 발악하는가..." },
            new[] { "육체는 바꿔도...네 영혼의 흔적까지는 지울 수 없다...", "사냥꾼은 이미 널 찾았다..." },
        };

        private static readonly string[] NoLines = new string[0];

        /// <summary>그 보스의 처치 대사. 최종 보스와 정의되지 않은 번호는 빈 목록이다.</summary>
        public static IReadOnlyList<string> DefeatLinesFor(int bossIndex)
        {
            return bossIndex >= 0 && bossIndex < DefeatLines.Length ? DefeatLines[bossIndex] : NoLines;
        }

        /// <summary>처치 대사 전체 길이(초). 대사가 없으면 0이다.</summary>
        public static float DefeatTotalSeconds(int bossIndex)
        {
            return DefeatLinesFor(bossIndex).Count * SecondsPerLine;
        }

        /// <summary>처치 후 seconds초에 보여 줄 대사. 범위 밖(음수·끝난 뒤)이면 null.</summary>
        public static string DefeatLineAt(int bossIndex, float seconds)
        {
            var lines = DefeatLinesFor(bossIndex);
            if (seconds < 0f || lines.Count == 0) return null;

            var index = (int)(seconds / SecondsPerLine);
            return index < lines.Count ? lines[index] : null;
        }

        /// <summary>그 보스의 등장 대사. 정의되지 않은 번호는 빈 목록이다.</summary>
        public static IReadOnlyList<string> LinesFor(int bossIndex)
        {
            return bossIndex >= 0 && bossIndex < Lines.Length ? Lines[bossIndex] : NoLines;
        }

        /// <summary>컷씬 전체 길이(초). 대사가 없으면 0이라 컷씬 없이 바로 필드 확장으로 넘어간다.</summary>
        public static float TotalSeconds(int bossIndex)
        {
            return LinesFor(bossIndex).Count * SecondsPerLine;
        }

        /// <summary>컷씬 시작 후 seconds초에 보여 줄 대사. 컷씬 밖(음수·끝난 뒤)이면 null.</summary>
        public static string LineAt(int bossIndex, float seconds)
        {
            var lines = LinesFor(bossIndex);
            if (seconds < 0f || lines.Count == 0) return null;

            var index = (int)(seconds / SecondsPerLine);
            return index < lines.Count ? lines[index] : null;
        }
    }
}
