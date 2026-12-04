namespace SoulShift.Enemies
{
    /// <summary>엘리트 적의 종류(#678). 정의 ID(EnemyDefinition.Id)로 정한다. 네 종류 밖의 엘리트(예: 일반 잡몹)는 Other다.</summary>
    public enum EliteEnemyKind
    {
        Other = 0,
        Knight = 1,
        Mage = 2,
        Assassin = 3,
        Golem = 4
    }

    /// <summary>엘리트 규칙(순수 함수·상수). 종류별 스킬 ID와 쿨타임 기본값.</summary>
    public static class EliteEnemyRules
    {
        /// <summary>
        /// 엘리트 스킬 쿨타임(초). A(#677)의 수치와 같은 값이어야 한다. A의 정의가 아직 없어 임시값(TBD)이며,
        /// A가 수치를 정의하면 EliteSkillUser의 Inspector 값이나 이 상수를 그쪽으로 맞춘다.
        /// </summary>
        public const float DefaultSkillCooldown = 2.5f;

        public const string KnightSkillId = "knight.sword_wave";      // 검기 파동
        public const string MageSkillId = "mage.wandering_embers";    // 떠도는 불씨
        public const string AssassinSkillId = "assassin.fan_daggers"; // 사방 비수
        public const string GolemSkillId = "golem.boulder_throw";     // 거석 투척

        /// <summary>정의 ID로 종류를 정한다. 모르는 ID·null은 Other.</summary>
        public static EliteEnemyKind KindOf(string enemyId)
        {
            switch (enemyId)
            {
                case "enemy.warrior": return EliteEnemyKind.Knight;
                case "enemy.mage": return EliteEnemyKind.Mage;
                case "enemy.assassin": return EliteEnemyKind.Assassin;
                case "enemy.golem": return EliteEnemyKind.Golem;
                default: return EliteEnemyKind.Other;
            }
        }

        /// <summary>종류가 쓰는 스킬 정의 ID. 스킬이 없는 종류(Other)는 null.</summary>
        public static string SkillIdOf(EliteEnemyKind kind)
        {
            switch (kind)
            {
                case EliteEnemyKind.Knight: return KnightSkillId;
                case EliteEnemyKind.Mage: return MageSkillId;
                case EliteEnemyKind.Assassin: return AssassinSkillId;
                case EliteEnemyKind.Golem: return GolemSkillId;
                default: return null;
            }
        }

        /// <summary>유효한 쿨타임(유한한 양수)인지.</summary>
        public static bool IsValidCooldown(float seconds) => seconds > 0f && !float.IsNaN(seconds) && !float.IsInfinity(seconds);
    }
}
