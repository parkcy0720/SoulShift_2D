# 적 스킬 이펙트 12종 · v1

이미지 12종과 연출 전용 프리팹 12종, 캐릭터별 시연 씬 4개로 구성한다. PNG는 실제 128×128 · 32 PPU · Point · 투명 배경 · 무압축 · 밉맵 없음이다.

| 캐릭터 | 파일 ID | 연출 |
| --- | --- | --- |
| 기사 | Knight_GhostSwords | 유령 검 3개가 몸 주변을 공전 |
| 기사 | Knight_SwordWave | 은빛·금빛 검기가 앞으로 연속 비행 |
| 기사 | Knight_SwordRain | 세 지점 예고 → 검 낙하 → 착탄 섬광 |
| 마법사 | Mage_ChainLightning | 첫 대상 → 다음 두 대상에 차례로 전이·섬광 |
| 마법사 | Mage_WanderingEmber | 불씨 3개가 떠돌다가 대상에 접근해 폭발 |
| 마법사 | Mage_FrostField | 세 위치의 서리 지대 생성·유지·소멸 |
| 암살자 | Assassin_FourWayDaggers | 비수 4개가 네 방향으로 날아가며 잔상 |
| 암살자 | Assassin_ShadowPursuit | 보라색 그림자 분신이 세 지점을 연속 추격·찌르기 |
| 암살자 | Assassin_DeathMark | 표식 부착 → 대상 소멸 시연 → 비수 파편 확산 |
| 골렘 | Golem_EarthPulse | 돌·흙 충격파가 발밑에서 세 번 확산 |
| 골렘 | Golem_SeismicDrop | 지점 예고 → 도약·착지 시연 → 돌 파편·충격파 |
| 골렘 | Golem_BoulderThrow | 바위 3개가 포물선 비행 → 먼지·돌 착탄 |

## 폴더

- `Sprites`: 개별 투명 PNG. 다른 스킬 코드의 Sprite 필드에도 직접 사용할 수 있다.
- `Prefabs`: Sprite를 조합해 공전·낙하·비행·분신·폭발 등을 재생하는 프리팹. 스프라이트 풀을 재사용한다.
- `Scenes`: `EnemySkills_knight`, `EnemySkills_mage`, `EnemySkills_assassin`, `EnemySkills_golem`. 씬을 열고 Play하면 각 캐릭터의 세 연출이 4초 주기로 반복된다. 왼쪽 캐릭터가 시전자이고, 오른쪽 영혼 머리 표시가 있는 기사가 시연용 대상이다.
- `generation-prompts.json`: 내장 image_gen 도구로 개별 생성한 이미지의 전체 프롬프트. 고해상도 원본은 배포 묶음의 `Sources`에도 보관한다.
- 움직이는 GIF 4개는 배포 묶음의 `Previews`에 있다. 각 960×320, 64개 원본 프레임으로 인코딩한 4초 무한 반복이다. 동일한 정지 프레임은 GIF 인코더가 합칠 수 있다.

## 실제 게임 연결 시 구분할 것

이 결과물은 아트와 시각 연출 시퀀스다. 기존 4종 적 AI·스킬 피해 판정·레벨별 개수·사거리·쿨타임·상태이상·사망 판정을 변경하지 않았다. 시연 씬의 점프와 대상 소멸도 실제 전투 판정이 아니다. 기존 적·보스 프리팹이나 Main Scene에는 자동으로 연결하지 않았다.

- `EnemySkillVfx`는 피해·충돌·Rigidbody·AI를 추가하지 않는다. `Play()`로 재생, `Stop()`으로 즉시 숨김, `Sample(0~1)`로 연출 시점을 지정할 수 있다. 0~1은 시연 시퀀스의 진행률이며 실제 피해 발생 시간을 뜻하지 않는다.
- 실제 발동 이벤트에 연결하는 B/C는 기존 스킬의 대상·개수·진행 상태에 맞춰 Sprite나 시퀀스를 사용한다. `SetTargetWorld(index, worldPosition)`으로 시연용 세 대상 위치를 바꿀 수 있다. 레벨에 따른 실제 개수·판정은 기존 스킬 데이터가 계속 결정한다.
- 지속형 장판·유령 검은 실제 지속 시간 동안 유지하고, 표식의 파편은 실제 대상 사망 이벤트에서만 재생해야 한다. 전체 4초 시연을 그대로 실제 판정으로 사용하지 않는다.
- 진동 강하의 실제 이동은 기존 도약 어댑터가 담당한다. `PreviewCasterOffset`은 시연 씬에서 도약 모습을 보여 주기 위한 값이다.
- 캐릭터를 가리지 않도록 연출 기본 Order는 -10, 지면 예고와 그림자는 그보다 뒤다. 실제 배치에서는 대상과 같은 Sorting Layer를 쓰고 몸보다 낮은 Order로 맞춘다.
- 기존 공격 예고 `CombatFeedback/v1/Sprites/Telegraph_Impact.png`를 낙검·진동 강하에 재사용한다. 효과 패키지로 옮길 때 이 PNG와 메타 파일도 포함한다.
- 비활성화와 `Stop`은 모든 입자를 숨긴다. 일시정지 시 Unity timeScale 0에서는 자동 진행이 멈추며, 다른 정지 정책은 호출 시스템이 동일하게 적용한다.

