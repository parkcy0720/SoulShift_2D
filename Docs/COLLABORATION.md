# Soul Shift 협업 규칙

> Unity 프로젝트를 개발하는 4인 팀의 Git Flow 기반 협업 기준이다.
> main은 발표·배포 버전, develop은 개발 통합 버전으로 구분하며 release와 hotfix 브랜치를 운영한다.

## 1. 핵심 원칙

- 저장소 기본 브랜치는 `main`으로 두고 발표·배포 가능한 안정 버전을 유지한다.
- 일상 개발은 `develop`에서 통합한다. develop도 컴파일·기본 실행이 가능해야 하며 통합 테스트를 수행한다.
- 일반 개발 변경은 최신 `develop`에서 만든 짧은 작업 브랜치에서 진행하고, PR을 통해 `develop`에 병합한다.
- `main`과 `develop` 직접 Push 및 Force Push는 금지한다.
- PR 작성자 외 팀원 최소 1명의 승인과 관련 테스트 완료 후 병합한다.
- 하나의 Issue와 PR은 하나의 작업 목적을 가진다. 큰 기능은 실행 가능한 작은 단위로 나눈다.
- 담당 분야가 같더라도 개인별 장기 브랜치를 유지하지 않는다.
- 기획 변경과 미정 규칙 확정은 팀에서 논의하고, 기획서·요구사항 명세서에 반영한 뒤 구현한다.

## 2. 작업 흐름

1. Issue를 만들고 담당자, 작업 범위, 완료 조건을 기록한다.
2. 수정할 공용 파일과 다른 작업의 의존성을 공유한다.
3. 최신 `develop`에서 작업 브랜치를 생성한다.
4. 개발하고 Unity에서 직접 테스트한다.
5. 의미 있는 단위로 Commit하고 원격 작업 브랜치에 Push한다.
6. `develop`을 대상으로 PR을 작성하고 리뷰를 요청한다.
7. 리뷰 수정사항을 같은 브랜치에 반영하고 재검증한다.
8. 병합 조건을 충족하면 Create a merge commit으로 병합한다.
9. 병합된 `develop`을 실행 확인하고 완료 상태와 테스트 결과를 기록한다.
10. 사용이 끝난 원격 작업 브랜치를 삭제하고, 다음 작업은 최신 `develop`에서 시작한다.

## 3. 브랜치 규칙

| 브랜치 | 역할 | 생성 기준 / PR 대상 |
| --- | --- | --- |
| `main` | 발표·배포 안정 버전 | 기본 브랜치 |
| `develop` | 개발 통합 및 테스트 | 최초 main에서 생성, 장기 유지 |
| `feat/*` | 새로운 기능 | develop / develop |
| `fix/*` | 버그 수정 | develop / develop |
| `docs/*` | 문서 변경 | develop / develop |
| `refactor/*` | 동작을 유지하는 구조 개선 | develop / develop |
| `test/*` | 테스트 추가·수정 | develop / develop |
| `chore/*` | 설정, 패키지 등 기타 작업 | develop / develop |
| `design/*` | UI·시각 표현 작업 | develop / develop |
| `release/*` | 출시 준비·최종 QA | develop / main과 develop |
| `hotfix/*` | 배포 버전 긴급 수정 | main / main과 develop (진행 중 release에도 반영) |

일반 작업 브랜치명은 `타입/이슈번호-작업-내용`으로 작성한다. 출시 브랜치는 `release/0.1.0`, 긴급 수정은 `hotfix/35-startup-crash`처럼 작성한다. 영어 소문자와 하이픈을 사용한다.

```text
feat/12-player-possession
fix/31-decay-gauge
docs/40-requirements
design/42-passive-slots
```

`mybranch`, 개인 이름, `test123`처럼 작업을 알 수 없는 이름은 사용하지 않는다.

## 4. 작업 시작과 동기화

### 새 작업 시작

브랜치를 전환하기 전에 `git status`로 미커밋 변경을 확인한다. 작업은 현재 브랜치에 Commit하거나 안전하게 보관하고, 다른 브랜치로 무심코 가져가지 않는다. Unity Scene을 저장하고 에디터를 닫은 뒤 브랜치를 전환한다.

