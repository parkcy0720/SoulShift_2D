# SOUL SHIFT 효과음 — #284

2026-11-10, 박채연 담당. UI 이동·확인·취소, 게임 오버·클리어를 포함해 기존 효과음을 교체하고 게임 전체 목록의 음원을 준비했다.

## 출처

**외부 음원 `wave.siren`을 제외한 기존 효과음은 SOUL SHIFT 프로젝트 자체 제작. 박채연의 요청으로 Codex가 작성한 `Tools/Audio/build_sfx.py`의 절차적 합성 결과다.**

- 기존 자체 합성 효과음에는 다운로드 음원, 외부 녹음, 상업용 샘플팩, 음원 생성 AI 모델을 사용하지 않았다. 외부 음원 `wave.siren`은 아래 #682 절의 별도 출처·라이선스를 따른다.
- NumPy로 사인파·비정수배 공명·대역 제한 잡음·짧은 잔향을 합성했다. NumPy는 계산 도구이며 음원 제공자가 아니다.
- 외부 샘플에 대한 저작자 표시 의무나 별도 샘플 라이선스는 없다. 외부 제작자의 녹음처럼 표기하지 않는다.
- 크레딧 예시: `효과음: SOUL SHIFT 자체 제작 (박채연 / Codex 절차적 합성)`.
- 파일별 출처·용도·연결 상태·제작 설정·SHA-256·RMS/Peak는 `sfx_manifest.csv` 및 `sfx_manifest.json`에 전부 기록한다.
- 재생성: 저장소 루트에서 `python Tools/Audio/build_sfx.py` (Python 3, NumPy 필요). 같은 스크립트·환경·시드로 재생성할 수 있다. 외부 서버를 사용하지 않는다.

## 들어보기와 음색

### 2026-11-22 감찰관 공격 전용 클립 10종 (inspector-lens-v2)

- `boss.tracking_beam`, `boss.watcher_eyes`, `boss.teleport`, `boss.homing_barrage`, `boss.prism_cross`와 각 `boss.warning.*`를 추가했다. 예고 5개는 각각 0.65초, 실행은 3.05/2.8/1.95/1.45/1.25초다. 44.1kHz 모노 PCM16, 예고 Peak≤0.26·실행 Peak≤0.42.
- 렌즈 차임·마력 충전·짧은 전기/공기 질감을 자체 합성했다. 외부 샘플·녹음·음원 생성 모델 없음. 생성기: Tools/Audio/build_sfx.py의 `synth_inspector_pattern`, `--only`로 10개 ID를 지정해 재생성한다. 당시 기준 기존 117 WAV는 바이트를 유지했다.
- 이 단계(감찰관 10클립)에서는 연결 코드를 수정하지 않았다. 이후 이 PR에서 `SoulEnemySfx.cs`·`SoulSfxBindings.cs`를 수정했다(아래 사냥꾼 절 참고). 기존 Resources ID 검색이 새 전용 파일을 우선 선택한다. 일부 모듈은 PatternActivated가 실제 발사보다 앞선 패턴 시작에 오므로 실행 클립에 현재 기본 단계 시간을 담았다: 추적 광선 Lock 1.6초/발사 2.1초, 감시안 탄 1.2·2.2초, 순간이동 출현 1.0초/타격 1.6초, 유도탄 발사 0.8초. 교차 광선은 실제 발사 시작에 재생한다.
- **B 확인:** 위 Inspector 시간이 바뀌거나 단계 도중 취소되면 합성 클립의 시점이 어긋날 수 있다. 단계별 단발 클립 재생으로 나누는 것은 #566 연결 후속이며 이번에는 연결 코드를 바꾸지 않았다. 실제 게임 청취·최종 믹스 승인은 NOT_RUN이다.

### 2026-11-22 집행관 공격 전용 클립 10종 (warden-pattern-v2)

- `boss.chain_pull`, `boss.chain_sweep`, `boss.ground_slam`, `boss.chain_fence`, `boss.chain_march` 및 각각의 `boss.warning.*` WAV를 추가했다. 예고는 0.7초·Peak≤0.27, 실행은 0.72/0.85/0.9/0.8/1.4초·Peak≤0.42이며 모두 44.1kHz 모노 PCM16이다.
- 당기기=금속 발사·짧은 사슬 덜컹임, 회전=금속 공명·공기 베기, 내리찍기=쇠와 돌의 강한 단발 충격, 가두기=철창 조각이 맞물린 뒤 잠김, 진군=현재 0.25초 간격에 맞춘 5회 충격이다. 예고음은 공격별 금속 음높이로 구분한다.
- 기존 임시 대체음 10개는 수정하지 않았다. `SoulEnemySfx`·`SoulSfxTemporaryClips` 등 B와 공동 작업하는 연결 코드는 이 단계에서 수정하지 않았다(이후 단계에서 `SoulEnemySfx.cs`·`SoulSfxBindings.cs` 수정, 아래 사냥꾼 절 참고). 기존 ID 검색이 새 파일을 우선 선택하며, 연결·중단은 develop #576에 이미 있고 음량은 병합 뒤 청취로 확인한다.
- 진군 클립은 현재 5회·0.25초용이다. 맵 경계로 충격이 줄거나 간격을 바꾸면 실제 충격과 어긋날 수 있다. B와 충격마다 단발 재생하는 연결을 협의할 항목이며 이번에는 연결 코드를 바꾸지 않는다.
- 출처: 기존과 동일한 자체 절차 합성. 외부 녹음·샘플·음원 생성 모델 없음. `Tools/Audio/build_sfx.py --only` 뒤에 위 10개 ID를 지정하면 재생성한다. 기존 107개 WAV의 바이트는 유지했다. 사용자 직접 청취·게임 최종 믹스는 NOT_RUN이다.

