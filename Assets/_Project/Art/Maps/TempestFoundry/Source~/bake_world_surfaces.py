"""Bake the two battlefields' mineral wash and Arach's six URP metal finishes.

Run directly with Python, numpy, scipy and Pillow. The storm-eye art and the
original painted enamel stay separate from these lighting inputs.
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates


PROJECT = Path(__file__).resolve().parents[4]
FOUNDRY = PROJECT / "Art/Maps/TempestFoundry"
WARDEN = PROJECT / "Materials/TempestWarden"
ENAMEL = PROJECT / "Art/Characters/TempestWarden/Arach_Enamel.png"


def byte(values):
    return np.uint8(np.clip(np.rint(values * 255.0), 0, 255))


def noise(rng, x, y, intervals):
    knots = rng.uniform(-1, 1, (intervals + 5, intervals + 5))
    return map_coordinates(knots, [2 + y * intervals, 2 + x * intervals], order=3, mode="nearest")


def weather_plate():
    """Broad silt shelves, deposits and traffic-burnished strokes seen from above."""
    rng = np.random.default_rng(351870)
    y, x = np.mgrid[0:768, 0:768] / 767
    coarse = noise(rng, x, y, 8)
    middle = noise(rng, x, y, 27)
    fine = noise(rng, x, y, 92)
    xw = x + .025 * coarse + .010 * middle
    yw = y + .029 * noise(rng, x, y, 6) + .008 * fine

    def ribbon(path, width):
        dist = np.full_like(x, 2.0)
        for (ax, ay), (bx, by) in zip(path[:-1], path[1:]):
            dx, dy = bx - ax, by - ay
            along = np.clip(((xw-ax)*dx + (yw-ay)*dy) / (dx*dx + dy*dy), 0, 1)
            dist = np.minimum(dist, np.hypot(xw-ax-along*dx, yw-ay-along*dy))
        return np.exp(-np.square(dist/width))

    # Natural drain lines, independent from the repeating UVs of the paving.
    channel = np.maximum(
        ribbon([(-.1,.25),(.14,.31),(.26,.38),(.43,.41),(.56,.52),(.79,.59),(1.1,.81)], .052),
        ribbon([(.07,.98),(.24,.77),(.34,.73),(.49,.59),(.56,.52)], .037))
    shelf = np.maximum(
        ribbon([(.02,.11),(.17,.18),(.31,.23),(.43,.21),(.64,.35),(.75,.38)], .071),
        ribbon([(.31,1.04),(.51,.87),(.61,.83),(.74,.76),(1.03,.70)], .075))
    damp = np.clip(.15 + .66*channel + .17*coarse + .08*middle + .035*fine,0,1)
    ochre = np.clip(.16 + .64*shelf - .26*channel - .16*coarse + .10*middle,0,1)
    # Parallel short dry-brush strokes break up the banks, including at mip distance.
    current = 255*yw - 73*xw + 1.9*middle
    bristle = (.5+.5*np.cos(current))**8
    chalk = np.clip((.14+.55*shelf+.29*channel)*bristle + .07*middle,0,1)
    # A linear 50% neutral multiplier works both in URP Lit's detail pass and
    # in the Foundry's painted shader. Save the wash with north up in Unity UV.
    mult = (1 + damp[...,None]*[-.41,-.25,-.15]
              + ochre[...,None]*[.37,.14,-.13]
              + chalk[...,None]*[.27,.24,.13])
    Image.fromarray(byte(mult[::-1]*.5)).save(FOUNDRY/"Mineral wash.png")


def warden_finishes():
    atlas = np.asarray(Image.open(ENAMEL).convert("RGB"), float) / 255
    normal = np.empty_like(atlas, dtype=np.uint8)
    response = np.empty((*atlas.shape[:2],4),dtype=np.uint8)
    # Metallic / smoothness for undamaged glaze, chased copper, exposed iron and lacquer.
    metals = [.18,.09,.28,.51,.68,.15]
    polish = [.49,.40,.48,.28,.48,.43]
    for kind in range(6):
        row, col = 1-kind//3, kind%3
        si = np.s_[row*512:(row+1)*512,col*512:(col+1)*512]
        ink = atlas[si]
        lum = ink @ np.array([.27,.57,.16])
        y,x = np.mgrid[0:512,0:512] / 511
        rng = np.random.default_rng(18094+kind)
        def blur(a, sigma):
            return gaussian_filter(a,sigma,mode=("nearest","wrap"))
        trail = blur(lum,1.1)-blur(lum,9)
        motif = np.clip((trail-.032)*5.8,0,1)
        bed = np.clip((-trail-.017)*5.8,0,1)
        chase = noise(rng,x,y,28)
        # Rolled shell and brass rims have sweeps along the UV perimeter.
        # Steel instead has hammer dimples, lacquer and porcelain keep quieter reflections.
        band = np.cos(2*np.pi*(y*(41 if kind==4 else 21)+.62*np.cos(2*np.pi*x)+.22*chase))
        pit = np.clip((-chase-.38)/.62,0,1)
        radius = (np.sin(np.pi*x)**.65) * (np.sin(np.pi*y)**.5)
        relief = 8.4*motif - 3.0*bed - pit*(2.5 if kind in (3,4) else .7)
        relief += (.72 if kind in (3,4) else .24)*band + .55*chase
        relief = blur(relief,.9) * radius
        dy, dx = np.gradient(relief)
        vec = np.stack([-dx,dy,np.ones_like(dx)],axis=-1)
        vec /= np.linalg.norm(vec,axis=2,keepdims=True)
        normal[si] = byte(.5+.5*vec)
        metal = metals[kind] + (.24 if kind!=4 else .17)*motif - .10*pit
        sheen = polish[kind] + .21*motif - .20*bed - .11*pit + .040*chase + .025*band
        response[si] = byte(np.stack([metal,metal,metal,sheen],axis=-1))
    Image.fromarray(normal).save(WARDEN/"Rolled enamel relief.png")
    Image.fromarray(response).save(WARDEN/"Rolled enamel finish.png")


if __name__ == "__main__":
    weather_plate()
    warden_finishes()