```bash
git status
git switch develop
git pull --ff-only origin develop
git switch -c feat/12-player-possession
```

`--ff-only`가 실패하면 로컬 develop의 변경 여부를 확인하고 팀원과 해결한다. 강제 초기화로 덮어쓰지 않는다.

### 진행 중인 브랜치에 최신 develop 반영

현재 작업을 Commit하고, 작업 브랜치에 있는지 확인한 후 실행한다.

```bash
git branch --show-current
git fetch origin
git merge origin/develop
```

충돌을 해결한 뒤 Unity 테스트를 다시 수행하고 Push한다. 공유 브랜치는 임의 Rebase나 Force Push로 이력을 바꾸지 않는다.

GitHub Desktop을 사용해도 생성 기준과 PR 대상은 모두 `develop`으로 동일하게 적용한다.

## 5. Issue 규칙

- 기능·버그·설정 작업은 시작 전에 Issue를 만든다. 단순 오탈자 수정은 Issue 없이 PR을 작성할 수 있다.
- 제목은 `[Feat] 플레이어 빙의 구현`처럼 타입과 작업 내용을 적는다.
- 담당자는 원칙적으로 1명으로 지정하고, 협업자가 있으면 본문에 기록한다.
- 다른 기능이 선행되어야 하면 관련 Issue와 의존 관계를 적는다.
- 요구사항 ID가 있으면 함께 기록한다. 미정 내용을 임의로 구현하지 않는다.

### Issue 본문 예시

```markdown
## 작업 내용
시체 근처에서 E 키로 빙의하는 기능 구현

## 관련 요구사항
- POS-002

## 작업 범위
- 시체 탐지 및 입력 처리
- 공용 BodyData 변경 필요 여부 공유

## 완료 조건
- [ ] 유효한 시체에서만 빙의된다.
- [ ] 범위 밖에서는 빙의되지 않는다.
- [ ] 테스트 Scene에서 실행 결과를 확인했다.

## 의존성 및 참고
- 선행 Issue, 기획서 항목, 참고 이미지
```

## 6. Commit 규칙

형식은 `타입: 주요 내용`이며 콜론 뒤에 한 칸을 띄운다. 본문은 한국어로 작성해도 된다.

| 타입 | 용도 |
| --- | --- |
| feat | 새 기능 |
| fix | 버그 수정 |
| docs | 문서 |
| style | 동작 변경 없는 코드 형식 수정 |
| design | UI·시각 표현 |
| test | 테스트 |
| refactor | 동작 변경 없는 구조 개선 |
| chore | 설정·의존성·기타 관리 |
| rename | 파일·폴더 이름 변경 |
| remove | 파일·기능 삭제 |

- 한 Commit에는 하나의 의미 있는 변경을 담는다.
- 관련 없는 전체 코드 포맷 변경이나 파일 이동을 기능 수정에 섞지 않는다.
- `수정`, `최종수정`, `asdf`처럼 내용을 알 수 없는 메시지는 사용하지 않는다.
- Push 전 `git status`, `git diff`, `git diff --staged`로 포함 파일을 확인한다.
- 필요한 파일만 Stage하고, 에셋에 연결된 `.meta` 파일도 함께 확인한다.

```bash
git commit -m "feat: 시체 근처 빙의 입력 처리"
git push -u origin feat/12-player-possession
```

위 명령은 변경 파일을 선택해 Stage한 뒤 실행한다.

## 7. Pull Request 규칙

- 일반 작업 PR 대상은 `develop`이다. release와 hotfix는 브랜치 표 및 아래 출시 절차를 따른다.
- 제목은 `[Feat] 플레이어 빙의 구현 (#12)` 형식으로 작성한다.
- 작업 범위, 구현 방식, 실행 방법, 실제 테스트 결과를 적는다.
- UI·게임플레이 변경에는 가능한 경우 스크린샷이나 짧은 영상을 첨부한다.
- 미완성 작업은 Draft PR로 공유하고, 준비되면 리뷰 요청 상태로 전환한다.
- 작성자는 먼저 자신의 Diff를 확인하고 리뷰어를 지정한다.
- 일반 PR은 `Refs #12`로 Issue를 연결한다. 기본 브랜치가 main이므로 develop 병합만으로 자동 종료된다고 가정하지 않는다.
- develop 통합 검증이 끝나면 담당자가 PR 링크와 결과를 남기고 기능 Issue를 수동 종료한다. 출시 완료 여부는 별도 release Issue로 관리한다.