## 재생성·검증

- `Tools > SoulShift > Art > Build Enemy Skill VFX (12)`로 이미지 임포트·프리팹을 재생성한다.
- `Docs/Checks/EnemySkillVfxChecks.cs`는 별도 검증 프로젝트의 Editor 폴더에서 실행한다. 12종 이미지의 투명도·픽셀 크기·PPU, 동적 시퀀스 차이, 정지 시 입자 정리, 물리 컴포넌트 없음, 시연 씬 위치 저장을 확인한다.
- Unity가 렌더링한 256장의 프레임을 `Docs/Checks/encode_enemy_skill_gifs.py`로 GIF로 인코딩한다. Pillow를 사용하며 이미지 에셋을 다시 그리지 않는다. GIF 프레임 수·크기·4초 길이·프레임 변화도 검사한다.


## 2026-11-23 · 스킬 20종 가독성 보완(v2)

사용자 승인: 전체 스킬을 잘 보이고 화려하게, 사운드도 함께 보완. 기존 12종과 SkillVfx의 추가 8종을 합쳐 20종의 현재 사용 이미지 20개를 교체했다. 기사=청백 검날·금빛, 마법사=전기·불·서리·회복·정신의 색 구분, 암살자=은색 날·보라 잔상·붉은 표식, 골렘=밝은 돌 모서리·균열·파편을 강화했다.

19개는 기존 128×128 단일 스프라이트, 거석 폭주는 기존 Roll_v2 768×128의 6프레임이다. 원래 파일명·크기·프레임 수·32 PPU·Point·pivot·GUID·internalID를 유지했다. 최종 PNG는 투명/불투명 알파, 프레임별 최대 20색과 가장자리 여백을 사용한다. 코드상의 표시 크기·판정·사거리·시전/재생 시간은 변경하지 않았다. 거석 폭주의 Start/Trail/Impact/End 및 미사용 v1은 유지한다.

### 공유 범위와 연결 주의

기존 12종 등은 C의 플레이어 스킬 프리팹에서도 참조하므로 플레이어의 같은 이미지에도 변경이 적용된다. 공용 씬·프리팹·스킬 코드·적 AI는 수정하지 않았다. 20종은 아트 점검 범위이며 적이 5종을 모두 사용하도록 등록한 것이 아니다. 일부 추가 스킬은 플레이어 전용이고, 카탈로그의 art_only 표시는 과거 기록이다. 적 사용 여부·예고 표시와 겹침은 B 최호석·C 정원엽 확인이 필요하다.

### 제작 방식과 프롬프트

