namespace SoulShift.Core
{
    /// <summary>
    /// 일시정지를 건 이유. 이유가 하나라도 남아 있으면 PAUSE를 유지한다(TEAM_ROLES 정지 사유별 관리).
    /// </summary>
    public enum PauseReason
    {
        /// <summary>ESC로 연 Pause 메뉴.</summary>
        Menu,

        /// <summary>능력 선택·교체 화면(FR-G04).</summary>
        Selection,

        /// <summary>QA용 개발자 창(에디터·개발 빌드 전용, #393). 창을 닫을 때 이 사유만 푼다.</summary>
        DeveloperTool,

        /// <summary>HUD 상점 버튼으로 연 인게임 상점(#413, 01 §18.1). 상점을 닫을 때 이 사유만 푼다.</summary>
        Shop,

        /// <summary>스토리 컷씬. 종료 시 이 사유만 해제한다(#512).</summary>
        Story,

        /// <summary>영혼 사냥꾼의 맵 변경 연출(#552). 연출 동안 전투·타이머를 멈추고, 끝나면 이 사유만 해제한다.</summary>
        MapChange,

        /// <summary>시간 종료 보스 점프 일격 연출(#686). 대사부터 착지까지 화면 전체를 멈추고, 착지 직전에 이 사유만 해제한 뒤 사망 처리한다.</summary>
        TimeOver,

        /// <summary>중간 보스 처치 대사(#693). 대사가 나오는 동안 플레이어·적·잡몹·붕괴·타이머를 모두 멈추고, 대사가 끝나면 이 사유만 푼다.</summary>
        BossDefeat
    }
}