### PR 본문 예시

```markdown
## 변경 내용
- 구현 내용과 변경 이유

## 관련 요구사항 / Issue
- POS-002
- Refs #12

## 주요 파일 및 영향 범위
- 수정한 Scene, Prefab, 공용 인터페이스

## 구현 방식
- 핵심 구조와 선택 이유

## 테스트
- Unity 버전:
- 실행 Scene:
- 재현 절차:
- 기대 결과 / 실제 결과:
- 관련 TC 결과:
- 미실행 항목과 사유:

## 리뷰 요청 사항
- 특히 확인할 부분, 남은 제약

## 체크리스트
- [ ] 관련 없는 파일과 비밀정보가 포함되지 않았다.
- [ ] 컴파일 오류와 새로 발생한 Console 오류가 없다.
- [ ] 관련 기능과 예외 상황을 직접 테스트했다.
- [ ] 필요한 문서와 에셋 참조를 갱신했다.
```

본문 양식 외에도 [.github/pull_request_template.md](.github/pull_request_template.md)와 [.github/ISSUE_TEMPLATE/feature_request.md](.github/ISSUE_TEMPLATE/feature_request.md), [버그 양식](.github/ISSUE_TEMPLATE/bug_report.md)을 제공한다. 해당 경로를 저장소에 반영한 뒤 GitHub에서 표시를 확인한다.

## 8. 리뷰와 병합

### 리뷰 규칙

- 작성자 외 최소 1명이 Approve해야 한다. 작성자는 본인 PR을 승인할 수 없다.
- 공용 인터페이스나 Scene 변경은 영향을 받는 담당자에게 리뷰를 요청한다.
- 리뷰 요청을 받으면 다음 작업일 안에 확인하거나 가능한 시간을 알린다.
- 피드백에는 문제와 이유를 적고, 필수 수정과 선택 제안을 구분한다.
- `Changes requested` 항목은 해결 후 재검토를 요청한다.
- 승인 후 로직이 바뀌거나 충돌을 해결했다면 변경 내용을 알리고 다시 확인받는다.

### 병합 조건

- [ ] Draft 상태가 아니다.
- [ ] 작업 범위의 완료 조건을 충족했다.
- [ ] 작성자 외 팀원 1명 이상이 최신 변경을 승인했다.
- [ ] 필수 리뷰 의견과 충돌이 해결되었다.
- [ ] 최신 PR 대상 브랜치와 통합한 상태에서 관련 Unity 테스트를 통과했다.
- [ ] 설정된 필수 자동 검사가 있다면 모두 통과했다.
- [ ] 미실행 테스트를 통과했다고 표시하지 않았다.

조건이 충족되면 PR 작성자가 **Create a merge commit**으로 병합한다. 부재 시 지정한 팀원이 대신한다. 이 팀은 브랜치 간 이력을 보존하기 위해 Squash 및 Rebase merge를 사용하지 않는다. release와 hotfix의 최종 병합은 출시 담당자가 관리한다.

CI가 아직 없다면 PR에 수동 테스트 결과를 반드시 적는다. 문서에 규칙을 적는 것만으로 CI나 브랜치 보호가 활성화되지는 않는다.

## 9. 병합 후와 발표 빌드

- 병합자는 최신 develop에서 관련 기능을 실행 확인하고 결과를 PR에 기록한다.
- 문제 발견 시 Issue를 다시 열거나 새 버그 Issue를 연결한다.
- 원격 작업 브랜치는 병합 완료와 미반영 작업 유무를 확인한 뒤 삭제한다.
- 다음 작업은 아래처럼 최신 develop에서 새 브랜치를 만든다. 병합한 이전 브랜치를 재사용하지 않는다.

