# Phase 1 에셋 제작 요청서

Phase 1 목표는 **손맛 검증**이다 (회피 타이밍, 타격감, 스킬 연계). 그래서 타격감에 직접 영향을 주는 VFX·SFX가 최우선이고, 캐릭터·보스·맵은 3D 제작을 위한 컨셉 단계까지만 요청한다.

사양의 수치는 현재 코드와 프리팹 값에서 가져왔다. "제안"이라고 표시된 항목은 디자인이 확정되지 않았으므로 사용자 확인 후 바꿔도 된다.

---

## 0. 공통 규칙

### 스타일
- 스타일라이즈드 3D, 셀/툰 셰이딩, 굵고 명확한 실루엣, 채도 높은 팔레트, 약간 과장된 비율(머리·손·무기를 크게).
- 프롬프트에 **다른 게임 이름이나 작가 이름을 넣지 않는다.** 스타일은 특징으로만 설명한다 (IP 유사성 방지).

모든 이미지 프롬프트 앞에 붙일 공통 스타일 문구:

```
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors,
chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game.
```

### 파일
| 항목 | 규칙 |
|---|---|
| 형식 | PNG. 투명 배경이 필요한 것은 알파 포함 |
| 크기 | 텍스처는 2의 거듭제곱 (256, 512, 1024, 2048) |
| 색 | VFX·UI 텍스처는 **흰색/그레이스케일 + 알파**로 제작 (색은 Unity에서 입힘) |
| 이름 | `분류_이름_번호.png` 예: `VFX_HitSpark_01.png`, `TEX_ArenaFloor_01.png`, `CON_Wolf_Turnaround.png` |
| 위치 | 아래 각 섹션에 적힌 `Art/` 하위 폴더 |

### 스케일 기준 (Unity)
- 1 unit = 1m
- 플레이어 키 약 1.8m (충돌 캡슐 높이 2m, 반경 0.5m)
- 보스 몸통 4×4×4m, 전체 높이 약 5m
- 아레나 지름 60m

### GPT가 만들 수 있는 것 / 없는 것
| 종류 | GPT 이미지 생성 | 대안 |
|---|---|---|
| 컨셉 아트, 턴어라운드 시트 | 가능 | - |
| 타일 텍스처, VFX 스프라이트, UI 이미지 | 가능 | - |
| 리깅된 3D 모델 (FBX) | **불가** | 턴어라운드 → 이미지 기반 3D 생성 도구(Meshy, Tripo 등) 또는 모델러 외주 |
| 애니메이션 | **불가** | Mixamo(무료, Humanoid) 기반 후 Unity에서 타이밍 조정 |
| 효과음, BGM | **불가** | 7장 참고 |
| 폰트 파일 | **불가** | 무료 폰트 사용 (6장) |

---

## 1. 우선순위

| 순위 | 항목 | 이유 |
|---|---|---|
| **P0** | 5장 VFX, 7장 SFX | 타격감 검증에 직접 필요 |
| **P1** | 2장 캐릭터 컨셉, 3장 보스 컨셉, 애니메이션 목록 | 3D 제작 준비 (가장 오래 걸림) |
| **P2** | 4장 아레나 텍스처, 6장 UI | 현재 임시 도형과 디버그 UI로도 검증 가능 |

---

## 2. 플레이어 캐릭터: 근접 수인 (늑대) — `Art/Characters/Wolf/`

기획서: "늑대의 연타". 현재 코드는 빠른 3타 콤보 + 대시 캔슬 구조다.

### 2-1. 컨셉 시트 (1장)
- 전신 정면 + 3/4 뷰 + 컬러 팔레트 칩
- 2048×2048

```
[공통 스타일 문구]
Character concept sheet of an anthropomorphic wolf martial artist, athletic lean build,
plantigrade human-like legs, fluffy tail, tall pointed ears, blue-gray fur with white chest and muzzle,
sleeveless wrapped martial arts outfit with teal accent cloth, large clawed gauntlets on both hands.
Full body front view and three-quarter view side by side, color palette swatches at the bottom,
neutral gray background.
```
(털 색, 의상, 무기는 **제안**)