### 2026-11-22 보스 등장음 수정 (boss-arrival-v5)

- 교체 파일은 `Resources/SoulSfx/boss.warden.arrival.wav`, `boss.inspector.arrival.wav`, `boss.hunter.arrival.wav` 세 개입니다. 기존 길이 1.7/1.5/1.8초, 44,100Hz·모노·PCM16, 경로와 `.meta` GUID를 유지합니다.
- 집행관: 저음 받침과 중역 철판·사슬 타격. 감찰관: 짧은 상승음과 마력 렌즈의 비정수배 공명. 사냥꾼: 낮게 뒤틀리는 음과 대역 제한 잡음·변조로 만든 속삭임 같은 질감. 실제 사람 음성·외부 샘플·녹음·음원 생성 모델은 사용하지 않았습니다.
- 출처·라이선스는 위 자체 제작 기준과 같습니다. 기존 `Tools/Audio/build_sfx.py`를 사용하며 세 행의 `timbre_revision`·측정값·SHA-256을 CSV/JSON에 갱신했습니다.
- 세 개만 재생성: `python Tools/Audio/build_sfx.py --only boss.warden.arrival boss.inspector.arrival boss.hunter.arrival`. 다른 음원과 미리듣기 HTML은 건드리지 않습니다.
- 최종 청취·게임 믹스 승인은 별도 확인합니다. 수치 검사는 음색의 쾌적함이나 보스별 구분을 보장하지 않습니다.

**기본 공격은 `basic-light-v4`**로 별도 수정했다. 기사=짧은 공기 베기, 마법사=가벼운 마법 팝, 암살자=빠르고 마른 투척, 골렘=작은 자갈을 치는 타격, 영혼=짧은 공기·빛 스침이다. 길이는 0.10~0.17초, 저음 받침과 잔향 없이 RMS 목표 0.055 / Peak≤0.30으로 제작했다. 플레이어가 가한 피해의 공통 타격·처치 강조음도 줄여 기본 공격을 덮지 않게 했다. 이 5개 `attack.*` 음원은 적 기본 공격에서도 재사용 중이다. 다른 102종의 원본 음색은 v3를 유지한다.

`preview.html`을 브라우저로 열면 모든 음원을 검색하고 하나씩 재생할 수 있다. 자동 재생은 없고 기본 미리듣기 음량은 55%다. Unity에서는 WAV를 선택해 Inspector의 미리듣기로도 확인할 수 있다.

- **2026-11-16 #371:** 기존 12종 스킬 중 골렘 3종·그림자 추격·죽음의 표식 등 12개 WAV는 `skill-clarity-v4`로 교체했다(`sfx_manifest`의 `timbre_revision`). 이유와 수치는 `Docs/03_QA_AND_OPEN_ISSUES.md` "기존 12종 스킬 효과음 교체"를 따른다. 나머지는 아래 v3다.
- 현재 버전은 **light-crisp-v3**다. 44,100 Hz / 모노 / PCM16 WAV. 짧고 가벼운 어택, 맑은 배음, 빠른 감쇠로 경쾌하게 조정했다. UI는 목재 타격 대신 가벼운 플럭·차임을 쓰고 확인·획득·레벨업에는 짧은 상승 음형을 사용한다. 전투음은 금속·마법의 또렷함을 살리며 거슬리는 3.4kHz 부근의 존재감만 완만하게 줄인다.
- 시작·끝 샘플은 0. 끝부분 페이드로 클릭을 줄인다. Peak는 0.42 이하, 4kHz 초과 에너지는 파일별 15% 미만으로 검사한다. 이전의 1% 제한은 지나치게 둔탁해져 폐기했다.
- `SoulSfx`는 최대 12개 고정 AudioSource(소리를 재생하는 컴포넌트)를 재사용한다. 같은 ID는 기본 0.14초 간격, 풀에 빈 자리가 없으면 새 소리를 생략한다. 기존 꼬리를 잘라 새 소리를 넣지 않는다.
- 재생 중인 수에 따라 새 음량을 낮추고 6kHz 저역 통과 필터를 적용한다. 화면 밖 적 소리는 생략한다. UI·결과음도 같은 제한을 따른다.
- 이 수치는 청취 조정용 초기값이다. 파일 수치 검사는 사람이 듣는 쾌적함·최종 게임 믹스의 승인을 뜻하지 않는다.

