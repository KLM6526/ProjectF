"""Read-only asset checks. Run with Python + Pillow; writes VALIDATION.json."""
import hashlib
import json
import re
import wave
from pathlib import Path
from PIL import Image, ImageChops, ImageStat

ART = Path(__file__).resolve().parents[1]
expected = {r['path']: (r['width'], r['height']) for r in json.loads(
    (ART / 'Shared/CONCEPT_MAP_PROMPTS.json').read_text(encoding='utf-8-sig'))}
for name, size in {
    'HitSpark': (1024, 1024), 'SlashArc': (512, 256),
    'Telegraph_Circle': (1024, 1024), 'ImpactRing': (1024, 1024),
    'DashStreak': (256, 64), 'PerfectDodge': (512, 512), 'Debris': (1024, 1024),
}.items():
    expected[f'Effects/VFX_{name}_01.png'] = size
for name, size in {
    'BarFrame_Player': (512, 64), 'BarFrame_Boss': (1024, 64),
    'Icon_Part_Arm': (128, 128), 'Icon_Part_Arm_Broken': (128, 128),
    'Icon_Part_Core': (128, 128), 'Icon_Part_Core_Broken': (128, 128),
    'LockOn_01': (128, 128),
}.items():
    expected[f'UI/UI_{name}.png'] = size


def check():
    assets = []
    for relative, size in expected.items():
        path = ART / relative
        with Image.open(path) as image:
            assert image.size == size, (relative, image.size, size)
            assert image.mode == 'RGBA', (relative, image.mode)
            r, g, b, alpha = image.split()
            info = {'path': relative, 'size': size, 'alpha': alpha.getextrema()}
            if relative.startswith(('Effects/', 'UI/', 'Maps/Arena/DEC_')):
                assert info['alpha'][0] == 0 and info['alpha'][1] > 0, (relative, info['alpha'])
            if relative.startswith(('Effects/', 'UI/')):
                assert ImageChops.difference(r, g).getbbox() is None, relative
                assert ImageChops.difference(g, b).getbbox() is None, relative
            if path.stem in ('VFX_HitSpark_01', 'VFX_Debris_01'):
                assert alpha.crop((768, 768, 1024, 1024)).getbbox() is None, relative
                info['last_frame_transparent'] = True
            if path.name.startswith('DEC_'):
                for edge in ((0, 0, 1024, 1), (0, 1023, 1024, 1024),
                             (0, 0, 1, 1024), (1023, 0, 1024, 1024)):
                    assert alpha.crop(edge).getbbox() is None, (relative, edge)
            meta = Path(str(path) + '.meta').read_text()
            assert 'nPOTScale: 0' in meta, relative
            if path.name.startswith('TEX_'):
                assert 'wrapU: 2' in meta and 'wrapV: 2' in meta, relative
                rgb = image.convert('RGB')
                delta = ImageChops.difference(rgb.crop((0, 0, 1024, 1)),
                                             rgb.crop((0, 1023, 1024, 1024)))
                info['raw_repeat_edge_delta'] = ImageStat.Stat(delta).mean
            if relative.startswith(('UI/', 'Effects/')):
                assert 'enableMipMap: 0' in meta, relative
                assert 'textureCompression: 0' in meta, relative
            if relative.startswith('UI/'):
                assert 'textureType: 8' in meta, relative
            if path.stem == 'UI_BarFrame_Player':
                assert 'spriteBorder: {x: 80, y: 20, z: 80, w: 20}' in meta
        info['sha256'] = hashlib.sha256(path.read_bytes()).hexdigest()
        assets.append(info)
    wavs = sorted((ART / 'Audio').glob('*.wav'))
    assert len(wavs) == 25, len(wavs)
    for path in wavs:
        with wave.open(str(path), 'rb') as audio:
            bgm = path.name.startswith('BGM_')
            assert audio.getframerate() == 48000, path.name
            assert audio.getsampwidth() == 2, path.name
            assert audio.getnchannels() == (2 if bgm else 1), path.name
            duration = audio.getnframes() / 48000
            assert 60 <= duration <= 120 if bgm else 0 < duration < 5, path.name
            assets.append({'path': str(path.relative_to(ART)).replace('\\', '/'),
                           'seconds': duration, 'channels': audio.getnchannels(),
                           'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
    font = ART / 'UI/Fonts/DoHyeon-Regular.ttf'
    assert font.read_bytes()[:4] == b'\x00\x01\x00\x00'
    assert (font.parent / 'OFL-DoHyeon.txt').stat().st_size > 1000
    seen = {}
    for meta in ART.parents[1].rglob('*.meta'):
        if any(p.endswith('~') for p in meta.parts):
            continue
        match = re.search(r'^guid: ([0-9a-f]{32})$', meta.read_text(errors='replace'), re.M)
        assert match, meta
        guid = match.group(1)
        assert guid not in seen, (meta, seen.get(guid))
        seen[guid] = str(meta)
    for path in ART.rglob('*'):
        if path.suffix == '.meta' or any(p.startswith('.') or p.endswith('~') for p in path.relative_to(ART).parts):
            continue
        assert Path(str(path) + '.meta').exists(), f'Missing meta: {path}'
    return {'status': 'PASS technical checks; visual limitations remain',
            'png_count': len(expected), 'wav_count': len(wavs), 'ttf_count': 1,
            'limitations': ['Telegraph outer silhouette remains an art draft.',
                            'Stone textures require Mirror wrap; ordinary Repeat seams remain.',
                            'Unity gameplay, particle timing and in-game audio are not verified.'],
            'assets': assets}


if __name__ == '__main__':
    report = check()
    (ART / 'Shared/VALIDATION.json').write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding='utf-8')
    print(report['status'])
    print('PNG 24 + WAV 25 + TTF 1; grayscale/alpha/last frame/import metadata/GUID checks passed')
