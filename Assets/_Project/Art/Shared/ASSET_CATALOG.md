# Phase 1 에셋 목록

확인일: 2026-09-30. 기준: [제작 요청서](../ASSET_REQUESTS.md). 원본 보관용 `*~/` 폴더, 문서, 제작 스크립트, `.meta`는 아래 납품 수량에서 제외했다.

## 수량과 상태

| 분류 | 납품 수량 | 현재 상태 |
|---|---:|---|
| 컨셉 PNG | 5 | Wolf 2, Guardian 2, Arena 1. 3D 제작 참고 자료 |
| 맵 텍스처·데칼 PNG | 5 | 크기·데칼 알파 확인. 석재는 Mirror 반복 조건으로 전달 |
| VFX PNG | 7 | 크기·그레이스케일·알파·플립북 종료 투명 확인. 예고 원판 외곽은 초안 |
| UI PNG | 7 | 지정 크기·그레이스케일·알파 검사 및 시각 확인 완료 |
| SFX WAV | 24 | 48 kHz, PCM16, mono. 기존 검증 해시와 일치 |
| BGM WAV | 1 | 48 kHz, PCM16, stereo, 108초 루프. 기존 검증 해시와 일치 |
| 폰트 TTF | 1 | Do Hyeon Regular + OFL 원문 |
| **납품 에셋 합계** | **50** | **PNG 24 + WAV 25 + TTF 1** |

3D 모델, 리깅된 FBX, 실제 애니메이션 클립은 이번 제작물에 포함하지 않는다. 게임 코드·씬·프리팹에 리소스를 연결하고 전투 중 화면·소리·타이밍을 검증하는 작업은 별도다.

예고 원판은 정밀한 원형 경계 보완이 필요하다. 석재 PNG는 일반 Repeat의 경계가 완전 일치하지 않아 Mirror 임포트로 전달한다. 자세한 조건은 [VFX 제작 기록](../Effects/PRODUCTION.md)과 [맵 제작 기록](../Maps/Arena/PRODUCTION.md)을 참조한다. [미리보기](preview.html)에서 이미지와 소리를 확인할 수 있다.

## PNG 24종 / AI 이미지 목록

아래 24종은 모두 built-in imagegen 생성 이미지에서 납품 PNG를 내보낸 것이다. 파일별 프롬프트 링크를 제공한다. 해상도는 현재 PNG 파일에서 직접 읽었다.