## 전체 목록과 연결

**기존 107종은 현재 기능에 연결했다.** 추가한 집행관 전용 10종은 기존 ID의 Resources 검색으로 선택되며 B의 연결·최종 믹스 확인을 기다린다. 신규 스킬 7종(불굴의 의지·전장의 포효·정신 지배·망자의 발걸음·그림자 질주·가시 갑주·거석 폭주)의 14종은 #284 후속에서 `ReportSound`로 연결했다. 모든 ID와 용도는 `sfx_manifest.csv`의 127행을 기준으로 한다. 발동·명중이 동시에 일어나는 기술은 두 소리가 같은 프레임에 날 수 있으며, 반복·동시 재생 제한을 공통 적용한다.

| 묶음 | 포함 내용 |
| --- | --- |
| UI·결과 | 이동, 확인·시작, 취소·뒤로, Pause, Resume, 게임 오버, 클리어 |
| 아이템·성장 | 코인, 물약, 새 스킬, 레벨업, 교체, 상실 균열·파쇄, 후보 소진 코인 보상 |
| 플레이어 | 영혼/기사/마법사/암살자/골렘 기본 공격, 5종 명중, 처치 타격, 피격·사망, 빙의·직접 교체·이탈·붕괴·영혼 시간 만료 |
| 경고·상태 | 붕괴 임박, 영혼 시간 임박, 보스 제한시간 임박, 기절·둔화·밀쳐내기 |
| 적·보스 | 일반 적·잡몹 공격·피격·사망, 보스 3종 등장·기본 공격, 보스 피격·사망·보상, 패턴 예고·돌진·돌진 명중·방사형·충격파 |
| 추가 연출 | 컷씬 지면 진동·적 놀람·도주·포탈·필드 확장, 육체/적/보스 발걸음, 숲 바람·나뭇잎 |
| 스킬 | 아래 20종에 각각 발동 및 명중/효과 음원 2개, 총 40종 |

| 육체 | 현재 연결한 스킬 | 기능 구현 후 연결할 스킬 |
| --- | --- | --- |
| 기사 | 유령 검진, 검기 파동, 낙검의 비 | 불굴의 의지, 전장의 포효 |
| 마법사 | 연쇄 번개, 떠도는 불씨, 서리 지대, 회복 장막 | 정신 지배 |
| 암살자 | 사방 비수, 그림자 추격, 죽음의 표식 | 망자의 발걸음, 그림자 질주 |
| 골렘 | 대지의 맥동, 진동 강하, 거석 투척 | 가시 갑주, 거석 폭주 |

기본 공격 명중과 일반 적 피격은 공통 타격음으로 재사용한다. 스킬은 빈 쿨다운 시도 대신 실제 발사·지대 생성·착지·폭발·성공한 회복에서 알림을 낸다. 아직 구현되지 않은 기술의 동작이나 수치는 이 작업에서 만들지 않는다. 보스 컷씬·제한시간 등은 해당 컴포넌트가 있는 테스트 씬에서만 재생되며 Main에 기능을 새로 추가하지 않는다.

## Unity 연결·설정

- 기존 UI·결과·코인·물약·스킬 상실 WAV **9개 경로와 GUID를 유지**하면서 내용을 교체했다. 기존 참조가 새 소리를 사용한다.
- 전용 `Scripts/Player/Resources/SoulSfxRig.prefab`을 씬 로드 때 한 번 생성한다. 공용 Scene·Player·적·보스 Prefab은 수정하지 않는다.
- `SoulSfxBindings`는 A의 플레이어·빙의, C의 인벤토리·아이템, B의 적·보스, D의 GameFlow·맵 상태를 읽거나 구독한다. HP·쿨다운·보상·피해·상태 전이는 소유 시스템이 처리한다.
- C에는 `AutoSkillBehaviour.SoundRequested`와 `DropCollectionFeedback.SoundRequested`를 제공한다. 새 스킬은 `ReportSound(position)` / `ReportSound(position, true)`로 알린다. 외부 리스너 예외가 스킬 피해·투사체를 중단하지 않도록 격리했다.
- UI·결과·상실·드롭은 공통 뱅크가 없으면 기존 AudioSource로 재생한다. 음원이 교체되어 있으므로 이전 거친 소리를 사용하지 않는다.
- 정지·선택·결과 진입은 전투음을 정리한다. UI·빙의·선택 확정 등 화면 피드백은 정지 중에도 허용한다. 새 런과 타이틀 복귀는 공통 뱅크를 비운다. 환경음은 정지·결과에서 중단하고 재개 때 작게 페이드 인한다.

