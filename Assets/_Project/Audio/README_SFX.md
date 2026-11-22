# SOUL SHIFT 효과음 — #284

2026-11-10, 박채연 담당. UI 이동·확인·취소, 게임 오버·클리어를 포함해 기존 효과음을 교체하고 게임 전체 목록의 음원을 준비했다.

## 출처

**전체 107종: SOUL SHIFT 프로젝트 자체 제작. 박채연의 요청으로 Codex가 작성한 `Tools/Audio/build_sfx.py`의 절차적 합성 결과다.**

- 다운로드 음원, 외부 녹음, 상업용 샘플팩, 음원 생성 AI 모델을 사용하지 않았다.
- NumPy로 사인파·비정수배 공명·대역 제한 잡음·짧은 잔향을 합성했다. NumPy는 계산 도구이며 음원 제공자가 아니다.
- 외부 샘플에 대한 저작자 표시 의무나 별도 샘플 라이선스는 없다. 외부 제작자의 녹음처럼 표기하지 않는다.
- 크레딧 예시: `효과음: SOUL SHIFT 자체 제작 (박채연 / Codex 절차적 합성)`.
- 파일별 출처·용도·연결 상태·제작 설정·SHA-256·RMS/Peak는 `sfx_manifest.csv` 및 `sfx_manifest.json`에 전부 기록한다.
- 재생성: 저장소 루트에서 `python Tools/Audio/build_sfx.py` (Python 3, NumPy 필요). 같은 스크립트·환경·시드로 재생성할 수 있다. 외부 서버를 사용하지 않는다.

## 들어보기와 음색

**기본 공격은 `basic-light-v4`**로 별도 수정했다. 기사=짧은 공기 베기, 마법사=가벼운 마법 팝, 암살자=빠르고 마른 투척, 골렘=작은 자갈을 치는 타격, 영혼=짧은 공기·빛 스침이다. 길이는 0.10~0.17초, 저음 받침과 잔향 없이 RMS 목표 0.055 / Peak≤0.30으로 제작했다. 플레이어가 가한 피해의 공통 타격·처치 강조음도 줄여 기본 공격을 덮지 않게 했다. 이 5개 `attack.*` 음원은 적 기본 공격에서도 재사용 중이다. 다른 102종의 원본 음색은 v3를 유지한다.

`preview.html`을 브라우저로 열면 모든 음원을 검색하고 하나씩 재생할 수 있다. 자동 재생은 없고 기본 미리듣기 음량은 55%다. Unity에서는 WAV를 선택해 Inspector의 미리듣기로도 확인할 수 있다.

- **2026-11-16 #371:** 기존 12종 스킬 중 골렘 3종·그림자 추격·죽음의 표식 등 12개 WAV는 `skill-clarity-v4`로 교체했다(`sfx_manifest`의 `timbre_revision`). 이유와 수치는 `Docs/03_QA_AND_OPEN_ISSUES.md` "기존 12종 스킬 효과음 교체"를 따른다. 나머지는 아래 v3다.
- 현재 버전은 **light-crisp-v3**다. 44,100 Hz / 모노 / PCM16 WAV. 짧고 가벼운 어택, 맑은 배음, 빠른 감쇠로 경쾌하게 조정했다. UI는 목재 타격 대신 가벼운 플럭·차임을 쓰고 확인·획득·레벨업에는 짧은 상승 음형을 사용한다. 전투음은 금속·마법의 또렷함을 살리며 거슬리는 3.4kHz 부근의 존재감만 완만하게 줄인다.
- 시작·끝 샘플은 0. 끝부분 페이드로 클릭을 줄인다. Peak는 0.42 이하, 4kHz 초과 에너지는 파일별 15% 미만으로 검사한다. 이전의 1% 제한은 지나치게 둔탁해져 폐기했다.
- `SoulSfx`는 최대 12개 고정 AudioSource(소리를 재생하는 컴포넌트)를 재사용한다. 같은 ID는 기본 0.14초 간격, 풀에 빈 자리가 없으면 새 소리를 생략한다. 기존 꼬리를 잘라 새 소리를 넣지 않는다.
- 재생 중인 수에 따라 새 음량을 낮추고 6kHz 저역 통과 필터를 적용한다. 화면 밖 적 소리는 생략한다. UI·결과음도 같은 제한을 따른다.
- 이 수치는 청취 조정용 초기값이다. 파일 수치 검사는 사람이 듣는 쾌적함·최종 게임 믹스의 승인을 뜻하지 않는다.

