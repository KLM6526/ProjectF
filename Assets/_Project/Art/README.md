# 리소스 제작 폴더

Phase 1 초안 **PNG 24장 + WAV 25개 + TTF 1개**를 제작했다. 3D 모델·리깅·애니메이션 클립은 제외했다.

- [전체 파일 목록](Shared/ASSET_CATALOG.md) · [출처와 라이선스](Shared/LICENSES.md)
- [이미지·오디오 미리보기](Shared/preview.html): 브라우저에서 열기
- [통합 검증 스크립트](Shared/validate_assets.py)

UI·VFX의 지정 해상도/그레이스케일/알파와 오디오 규격을 검증했다. 예고 원판의 정밀한 외곽과 일반 Repeat용 맵 경계는 보완 대상이다. 맵은 현재 Mirror 임포트 설정을 사용한다. 게임 이벤트·씬 연결과 전투 중 검증은 별도다.

| 폴더 | 용도 |
| --- | --- |
| Maps | 맵과 환경의 모델, 텍스처 등 시각 리소스 |
| Characters | 플레이어, 적, NPC 모델, 스프라이트, 애니메이션 |
| Effects | 파티클, 이펙트 텍스처 등 시각 효과 |
| Weapons | 무기 모델, 스프라이트, 텍스처, 애니메이션 |
| Skills | 스킬 전용 아이콘, 애니메이션 및 시각 리소스 |
| Props | 배치 소품과 오브젝트 리소스 |
| UI | 공통 UI 아이콘, 이미지, 폰트 |
| Audio | 배경음악, 효과음, 음성 |
| Shared | 여러 리소스 분야에서 공유하는 원본 및 자산 |

기존 `Assets/_Project/Materials`, `Prefabs`, `Scenes`는 현재 위치에서 재사용한다. 실제 제작 사양은 요청마다 정한다.