### 2-2. 턴어라운드 시트 (3D 제작 입력용)
- 정면 / 측면 / 후면, **A-포즈**, 무표정, 정사영(원근 없음), 평면 조명, 그림자 없음
- 세 뷰의 키와 비율이 정확히 일치해야 함
- 2048×1024

```
[공통 스타일 문구]
Orthographic character turnaround of the same wolf martial artist: front, side, and back views,
A-pose with arms 45 degrees down, neutral expression, flat even lighting, no shadows, no perspective,
identical height and proportions across all three views, plain white background.
```

### 2-3. 3D 모델 제작 사양 (모델러 / AI 3D 도구용)
| 항목 | 사양 |
|---|---|
| 리그 | Unity **Humanoid** 호환 |
| 다리 | **사람형(plantigrade)**. 역관절(digitigrade)이면 Mixamo 애니메이션 리타깃이 틀어짐 |
| 추가 본 | 꼬리 4~6개, 귀 좌우 각 2개 (물리 연출용) |
| 폴리곤 | 15k~30k tris |
| 텍스처 | 2048 Base Color 1장 (+ 필요 시 Emission). 툰 셰이딩이라 Normal/Roughness 선택 사항 |
| 무기 | 건틀릿은 손 본에 붙는 별도 메시 |

### 2-4. 애니메이션 목록
타이밍은 현재 `PlayerTuning` 값 기준 (30fps 환산). 애니메이션이 먼저 나오면 코드 수치를 애니메이션에 맞춰도 된다.

| 이름 | 길이 | 타이밍 | 비고 |
|---|---|---|---|
| Idle | 루프 | - | 전투 대기 자세 |
| Run | 루프 | - | 이동 속도 6 m/s |
| Dash | 0.2초 (6f) | 앞부분이 빠름 | 앞으로 짧게 튀어나감 |
| Attack1 | 0.38초 (약 11f) | 준비 3f / 판정 2f / 후딜 6f | 오른손 잽 |
| Attack2 | 0.40초 (약 12f) | 준비 3f / 판정 2f / 후딜 7f | 왼손 훅 |
| Attack3 | 0.63초 (약 19f) | 준비 5f / 판정 3f / 후딜 11f | 양손 내려찍기 마무리, 앞으로 크게 전진 |
| HitReact | 0.3초 | - | 피격 |
| Down | - | - | 부활 규칙 확정 후 (기획서 8장) |

---

## 3. 보스: 과녁용 가디언 — `Art/Characters/Guardian/`

현재 Boss 프리팹 구조와 맞춰야 한다. **걷지 않는 고정형 보스**이고, 부위 파괴가 핵심이다.

| 부위 | 현재 위치/크기 | 역할 |
|---|---|---|
| Body | 4×4×4m 블록, 지면~4m | 파괴 불가 |
| LeftArm / RightArm | 몸통 좌우, 지면~3m까지 늘어짐 | 파괴 가능 (데미지 x1.2) |
| Core | 정면 아래쪽, 높이 약 1.2m, 지름 1.2m | 약점 (데미지 x2.5), **청록색 발광** |

모든 부위는 **지면에 선 플레이어가 근접 공격으로 닿는 높이(0~3m)** 에 있어야 한다.

### 3-1. 컨셉 시트
```
[공통 스타일 문구]
Concept art of a giant ancient stone guardian statue shaped like a hunched bear-like totem beast,
rooted in place, massive blocky torso, two heavy stone arms hanging down to the ground,
a glowing cyan crystal core embedded low on the front of the torso, moss and carved runes on the stone.
Show the full creature from the front and three-quarter view, a small human-sized figure for scale
(the guardian is about 5 meters tall), neutral gray background.
```
(곰형 토템 석상은 **제안**)

### 3-2. 부위 파괴 시트
- 같은 보스를 정면에서 3장: 온전한 상태 / 한쪽 팔 파괴 / 코어 파괴(빛 꺼짐)
- 2048×1024

### 3-3. 3D 제작 사양
| 항목 | 사양 |
|---|---|
| 메시 | Body, LeftArm, RightArm, Core를 **별도 메시**로 분리 (각각 피벗 포함) |
| 리그 | Generic, 팔 위주의 단순 리그 |
| 애니메이션 | Idle, Slam(양팔 들었다 내려찍기, 예고 1.2초), Stomp(한 팔 내려찍기, 예고 0.9초), Stagger(3초), Death |

