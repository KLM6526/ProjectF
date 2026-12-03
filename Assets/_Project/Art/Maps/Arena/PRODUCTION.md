# 아레나 이미지 제작 기록

2026-09-30. built-in imagegen으로 분위기 컨셉 1장, 석재 텍스처 3장, 투명 데칼 2장을 생성했다. 최종 프롬프트·생성 원본 경로는 [CONCEPT_MAP_PROMPTS.json](../../Shared/CONCEPT_MAP_PROMPTS.json), 프로젝트에 보관한 생성 원본은 `../../Shared/Sources~/`에 있다.

| 파일 | 크기 | 적용 |
|---|---|---|
| CON_Arena_01.png | 1920×1080 | 분위기·배치 참고. 실제 3D 씬 아님 |
| TEX_ArenaFloor_01.png | 1024×1024 | 금 간 석판 바닥 |
| TEX_ArenaPillar_01.png | 1024×1024 | 룬이 있는 기둥 석재 |
| TEX_ArenaWall_01.png | 1024×1024 | 외벽 석재 |
| DEC_Moss_01.png | 1024×1024 | RGBA 이끼 데칼 |
| DEC_Crack_01.png | 1024×1024 | RGBA 균열 데칼 |

## 내보내기와 검증

- 생성 도구가 요청 크기와 다른 이미지를 반환하여 System.Drawing으로 비율을 유지해 규격 크기로 리샘플했다. 컨셉은 확대본이며 원래 생성 해상도 이상의 세부 묘사가 추가된 것은 아니다.
- 데칼 2종은 실제 알파가 있고 네 바깥 경계가 투명하다. 리샘플 후 알파 1/255의 수치 잔상은 전체 이미지에서 0으로 양자화했고, 색상과 2~255의 알파는 보존했다.
- 석재 3종은 일반 Repeat에서 반대쪽 경계가 정확히 맞지 않는다. **이번 초안은 Unity의 Mirror 반복 설정으로 연결 경계를 맞춘다.** Mirror는 각 반복 경계에서 이미지를 반사한다. [Unity 공식 설명](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/texturewrapmode/mirror)
- Mirror에서는 룬과 석재 무늬도 번갈아 반전된다. 이는 요청된 일반 Repeat용 무봉제 PNG와 다른 조건이다. 비반전 반복이 필요한 최종 텍스처는 별도 경계 보정이 필요하다.
- 손그림식 모서리 명암이 포함되어 있어 엄밀한 무조명 albedo 측정 데이터가 아니다. 현재 툰 스타일 검증용 초안이다.
- `.meta`: 석재는 Default/sRGB/Mipmap/Mirror, 데칼은 Default/sRGB/Alpha/Clamp. 실제 머티리얼·데칼 프로젝터·씬 연결은 별도 작업이다.