## 전체 목록과 연결

**107종 모두 현재 기능에 연결했다.** 신규 스킬 7종(불굴의 의지·전장의 포효·정신 지배·망자의 발걸음·그림자 질주·가시 갑주·거석 폭주)의 14종은 #284 후속에서 `ReportSound`로 연결했다. 모든 ID와 용도는 `sfx_manifest.csv`의 107행을 기준으로 한다. 발동·명중이 동시에 일어나는 기술은 두 소리가 같은 프레임에 날 수 있으며, 반복·동시 재생 제한을 공통 적용한다.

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

## 보스 패턴 예고음·타격음 31종 — 합성 초안 (#566 #372)

**임시/초안이다. 사람이 실제로 들어보고 승인하거나 교체해야 한다.** 이 31개는 청취 없이 수치(Peak·4kHz 위 에너지)만 검사했다.

- 출처: SOUL SHIFT 자체 제작. `Tools/Audio/build_boss_sfx.py`의 절차적 합성(Python 3 + NumPy). 외부 샘플·녹음·음원 생성 모델·다운로드 음원은 쓰지 않았다. 위 107종과 같은 규칙이다. 재생성: `python Tools/Audio/build_boss_sfx.py`.
- 이 스크립트는 자기 WAV·.meta와 `sfx_manifest.csv/json`의 자기 행(`timbre_revision` = `boss-sfx-draft-v1`)만 만들거나 교체한다. `build_sfx.py`는 전체 매니페스트를 새로 쓰므로, #427 스택 소리 2종이 빠지지 않게 보스 클립은 따로 만들었다.
- **예고음 15종** `boss.warning.<패턴>`: 사냥꾼 계열(chain_charge·soul_absorb·spiral_barrage·shadow_clone·soul_bomb)은 왜곡된 저음·속삭임·맥박, 집행관 계열(chain_pull·chain_sweep·ground_slam·chain_fence·chain_march)은 사슬·발구름·진동, 감찰관 계열(tracking_beam·watcher_eyes·teleport·homing_barrage·prism_cross)은 충전음·깜빡임·똑딱임·화음이다. 0.45~0.95초, 일반 효과음보다 조금 큰 RMS(-20dBFS)로 만들어 우선 재생 규칙과 함께 가려지지 않게 했다.
- **타격음 16종** `boss.<패턴>_hit`(기본 돌진 `boss.charge_hit`은 기존 파일 유지): 섬광 잡음 + 저음 폭발 + 패턴별 울림. 0.2~0.6초. 틱 피해 패턴(soul_absorb·tracking_beam)은 짧고 약하게 만들었다.
- 예고음 전용 클립이 생겼으므로 `SoulSfxTemporaryClips`에서 예고음 15줄을 뺐다. 실행음 15종은 아직 임시 연결(기존 클립)이며 전용 클립이 없다.
- 연결 규칙: 피해가 실제로 들어간 순간(`PlayerStateController.TakeDamage`가 true)에 `SoulEnemySfx.PatternHit(kind)` 한 줄. 틱 패턴은 0.7초 간격, 한 프레임 최대 2개, 비우선 재생이라 예고음(`PlayPriority`)을 밀어내지 않는다. 새 패턴의 타격음 ID는 `boss.<snake_case 패턴 이름>_hit`로 `PatternHitSoundId`에 한 줄 추가한다.
- 클립 수는 140개(107 + 스택 2 + 보스 31). `preview.html`은 107종 기준 그대로다(재생성 안 함).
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