---

## 4. 아레나 — `Art/Maps/Arena/`

현재 배치: 지름 60m 원형 바닥, 반경 12m 지점에 기둥 4개(2×4×2m), 플레이어 스폰은 남쪽, 보스는 중앙 북쪽.

### 4-1. 분위기 컨셉 (1장, 1920×1080)
```
[공통 스타일 문구]
Environment concept of a circular ancient temple courtyard arena, about 60 meters wide,
cracked stone floor tiles with carved rune circles, four thick stone pillars around the center,
overgrown moss and roots, low stone walls on the edge, dusk sky with warm orange light,
a giant stone guardian at the center, top-down three-quarter camera angle.
```

### 4-2. 타일 텍스처 (각 1024×1024, **이음새 없이 반복**)
| 파일 | 내용 |
|---|---|
| `TEX_ArenaFloor_01` | 금 간 석판 바닥 |
| `TEX_ArenaPillar_01` | 룬이 새겨진 기둥 석재 |
| `TEX_ArenaWall_01` | 낮은 외벽 석재 |
| `DEC_Moss_01`, `DEC_Crack_01` | 바닥 위에 얹는 이끼·균열 데칼 (알파 포함) |

```
[공통 스타일 문구]
Seamless tileable texture, top-down flat view, [내용], hand-painted, no lighting baked in, no shadows,
edges must tile perfectly.
```

---

## 5. VFX 텍스처 — `Art/Effects/` (P0)

모두 **흰색/그레이스케일 + 알파**. 색은 Unity에서 입힌다.

| 파일 | 크기 | 형식 | 용도 |
|---|---|---|---|
| `VFX_HitSpark_01` | 1024 | 4×4 플립북 (16프레임) | 타격 순간 불꽃 |
| `VFX_SlashArc_01` | 512×256 | 단일 | 공격 궤적 (초승달 모양) |
| `VFX_Telegraph_Circle_01` | 1024 | 단일 | 보스 공격 예고 원판 (현재 빨간 원기둥 대체) |
| `VFX_ImpactRing_01` | 1024 | 단일 | 보스 내려찍기 충격파 링 |
| `VFX_DashStreak_01` | 256×64 | 단일 | 대시 잔상 줄기 |
| `VFX_PerfectDodge_01` | 512 | 단일 | 완벽 회피 섬광 (방사형 폭발) |
| `VFX_Debris_01` | 1024 | 4×4 플립북 | 부위 파괴 파편·먼지 |

### 예고 원판 (가장 중요)
- 바깥 테두리는 굵은 링, 안쪽은 중심으로 갈수록 옅어지는 방사형 그라데이션, 테두리 안쪽에 룬 문양
- 위에서 내려다본 정원(正圓), 중심 정렬, 가장자리 여백 없음

```
Top-down game VFX texture, white on transparent background, perfect circle telegraph marker:
thick solid outer ring, inner radial gradient fading toward the center, small carved rune symbols
along the inside of the ring, centered, fills the canvas edge to edge, no color, no background.
```

### 플립북 공통
```
Game VFX sprite sheet, 4 by 4 grid of 16 frames, white on transparent background,
[내용] animated from frame 1 (start) to frame 16 (fully faded), each frame centered in its cell,
no color, no background, consistent scale across frames.
```

---

## 6. UI — `Art/UI/` (P2)

| 파일 | 크기 | 비고 |
|---|---|---|
| `UI_BarFrame_Player` | 512×64 | HP·스태미나 바 프레임, **9-slice 가능하게** 양 끝에만 장식 |
| `UI_BarFrame_Boss` | 1024×64 | 보스 HP 바 프레임, 가운데 장식 |
| `UI_Icon_Part_Arm`, `UI_Icon_Part_Core` | 128 | 부위 아이콘 + `_Broken` 변형 |
| `UI_LockOn_01` | 128 | 락온 표시 (다음 작업에서 사용) |

- 폰트: GPT로 만들 수 없으므로 Google Fonts의 상업 사용 가능 폰트 사용 (한글 지원: Black Han Sans, Do Hyeon 등)
- 배너 문구: "PERFECT DODGE", "STAGGER", "DEFEATED"

---