Built-in image_gen으로 기존 PNG를 각각 참조하여 재제작했다. Python/Pillow는 알파 기준 230 정리, 최근접 축소, 최대 20색 내보내기, 기존 캔버스 배치와 비교 자료 생성에만 사용했다. 이미지의 창작 부분을 코드로 그리지 않았다. 아래 원본 파일명은 생성 이력 식별용이며 Unity는 교체한 기존 PNG만 참조한다.

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Knight_GhostSwords.png` — 생성 원본 `exec-37c06bcf-fe31-4c2b-a5c3-51244c8b40f9.png`

```text
Edit this existing SoulShift_2D game sprite, precise-object-edit. One single vertical ethereal longsword pointing UP, hilt at bottom. Make the ice-cyan blade visibly thick with a near-white spine and sharply outlined cyan stepped pixel sparks. Very short bounded aura. It must still be one sword, no extra blades. Match reference 2D top-down dark fantasy pixel art, crisp hard pixel clusters designed for final 128x128 at 32PPU, constrained approximately 12-color palette, strong readable silhouette at small size. More spectacular and luminous attack accent without smooth blur or gradients. Preserve exact principal orientation, anchor, shape role and full object entirely inside a square with 10% clear margin. Genuine transparent background. No text, UI, character, shadow plane, frame or scene. Single isolated game sprite only, not a sheet. This will replace this exact existing sprite while its canvas and sprite metadata remain unchanged.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Knight_SwordWave.png` — 생성 원본 `exec-c782e429-10cb-4164-bb42-fbbdae3f2661.png`

```text
Edit this existing SoulShift_2D game sprite, precise-object-edit. One single crescent sword-wave projectile pointing RIGHT with upper and lower sharp tips on right. Thick ivory cutting edge, rich gold inner band, a few sharp sparks and short rear streaks. Preserve the open crescent silhouette and horizontal motion. Match reference 2D top-down dark fantasy pixel art, crisp hard pixel clusters designed for final 128x128 at 32PPU, constrained approximately 12-color palette, strong readable silhouette at small size. More spectacular and luminous attack accent without smooth blur or gradients. Preserve exact principal orientation, anchor, shape role and full object entirely inside a square with 10% clear margin. Genuine transparent background. No text, UI, character, shadow plane, frame or scene. Single isolated game sprite only, not a sheet. This will replace this exact existing sprite while its canvas and sprite metadata remain unchanged.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Knight_SwordRain.png` — 생성 원본 `exec-7946a8f5-c84f-45f7-af34-44914539ccf5.png`

```text
Edit this existing SoulShift_2D game sprite, precise-object-edit. One single vertical falling longsword pointing DOWN, hilt above. Thick readable ivory and golden blade, compact blazing tip and small metal glints. No floor, target or warning added. Match reference 2D top-down dark fantasy pixel art, crisp hard pixel clusters designed for final 128x128 at 32PPU, constrained approximately 12-color palette, strong readable silhouette at small size. More spectacular and luminous attack accent without smooth blur or gradients. Preserve exact principal orientation, anchor, shape role and full object entirely inside a square with 10% clear margin. Genuine transparent background. No text, UI, character, shadow plane, frame or scene. Single isolated game sprite only, not a sheet. This will replace this exact existing sprite while its canvas and sprite metadata remain unchanged.
```

- `Assets/_Project/Art/SkillVfx/Knight_IndomitableWill/Knight_IndomitableWill_v1.png` — 생성 원본 `exec-691022f7-7592-48a1-b335-d64751d1a9a4.png`

```text
Edit this existing SoulShift_2D game sprite, precise-object-edit. One compact heraldic dark steel shield with gold cross and a bright ivory rim. Flanking small golden deflection sparks and arc, leave ample negative space. Keep its shield silhouette. Match reference 2D top-down dark fantasy pixel art, crisp hard pixel clusters designed for final 128x128 at 32PPU, constrained approximately 12-color palette, strong readable silhouette at small size. More spectacular and luminous attack accent without smooth blur or gradients. Preserve exact principal orientation, anchor, shape role and full object entirely inside a square with 10% clear margin. Genuine transparent background. No text, UI, character, shadow plane, frame or scene. Single isolated game sprite only, not a sheet. This will replace this exact existing sprite while its canvas and sprite metadata remain unchanged.
```

- `Assets/_Project/Art/SkillVfx/Knight_BattleCry/Knight_BattleCry_v1.png` — 생성 원본 `exec-b03ee4c4-974b-4495-86cf-207f17ade86e.png`

```text
Edit this existing SoulShift_2D game sprite, precise-object-edit. One circular hollow golden battle roar shockwave seen from directly overhead. Bold gold/ivory segmented rim, eight outward sharp rays and short pressure streaks. Completely transparent empty center. No filled disc. Match reference 2D top-down dark fantasy pixel art, crisp hard pixel clusters designed for final 128x128 at 32PPU, constrained approximately 12-color palette, strong readable silhouette at small size. More spectacular and luminous attack accent without smooth blur or gradients. Preserve exact principal orientation, anchor, shape role and full object entirely inside a square with 10% clear margin. Genuine transparent background. No text, UI, character, shadow plane, frame or scene. Single isolated game sprite only, not a sheet. This will replace this exact existing sprite while its canvas and sprite metadata remain unchanged.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Mage_ChainLightning.png` — 생성 원본 `exec-8ec86b70-ee4f-42ae-90a3-30971caa00bd.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single horizontal branching electric lightning strip, traveling left to RIGHT. Thick white hot cyan central bolt, clearly readable short jagged branches and bright endpoint. Compact transparent margin, no character. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Mage_WanderingEmber.png` — 생성 원본 `exec-bd94de28-ed0b-4e56-8084-b7e19c8640c5.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single round bright orange fireball with ivory yellow core occupying a broad central region, angular orange-red flame tongues and short wispy trail towards LEFT, flying RIGHT. Readable substantial round core. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Mage_FrostField.png` — 생성 원본 `exec-fdeb1b8a-990c-455e-9294-b528fae1c4c8.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single top-down elliptical frost ground field with ice-blue bright crystalline broken perimeter, dark transparent interior with sparse cracks and a few sharp ice shards. Maintain floor ellipse, do not become a sphere or icon. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/SkillVfx/Mage_HealVeil/Mage_HealVeil_v2.png` — 생성 원본 `exec-3d6f161a-3b6f-46d4-8914-2087575be2d4.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single overhead circular healing veil ring, emerald green and pale mint luminous thick segmented border, four bright small healing diamonds. Fully transparent empty center, sparse inward rising flecks, no solid green disk. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/SkillVfx/Mage_MindControl/Mage_MindControl_v1.png` — 생성 원본 `exec-f85362fe-0283-460e-89b8-6b621dc84d64.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single floating violet magical eye sigil, bright lavender ivory iris, strong sharp diamond eyelid, two orbiting short violet arcs and sparse glints. Preserve eye shape and vertical symmetry, clear readable mark. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Assassin_FourWayDaggers.png` — 생성 원본 `exec-9361c88e-2d6f-43c0-88d8-e2c113227370.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single horizontal throwing dagger pointing RIGHT, steel ivory thick blade edge, dark violet hilt at LEFT, short purple-black trail left and a few violet shards. It must be ONE dagger, not four; runtime creates directions. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Assassin_ShadowPursuit.png` — 생성 원본 `exec-581c327d-51fc-4c51-9e0f-75e966fee70c.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single hooded assassin shadow clone bust silhouette facing down-right, complete crouched hooded humanoid with two bright pale lavender dagger blades, dark violet cloth, strong violet outer edge and wispy dissolving lower body. Preserve reference identity; no circular icon border. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Assassin_DeathMark.png` — 생성 원본 `exec-ca471652-29c7-420f-8c49-98674a0a666f.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single crimson death mark sigil, sharp symmetric red four pointed rune with bright pink ivory central diamond and vivid crimson outline, readable broad solid strokes and small detached red shards. No skull, no character, keep mark role. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/SkillVfx/Assassin_DeadMansSteps/Assassin_DeadMansSteps_v1.png` — 생성 원본 `exec-34b4660b-a221-4400-be1c-ae0f24697018.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. Three spectral boot footprints aligned diagonally bottom-left to top-right, ghostly lavender soles with strong pale lilac contour and short dark violet dissolving tail. Preserve three boot sole silhouettes, keep space between, no actual legs. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/SkillVfx/Assassin_ShadowDash/Assassin_ShadowDash_v1.png` — 생성 원본 `exec-a0e19d3d-5047-4501-95f3-4e9bcdc872cc.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single horizontal rightward shadow dash streak with bright sharp lavender leading tip on RIGHT, thick violet energy blade-like center and three separated short purple rear streaks on LEFT. Preserve direction and overall wide narrow silhouette. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Golem_EarthPulse.png` — 생성 원본 `exec-25d6093c-e440-4529-b3ba-4dd0da34529d.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single top-down ground shockwave ellipse of broken ochre rocks and golden bright cracks, strong readable broken rim and several raised angular stone chips. Empty transparent central ground area, not a solid disc, keep low horizontal ellipse. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Golem_SeismicDrop.png` — 생성 원본 `exec-23f1527c-cacb-46ea-956b-f267db3cc6fd.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single ground landing impact, wide low elliptical blast of angular stone chunks and ivory ochre radial ground fissures with small dust streaks. Strong brilliant central impact, large clear shards, no character no boulder hovering. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/EnemySkillVfx/v1/Sprites/Golem_BoulderThrow.png` — 생성 원본 `exec-5a5da65b-5e15-4600-a632-ce2b4adfb732.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single compact rough spherical thrown boulder, broad chiseled dark brown stone facets, bright warm ivory-gold upper left edges, a few sharp chips and subtle violet cracks. Readable round heavy silhouette, not a ring, no ground shadow. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/SkillVfx/Golem_ThornArmor/Golem_ThornArmor_v1.png` — 생성 원본 `exec-93361d22-0be7-409d-8b48-b616bdf685e1.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. A single hollow circular stone thorn armor ring from overhead, eight chunky chiseled outward spikes, brown rock bases and pale gold stone tip highlights, bright amber connecting cracks but fully transparent empty center. Make spikes strong and visually distinct. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

