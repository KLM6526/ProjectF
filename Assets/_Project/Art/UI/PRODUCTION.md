# UI 제작 결과

제작일: 2026-09-29. `ASSET_REQUESTS.md` 6장 기준. UI PNG 7종, 한글 폰트 1종 완료. 기존 게임 코드·프리팹·씬은 수정하지 않았다.

## 납품 PNG

`ArenaSkills/`의 팀전용 능력 아이콘은 영웅 16명별로 기본 공격, Q, E, C, 궁극기 5개씩 총 80종이다. `Sources~/build_guardian_icons.py`의 직접 작성한 도형을 112×112 RGBA PNG로 렌더링한다. 소총의 조준점, 코뿔소의 망치, 나방의 초승 광탄과 궤도 광선 등 기술 동작을 나타내는 모양과 영웅별 색상을 함께 사용한다. 전장 설정 단계에서 각 아이콘을 해당 캐릭터의 `SkillDef.icon`에 연결하며, 전투 HUD가 현재 캐릭터의 아이콘을 표시한다.

모든 파일은 RGBA PNG이며 RGB가 동일한 그레이스케일이다. 색상은 Unity에서 곱한다.

| 파일 | 크기 | 사용 방법 |
|---|---|---|
| UI_BarFrame_Player.png | 512×64 | 9-slice. Sprite Border Left=80, Bottom=20, Right=80, Top=20 px. 양쪽 장식은 고정하고 직선 구간만 늘린다. |
| UI_BarFrame_Boss.png | 1024×64 | 중앙 장식 포함. Image Type=Simple, 기본 가로 비율 유지. 중앙 장식을 늘리는 9-slice는 적용하지 않는다. |
| UI_Icon_Part_Arm.png | 128×128 | 정상 팔 |
| UI_Icon_Part_Arm_Broken.png | 128×128 | 같은 팔이 중간에서 끊어진 파괴 상태 |
| UI_Icon_Part_Core.png | 128×128 | 정상 크리스털 코어 |
| UI_Icon_Part_Core_Broken.png | 128×128 | 같은 코어가 갈라지고 어두워진 파괴 상태 |
| UI_LockOn_01.png | 128×128 | 투명 중앙을 가진 네 방향 락온 표시 |

권장 Sprite 설정: Single, Full Rect, Pivot=(0.5,0.5), Pixels Per Unit=100, Mip Maps off, Alpha Is Transparency on, Wrap=Clamp, Filter=Bilinear, Compression=None. 플레이어 프레임의 최소 권장 가로 크기는 160 px이며 기본 높이 64 px를 유지한다. 보스 프레임은 1024×64 비율을 유지한다. 채움 이미지는 별도로 아래에 배치한다.

## 배너 / 폰트

요청된 문구는 이미지에 굽지 않고 Do Hyeon을 사용하는 런타임 UI 텍스트로 남긴다. 배너 배경 PNG는 요청되지 않았다.

| 용도 | 정확한 텍스트 |
|---|---|
| 완벽 회피 | PERFECT DODGE |
| 보스 경직 | STAGGER |
| 격파 | DEFEATED |

- 폰트: `Fonts/DoHyeon-Regular.ttf`.
- 저작권: Copyright 2018 The Do Hyeon Project Authors.
- 라이선스: SIL Open Font License 1.1. 상업용 게임에 포함 가능하며 재배포 시 저작권 고지와 OFL을 함께 보존한다. 폰트 파일 자체만 별도로 판매하지 않는다.
- 라이선스 원문: `Fonts/OFL-DoHyeon.txt`.
- 공식 폰트 출처: [Google Fonts / Do Hyeon](https://github.com/google/fonts/blob/main/ofl/dohyeon/DoHyeon-Regular.ttf).
- 공식 라이선스 출처: [Google Fonts / OFL](https://github.com/google/fonts/blob/main/ofl/dohyeon/OFL.txt).
- 다운로드: 2026-09-29, 원본 수정 없음.
- TTF SHA-256: `35644BE7F28E0A68A447B1F7AF351DCDE5674B870F24F7B5F43E26D00B4AB653`.
- OFL SHA-256: `DE5FF32211A4340B01477AF39EE339D639438955E409F79B666D4B9207F3C92C`.

## 생성 기록 / AI 표시

PNG 7종은 모두 built-in `imagegen`으로 생성했다. CLI/API 대체 경로는 사용하지 않았다. 외부 게임 이름·작가 이름·외부 이미지 입력은 사용하지 않았다. 파괴 변형은 이번에 생성한 정상 아이콘을 참조했다. AI 생성 콘텐츠 목록에 이 7종을 포함한다. 폰트는 AI 생성물이 아니다. AI PNG에는 외부 CC0/OFL 라이선스를 부여하지 않는다. 사용 계정의 OpenAI 적용 약관을 따른다.

정확한 생성 프롬프트 전체는 `PROMPTS.json`에 보존했다. 생성 원본은 `Sources~/`에 있다. Unity는 이름이 ~로 끝나는 폴더를 임포트하지 않는다. [Unity 공식 문서](https://docs.unity3d.com/6000.4/Documentation/Manual/SpecialFolders.html#HiddenAssets)

생성 도구 원본 디렉터리:
`C:/Users/kangt/.codex/generated_images/01a0ed42-0e20-7160-a84c-e44441ef254e/`

| 최종 파일 | 생성 도구 원본 파일 |
|---|---|
| UI_BarFrame_Player | exec-85a2c00d-ee82-495b-b771-8d214521a18f.png |
| UI_BarFrame_Boss | exec-23569860-0e25-412e-b963-a1066cb0e166.png |
| UI_Icon_Part_Arm | exec-81e596ad-ea40-4145-9998-6ca08411be6e.png |
| UI_Icon_Part_Arm_Broken | exec-6adc98a0-9dda-4557-8557-bcc296aa5123.png |
| UI_Icon_Part_Core | exec-1db6ad9b-ee3e-4327-a4fb-10a22dd6f54e.png |
| UI_Icon_Part_Core_Broken | exec-427a7d9b-b67a-4369-bb22-d491a0750935.png |
| UI_LockOn_01 | exec-b47fc3c0-be11-4219-adef-f5c954980623.png |

## 내보내기 / 검증

원본은 도구가 큰 캔버스로 반환했다. `Normalize-UI.ps1`이 System.Drawing으로 요청 해상도에 내보낸다. 프레임 두 장의 빈 여백은 알파 32 초과 실루엣 경계로 계산하고 제거한다. 아이콘은 원본 정사각형 전체를 축소하여 여백을 유지한다. 모든 RGB는 밝기를 유지한 그레이스케일로 중립화한다. 출력 알파 8 이하는 0으로 정리하며 나머지 생성 알파를 유지한다.

원본 프레임 crop (좌상단 좌표):
- Player: x=10, y=211, width=2152, height=296.
- Boss: x=7, y=429, width=1572, height=116.

검사 실행:
```powershell
& .\Assets\_Project\Art\UI\Normalize-UI.ps1 -CheckOnly
```

실행 결과: PNG 7종 모두 크기, 그레이스케일, 유효한 투명/불투명 픽셀 검사 통과. 바 채움 영역과 락온 중앙의 투명도 검사 통과. 최종 7종은 원본 크기로 직접 시각 확인했다. Unity 실행 화면 연결은 요청서 9장 작업 범위다.