## 7. 오디오 — `Art/Audio/` (P0, GPT 생성 불가)

| 파일 | 개수 | 비고 |
|---|---|---|
| `SFX_Swing_Light`, `SFX_Swing_Heavy` | 각 2~3 변형 | 1·2타 / 3타 |
| `SFX_Hit_Light`, `SFX_Hit_Heavy` | 각 2~3 변형 | 히트스톱과 동시에 재생 |
| `SFX_Dash` | 2 | |
| `SFX_PerfectDodge` | 1 | 짧고 밝은 효과음 |
| `SFX_Boss_Telegraph` | 1 | 예고 시작 경고음 |
| `SFX_Boss_Slam`, `SFX_Boss_Stomp` | 각 1~2 | 묵직한 충격음 |
| `SFX_PartBreak` | 1~2 | 돌 부서지는 소리 |
| `SFX_Player_Hurt` | 2 | |
| `BGM_Boss_Loop` | 1 | 루프 가능, 1~2분 |

- 형식: WAV, 48kHz, 효과음은 모노
- 소스 제안: ElevenLabs Sound Effects(AI 생성), Sonniss GDC 무료 번들, freesound.org(CC0 필터), Unity Asset Store
- 받은 파일마다 **라이선스(상업 이용 가능 여부)** 를 기록할 것

---

## 8. 라이선스와 출시 주의사항
- Steam은 스토어 등록 시 **AI 생성 콘텐츠 사용 여부를 신고**해야 한다. 어떤 에셋을 AI로 만들었는지 목록을 유지한다.
- 외부 에셋은 출처와 라이선스를 `Art/Shared/LICENSES.md` 같은 한 곳에 기록한다.

---

## 9. 코드 쪽 연결 작업 (에셋 도착 후 Claude 담당)
- 툰 셰이더 (URP)
- 예고 원판 → `VFX_Telegraph_Circle_01` 데칼로 교체 (`Boss.cs`의 Telegraph)
- 히트 스파크, 슬래시 궤적, 대시 잔상 → 파티클 시스템 연결 (`PlayerCombat`, `PlayerMotor`)
- 효과음 재생 연결
- 캐릭터 모델 교체 + Animator + NetworkAnimator (다른 플레이어의 공격 모션 동기화)

---

# Phase 2 에셋 요청

기준: 기획서 8장 (Phase 2 상세 기획). 공통 규칙(0장)은 그대로 적용한다.

## P2-1. 매 캐릭터 (원거리, TPS 소총수) — `Art/Characters/Hawk/`
- 늑대와 같은 형식: 컨셉 시트 1장 + 턴어라운드(정면/측면/후면, A-포즈) + `MODELING_HANDOFF.md` 추가 항목.
- 제안: 날렵한 체형의 매 수인 소총수, 갈색·크림색 깃털, 짙은 남색 천, 스코프 달린 소총(별도 메시, 오른손 본). 사람형 다리, 날개는 팔이 아닌 **등의 접힌 장식 날개**(Humanoid 리그 유지).
- TPS 조준 자세가 기본이므로 **상체 조준 레이어**용 애니메이션이 필요하다.
- 애니메이션 목록: Idle, Run, Strafe(4방향), Dash(뒤로 도약), AimIdle, Fire(단발/연사 반동), Reload, ZoomAim, Skill(관통탄/표식탄), Hover(체공), HitReact, Down.

## P2-2. 잡몹 3종 — `Art/Characters/Mobs/`
| 이름 | 크기 | 설명 |
|---|---|---|
| 돌격병 | 약 1.2m | 작은 석상 짐승(여우/늑대형), 떼로 등장. 가디언과 같은 돌+이끼+청록 발광 테마 |
| 사수 | 약 1.5m | 등에 발광 수정 포대를 단 석상, 원거리 투사체 |
| 정예 | 돌격병의 1.5배 | 돌격병 강화형, 금 간 갑옷 + 강한 발광 |
- 각 1장 컨셉(정면 + 3/4) 2048×2048. 3D는 모델러/AI 3D 도구 입력용으로 턴어라운드 포함.

