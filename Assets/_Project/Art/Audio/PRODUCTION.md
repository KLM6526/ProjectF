# Phase 1 오디오 제작 결과

제작일: 2026-09-29. 납품 WAV **25개: SFX 24개 + BGM 1개**. 전부 48 kHz / PCM 16-bit. 효과음 mono, BGM stereo 108초.

## 실제 출처와 상업 이용

- **K — Kenney, Impact Sounds 1.0**: https://kenney.nl/assets/impact-sounds . CC0 1.0. 원본 ZIP의 `License.txt`에 개인·교육·상업 이용 및 크레딧 선택 사항 명시. 원문: `Source~/kenney_impact-sounds_LICENSE.txt`.
- **R — Kenney, RPG Audio**: https://kenney.nl/assets/rpg-audio . CC0 1.0. 원본 ZIP의 `License.txt`에 개인·상업 이용 및 크레딧 선택 사항 명시. 원문: `Source~/kenney_rpg-audio_LICENSE.txt`.
- **M — Emma_MA, Determined Pursuit (epic orchestra loop)**: https://opengameart.org/content/determined-pursuit-epic-orchestra-loop . 제작자 게시물의 CC0 및 2017년 1월 public domain 선언 확인. 출처 HTML 보관: `Source~/determined_pursuit_source.html`. 108초 완곡 루프를 유지했다.
- **D — ProjectF 제작 DSP**: 이 작업에서 작성한 수학적 오실레이터로 만든 효과음/저음 레이어. 외부 샘플, 음성 모델, 외부 음원 생성 서비스 미사용. 프로젝트용 원본 제작물. 상업 이용을 제한하는 제3자 음원 라이선스 없음.
- CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/ . Kenney와 Emma_MA 원본은 CC0 조건으로 상업 사용 가능. 출처 표기를 유지하는 것을 권장하며 필수 크레딧은 아니다.

원본은 다운로드한 ZIP/WAV를 `Source~/`에 그대로 보존했다. WAV 변환·피치·트리밍·레이어링은 `build_audio.py`로 재현된다. 기존 Unity Editor의 Vorbis DLL을 디코딩에만 사용했다. DLL을 복사하거나 게임에 포함하지 않았다.

## 파일별 출처