```bash
git switch develop
git pull --ff-only origin develop
git switch -c feat/18-enemy-ai
```

### release: 발표·배포 준비

1. 출시 대상 기능이 develop에 모이면 출시 담당자가 최신 develop에서 `release/0.1.0`을 만든다.
2. release에는 버그 수정, 버전 정보, QA 문서만 반영한다. 새 기능은 develop에서 계속 개발한다.
3. release 수정은 해당 release에서 별도 fix 브랜치를 만들고 PR로 되돌려 합친다.
4. 전체 QA와 PC 빌드를 검증하고, 출시 담당자 외 최소 1명이 승인한다.
5. `release/0.1.0 → main` PR을 Merge Commit으로 병합한다. 동시에 두 release를 출시하지 않는다.
6. 검증한 main의 Commit에 `v0.1.0` 태그를 지정하고 빌드, Commit SHA, Unity 버전, QA 결과를 기록한다.
7. 같은 release에서 `develop`으로 별도 PR을 보내 출시 준비 중 수정 사항을 반영한다.
8. main과 develop 양쪽 반영 및 실행 확인이 끝난 뒤 release를 삭제한다. 첫 PR 병합 직후 자동 삭제하지 않는다.

release 분기 후 새로운 develop 기능을 release로 통째로 가져오지 않는다. main이 hotfix로 바뀌었다면 출시 전에 그 수정 사항을 release에도 반영하고 재검증한다.

## 10. Unity 협업 규칙

### 버전과 파일 관리

- 팀이 합의한 Unity 버전을 사용한다. 버전·패키지·프로젝트 설정 변경은 별도 Issue와 PR에서 합의한다.
- `Assets/`, `Packages/`, `ProjectSettings/`를 Git으로 관리한다.
- 추적하는 에셋과 폴더의 `.meta`도 함께 관리한다. 임의로 삭제하거나 재생성하지 않는다.
- 에셋 이동·이름 변경은 가능한 Unity 에디터에서 수행하고 `.meta`의 이동도 확인한다.
- Unity용 `.gitignore`로 `Library/`, `Temp/`, `Logs/`, `obj/`, 개인 설정 및 생성된 빌드 산출물을 제외한다.
- 최초 프로젝트 설정 시 텍스트 직렬화와 메타데이터 버전 관리를 팀에서 확인하고 설정 변경은 PR로 공유한다.
- 불필요한 대용량 파일을 커밋하지 않는다. 대형 원본 에셋은 추가 전에 저장 방식과 Git LFS 사용 여부를 합의한다.

### Scene과 Prefab

- 같은 Scene·Prefab을 동시에 수정하지 않도록 Issue 또는 팀 채널에 수정 시작과 종료를 공유한다.
- 통합 Scene은 담당자를 지정한다. 담당 외 수정이 필요하면 먼저 알린다.
- 개발은 기능별 테스트 Scene과 Prefab으로 분리한다.
- 예시 경로: `Assets/Scenes/Test/PlayerTest.unity`, `Assets/Scenes/Test/EnemyTest.unity`.
- Prefab만 전달하고 완료로 처리하지 않는다. 연결 방법과 필요한 Inspector 참조를 PR에 기록한다.
- 충돌 후 Missing Script, 끊어진 Inspector 참조, 중복 오브젝트 여부를 Unity에서 확인한다.

## 11. 충돌과 긴급 수정

- 충돌이 나면 PR 작성자가 상대 변경 담당자와 함께 해결한다.
- Scene, Prefab, ProjectSettings, 공용 Manager는 한쪽 변경을 통째로 덮어쓰지 않는다.
- 해결한 파일을 검토하고 관련 기능을 다시 테스트한 뒤 Commit·Push한다.
- 해결 방법이 불명확하면 작업을 멈추고 공유한다. `git reset --hard`나 Force Push로 숨기지 않는다.
- develop에서만 발생한 오류는 develop 기준 `fix/*`로 수정한다.
- 배포된 main의 치명적 오류는 최신 main에서 `hotfix/이슈번호-내용`을 만든다.
- 수정·검증·리뷰 후 hotfix → main PR을 Merge Commit으로 병합하고 새 패치 버전 태그와 빌드를 기록한다.
- hotfix → develop PR도 병합해 수정이 다음 버전에서 사라지지 않게 한다.
- 진행 중인 release가 있다면 hotfix → release PR도 반영한다. 이 팀은 develop과 진행 중 release에 모두 즉시 반영한다.
- 충돌 시 다음 버전의 버전 번호를 과거 패치 번호로 덮어쓰지 않는다. 각 대상에서 테스트하고 모든 반영이 끝난 뒤 hotfix를 삭제한다.
- 즉시 복구가 필요하면 문제 PR을 되돌리는 Revert PR을 검토한다. main과 develop의 이력을 강제로 지우지 않는다.