- `Assets/_Project/Art/SkillVfx/Golem_BoulderRampage/Golem_BoulderRampage_Roll_v2.png` — 생성 원본 `exec-0bd7963f-0879-49c6-a5c9-d3c81a7ecb90.png`

```text
Precise-object-edit of existing SoulShift_2D sprite. EXACTLY SIX animation frames in ONE HORIZONTAL row, square equal cells, no other rows. A compact spherical rolling brown stone golem boulder with mossy stone facets, bright ivory gold edges and amber cracks. Six progressive rotating facet positions, exact same circular silhouette size and center in all six cells, NO trails outside silhouette, all six fully visible with margins. Preserve six frame row reference layout and stone identity. Final output needs six 128x128 cells. Match existing top-down dark fantasy pixel art game. Spectacular yet clearly readable at 128x128, hard stepped pixel clusters, constrained 12-color palette, strong pale bright core and dark contrasting outlines. No soft airbrush, no blur, no gradients, no UI or text. Keep EXACT orientation, anchor and functional silhouette. Object fully inside transparent canvas with 8% clear margin, preserve alpha background and empty interior where present. This is production replacement with same canvas, sprite pivot and timing. For animation preserve exact six frame row; otherwise single isolated sprite only.
```

## 2026-11-23 · 사용자 색상 수정

