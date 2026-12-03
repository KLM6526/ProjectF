# Project F

수인 영웅 한 명과 아군 AI 네 명이 세 거점을 두고 적 AI 다섯 명과 싸우는 Windows용 3인칭 액션 게임입니다. 거점과 교전으로 팀 파워 100을 모으면 상대 가디언을 공격할 수 있습니다. 먼저 상처 세 번을 낸 팀이 승리합니다. 폭풍 주조소에서는 아군 두 명을 집결시켜 중립 보스 **뇌전의 아라크**를 함께 공략할 수 있습니다.

[전체 게임 기획서](Docs/ProjectF_전체_게임_기획서.md) · [PDF](Docs/ProjectF_전체_게임_기획서.pdf) · [Word](Docs/ProjectF_전체_게임_기획서.docx) · [플레이 안내](Docs/Windows/플레이%20안내.txt) · [2D 픽셀 전환 기획](Docs/픽셀_캐릭터_전투_기획안.md)

![폭풍 주조소에서 두 코일을 파괴한 뒤 아라크의 핵이 노출된 실제 플레이 화면](Docs/Images/tempest-warden.png)

## 제출 버전

| 항목 | 내용 |
| --- | --- |
| 개발 소스 | 0.1.2 · Unity 6000.4.0f1 · Windows x64 |
| 콘텐츠 | 수인 영웅 16종, A/B 스킬 경로, 폭풍 주조소와 삼문 유적 |
| 검증 | 전달용 Windows ZIP의 내부 베타를 완료한 버전은 0.1.1입니다. 0.1.2는 경기 흐름 검사 17건을 통과했고 최종 베타 검증은 미완료입니다. |
| 미술 | 현재 플레이 버전은 3D 영웅을 사용합니다. 2D 픽셀 캐릭터는 다음 제작 방향입니다. |

## Unity에서 플레이

1. Git LFS를 설치한 뒤 아래 명령으로 프로젝트와 원본 리소스를 내려받습니다.

   ```shell
   git lfs install
   git clone https://github.com/KLM6526/ProjectF.git
   cd ProjectF
   git lfs pull
   ```

2. Unity Hub에서 **6000.4.0f1**과 Windows Build Support를 설치하고 복제한 폴더를 엽니다. 처음 열 때 Package Manager가 FishNet과 Unity 패키지를 복원합니다.
3. 원본과 동일한 총기 효과음을 사용하려면 Unity Package Manager의 **My Assets**에서 SoundLab_1의 **Free Weapon Sound Effects 1.1.0**을 가져옵니다. 프로젝트가 참조하는 경로는 `Assets/FreeWeaponSFX_v1.1/`입니다. 이 외부 팩의 원본 파일은 별도 취득 항목입니다. [제작자 에셋 페이지](https://assetstore.unity.com/packages/audio/sound-fx/weapons/free-weapon-sound-effects-388474) · [크레디트](Docs/Windows/Credits.txt)
4. `Assets/_Project/Scenes/TempestFoundry.unity`를 열고 **Play**를 누릅니다. 타이틀에서 전장을 고른 뒤 영웅과 A/B 경로를 선택하고 **전장 진입**을 누릅니다.

이동은 WASD, 기본 공격은 좌클릭, 대시는 Space입니다. Q·E·C는 일반 기술, F는 궁극기, T는 집결입니다. 부엉이와 매의 탄창형 경로는 R로 장전합니다.

## Windows 실행본 만들기

프로젝트에 저장된 출하 씬 두 곳을 그대로 빌드하려면 Unity 편집기를 닫고 프로젝트 루트에서 아래 PowerShell 명령을 실행합니다. Unity 설치 위치가 다르면 실행 파일 경로를 맞춥니다.

```powershell
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe'
& $editor -batchmode -quit -projectPath "$PWD" -buildTarget Win64 -executeMethod GuardianArenaBuild.BuildPrepared -logFile "$PWD\windows-build.log"
```

빌드 결과는 `Builds/TempestFoundry/ProjectF.exe`입니다. Unity Test Runner에서 EditMode와 PlayMode 검사를 실행할 수 있습니다. [Windows 패키징 스크립트](Docs/Windows/Package-Windows.ps1) · [내부 베타 검사](Docs/Windows/Test-WindowsBeta.ps1)