| 파일 (Art 기준) | 크기 | 용도 | AI 생성 | 프롬프트 기록 |
|---|---|---|---|---|
| [Characters/Guardian/CON_Guardian_Concept_01.png](../Characters/Guardian/CON_Guardian_Concept_01.png) | 2048×2048 | 고정형 가디언 컨셉 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Characters/Guardian/CON_Guardian_PartBreak_01.png](../Characters/Guardian/CON_Guardian_PartBreak_01.png) | 2048×1024 | 온전함·팔 파괴·코어 파괴 참고 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Characters/Wolf/CON_Wolf_Concept_01.png](../Characters/Wolf/CON_Wolf_Concept_01.png) | 2048×2048 | 늑대 전신 정면·3/4 컨셉 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Characters/Wolf/CON_Wolf_Turnaround.png](../Characters/Wolf/CON_Wolf_Turnaround.png) | 2048×1024 | 늑대 정면·측면·후면 A-포즈 참고 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Effects/VFX_DashStreak_01.png](../Effects/VFX_DashStreak_01.png) | 256×64 | 대시 잔상 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Effects/VFX_Debris_01.png](../Effects/VFX_Debris_01.png) | 1024×1024 | 돌 파편·먼지, 4×4 / 16프레임 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Effects/VFX_HitSpark_01.png](../Effects/VFX_HitSpark_01.png) | 1024×1024 | 타격 불꽃, 4×4 / 16프레임 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Effects/VFX_ImpactRing_01.png](../Effects/VFX_ImpactRing_01.png) | 1024×1024 | 내려찍기 충격파 링 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Effects/VFX_PerfectDodge_01.png](../Effects/VFX_PerfectDodge_01.png) | 512×512 | 완벽 회피 섬광 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Effects/VFX_SlashArc_01.png](../Effects/VFX_SlashArc_01.png) | 512×256 | 초승달 공격 궤적 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Effects/VFX_Telegraph_Circle_01.png](../Effects/VFX_Telegraph_Circle_01.png) | 1024×1024 | 보스 공격 예고 원판 | 예 | [VFX](../Effects/PRODUCTION.md) |
| [Maps/Arena/CON_Arena_01.png](../Maps/Arena/CON_Arena_01.png) | 1920×1080 | 원형 사원 아레나 분위기 컨셉 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Maps/Arena/DEC_Crack_01.png](../Maps/Arena/DEC_Crack_01.png) | 1024×1024 | 균열 알파 데칼 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Maps/Arena/DEC_Moss_01.png](../Maps/Arena/DEC_Moss_01.png) | 1024×1024 | 이끼 알파 데칼 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Maps/Arena/TEX_ArenaFloor_01.png](../Maps/Arena/TEX_ArenaFloor_01.png) | 1024×1024 | 석판 바닥 반복 텍스처 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Maps/Arena/TEX_ArenaPillar_01.png](../Maps/Arena/TEX_ArenaPillar_01.png) | 1024×1024 | 룬 기둥 반복 텍스처 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [Maps/Arena/TEX_ArenaWall_01.png](../Maps/Arena/TEX_ArenaWall_01.png) | 1024×1024 | 외벽 석재 반복 텍스처 | 예 | [컨셉·맵](CONCEPT_MAP_PROMPTS.json) |
| [UI/UI_BarFrame_Boss.png](../UI/UI_BarFrame_Boss.png) | 1024×64 | 중앙 장식 보스 HP 프레임 | 예 | [UI](../UI/PROMPTS.json) |
| [UI/UI_BarFrame_Player.png](../UI/UI_BarFrame_Player.png) | 512×64 | HP·스태미나 프레임, 9-slice | 예 | [UI](../UI/PROMPTS.json) |
| [UI/UI_Icon_Part_Arm_Broken.png](../UI/UI_Icon_Part_Arm_Broken.png) | 128×128 | 파괴된 팔 아이콘 | 예 | [UI](../UI/PROMPTS.json) |
| [UI/UI_Icon_Part_Arm.png](../UI/UI_Icon_Part_Arm.png) | 128×128 | 정상 팔 아이콘 | 예 | [UI](../UI/PROMPTS.json) |
| [UI/UI_Icon_Part_Core_Broken.png](../UI/UI_Icon_Part_Core_Broken.png) | 128×128 | 파괴된 코어 아이콘 | 예 | [UI](../UI/PROMPTS.json) |
| [UI/UI_Icon_Part_Core.png](../UI/UI_Icon_Part_Core.png) | 128×128 | 정상 코어 아이콘 | 예 | [UI](../UI/PROMPTS.json) |
| [UI/UI_LockOn_01.png](../UI/UI_LockOn_01.png) | 128×128 | 락온 표시 | 예 | [UI](../UI/PROMPTS.json) |

## WAV 25종

전부 48 kHz / PCM16. 아래 채널·길이는 [오디오 검증 기록](../Audio/audio_validation.json) 기준이며, 현재 파일 25개의 SHA-256이 기록과 모두 일치한다. 개별 원본 샘플명·편집 방식·라이선스 대응은 [Audio/PRODUCTION.md](../Audio/PRODUCTION.md)와 [audio_manifest.json](../Audio/audio_manifest.json)에 있다.