Inspector 설정:

1. Project에서 `Assets/_Project/Audio/Resources/SoulSfxSettings.asset`을 선택한다.
2. **Master Volume**으로 공통 효과음 음량을 조정한다. UI 개별 볼륨은 기존 설정도 함께 적용한다.
3. **Low Pass Hz**를 낮추면 고음이 더 줄어든다. 경쾌한 v3 기본은 6000이다.
4. **Max Voices**는 동시에 재생할 최대 개수, **Repeat Interval**은 같은 소리 최소 간격이다.
5. **Wind Volume / Leaves Volume**은 환경음 음량이다. 0이면 해당 환경음을 끈다.

Play를 정지한 상태에서 설정하고 다시 Play하면 적용된다.

전용 설정·프리팹 재생성은 Unity CLI의 `script eval_file --file Tools/Audio/setup_bank.cs`로 실행한다. 이미 있는 설정·프리팹은 덮어쓰지 않는다. 음원은 PCM / Decompress On Load로 가져온다. BGM은 이 작업에 포함하지 않는다.

## 검증

- 생성 스크립트: 전 파일 finite·비무음·Peak·고음 에너지·파일 해시 검사.
- `SoulSfxPlayModeTests`: 실제 Unity import 107종, 12개 풀 제한·중복 억제·꼬리 보존, 정지/재시작/비활성, 비정상 음량 거부.
- 스킬·드롭·전투의 기존 회귀와 실제 Main 연결을 확인한다. 실행 결과는 `Docs/03_QA_AND_OPEN_ISSUES.md`의 #284 기록에 남긴다.
- **사람의 전체 음원 청취 승인, 15분 최종 믹스, Windows 실행 빌드 청취는 별도 확인 대상이다.**

### 2026-11-23 영혼 사냥꾼 전용 10클립 (hunter-rift-v2)

- 추가: `boss.chain_charge`, `boss.soul_absorb`, `boss.spiral_barrage`, `boss.shadow_clone`, `boss.soul_bomb` 및 각각 `boss.warning.*` WAV/meta. 기존 대체음 WAV는 교체하지 않는다.
- 음색: 연속 돌진=3회 공간 베기·저음, 흡수=변조된 숨결/흡입·저음 진동, 나선=짧은 발사음 24회, 분신=겹쳐지는 균열·속삭임 질감, 폭탄=불안정한 맥동·마지막 폭발. 실제 사람 음성은 없다.
- 포맷: 44,100Hz·모노 PCM16. 예고 0.75초, 실행 2.95/3.45/3.35/0.95/5.65초. 예고 Peak≤0.27, 실행≤0.42, 고음 에너지·finite·끝점 검사 통과. 전체 manifest 137행, 기존 WAV 바이트 유지.
- 출처/라이선스: 프로젝트 자체 절차 합성(`Tools/Audio/build_sfx.py`, NumPy). 외부 녹음·샘플·음원 모델 미사용. 외부 샘플 라이선스·저작자 표시 의무 없음. 기존 README의 자체 제작 기준 적용.
- B 공동 작업 #566: `SoulEnemySfx.cs`·`SoulSfxBindings.cs`는 develop #576의 단계별 재생·중단 연결 위에서 필요한 부분만 수정했다(`SoulSfxTemporaryClips`는 그대로). 기존 ID 조회가 전용 파일을 우선 선택한다. 예고음 WAV 15개는 #576 초안 대신 이 PR의 재제작본을 쓴다.
- 단계 시점은 현재 PatternActivated 기준 기본값(돌진 0/1.1/2.2초, 나선 간격 0.12초×24회, 흡수 3초, 분신 돌진 시작, 폭탄 추격 시작 5초 뒤 폭발)으로 합성했다. 단계별 재생·중단 연결은 develop #576에 이미 있어 B 확인 요청은 필요 없다. 병합 뒤 긴 실행음(최대 3.05초 이상)과 타격음(`boss.*_hit`)이 겹쳐 들리는지, 조기 종료·조기 파괴 때 어긋나지 않는지 청취 확인이 필요하다.
- NOT_RUN: 사용자 직접 청취, 실제 Main의 혼합 음량, Windows 빌드 청취. 수치 검사는 음색·최종 믹스 승인과 구분한다.

## 보스 패턴 예고음·타격음 31종 — 합성 초안 (#566 #372)

**임시/초안이다. 사람이 실제로 들어보고 승인하거나 교체해야 한다.** 이 31개는 청취 없이 수치(Peak·4kHz 위 에너지)만 검사했다.

