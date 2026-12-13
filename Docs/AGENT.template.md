# AGENT.md

<!--
사용법
1. 이 파일을 프로젝트 루트에 AGENT.md로 복사한다.  (cp Docs/AGENT.template.md AGENT.md)
2. <> 부분을 자기 정보로 채운다. 필요 없는 항목은 지운다.
3. AGENT.md는 .gitignore에 등록돼 있어 GitHub에 올라가지 않는다. 이 템플릿 파일만 공유된다.
4. 작업이 바뀔 때마다 "지금 하는 작업"과 "진행 메모"를 갱신한다.

참고: Claude Code는 AGENT.md를 자동으로 읽지 않는다.
- 방법 1: 작업을 시작할 때 "AGENT.md 읽고 시작해"라고 말한다.
- 방법 2: 같은 내용을 프로젝트 루트의 CLAUDE.local.md로 저장한다. 매 세션 자동으로 읽힌다.
- CLAUDE.local.md도 .gitignore에 등록돼 있어 GitHub에 올라가지 않는다.
-->

## 나는 누구인가

- 이름: <이름>
- 담당: <A — 플레이어·빙의 / B — 전투·적·보스 / C — 스킬·아이템 / D — 게임 진행·UI·맵>
- Unity·C# 경험: <예: Unity 처음 / C# 기초 / 2D 프로젝트 경험 있음>

## 내 담당 범위

[TEAM_ROLES.md](Docs/TEAM_ROLES.md)의 내 담당 항목을 기준으로 한다.

- 주요 구성 요소: <예: PlayerStateController, PossessionSystem, CollapseSystem>
- 작업 폴더: <예: Assets/_Project/Scripts/Player/>
- 함께 맡은 에셋·연출: <예: 영혼·플레이어 애니메이션 연결, 빙의·육체 소멸 연출>
- 담당 QA: <예: TC-02~08, TC-10~11, TC-16>

## 다른 담당과 연결되는 부분

내가 값을 넘기거나 받는 지점만 적는다. 상대 시스템은 직접 고치지 않는다.

| 연결 | 내가 하는 일 | 상대 담당 |
| --- | --- | --- |
| <예: 적 사망 → 시체 → 빙의> | <예: 시체의 유효 여부를 확인해 빙의> | <예: B — 최호석> |
| <> | <> | <> |

## 지금 하는 작업

- 개발 단계: <1. 공통 기반 / 2. 핵심 재미 검증 / 3. MVP 확장 / 4. 완성·제출>
- 이슈·브랜치: <예: #12, feat/12-player-possession>
- 목표: <이번 작업에서 완성할 것 한두 줄>
- 완료 조건: <어떻게 확인하면 끝난 것인지>

## AI에게 요청하는 방식

- 작업 전에 [00_README.md](Docs/00_README.md), [01_GAME_SPEC.md](Docs/01_GAME_SPEC.md), [02_IMPLEMENTATION_PLAN.md](Docs/02_IMPLEMENTATION_PLAN.md), [TEAM_ROLES.md](Docs/TEAM_ROLES.md)의 관련 부분을 먼저 확인한다.
- 내 담당 폴더 밖의 파일을 수정해야 하면 먼저 알려주고, 필요한 인터페이스와 해당 담당자를 정리해 준다.
- 공용 Scene·Prefab은 수정하지 않는다. 내 기능 Prefab으로 만든다.
- 미정 사항은 임의로 정하지 않고 Inspector 값이나 정책 함수로 분리한 뒤 알려준다.
- 한 번에 작은 단위로 구현하고, 내가 직접 실행해 확인할 방법을 함께 알려준다.
- 설명 방식: <예: 한국어로, 코드마다 왜 이렇게 했는지 짧게 설명 / 결과만 간단히>

## 진행 메모

<!-- 사용법·설정값·남은 문제를 짧게 남긴다. 발표 때 AI 코드 검증 과정 설명에도 쓴다. -->

- <날짜>: <한 일 / 확인한 것 / 남은 문제>
