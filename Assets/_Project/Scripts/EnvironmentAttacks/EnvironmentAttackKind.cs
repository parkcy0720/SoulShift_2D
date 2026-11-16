namespace SoulShift.EnvironmentAttacks
{
    /// <summary>일회용 환경 공격 종류(상자 선택창 3종). 보스 쪽 대응: 화로 불꽃=Circle, 감시 광선=Band, 영혼 균열=Rift.</summary>
    public enum EnvironmentAttackKind
    {
        /// <summary>화로 불꽃. 화면 안 적 위치에 원형 폭발(집행관 버전).</summary>
        BrazierFlame = 0,

        /// <summary>감시 광선. 화면 안 적 높이의 가로 광선(감찰관 버전).</summary>
        WatcherBeam = 1,

        /// <summary>영혼 균열. 플레이어에서 가장 가까운 적 방향으로 뻗는 부채꼴 균열(사냥꾼 버전).</summary>
        SoulRift = 2,
    }
}