## 12. AI 활용 규칙

- AI에 현재 기획, 요구사항, 공용 인터페이스와 이 협업 규칙을 제공한다.
- AI가 작성했더라도 담당자가 코드와 실행 결과를 책임진다.
- AI가 제안한 미정 게임 규칙, 추가 패키지, 공용 구조 변경은 합의 없이 반영하지 않는다.
- API 키, 토큰, 비밀번호와 불필요한 개인정보를 프롬프트나 저장소에 넣지 않는다.
- AI의 “테스트 통과” 설명만으로 완료 처리하지 않는다. 실제 실행한 테스트와 결과를 기록한다.
- 외부 코드와 에셋은 사용 조건을 확인하고 필요한 출처를 남긴다.

## 13. 작업 상태와 완료 기준

GitHub Issue와 PR을 코드 작업 기록의 기준으로 삼는다. Notion을 병행한다면 Issue 링크를 연결하고 아래 상태를 맞춘다. 자동화가 없으면 담당자가 수동 갱신한다.

| 상태 | 기준 |
| --- | --- |
| 시작 전 | 범위와 담당자가 정해짐 |
| 진행 중 | 개발 시작, Draft PR 포함 |
| 리뷰 중 | 테스트 기록과 PR 작성 후 리뷰 요청 |
| 완료 | PR 병합 및 develop 실행 확인 완료 |
| 취소됨 | 중단 사유를 기록하고 Issue 정리 |

Push만으로 완료 처리하지 않는다. 관련 Issue의 완료 조건, 리뷰, develop 병합 및 통합 확인까지 끝나야 완료다.

## 14. 저장소 관리자 설정 체크리스트

다음은 관리자가 확인할 설정 목록이며, 이 문서 작성으로 실제 설정되지는 않는다. 저장소에서 지원되는 보호 기능을 사용하고, 사용할 수 없는 항목은 팀 운영 규칙으로 지킨다.

- [ ] 기본 브랜치를 main으로 설정하고 develop 생성·유지
- [ ] main과 develop 병합에 PR 및 작성자 외 승인 1명 이상 요구
- [ ] 변경 후 오래된 승인 무효화 또는 최신 변경 재승인 규칙 적용
- [ ] 미해결 리뷰 대화 처리 요구
- [ ] main과 develop Force Push와 삭제 제한
- [ ] Create a merge commit 허용; 이 팀은 Squash/Rebase merge 미사용
- [ ] Merge Commit과 충돌하는 선형 이력 강제 설정 미사용
- [ ] release/hotfix의 다중 대상 반영 전 자동 브랜치 삭제 방지
- [ ] CI 구축 후 실제 검사 이름을 필수 상태 검사에 등록
- [ ] 기존 문서의 develop 대상 PR 규칙을 이 문서와 일치시키기

이 문서 묶음의 TEAM_ROLES.md, CONTRIBUTING.md, AGENTS.md는 본 Git Flow 규칙을 참조한다. 기존 저장소에 다른 복사본이 있다면 이 문서와 함께 갱신한다.

## 참고

- 입력 자료: 팀 기존 CONTRIBUTING.md
- [Git Flow 원안: A successful Git branching model](https://nvie.com/posts/a-successful-git-branching-model/)
- 승인 인원, PR 운영, Unity 검증 및 작업 상태 규칙은 이 프로젝트에 맞춰 정의한 팀 운영 정책이다.
