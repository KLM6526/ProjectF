# Phase 1 리소스 출처와 라이선스

확인일: 2026-09-30. 납품 범위는 [에셋 목록](ASSET_CATALOG.md)의 PNG 24종, WAV 25종, TTF 1종이다. 이 문서는 실제 제작 방식과 외부 원본의 이용 조건을 기록한다.

## 1. AI 생성 이미지 24종

컨셉 5종, 맵 텍스처·데칼 5종, VFX 7종, UI 7종은 built-in imagegen으로 생성했다. **파일별 AI 표시와 프롬프트 링크는 [에셋 목록의 PNG 24종 표](ASSET_CATALOG.md#png-24종--ai-이미지-목록)**에 모두 기록했다.

| 범위 | 프롬프트·원본 기록 |
|---|---|
| Characters/Wolf, Characters/Guardian, Maps/Arena — 10종 | [CONCEPT_MAP_PROMPTS.json](CONCEPT_MAP_PROMPTS.json) |
| Effects — 7종 | [Effects/PRODUCTION.md](../Effects/PRODUCTION.md) |
| UI — 7종 | [UI/PROMPTS.json](../UI/PROMPTS.json), [UI/PRODUCTION.md](../UI/PRODUCTION.md) |

이 이미지들에 외부 CC0·OFL 라이선스를 부여하지 않는다. AI 사용 기록은 향후 출시 자료 작성 시 참조한다. 생성 이미지의 내보내기·후처리 기록은 각 제작 문서에 유지한다.

## 2. 외부 오디오 원본

각 원본의 공식 배포 페이지와 보관된 라이선스를 대조했다. 아래 세 음원 출처는 CC0로 배포되며 상업 사용·편집이 가능하다. CC0 이용 조건 원문: [CC0 1.0 Legal Code](https://creativecommons.org/publicdomain/zero/1.0/legalcode.en), [요약](https://creativecommons.org/publicdomain/zero/1.0/).

| 출처 | 제작자 / 배포 페이지 | 라이선스·보관 근거 | 사용 납품물 |
|---|---|---|---|
| Impact Sounds 1.0 | Kenney — [공식 페이지](https://kenney.nl/assets/impact-sounds) | CC0 1.0. [원본 ZIP의 License.txt 보관본](../Audio/Source~/kenney_impact-sounds_LICENSE.txt). 상업 사용 가능, 크레딧 선택 사항 | Hit Light 3, Hit Heavy 3, Boss Telegraph 1, Boss Slam 2, Boss Stomp 2, PartBreak 2, Player Hurt 2 — 총 15종 |
| RPG Audio | Kenney Vleugels — [공식 페이지](https://kenney.nl/assets/rpg-audio) | CC0 1.0. [원본 ZIP의 License.txt 보관본](../Audio/Source~/kenney_rpg-audio_LICENSE.txt). 상업 사용 가능, 크레딧 선택 사항 | Swing Light 3, Swing Heavy 3, Dash 2 — 총 8종 |
| Determined Pursuit (epic orchestra loop) | Emma_MA — [제작자 게시물](https://opengameart.org/content/determined-pursuit-epic-orchestra-loop) | 게시물 CC0 표기 및 2017년 1월 public domain 선언. [게시물 HTML 보관본](../Audio/Source~/determined_pursuit_source.html). 상업 사용 가능, 출처 표시 필수 아님 | BGM_Boss_Loop_01.wav — 108초 stereo 루프 1종 |

외부 오디오를 사용하는 납품물은 24종이다. 나머지 `SFX_PerfectDodge_01.wav`는 프로젝트용 수학적 오실레이터로 합성했다. 여러 효과음에 추가된 저음·경고 레이어도 같은 방식이다. 외부 음성·음악 생성 모델은 사용하지 않았다.

파일별 원본 샘플명, 변환·레이어링 방식, 이용 조건은 [Audio/PRODUCTION.md의 파일별 출처](../Audio/PRODUCTION.md#파일별-출처)와 [audio_manifest.json](../Audio/audio_manifest.json)을 기준으로 한다. 원본 ZIP·WAV·라이선스·게시물은 `Audio/Source~/`에 보존했다. 원본 해시는 [오디오 제작 기록](../Audio/PRODUCTION.md#원본-파일-sha-256)에 있다.

AI가 작성한 DSP 코드로 만든 레이어와 생성 모델의 음원 산출물은 제작 방식이 다르므로 이 기록에서 구분한다. 외부 원본의 AI 사용 여부는 제작자 문서에 명시되어 있지 않다.

## 3. 한글 폰트

| 항목 | 기록 |
|---|---|
| 납품 파일 | [UI/Fonts/DoHyeon-Regular.ttf](../UI/Fonts/DoHyeon-Regular.ttf) |
| 저작권 | Copyright 2018 The Do Hyeon Project Authors |
| 공식 배포 | [Google Fonts / Do Hyeon](https://github.com/google/fonts/blob/main/ofl/dohyeon/DoHyeon-Regular.ttf) |
| 라이선스 | SIL Open Font License 1.1 — [공식 원문](https://github.com/google/fonts/blob/main/ofl/dohyeon/OFL.txt), [프로젝트 보관본](../UI/Fonts/OFL-DoHyeon.txt) |
| 상업 이용 | 게임에 포함·배포 가능. 저작권 고지와 OFL 원문을 함께 보존한다. 폰트 자체만 별도로 판매하지 않는다. |
| 변경 여부 | 원본 TTF 수정 없음. AI 생성 폰트 아님. |
| SHA-256 | `35644BE7F28E0A68A447B1F7AF351DCDE5674B870F24F7B5F43E26D00B4AB653` |

## 4. 인수인계

게임에 실제 포함한 외부 리소스의 라이선스 원문은 배포 자료에도 보존한다. UI·오디오·VFX 연결과 3D 모델 제작은 별도 작업이며, 이 라이선스 기록으로 구현 완료를 의미하지 않는다.