| 납품 파일 | 길이(초) | 사용한 원본 | 편집 | 라이선스 / 상업 이용 |
|---|---:|---|---|---|
| `BGM_Boss_Loop_01.wav` | 108.000 | Emma_MA/determined_pursuit_loop.wav | Original 108-second stereo loop, Fourier 44.1-to-48 kHz resample; 2 ms seam correction; peak -4.44 dBFS | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Boss_Slam_01.wav` | 1.150 | Impact Sounds/Audio/impactMetal_heavy_001.ogg<br>Impact Sounds/Audio/impactMining_002.ogg | Low stone/metal impact with sub drop and settling debris | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Boss_Slam_02.wav` | 1.150 | Impact Sounds/Audio/impactMetal_heavy_002.ogg<br>Impact Sounds/Audio/impactMining_003.ogg | Low stone/metal impact with sub drop and settling debris | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Boss_Stomp_01.wav` | 0.780 | Impact Sounds/Audio/impactMining_002.ogg<br>Impact Sounds/Audio/impactMetal_heavy_001.ogg | Shorter, higher stone impact than Slam | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Boss_Stomp_02.wav` | 0.780 | Impact Sounds/Audio/impactMining_003.ogg<br>Impact Sounds/Audio/impactMetal_heavy_002.ogg | Shorter, higher stone impact than Slam | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Boss_Telegraph_01.wav` | 0.720 | Impact Sounds/Audio/impactBell_heavy_001.ogg | Bell plus synthesized rising warning; replay once at telegraph start | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Dash_01.wav` | 0.260 | RPG Audio/Audio/cloth3.ogg<br>RPG Audio/Audio/knifeSlice.ogg | Fast layered air/cloth swish; 0.2-second dash cue | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Dash_02.wav` | 0.260 | RPG Audio/Audio/cloth4.ogg<br>RPG Audio/Audio/knifeSlice2.ogg | Fast layered air/cloth swish; 0.2-second dash cue | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Hit_Heavy_01.wav` | 0.520 | Impact Sounds/Audio/impactPunch_heavy_000.ogg<br>Impact Sounds/Audio/impactMining_000.ogg | Heavy punch and stone layers plus synthesized low impact | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Hit_Heavy_02.wav` | 0.520 | Impact Sounds/Audio/impactPunch_heavy_001.ogg<br>Impact Sounds/Audio/impactMining_001.ogg | Heavy punch and stone layers plus synthesized low impact | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Hit_Heavy_03.wav` | 0.520 | Impact Sounds/Audio/impactPunch_heavy_002.ogg<br>Impact Sounds/Audio/impactMining_002.ogg | Heavy punch and stone layers plus synthesized low impact | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Hit_Light_01.wav` | 0.320 | Impact Sounds/Audio/impactPunch_medium_000.ogg<br>Impact Sounds/Audio/impactMining_000.ogg | Punch plus short stone attack; zero playback pre-roll | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Hit_Light_02.wav` | 0.320 | Impact Sounds/Audio/impactPunch_medium_001.ogg<br>Impact Sounds/Audio/impactMining_001.ogg | Punch plus short stone attack; zero playback pre-roll | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Hit_Light_03.wav` | 0.320 | Impact Sounds/Audio/impactPunch_medium_002.ogg<br>Impact Sounds/Audio/impactMining_002.ogg | Punch plus short stone attack; zero playback pre-roll | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_PartBreak_01.wav` | 1.120 | Impact Sounds/Audio/impactMining_000.ogg<br>Impact Sounds/Audio/impactMining_001.ogg<br>Impact Sounds/Audio/impactMining_002.ogg<br>Impact Sounds/Audio/impactMining_003.ogg<br>Impact Sounds/Audio/impactMining_004.ogg | Staggered stone fragments plus synthesized low crack | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_PartBreak_02.wav` | 1.120 | Impact Sounds/Audio/impactMining_000.ogg<br>Impact Sounds/Audio/impactMining_001.ogg<br>Impact Sounds/Audio/impactMining_002.ogg<br>Impact Sounds/Audio/impactMining_003.ogg<br>Impact Sounds/Audio/impactMining_004.ogg | Staggered stone fragments plus synthesized low crack | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_PerfectDodge_01.wav` | 0.480 | D: ProjectF 원본 오실레이터 | Synthesized rising bright chime; distinct success cue | ProjectF 원본 DSP / 가능 |
| `SFX_Player_Hurt_01.wav` | 0.380 | Impact Sounds/Audio/impactSoft_heavy_000.ogg | Non-vocal hit confirmation: soft body impact plus falling tone; no character voice | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Player_Hurt_02.wav` | 0.380 | Impact Sounds/Audio/impactSoft_heavy_001.ogg | Non-vocal hit confirmation: soft body impact plus falling tone; no character voice | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Swing_Heavy_01.wav` | 0.400 | RPG Audio/Audio/knifeSlice.ogg<br>RPG Audio/Audio/cloth1.ogg | Lower pitch and cloth layer; finisher swing | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Swing_Heavy_02.wav` | 0.400 | RPG Audio/Audio/knifeSlice2.ogg<br>RPG Audio/Audio/cloth2.ogg | Lower pitch and cloth layer; finisher swing | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Swing_Heavy_03.wav` | 0.400 | RPG Audio/Audio/knifeSlice.ogg<br>RPG Audio/Audio/cloth3.ogg | Lower pitch and cloth layer; finisher swing | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Swing_Light_01.wav` | 0.240 | RPG Audio/Audio/knifeSlice.ogg | Trim, speed variation; quick gauntlet swish | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Swing_Light_02.wav` | 0.240 | RPG Audio/Audio/knifeSlice2.ogg | Trim, speed variation; quick gauntlet swish | CC0 1.0 원본 + 프로젝트 편집 / 가능 |
| `SFX_Swing_Light_03.wav` | 0.240 | RPG Audio/Audio/knifeSlice.ogg | Trim, speed variation; quick gauntlet swish | CC0 1.0 원본 + 프로젝트 편집 / 가능 |

## 전달 및 검증

