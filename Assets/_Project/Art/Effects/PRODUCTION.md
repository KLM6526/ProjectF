# VFX 제작 기록

2026-09-30 갱신 · built-in `image_gen__imagegen`, `transparent_background: true`. 최초 7종 생성 후 플립북 2종을 같은 도구로 수정했다. Unity 연결과 실제 전투 재생 검증은 별도 작업이다.

## 저장 결과와 검증 한계

- 7종 PNG 모두 이 문서와 같은 `Effects/` 폴더에 저장했다. 모두 32비트 RGBA이며 4픽셀 간격 샘플에서 알파 최솟값 0, 최댓값 255를 확인했다.
- 원본 생성 크기는 정사각 5종 1254×1254, SlashArc 1774×887, DashStreak 1983×793이다. 요청 크기에 맞추어 Windows System.Drawing의 SourceCopy + HighQualityBicubic으로 리샘플했다.
- **그레이스케일 확인 완료.** 내보내기에서 RGB를 휘도(0.2126R + 0.7152G + 0.0722B)로 중립화했다. 최종 전체 픽셀에서 R=G=B를 확인했다.
- **플립북은 초안이다.** 4×4 배치와 시작→확산→소멸 흐름은 눈으로 확인했다. 고정 256×256 셀의 프레임 사이에서 개별 파편 위치나 크기가 정확히 이어지는지는 재생 검증하지 않았다. HitSpark 후반은 날카로운 불꽃보다 둥근 파편처럼 보인다.
- **16번 셀 완전 투명 확인 완료.** imagegen으로 마지막 셀을 수정하고, 내보내기에서 알파 1/255의 수치 잔상을 0으로 양자화했다. 전체 이미지에 동일하게 적용했으며 2~255의 알파는 보존했다. 수정 프롬프트는 [REPAIR_PROMPTS.json](REPAIR_PROMPTS.json), 기존 납품본과 수정 원본은 `Sources~/`에 보존했다.
- **예고 원판은 초안이다.** 룬과 중심으로 약해지는 밝기는 있지만 외곽에 불규칙한 질감이 있고 완전한 수학적 정원 및 매끈한 방사형 알파를 보장하지 않는다.
- DashStreak 원본은 요청한 4:1보다 세로가 긴 약 2.5:1로 생성되어 최종 256×64 리샘플 시 세로가 압축됐다.
- 최종 크기: HitSpark/Telegraph/ImpactRing/Debris 1024×1024, SlashArc 512×256, DashStreak 256×64, PerfectDodge 512×512. 치수 확인 통과. Unity 임포트는 Default, Clamp, 알파 보존, 압축 없음. 플립북은 밉맵을 끈다.

## Unity 연결 메모

- 플립북: Texture Sheet Animation의 Grid 4×4, Whole Sheet, 왼쪽 위에서 가로 순서. HitSpark 0.25~0.35초, Debris 0.6~0.9초를 첫 조정값으로 사용한다. 파티클 수명 끝의 알파를 0으로 설정한다.
- 예고 원판: 현재는 시각 초안이다. 생성 도구 수정으로도 완전한 정원 외곽을 확보하지 못했다. 실제 공격 반경 표시는 기존 정확한 원형 도형을 유지하고, 이 PNG의 불규칙한 외곽을 판정 경계로 사용하지 않는다.
- VFX를 임포트하는 것만으로 파티클 시스템이나 게임 이벤트 연결이 만들어지지는 않는다.

## VFX_HitSpark_01.png

- 요청 크기: 1024×1024
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-cad7a2fd-2971-4936-bd6f-33c61410db60.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Game VFX sprite sheet, exactly 4 by 4 grid of 16 frames in a 1024x1024 PNG; each cell 256x256. White hit spark impact animated in reading order left to right top to bottom from frame 1 tiny flash, frames 2-4 sharp explosive starburst, frames 5-12 expanding short sparks, frames 13-15 fading specks, frame 16 fully transparent. Every frame centered in its cell with consistent world scale and no content crossing cell boundaries. Transparent gutters within each cell; no grid lines, numbers or labels.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