- 출처: SOUL SHIFT 자체 제작. `Tools/Audio/build_boss_sfx.py`의 절차적 합성(Python 3 + NumPy). 외부 샘플·녹음·음원 생성 모델·다운로드 음원은 쓰지 않았다. 위 107종과 같은 규칙이다. 재생성: `python Tools/Audio/build_boss_sfx.py`는 **도약 착지(#554) 예고음·타격음 2개(`boss.warning.leap_landing`, `boss.leap_landing_hit`)만** 다시 만든다. 다른 ID는 `--only <ID...>`로 직접 지정하며, #579 전용 클립으로 교체된 예고음 14개는 초안으로 되돌아가므로 `--include-replaced-warnings` 없이는 거부한다.
- 이 스크립트는 자기 WAV·.meta와 `sfx_manifest.csv/json`의 자기 행(`timbre_revision` = `boss-sfx-draft-v1`)만 만들거나 교체한다. `build_sfx.py`는 전체 매니페스트를 새로 쓰므로, #427 스택 소리 2종이 빠지지 않게 보스 클립은 따로 만들었다.
- **예고음 15종** `boss.warning.<패턴>`: 사냥꾼 계열(chain_charge·soul_absorb·spiral_barrage·shadow_clone·soul_bomb)은 왜곡된 저음·속삭임·맥박, 집행관 계열(chain_pull·chain_sweep·ground_slam·chain_fence·chain_march)은 사슬·발구름·진동, 감찰관 계열(tracking_beam·watcher_eyes·teleport·homing_barrage·prism_cross)은 충전음·깜빡임·똑딱임·화음이다. 0.45~0.95초, 일반 효과음보다 조금 큰 RMS(-20dBFS)로 만들어 우선 재생 규칙과 함께 가려지지 않게 했다.
- **타격음 16종** `boss.<패턴>_hit`(기본 돌진 `boss.charge_hit`은 기존 파일 유지): 섬광 잡음 + 저음 폭발 + 패턴별 울림. 0.2~0.6초. 틱 피해 패턴(soul_absorb·tracking_beam)은 짧고 약하게 만들었다.
- 예고음 전용 클립이 생겼으므로 `SoulSfxTemporaryClips`에서 예고음 15줄을 뺐다. 실행음 15종은 아직 임시 연결(기존 클립)이며 전용 클립이 없다.
- 연결 규칙: 피해가 실제로 들어간 순간(`PlayerStateController.TakeDamage`가 true)에 `SoulEnemySfx.PatternHit(kind)` 한 줄. 틱 패턴은 0.7초 간격, 한 프레임 최대 2개, 비우선 재생이라 예고음(`PlayPriority`)을 밀어내지 않는다. 새 패턴의 타격음 ID는 `boss.<snake_case 패턴 이름>_hit`로 `PatternHitSoundId`에 한 줄 추가한다.
- 클립 수는 140개(107 + 스택 2 + 보스 31). `preview.html`은 107종 기준 그대로다(재생성 안 함).


## 2026-11-23 develop 충돌 정리

사용자가 승인한 전용 예고/실행 클립과 develop #566의 실제 피격음16개·연결을 함께 유지했다. 겹치는 예고15개 WAV는 본 PR의 재제작 버전을 사용한다. 기존 meta/GUID는 변경하지 않았다. 위107/137/140개 및 임시 연결 설명은 각 시점의 이력이며 현재 목록은 manifest를 기준으로 한다. B의 피격 이벤트 연결·새 단계 로직을 삭제하지 않았다.

## 2026-11-23 · 스킬 20종 효과음 보완(skill-clarity-v5)

- 기사·마법사·암살자·골렘 각각 5종의 발동·효과음 2개씩, 총 40 WAV를 교체했다. 기존 `skill.<스킬 ID>`와 `.impact` 경로·GUID·44,100 Hz/모노/PCM16·샘플 수(발동 0.7초, 효과 0.42초)를 유지했다. 기존 `SoundRequested` → `SoulSfxBindings` → Resources 연결을 그대로 사용하며 연결 코드는 변경하지 않았다.
- 기사=금속/검기, 마법사=전기/연소/결정/회복/정신 공명, 암살자=투척/절단/그림자, 골렘=지면/바위 충격으로 구분했다. 발동 peak≤0.30, 효과 peak≤0.36, 양끝 페이드와 4kHz 초과 에너지<15%를 검사했다. 실제 다수 전투 청취는 NOT_RUN이며 최종 음량은 사용자 확인 대상이다.
- **출처:** SOUL SHIFT 자체 제작 — Codex 절차적 합성. **제작 도구:** Python 3/NumPy, `Tools/Audio/build_enemy_skill_sfx.py`. **라이선스/권리:** 외부 음원·녹음·모델·샘플을 사용하지 않은 프로젝트 자체 합성물이며 외부 표시 의무 없음. 재현 가능한 ID별 seed를 사용한다.
- 재생성: `python Tools/Audio/build_enemy_skill_sfx.py [knight|mage|assassin|golem]`. 인자 생략 시 40개만 재생성하고 다른 WAV와 manifest 행은 보존한다. `build_sfx.py`는 v5 SHA가 일치하는 승인 음원과 전용 생성기 목록을 보존한다. 별도 오디오 복사본에서 40개 SHA 보존을 확인했다.
- 실제 변경 목록과 SHA는 `sfx_manifest.json`/CSV에서 `skill-clarity-v5` 행을 확인한다. 새로운 적 스킬 사용 등록이나 플레이어 전용 스킬의 적 적용은 이 작업 범위에 포함하지 않는다.


## 2026-11-24 · 신규 보스 행동 전용 5종

| ID | 용도 | 길이 | 연결 |
| --- | --- | --- | --- |
| boss.leap_landing | 도약 착지 지면 충격 | 0.6초 | #574 BossLeapLandingPattern 착지 실행음 슬롯(기존 PatternImpact 경로) |
| boss.action.input_reversal | 입력 반전 발동 | 0.45초 | 실제 범위 발동(빗나가도 지면 효과 재생) |
| boss.action.map_raise | 낫 들기 저음·속삭임 | 0.7초 | Raise |
| boss.action.map_flash | 전환 섬광 | 0.3초 | Flash |
| boss.action.map_spread | 확산 왜곡 | 1.5초 | Spread |

**출처/권리:** SOUL SHIFT 자체 합성물(Codex). 외부 녹음·샘플·음원 모델을 사용하지 않았고 외부 저작자 표시 의무가 없다. Python3/NumPy, ID별 고정 seed의 사인/비정수 배음·대역 제한 잡음·페이드로 제작했다. 생성기는 `Tools/Audio/build_boss_action_sfx.py`이며 이 5개만 갱신하고 다른 WAV와 manifest 행을 보존한다.

44,100Hz·모노·PCM16, peak≤0.36, 양끝 fade/0 샘플, 4kHz 초과 에너지<15%를 검사한다. 최신 develop의 기존 WAV 165개(legacy 포함)는 SHA 그대로 유지했다. B #574의 별도 예고/타격음과 원래 입력 반전 기본 예고음은 교체하지 않는다. B의 SoulEnemySfx/SoulSfxBindings 코드는 수정하지 않으며 A 전용 시각 단계에서 추가 음원을 요청한다. 맵 전환의 MapChange 정지에는 표시용으로 재생하고 메뉴 정지/취소/종료에는 정리한다. 실제 Main 청취 최종 확인은 사용자 대상이다.
## 2026-11-23 보스 환경 공격 전용6종 (hazard-vfx-v2)

| 공격 | 예고 ID / 길이 | 실행 ID / 길이 | 음색 |
| --- | --- | --- | --- |
| 화로 불꽃 | hazard.warning.furnace /0.65초 | hazard.furnace /0.68초 | 작은 점화·열기 → 저음받침과 불꽃 분출·불티 |
| 감시 광선 | hazard.warning.watch_beam /0.75초 | hazard.watch_beam /0.38초 | 상승하는 렌즈 공명 → 짧고 날카로운 마력 방출 |
| 영혼 균열 | hazard.warning.soul_rift /0.75초 | hazard.soul_rift /0.65초 | 저음 왜곡·속삭임 질감 → 지면 파열·짧은 공명 |

출처/라이선스: 프로젝트 자체 제작. Tools/Audio/build_hazard_sfx.py가 Python3+NumPy로 사인파·대역제한잡음·짧은 반사음을 절차 합성한다. 다운로드·외부샘플·녹음·실제 사람음성·음원 모델을 사용하지 않아 외부샘플 라이선스/표시 의무가 없다. 위 자체 제작 크레딧 규칙을 적용한다.

44,100Hz·모노PCM16, 예고Peak≤0.27·실행≤0.42, 시작/끝0·꼬리페이드·4kHz이상에너지<15%·비무음/finite 검사PASS. 기존 WAV140개 바이트와 기존 meta 유지. manifest144개 해시 일치, 별도 빙의스택2개 포함 실제146클립. 생성기는 자기6파일/행만 갱신하고 나머지 manifest와 파일은 보존한다.

연결: A의 BossHazardFeedback이 B의 HazardTelegraphed에서 PlayPriority로 예고, HazardResolved에서 일반 Play로 실행한다. 예고/판정 실제 이벤트에 즉시 반응하므로 보스 스킬의 복합 클립처럼 미래 시각을 미리 합성하지 않았다. HazardsCleared/비활성에서 자기 hazard.* 소리만 중단한다. SoulEnemySfx/SoulSfx/임시대체음표는 수정하지 않았다. #566 보스 스킬 사운드와 별도 ID그룹이다.

새 클립과 .meta는 Resources/SoulSfx/hazard.*.wav로 추가했다. preview.html 또는 Unity Inspector에서 개별청취 가능. 재생성: python Tools/Audio/build_hazard_sfx.py. 사용자 직접 청취·Main 혼합음량·Windows 빌드 청취는 NOT_RUN.

## 2026-11-29 · #637 추가 6종 (issue637-v1)

| ID | 용도 | 길이 | 연결 |
| --- | --- | --- | --- |
| shop.open | 상점이 열릴 때 | 0.42초 | `QuickBuyShopView.Opened` |
| shop.hover | 상점 상품에 커서를 올릴 때 | 0.10초 | `QuickBuyShopView.ProductHovered` |
| shop.purchase | 구매 성공 | 0.62초 | `QuickBuyShopView.Purchased` |
| map.lava_sizzle | 용암 치이익(실제 용암 피해가 들어간 순간) | 0.80초 | `WardenLavaMap.PlayerDamagedByLava` |
| map.plate_step | 발판을 밟아 효과가 작동한 순간 | 0.46초 | `InspectorObservationMap.PlateStepped` |
| death.slow | 사망 슬로우(슬로모션이 켜지는 순간) | 1.15초 | `GameFlow.IsSlowMotionActive` 감시 |

- 연결은 `SoulSfxBindings`가 이벤트를 읽기만 하며 소유 시스템 코드는 바꾸지 않았다. 보스·일회용 환경 공격은 기존 `hazard.*` 6종을 쓴다(`PlayerEnvironmentAttack.Detonated` 연결, 새 음원 없음). 상자 선택창은 기존 `ui.*`를 쓴다.
- **출처/권리:** SOUL SHIFT 자체 제작 — Codex 절차적 합성. 사인파·비정수 배음·대역 제한 잡음·짧은 반사만 사용했고 외부 샘플·녹음·음원 생성 모델은 쓰지 않았다. 외부 저작자 표시 의무 없음.
- **규격:** 44.1kHz·모노·PCM16, 시작·끝 샘플 0, Peak ≤ 0.42, 4kHz 초과 에너지 < 15%. 측정값과 SHA-256은 `sfx_manifest.csv/json`(`timbre_revision` = `issue637-v1`).
- **재생성:** `python Tools/Audio/build_issue637_sfx.py [--only ID ...]`. 같은 ID는 같은 시드로 같은 파일이 나온다. 자기 WAV·`.meta`·매니페스트 행만 갱신한다.
- 전체 목록·볼륨 점검·후속 연결은 `Docs/SOUND_REVIEW_637.md`. 실제 청취·최종 믹스는 NOT_RUN이다.

## #682 웨이브 경고 사이렌 — Pixabay 외부 음원 (2026-12-04)

- 사용자가 직접 선택·제공한 **Alarm — 8footdino_on_scratch / Pixabay**를 사용한다. 이번 음원은 자체 합성이 아니다. 앞선 합성 v1~v5는 프로젝트 밖 청취용 미리보기이며 게임에는 넣지 않는다.
- 원본: https://pixabay.com/sound-effects/film-special-effects-alarm-301729/
- 제작자: https://pixabay.com/ko/users/8footdino_on_scratch-48867414/
- 라이선스: Pixabay Content License, https://pixabay.com/service/license-summary/ (전체 약관: https://pixabay.com/service/terms/). 무료 사용·편집 및 출처 표기 비필수 조건을 확인했다. 음원 자체의 독립 판매·배포는 허용하지 않는다. 원본 MP3는 저장소에 넣지 않고 사용자 로컬 파일로 보관한다.
- 제공받은 출처 문구: `Sound Effect by 8footdino_on_scratch from Pixabay`.
- 원본 SHA-256: `55fea092422ce8967f74f0cbb0252a080ccb694139cf03a8ecdb1562dc797f5e`.
- 편집: 원본 앞 0~3초 → 44,100Hz·모노 PCM16. DC 제거, 시작 15ms·끝 80ms 페이드, RMS 목표 0.09 / Peak 상한 0.42. 음높이를 바꾸거나 루프를 추가하지 않는다.
- 파일: `Resources/SoulSfx/wave.siren.wav`, 길이 **3.000초(132,300샘플)**.
- WAV SHA-256: `1a12d6cbd75a4ccb618997f7fd32b0184369912b90e0f425dc126185dfc9457a`. RMS **-20.92 dBFS**, Peak **-9.0 dBFS**. 파일별 값은 CSV/JSON에도 기록한다.
- 재현: `python Tools/Audio/import_wave_siren.py --source "원본 MP3 경로"` (NumPy, FFmpeg 필요). 입력 해시가 다른 파일은 거부하고, 이 ID만 생성하며 다른 WAV의 전후 SHA-256을 확인한다. FFmpeg 버전/디코더에 따라 PCM 바이트가 달라질 수 있으므로 재생성 후 기록된 해시와 비교한다.
- 일반 `build_sfx.py`의 `--only` 목록에는 넣지 않는다. 외부 음원을 합성으로 잘못 재생성하지 않으며, 기존 생성기의 매니페스트 병합은 이 행을 보존한다.
- 연동: A의 `SoulSfxBindings`가 같은 Scene의 D `WaveWarningView.Shown`을 한 번 구독하여 `SoulSfx.Play("wave.siren", waveSirenGain)`을 호출한다. gain 기본 0.65는 Inspector에서 조정 가능한 청취용 값이다. D의 경고 코드·공용 Scene/Prefab·B 웨이브 규칙은 수정하지 않는다.
- 정지: 일반 Play이므로 `!IsPlaying`에서 거부한다. 3초 도중 Pause/게임 오버가 오면 기존 SoulSfx.StateChanged에서 **즉시 Stop**하며, 재개 때 남은 꼬리나 처음부터 다시 울리지 않는다. 재시작은 RunResetRequested/StopAll로 정리한다. 무정지 1회 재생만 3초이며, 중단되면 짧아진다.
- D 확인 요청: 화면 기본 길이는 2.5초로, 사운드는 화면이 사라진 뒤 0.5초 더 이어진다(AD-Q59의 사운드 3초 유지). 시작은 Shown과 같은 프레임이다. 현재 Pause 시 소리가 끊기고 재개하지 않는 동작과 최종 믹스를 확인한다.
- 실제 청취·사람이 조작하는 Main 확인·전체 회귀 실행 결과는 PR 본문을 따른다. 자동 시험 통과와 청취 승인을 구분한다.

### 2026-12-05 #685 시간 종료 점프·착지 (timeover-jump-slam-v1)

- 사용자 선택: 절차 합성. 두 음원 모두 SOUL SHIFT 자체 제작(박채연/Codex); 외부 녹음·샘플·다운로드·생성형 오디오 모델 미사용. 소스/라이선스는 자체 제작 기준이며 외부 저작물로 표기하지 않는다.
- 재현: Python 3.13.2 + NumPy 2.4.2, python Tools/Audio/build_timeover_sfx.py. 검증만: 같은 명령에 --verify-only. 고정 PCG64 시드 68501~68503, 대역 제한 잡음·상승 chirp·저음 공명·감쇠 잔향, DC 제거·8ms 시작/80ms 끝 페이드·RMS/Peak 제한 후 PCM16 양자화. 기존 WAV 190개의 SHA-256은 보존했다.
- boss.timeover_jump: 0.900초, Peak -8.87dBFS(0.36), RMS -22.82dBFS. 0.62초 상승 + 0.08초 정점 + 0.14초 급강하에 맞춘 도약·공기 소리.
- boss.timeover_slam: 1.250초, Peak -7.54dBFS(0.42), RMS -24.73dBFS. 저음 중심 돌/지면 타격과 짧은 잔향. 사망 슬로우와 함께 재생하며 기존 SoulSfx의 음높이 정책은 변경하지 않는다.
- 측정: 양자화된 PCM16을 32768로 나눈 표본에서 max(abs(x))와 sqrt(mean(x*x)), dBFS=20log10(value). 4kHz 초과 FFT 전력 비율은 두 클립 모두 0.00000002 이하. 44.1kHz·모노·PCM16·끝점 0, 해시/출처/측정은 manifest CSV/JSON에 기록했다.
- 기존 Rise의 PlayJumpSound와 KillNow의 착지 훅을 유지한다. TimeOver 단독 정지 중 점프음은 허용하고 메뉴·선택 등 다른 정지가 겹치면 즉시 중단/재생 거절한다. 재시작·결과 화면에 두 소리가 남지 않는다.
- 착지 효과: PlayerTimeOverImpactFx가 Struck 위치에 먼지 10·충격파 링 1·작은 파편 8을 한 번 재생한다. 실제 시간 0.65초(TBD), 반경 2.2유닛(TBD), 32 PPU·Point·RGBA32(압축 없음)·Mipmap Off·Clamp 런타임 텍스처. 하나의 미리 만든 풀을 재사용하며 Scene·Prefab·B의 점프 코드는 수정하지 않는다.
- Inspector TBD: 효과 길이 0.65(상한 1)·반경 2.2(상한 4)·먼지 10(상한 12)·파편 8(상한 8)·먼지 불투명도 0.45(상한 0.65)·색/정렬. 직접 청취·게임 내 최종 믹스 승인은 별도 확인한다.
- 직접 확인: 개발자 창 DeveloperWindow.TimeOver → 도약음 → 착지음·먼지/링/파편 → 사망 슬로우 → 게임 오버 → 재시작 후 잔류 없음. #685 닫기는 사용자 게임 안 확인 후 진행한다.