최신 색 기준: 암살자 5종은 진홍/적색(비수 칼날은 은색), 마법사 정신 지배는 청색/청백색이다. 앞의 보라색 제작 기록을 대체한다. 이미 붉은 죽음의 표식은 유지하고 나머지 암살자 4 PNG와 정신 지배 1 PNG만 같은 경로/규격으로 교체했다. 효과음은 v5 유지.

- `Assassin_FourWayDaggers.png` / `exec-61ea5c58-1efb-49b3-94dd-c1e2669ce16b.png`

```text
Precise color-only edit of this existing 128x128 SoulShift_2D pixel art sprite. Change ALL violet, purple and lavender magic, fabric edge glow, trails and spectral material into a coherent CRIMSON RED palette: dark burgundy shadows, saturated scarlet red midtones, pale warm red highlights. Keep metallic dagger cutting edges silver ivory, bright near-white highlights. The shadow clone cloak must be dark burgundy with clearly red edges and pale red eyes. Footprint soles must be pale red with scarlet contour. Absolutely no remaining purple/violet. Preserve the EXACT pixel silhouette, exact composition, orientation, object count, shape proportions, position, transparent empty regions and transparent padding. Do not redesign or add anything. Crisp nearest-neighbor pixel art, no blur, no soft glow haze, no added background. Transparent background. This is an existing production asset; only the palette should change. Keep all objects entirely visible.
```

- `Assassin_ShadowPursuit.png` / `exec-090ddefc-e316-4c5c-b732-c214f6b727dd.png`

```text
Precise color-only edit of this existing 128x128 SoulShift_2D pixel art sprite. Change ALL violet, purple and lavender magic, fabric edge glow, trails and spectral material into a coherent CRIMSON RED palette: dark burgundy shadows, saturated scarlet red midtones, pale warm red highlights. Keep metallic dagger cutting edges silver ivory, bright near-white highlights. The shadow clone cloak must be dark burgundy with clearly red edges and pale red eyes. Footprint soles must be pale red with scarlet contour. Absolutely no remaining purple/violet. Preserve the EXACT pixel silhouette, exact composition, orientation, object count, shape proportions, position, transparent empty regions and transparent padding. Do not redesign or add anything. Crisp nearest-neighbor pixel art, no blur, no soft glow haze, no added background. Transparent background. This is an existing production asset; only the palette should change. Keep all objects entirely visible.
```

- `Assassin_DeadMansSteps_v1.png` / `exec-31e415fc-e0ac-4bd4-b46b-96d34156d159.png`