## VFX_SlashArc_01.png

- 요청 크기: 512×256
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-6c4c8c3d-b72e-44f7-94c6-7857910f2331.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Single game VFX slash arc sprite PNG exactly 512x256 pixels, wide 2:1 aspect. Clean white crescent shaped attack trail, sweeping thick center and sharply tapered tips, gentle translucent falloff inside the arc. Centered full sprite with clear alpha outside. No weapon or character, no text.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

## VFX_Telegraph_Circle_01.png

- 요청 크기: 1024×1024
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-b1988bd9-e9ae-46e8-9bc2-cf6174e57573.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Top-down game VFX texture, exactly 1024x1024 PNG. White on transparent background, perfect mathematically circular telegraph marker: thick solid outer ring, inner radial alpha gradient fading toward the center, small carved rune symbols along the inside of the ring. Centered orthographic perfect circle fills canvas edge to edge, outer ring touches all four canvas edges at their midpoints; no margin. Gray-white neutral RGB, radial fading in alpha, background beyond circle fully transparent. No perspective, no scene, no text or grid.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

## VFX_ImpactRing_01.png

- 요청 크기: 1024×1024
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-127a05ac-4e11-47c3-b52c-0fc375365c85.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Single top-down game VFX boss ground slam shockwave ring sprite, exactly 1024x1024 PNG. White clean circular impact ring centered, thick bright leading edge, subtly jagged stylized outer contour and tapered radial energy streaks, transparent inner center and fully transparent exterior. Perfect circle from above, no perspective, no ground or objects, no text.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

## VFX_DashStreak_01.png

- 요청 크기: 256×64
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-92e86cdc-bd4b-4394-a4db-bf854e75d125.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Single game VFX dash afterimage streak PNG exactly 256x64 pixels, very wide 4:1 aspect. Horizontal white tapered motion streak, compact bright leading tip at right, long smoothly fading leftward translucent tail with two thin parallel speed strands. Centered with clear alpha outside. No character, no objects, no text.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

## VFX_PerfectDodge_01.png

- 요청 크기: 512×512
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-293e030c-2e7e-443d-8889-b279be4008e4.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Single game VFX perfect dodge flash sprite, exactly 512x512 PNG. Centered radiant white starburst with crisp long tapered rays, bright compact center, shorter diagonal rays, subtle translucent radial glow. Dynamic readable cel shaded action-game flash. All rays contained in canvas, transparent exterior. No objects, no text.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

## VFX_Debris_01.png

- 요청 크기: 1024×1024
- 생성 원본: `C:\Users\kangt\.codex\generated_images\01a0ed2e-d83b-76f0-8fb7-a270b1261a88\exec-9bc08a74-bca8-4fe1-9d73-437fa4ed8906.png`
- 프롬프트:

```text
Stylized 3D game art, cel-shaded toon rendering, bold clean silhouette, saturated colors, chunky exaggerated proportions, hand-painted textures, simple readable shapes for a real-time action game. For this tintable VFX texture override saturated colors: exclusively neutral white and grayscale, equal red green blue channels, with real alpha transparency.
Use case: stylized-concept. Asset type: production Unity VFX texture.
Game VFX sprite sheet, exactly 4 by 4 grid of 16 frames in a 1024x1024 PNG, each cell 256x256. Neutral grayscale stylized stone fragments and pale dust burst for a guardian limb break, animated in reading order left to right top to bottom. Frame 1 compact fracture puff, frames 2-5 burst angular fragments and dust outward, frames 6-11 debris disperses and falls while dust expands, frames 12-15 fade away, frame 16 fully transparent. Each frame centered in its cell, consistent world scale, no clipping or content crossing cell boundaries. Real alpha, no grid lines, no labels, no numbers.
Return only this usable PNG sprite asset. Background must be actual transparency, not a checkerboard drawn into the image. No colors, watermark, labels, border, scene, or mockup.
```

