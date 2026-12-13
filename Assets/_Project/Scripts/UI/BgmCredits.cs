namespace SoulShift.UI
{
    /// <summary>
    /// BGM 출처(#322). 설정 화면 BGM 분류(#518) 아래에 보여 준다(예전 CREDITS 화면 내용).
    /// 곡 목록과 출처는 Audio/Bgm/ATTRIBUTION.md(#316)의 7곡과 같아야 한다. 곡을 바꾸면 두 곳을 함께 고친다(BgmCreditsTests가 잡는다).
    /// </summary>
    public static class BgmCredits
    {
        public const string Composer = "Kevin MacLeod (incompetech.com)";
        public const string LicenseName = "CC BY 4.0";
        public const string LicenseUrl = "creativecommons.org/licenses/by/4.0";

        public static readonly string[] Tracks =
        {
            "Mysterioso March", "Comfortable Mystery", "Myst on the Moor", "Chase Pulse",
            "The Descent", "Volatile Reaction", "Darkling",
        };

        /// <summary>화면에 그릴 글자. 작곡가, 곡 목록(두 줄로 나눔), 라이선스.</summary>
        public static string BuildText()
        {
            return "BGM  -  " + Composer + "\n"
                + string.Join(" · ", Tracks, 0, 4) + "\n"
                + string.Join(" · ", Tracks, 4, Tracks.Length - 4) + "\n"
                + "Licensed under " + LicenseName + "  " + LicenseUrl;
        }
    }
}