- `audio_manifest.json`: 파일별 원본 경로, 편집 방식, 길이, 라이선스. `audio_validation.json`: 출력 SHA-256, 채널, 길이, peak/RMS 측정값.
- 확인 완료: 요청 수량, WAV PCM16, 48 kHz, mono SFX/stereo BGM, 무음 파일 없음, 최대 피크 < -0.9 dBFS, SFX 양끝 0, BGM 108초 및 끝/시작 샘플 동일. BGM은 원래 마디 길이를 유지하며 리샘플링 후 끝 2 ms만 보정했다.
- BGM 재생 범위는 0초~108초 전체, Unity AudioSource `Loop` 활성화. 별도 intro/outro 없음. 보스 텔레그래프는 예고 시작 시 1회 재생하고 타이밍은 코드에서 제어한다.
- 권장 시작 볼륨: SFX 0.8, BGM 0.2. 실제 믹스는 전투 플레이로 확정한다.
- **Player_Hurt 2개는 보컬 없는 신체 충격 신호**다. 늑대 음성/배우의 피격 연기 녹음이 아니다.
- 합성 chime/저음 레이어는 AI가 작성한 DSP 코드로 생성했다. 외부 음성·음악 생성 모델 산출물이 아니다. 외부 원본의 AI 사용 여부는 제작자가 명시하지 않았다. Steam 표시를 위한 제작 방식 기록으로 이 문서를 유지한다.
- 수치 및 포맷 검증 완료. 게임 안에서 듣는 청감/볼륨/타이밍 검증과 코드 연결은 아직 수행하지 않았다.

검증만 재실행:

```powershell
& 'C:/Users/kangt/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' 'Assets/_Project/Art/Audio/build_audio.py' --check
```

재제작: 위 명령에서 `--check`를 제외한다. NumPy와 현재 설치된 Windows Unity Editor의 Vorbis DLL 필요.

## 가디언 팀전 추가 제작

`GuardianArena/`에는 새로 작곡한 24초 8마디 스트레오 루프와 모노 효과음 13개가 있다. 소리의 원천은 사인파, 감쇠시킨 배음과 고정 시드의 대역 제한 노이즈다. `Source~/build_guardian_score.py`로 원본 WAV를 다시 만들 수 있으며, `--check`로 현재 파일의 채널, 길이, 양 끝 샘플, 피크와 RMS를 검사한다.

| 리소스 | 재생 시점 |
|---|---|
| BGM_Three_Gates | 전장 및 영웅 선택, 경기 종료. 경기 시작 시 기존 전투 음악으로 전환 |
| SFX_Arena_Capture / Lost | 아군 거점 확보 / 아군 거점 상실 |
| SFX_Arena_Assault / Defend | 아군 가디언 공격 기회 / 적군 공격 기회 |
| SFX_Arena_Victory / Defeat | 경기 결과가 확정된 순간 |
| SFX_Arena_Break | 중립 보스의 코일 파괴 후 약점 노출 |
| SFX_Arena_WindLift | 폭풍 주조소의 기류 이동 시작 |
| SFX_Arena_Regroup / RaidCall | 아군 집결 / 보스 공략 명령을 접수한 순간 |
| SFX_Arena_WardenRise / WardenQuake / WardenFall | 아라크의 등장, 지면 충격, 붕괴. 보스에서 48m 안쪽의 플레이어에게 공간 음향으로 재생 |

`GuardianPresentationSetup`이 두 전장의 `GuardianSoundscape`에 클립을 직접 연결한다. 플레이어 근처의 액션음은 가까이 들리고, 다른 영웅의 전투음은 위치와 거리에 따라 달라진다. 설정에서 음악과 효과음 크기를 각각 조절한다.

## Phase 1 원본 해시

| 파일 | SHA-256 |
|---|---|
| `determined_pursuit_loop.wav` | `e4f3be098b50213b56a60aefe60fffae79cd9f7c9008088f93c187ef1bbc856b` |
| `determined_pursuit_source.html` | `cf0a42c52e470149abe8baee4c0a9a91b7df731948c87cde58b8c49b8663df39` |
| `kenney_impact-sounds.zip` | `029d734af1582474edf3a694d1b0cebc97c1c152f2f39fa34d4c2bafc5de77f8` |
| `kenney_impact-sounds_LICENSE.txt` | `b49aa9c56b04528b95913de13e506a0f7c5e807b9925db9bfef86af1f91120db` |
| `kenney_rpg-audio.zip` | `6dbeaf8544da958d8f2adcb4a4a4b76c1ade34a05f8ab9edccd327da7375f38b` |
| `kenney_rpg-audio_LICENSE.txt` | `5735dfd72cb64cbbceda4ebc00c380c41ca680edb82ff153aa7c9ab97614c539` |