| 파일 | 길이(초) | 채널 | 원본 출처 |
|---|---:|---|---|
| [BGM_Boss_Loop_01.wav](../Audio/BGM_Boss_Loop_01.wav) | 108.000 | stereo | Emma_MA / CC0 |
| [SFX_Boss_Slam_01.wav](../Audio/SFX_Boss_Slam_01.wav) | 1.150 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Boss_Slam_02.wav](../Audio/SFX_Boss_Slam_02.wav) | 1.150 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Boss_Stomp_01.wav](../Audio/SFX_Boss_Stomp_01.wav) | 0.780 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Boss_Stomp_02.wav](../Audio/SFX_Boss_Stomp_02.wav) | 0.780 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Boss_Telegraph_01.wav](../Audio/SFX_Boss_Telegraph_01.wav) | 0.720 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Dash_01.wav](../Audio/SFX_Dash_01.wav) | 0.260 | mono | Kenney RPG Audio / CC0 |
| [SFX_Dash_02.wav](../Audio/SFX_Dash_02.wav) | 0.260 | mono | Kenney RPG Audio / CC0 |
| [SFX_Hit_Heavy_01.wav](../Audio/SFX_Hit_Heavy_01.wav) | 0.520 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Hit_Heavy_02.wav](../Audio/SFX_Hit_Heavy_02.wav) | 0.520 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Hit_Heavy_03.wav](../Audio/SFX_Hit_Heavy_03.wav) | 0.520 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Hit_Light_01.wav](../Audio/SFX_Hit_Light_01.wav) | 0.320 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Hit_Light_02.wav](../Audio/SFX_Hit_Light_02.wav) | 0.320 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Hit_Light_03.wav](../Audio/SFX_Hit_Light_03.wav) | 0.320 | mono | Kenney Impact Sounds / CC0 |
| [SFX_PartBreak_01.wav](../Audio/SFX_PartBreak_01.wav) | 1.120 | mono | Kenney Impact Sounds / CC0 |
| [SFX_PartBreak_02.wav](../Audio/SFX_PartBreak_02.wav) | 1.120 | mono | Kenney Impact Sounds / CC0 |
| [SFX_PerfectDodge_01.wav](../Audio/SFX_PerfectDodge_01.wav) | 0.480 | mono | ProjectF DSP |
| [SFX_Player_Hurt_01.wav](../Audio/SFX_Player_Hurt_01.wav) | 0.380 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Player_Hurt_02.wav](../Audio/SFX_Player_Hurt_02.wav) | 0.380 | mono | Kenney Impact Sounds / CC0 |
| [SFX_Swing_Heavy_01.wav](../Audio/SFX_Swing_Heavy_01.wav) | 0.400 | mono | Kenney RPG Audio / CC0 |
| [SFX_Swing_Heavy_02.wav](../Audio/SFX_Swing_Heavy_02.wav) | 0.400 | mono | Kenney RPG Audio / CC0 |
| [SFX_Swing_Heavy_03.wav](../Audio/SFX_Swing_Heavy_03.wav) | 0.400 | mono | Kenney RPG Audio / CC0 |
| [SFX_Swing_Light_01.wav](../Audio/SFX_Swing_Light_01.wav) | 0.240 | mono | Kenney RPG Audio / CC0 |
| [SFX_Swing_Light_02.wav](../Audio/SFX_Swing_Light_02.wav) | 0.240 | mono | Kenney RPG Audio / CC0 |
| [SFX_Swing_Light_03.wav](../Audio/SFX_Swing_Light_03.wav) | 0.240 | mono | Kenney RPG Audio / CC0 |

- BGM은 0~108초 전체를 반복한다. 별도 intro/outro는 없다.
- Player_Hurt는 보컬 없는 신체 충격 신호다.
- 음량·청감·재생 타이밍은 게임 연결 후 확인한다.

## 폰트와 UI 전달 사항

- [DoHyeon-Regular.ttf](../UI/Fonts/DoHyeon-Regular.ttf), [OFL 원문](../UI/Fonts/OFL-DoHyeon.txt).
- Player 프레임 Sprite Border: Left=80, Bottom=20, Right=80, Top=20 px.
- Boss 프레임: Image Type=Simple, 1024×64 비율 유지. 중앙 장식이 있어 9-slice를 적용하지 않는다.
- 배너 문구는 런타임 텍스트: `PERFECT DODGE`, `STAGGER`, `DEFEATED`.
- 상세 내보내기·검증 방법: [UI/PRODUCTION.md](../UI/PRODUCTION.md).

## 제작 기록

- [라이선스·출처 통합 기록](LICENSES.md)
- [컨셉·맵 프롬프트 및 생성 원본 경로](CONCEPT_MAP_PROMPTS.json)
- [모델링·애니메이션 전달 사양](../Characters/MODELING_HANDOFF.md)
- [VFX 제작 기록](../Effects/PRODUCTION.md)
- [UI 제작 기록](../UI/PRODUCTION.md)
- [오디오 제작 기록](../Audio/PRODUCTION.md)

컨셉 이미지는 치수 설계도가 아니다. 실제 모델 제작 시 Guardian 코어 중심 높이 1.2m와 접근 가능한 부위 높이 0~3m 등 수치 사양을 우선 적용한다.