```text
Precise color-only edit of this existing 128x128 SoulShift_2D pixel art sprite. Change ALL violet, purple and lavender magic, fabric edge glow, trails and spectral material into a coherent CRIMSON RED palette: dark burgundy shadows, saturated scarlet red midtones, pale warm red highlights. Keep metallic dagger cutting edges silver ivory, bright near-white highlights. The shadow clone cloak must be dark burgundy with clearly red edges and pale red eyes. Footprint soles must be pale red with scarlet contour. Absolutely no remaining purple/violet. Preserve the EXACT pixel silhouette, exact composition, orientation, object count, shape proportions, position, transparent empty regions and transparent padding. Do not redesign or add anything. Crisp nearest-neighbor pixel art, no blur, no soft glow haze, no added background. Transparent background. This is an existing production asset; only the palette should change. Keep all objects entirely visible.
```

- `Assassin_ShadowDash_v1.png` / `exec-5c827224-403f-425f-bed0-f2602ed61080.png`

```text
Precise color-only edit of this existing 128x128 SoulShift_2D pixel art sprite. Change ALL violet, purple and lavender magic, fabric edge glow, trails and spectral material into a coherent CRIMSON RED palette: dark burgundy shadows, saturated scarlet red midtones, pale warm red highlights. Keep metallic dagger cutting edges silver ivory, bright near-white highlights. The shadow clone cloak must be dark burgundy with clearly red edges and pale red eyes. Footprint soles must be pale red with scarlet contour. Absolutely no remaining purple/violet. Preserve the EXACT pixel silhouette, exact composition, orientation, object count, shape proportions, position, transparent empty regions and transparent padding. Do not redesign or add anything. Crisp nearest-neighbor pixel art, no blur, no soft glow haze, no added background. Transparent background. This is an existing production asset; only the palette should change. Keep all objects entirely visible.
```

- `Mage_MindControl_v1.png` / `exec-aae49cf6-ec22-4aca-91f4-68120e891fd4.png`

```text
Precise color-only edit of this existing 128x128 SoulShift_2D pixel art sprite. Change ALL purple, violet and lavender into a coherent BLUE palette: deep navy shadows, saturated royal blue and cyan-blue midtones, pale icy blue-white highlights. Eye iris, diamond eyelid, orbiting arcs and glints must all read BLUE rather than purple. Preserve the contrasting dark pupil. Preserve the EXACT pixel silhouette, exact composition, orientation, object count, shape proportions, position, transparent empty regions and transparent padding. Do not redesign or add anything. Crisp nearest-neighbor pixel art, no blur, no soft glow haze, no added background. Transparent background. This is an existing production asset; only the palette should change. Keep all objects entirely visible.
```


## 2026-11-23 · 그림자 질주 실제 이미지 연결

`Resources/ShadowDashVisualSettings.asset`가 기존 적색 `Assassin_ShadowDash_v1.png`의 GUID/internalID를 직접 참조한다. 원본을 복사하거나 옮기지 않았다. 실제 `PlayerAutoSkillSource.TryBeginPhaseDash` 성공 시 A의 `PlayerShadowDashVisual.Begin`, `EndPhaseDash`에서 `End`를 호출한다. 기존 공용 프리팹을 수정하지 않고 성공한 질주에 표시 컴포넌트가 자동으로 붙는다.

- 잔상은 이동 방향에 맞춰 회전하고 흰색 곱색을 사용하므로 원본의 붉은 색이 유지된다. 최대 8개 SpriteRenderer를 재사용하며 판정/피해 컴포넌트가 없다.
- 질주 종료·빙의·스킬 상실·비활성화 시 즉시 숨긴다. 일시정지 중 잔상 나이·생성 간격은 진행하지 않는다. 속도 배율·적 통과·스킬 주기/지속시간·효과음 호출은 기존 스킬이 관리한다.
- 표시 설정은 위 asset의 Inspector에서 조정한다. `worldSize`는 잔상 가로/세로(1.6/0.55 유닛), `lifetime`은 개별 잔상 수명(0.22초), `interval`은 최소 생성 간격(0.06초), `sortingOffset`은 캐릭터보다 앞에 그릴 순서 차이(1)다. 모두 표시용 초기값이며 스킬의 실제 3초 지속시간이나 판정 범위를 바꾸지 않는다.
- C 정원엽 확인: `Scripts/SkillsIntegration/PlayerAutoSkillSource.cs`의 시작/종료 2개 호출. B 소유 적/보스 코드와 공용 Scene/Prefab은 수정하지 않았다. 플레이어 전용 스킬의 기존 사용 규칙을 유지한다.