## P2-3. UI — `Art/UI/`
| 파일 | 크기 | 비고 |
|---|---|---|
| `UI_Card_Frame_Common/Rare/Epic` | 384×512 | 카드 프레임 3등급, 9-slice 가능하게 모서리 장식 |
| `UI_Card_Icon_*` | 256×256 | 증강 카드 14종 아이콘 (목록은 기획서 8-3), 그레이스케일 + 알파 |
| `UI_Skill_{Wolf,Hawk}_{Attack,Q,E,C,F}_{Base,A,B}` | 128×128 | 스킬 아이콘 30종 (캐릭터 2 × 기본 공격/Q/E/C/궁극기 F × 기본/루트A/루트B, 목록은 기획서 8-8). 루트 A/B는 기본 아이콘의 변형으로 같은 스킬임을 알아볼 수 있게 |
| `UI_Crosshair_{Auto,Marksman,Burst}` | 128×128 | 매 기본 공격 루트별 조준점 |
| `UI_Scope_Vignette` | 1920×1080 | 줌 시 화면 가장자리 비네트 (중앙 투명) |
| `UI_SkillBar_Slot`, `UI_Route_Panel` | 128×128 / 768×256 | 스킬 슬롯 프레임(쿨다운 오버레이는 코드), 루트 선택 팝업 배경 |
| `UI_BarFrame_XP` | 1024×32 | 경험치 바 프레임 (9-slice) |
| `UI_Icon_Downed`, `UI_Revive_Ring` | 128 / 256 | 다운 표시, 부활 진행 원형 게이지 |
| `UI_Lobby_Background` | 1920×1080 | 로비 배경 (아레나 컨셉과 같은 분위기) |
| `UI_Portrait_Wolf`, `UI_Portrait_Hawk` | 512×512 | 캐릭터 선택 초상화 |

## P2-4. VFX — `Art/Effects/`
| 파일 | 크기 | 용도 |
|---|---|---|
| `VFX_Tracer_01` | 256×32 | 총알 궤적 (예광탄) |
| `VFX_MuzzleFlash_01` | 512 2×2 플립북 | 총구 화염 |
| `VFX_BulletImpact_01` | 512 2×2 플립북 | 탄착 (돌 파편) |
| `VFX_ChargeGlow_01` | 512 | 저격 차지 |
| `VFX_Burn_01` | 1024 4×4 플립북 | 화상 |
| `VFX_Shock_01` | 512×128 | 감전 연쇄 번개 |
| `VFX_LevelUp_01` | 512 | 레벨업 섬광 |
| `VFX_Barrier_01` | 1024 | 보스 결계 (위에서 본 원형, 반복 가능) |
| `VFX_MobSpawn_01` | 1024 4×4 플립북 | 잡몹 소환 |
| `VFX_Skill_*` | 스킬별 | 늑대/매 스킬 8종의 핵심 연출 (돌진 궤적, 포효 파동, 반격 섬광, 변신 오라, 관통탄 궤적, 체공 바람, 표식, 탄막 폭격). 루트별 차이는 색·크기로 구분 |

## P2-5. 오디오 — `Art/Audio/`
| 파일 | 개수 | 비고 |
|---|---|---|
| `SFX_Rifle_Auto`, `SFX_Rifle_Semi`, `SFX_Rifle_Burst` | 각 2~3 | 매 기본 공격 3방식 (연사/지정사수/3점사) |
| `SFX_Rifle_Reload`, `SFX_Rifle_Empty`, `SFX_Zoom_In` | 각 1 | 장전, 빈 탄창, 줌 |
| `SFX_Mob_Attack`, `SFX_Mob_Death`, `SFX_Mob_Spawn` | 각 2~3 | 돌 부서지는 질감 |
| `SFX_LevelUp`, `SFX_Card_Select`, `SFX_Skill_RankUp` | 각 1 | 밝고 짧게 |
| `SFX_Skill_{Wolf,Hawk}_{Q,E,C,F}` | 각 1~2 | 스킬 8종 사용음 (F = 궁극기) |
| `SFX_Downed`, `SFX_Revive` | 각 1 | |
| `SFX_Barrier_Break`, `SFX_Boss_Awaken`, `SFX_Boss_Sweep` | 각 1 | 보스 각성 연출 |
| `BGM_Wave_Loop`, `BGM_Lobby_Loop` | 각 1 | 루프, 1~2분 |
