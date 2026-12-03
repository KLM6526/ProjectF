"""Author and render the guardian roster's ability pictograms in a 64-unit design grid."""
from pathlib import Path
from io import BytesIO
from hashlib import sha256
import re
import uuid
from PIL import Image, ImageDraw, ImageColor

UI = Path(__file__).resolve().parent.parent
OUT = UI / "ArenaSkills"
SLOTS = ("Attack", "Q", "E", "C", "Ult")
KITS = {
    "Wolf": ("#6ad4de", "claws pounce roar counter moonfang"),
    "Hawk": ("#f4bb68", "rifle pierce wing target barrage"),
    "Bear": ("#cf9d65", "paw roar shield grab mountain"),
    "Rhino": ("#9eafbb", "hammer charge quake plates siege"),
    "Turtle": ("#54cfaf", "fist wall bubble shell tide"),
    "Dragon": ("#f28059", "claws flame wing crown dragon"),
    "Fox": ("#ad88f5", "ember nova mirror heart tails"),
    "Tiger": ("#efac43", "blade pounce stripe spin tiger"),
    "Shark": ("#61b1df", "spear hook dive bite fin"),
    "Deer": ("#9dc977", "seed grove roots leap tree"),
    "Rabbit": ("#efa9ac", "flask aid herb smoke elixir"),
    "Owl": ("#89a4ea", "heal sleep feather eye moon"),
    "Panda": ("#89c69b", "palm wave roll bamboo balance"),
    "Bat": ("#ce78af", "sonar drain swarm echo eclipse"),
    "Lion": ("#e3c465", "spear roar flag aid march"),
    "Moth": ("#b5a0e4", "lunar echoMark mothStep scales orbit"),
}
SCALE = 4


def render(name, color, ult):
    accent = ImageColor.getrgb(color)
    dark = tuple(round(c * .15 + 8) for c in accent)
    mid = tuple(round(c * .41 + 9) for c in accent)
    light = tuple(round(c * .25 + 188) for c in accent)
    img = Image.new("RGBA", (64 * SCALE, 64 * SCALE))
    d = ImageDraw.Draw(img)
    def pts(v): return [(round(x * SCALE), round(y * SCALE)) for x, y in zip(v[::2], v[1::2])]
    def p(*v, col=light): d.polygon(pts(v), fill=col)
    def l(*v, col=light, w=2.5): d.line(pts(v), fill=col, width=round(w * SCALE), joint="curve")
    def circle(x, y, r, col=accent, fill=False, w=2):
        d.ellipse([(int((x-r)*SCALE), int((y-r)*SCALE)), (int((x+r)*SCALE), int((y+r)*SCALE))],
                  fill=col if fill else None, outline=None if fill else col, width=int(w*SCALE))
    def arc(x, y, r, start, end, col=accent, w=2.5):
        d.arc([(int((x-r)*SCALE), int((y-r)*SCALE)), (int((x+r)*SCALE), int((y+r)*SCALE))],
              start, end, fill=col, width=round(w*SCALE))
    def diamond(x, y, r=3, col=accent): p(x, y-r, x+r, y, x, y+r, x-r, y, col=col)
    def cross(x, y, r, col=light): l(x-r,y,x+r,y,col=col,w=4); l(x,y-r,x,y+r,col=col,w=4)
    def flash(x=32,y=32):
        p(x-1,y-15,x-12,y+2,x-3,y+1,x-7,y+15,x+13,y-5,x+3,y-3)
    def feather():
        p(14,47,18,33,30,20,51,12,46,26,35,37,26,39,28,34)
        l(13,50,24,39,42,22,col=accent,w=2.6)
    def horns():
        p(15,13,20,30,27,27,32,31,37,27,44,30,50,13,49,35,41,46,32,51,22,45,15,35)
        p(19,34,29,37,26,40,col=mid); p(45,34,35,37,38,40,col=mid)
        p(28,44,36,44,32,48,col=accent)
    def plume(x,y,s=1):
        shape = [(-8,8),(-9,1),(-5,-6),(-4,-1),(1,-13),(6,-4),(5,1),(9,-2),(8,7),(2,12),(-4,11)]
        p(*[a for dx,dy in shape for a in (x+dx*s,y+dy*s)], col=light)
        p(x-3*s,y+7*s,x+1*s,y-1*s,x+4*s,y+6*s,x+1*s,y+10*s,col=accent)
    def leaf(x,y,s=1):
        p(x-7*s,y+7*s,x-8*s,y,x-3*s,y-6*s,x+9*s,y-9*s,x+6*s,y+2*s,x,y+7*s)
        l(x-9*s,y+10*s,x+5*s,y-5*s,col=accent,w=1.7)
    def flask():
        p(25,13,40,13,40,17,37,18,37,27,47,39,46,46,41,50,23,50,17,46,17,40,28,27,28,18,25,17)
        p(28,34,33,36,38,32,43,40,42,45,23,45,21,41,col=accent)
    def arrows():
        for x in (14,23): l(x,43,x+9,34,col=accent,w=2)
    # Cut corners and the bright top edge remain visible behind the skill cooldown.
    p(3,10,10,3,56,3,62,9,62,54,54,62,10,62,3,55,col=mid)
    p(5,11,11,5,55,5,60,10,60,53,53,60,11,60,5,54,col=dark)
    l(11,6,34,6,col=accent,w=1)
    if ult: diamond(52,11,2.4,(255,212,121)); diamond(11,52,2.4,(255,212,121))
    if name in ("claws","pounce","stripe"):
        for x,y in ((14,0),(22,-3),(30,-4)):
            p(x,47+y,x+5,33+y,x+20,18+y,x+13,32+y,col=light if x != 14 else accent)
        if name == "pounce": arrows()
        if name == "stripe": arc(33,32,19,40,144,w=3)
    elif name in ("roar","sonar","echo"):
        if name == "roar":
            p(12,21,29,22,34,29,28,30,36,35,26,42,17,40,25,35,21,30,14,30)
            for r in (10,16,22): arc(29,32,r,-38,38,col=accent if r==16 else light)
        elif name == "sonar":
            diamond(23,32,8,light)
            for r in (12,19,26): arc(22,32,r,-38,38)
        else:
            for r in (8,14,20): arc(32,32,r,197,337,col=accent if r==14 else light)
            p(17,36,28,37,32,32,36,37,47,36,39,44,32,48,25,44)
    elif name in ("shield","counter","plates"):
        p(32,12,49,19,46,36,40,44,32,51,22,42,17,33,15,19)
        p(32,18,43,23,40,35,32,44,24,35,21,23,col=mid)
        if name=="counter": p(20,35,41,22,38,30,45,29,23,45,26,36,col=accent)
        elif name=="plates":
            for y in (24,30,36): l(24,y,32,y+4,40,y,col=accent)
        else: l(32,19,32,42,col=accent,w=3)
    elif name in ("moon","moonfang","eclipse"):
        circle(31,31,17,light,True)
        if name!="moon": circle(38,25,15,dark,True)
        if name=="moonfang": p(29,40,33,28,38,36,44,31,41,43,35,49,col=accent)
        elif name=="eclipse": arc(32,32,21,24,154,w=3); diamond(44,18)
        else: circle(31,31,21,accent,False,1); diamond(44,16,3,dark)
    elif name in ("rifle","pierce","barrage","spear","hook","sleep"):
        if name=="rifle":
            p(13,42,17,36,23,32,24,28,32,24,35,25,47,14,51,17,38,30,36,34,30,38,28,43,24,42,25,37,19,40,16,46)
            l(29,27,35,21,col=accent,w=3)
        elif name=="barrage":
            for x,y in ((13,0),(21,2),(30,1)): p(x,46-y,x+7,25-y,x+18,15-y,x+12,33-y,col=light if x!=21 else accent)
        elif name=="hook":
            l(16,48,36,27,43,18,col=light,w=4); l(24,38,30,46,42,43,49,32,43,36,col=accent,w=3)
            p(37,22,50,12,46,28,42,25)
        else:
            l(15,49,42,22,w=4); p(32,22,50,13,44,31,41,23)
            if name=="spear": l(24,39,30,41,26,46,col=accent)
            elif name=="sleep": arc(20,21,7,80,295,col=accent,w=4)
            else: arrows()
    elif name in ("wing","feather","leap","aid"):
        feather()
        if name=="leap": arc(21,39,11,158,264)
        if name=="aid": cross(20,22,6,accent)
        if name=="wing": p(15,45,15,32,22,21,32,15,24,28,col=accent)
    elif name in ("target","eye"):
        if name=="target":
            circle(32,32,13,light); circle(32,32,5,accent,True)
            for x0,y0,x1,y1 in ((32,11,32,20),(32,44,32,53),(11,32,20,32),(44,32,53,32)): l(x0,y0,x1,y1,w=3)
        else:
            p(11,32,22,23,32,20,44,24,53,32,43,40,32,44,21,40)
            circle(32,32,9,dark,True); circle(32,32,5,accent,True)
    elif name in ("paw","grab","palm","fist"):
        if name=="paw":
            for x,y in ((18,29),(25,20),(36,20),(45,28)): circle(x,y,4,accent,True)
            p(16,41,23,34,27,30,35,30,42,35,47,42,42,47,33,44,22,47)
        else:
            p(16,32,20,28,24,31,23,21,27,18,30,20,32,16,36,18,37,17,41,19,42,23,46,22,49,26,46,40,36,49,26,48)
            l(23,32,29,39,37,36,col=mid,w=3)
            if name=="grab": arc(36,32,19,345,94)
            if name=="palm": l(16,44,12,49,col=accent); l(22,49,20,54,col=accent)
    elif name in ("mountain","quake","siege","charge"):
        if name=="mountain":
            p(10,45,23,23,29,30,36,15,54,45); p(36,21,31,34,36,31,41,35,col=mid)
        elif name=="quake":
            p(22,17,40,17,40,30,46,33,46,39,23,39); l(13,43,26,43,22,49,35,44,48,44,col=accent)
        else:
            p(11,40,25,23,39,23,50,12,47,31,39,39,25,43); p(30,28,37,27,33,32,col=mid)
            if name=="siege": circle(24,44,4,accent,True); circle(38,42,4,accent,True)
            else: arrows()
    elif name=="hammer":
        l(15,48,36,27,w=6); p(24,17,29,12,49,29,45,36,39,38,22,24); l(26,17,45,33,col=accent)
    elif name in ("wall","wave","tide","shell","bubble"):
        if name=="bubble":
            circle(29,35,14,light,False,3); circle(44,21,8,accent); arc(29,35,9,190,263)
        elif name=="shell":
            p(13,36,17,24,25,17,39,17,48,26,51,38,43,44,22,44); l(17,35,27,33,29,22,37,22,41,33,48,36,col=mid); l(26,34,31,42,40,34,col=mid)
        else:
            p(10,40,18,37,25,28,27,20,34,17,45,19,38,23,38,29,44,35,52,36,47,44,35,48,20,46)
            l(15,42,24,40,31,34,37,36,col=accent)
            if name=="wall": l(15,20,15,34,col=accent,w=3); l(20,17,20,29,col=accent)
            if name=="tide": arc(32,32,21,135,290,w=2)
    elif name in ("flame","ember","nova","dragon"):
        if name=="dragon": horns(); plume(42,41,.65)
        else:
            plume(32,33,1.45)
            if name=="nova":
                for x,y in ((15,20),(48,20),(16,45),(47,43)): diamond(x,y,2.5)
            if name=="flame": p(15,44,12,38,17,32,16,26,23,32,22,38,col=accent)
    elif name in ("crown","march","flag"):
        if name=="flag":
            l(20,49,20,16,w=4); p(21,16,32,17,39,21,49,19,46,32,36,35,25,29)
        else:
            p(12,22,22,28,32,16,41,28,52,21,45,39,19,39); l(20,44,44,44,col=accent,w=3)
            if name=="march": diamond(32,31,4,dark); l(22,49,42,49,col=accent)
    elif name in ("mirror","heart","tails","tiger","bite","fin"):
        if name in ("tiger","bite"): horns()
        elif name=="fin": p(10,44,25,34,40,14,44,31,43,38,53,40,41,45,29,43,21,47)
        elif name=="tails":
            for v in ((31,47,13,35,12,21,23,31),(31,47,23,20,27,12,33,32),(32,47,39,16,45,12,43,33),(32,48,47,32,52,24,50,40)): p(*v)
        elif name=="heart": p(32,47,13,29,15,20,23,17,32,24,40,17,49,21,51,29); diamond(32,31,4,accent)
        else:
            p(12,25,18,18,27,20,26,34,20,41,14,35,col=accent); p(27,22,35,15,45,18,50,24,46,38,38,46,29,39); l(32,27,36,29,39,26,col=mid)
    elif name in ("blade","spin","dive","roll"):
        if name in ("roll","spin"):
            arc(32,32,17,255,525,light,4); p(17,23,14,34,24,28,col=accent)
            if name=="spin": p(21,43,30,27,45,18,39,32)
            else: circle(33,33,9,accent,False,3)
        elif name=="dive":
            p(14,39,31,31,41,18,42,30,47,33,38,39); l(12,43,24,46,34,43,45,47,53,44,col=accent)
        else:
            p(16,47,25,34,29,29,49,12,46,28,30,40,24,39,20,49); l(20,32,31,42,col=accent,w=3)
    elif name in ("tree","seed","grove","roots","herb","bamboo"):
        if name in ("tree","grove"):
            l(32,48,32,29,23,21,w=4); l(32,34,43,22,w=3); leaf(24,23,.77); leaf(39,21,.83); leaf(34,16,.67)
            p(21,49,29,44,32,39,35,44,44,49,col=accent)
            if name=="grove": cross(16,35,4.5,accent)
        elif name=="bamboo":
            for x in (23,33): l(x,49,x+5,15,w=4)
            for x,y in ((29,22),(37,33),(24,40)): leaf(x+5,y,.62)
        elif name=="roots":
            l(32,14,33,28,22,36,16,48,w=4); l(32,27,40,33,45,46,w=4); l(28,33,31,39,28,48,col=accent)
        else:
            leaf(31,31,1.55)
            if name=="herb": cross(42,42,6,accent)
            else: diamond(18,43,3.5)
    elif name in ("flask","elixir","heal","smoke"):
        if name in ("flask","elixir"):
            flask()
            if name=="elixir": cross(32,40,4,dark); diamond(45,23)
        elif name=="heal": p(15,46,21,31,32,18,32,29,43,27,34,39); cross(43,20,6,accent)
        else:
            for x,y,r in ((21,36,8),(31,30,12),(41,37,9),(32,40,8)): circle(x,y,r,light,True)
            l(17,46,30,48,44,45,col=accent)
    elif name in ("balance","drain","swarm"):
        if name=="balance": circle(32,32,17,light); arc(32,25,8,90,270,col=accent,w=5); arc(32,39,8,270,450,col=light,w=5); diamond(33,23); diamond(30,42,3,light)
        elif name=="swarm":
            for x,y,s in ((23,22,.77),(38,30,1),(22,42,.60)):
                p(x-11*s,y-5*s,x-3*s,y-1*s,x,y-5*s,x+4*s,y-1*s,x+13*s,y-6*s,x+8*s,y+4*s,x+3*s,y+3*s,x,y+8*s,x-4*s,y+3*s,x-8*s,y+4*s)
        else:
            circle(22,39,8,light); circle(43,23,7,accent); l(23,37,31,27,34,32,43,22,w=3)
    elif name in ("lunar","echoMark","mothStep","scales","orbit"):
        if name=="lunar":
            circle(32,30,14,light,True); circle(38,24,13,dark,True)
            l(17,45,31,33,45,22,col=accent,w=3); diamond(47,19)
        elif name=="echoMark":
            circle(32,32,7,light); arc(32,32,14,115,285); arc(32,32,19,-65,65,col=light)
            diamond(32,32,3)
        elif name=="mothStep":
            p(14,16,29,22,33,33,22,37,16,30); p(33,33,49,20,47,34,37,38)
            l(13,45,26,40,col=accent,w=3); l(19,50,33,44,col=accent)
        elif name=="scales":
            for xx,yy in ((20,23),(32,18),(41,24),(26,31)): p(xx-2,yy-5,xx+5,yy-2,xx+1,yy+5,xx-4,yy+4,col=accent)
            cross(35,40,9)
        else:
            circle(32,32,10,light,False,3); arc(32,32,19,32,212)
            l(14,46,49,19,col=light,w=3); diamond(47,20,4,accent)
    else: raise ValueError(name)
    return img.resize((112,112), Image.Resampling.LANCZOS)


def main():
    OUT.mkdir(exist_ok=True)
    template = (UI / "UI_LockOn_01.png.meta").read_text()
    existing = set()
    for hero, (color, kinds) in KITS.items():
        assert len(kinds.split()) == 5
        for slot, kind in zip(SLOTS, kinds.split()):
            image = render(kind, color, slot == "Ult")
            path = OUT / f"{hero}_{slot}.png"
            digest = sha256(image.tobytes()).digest()
            assert digest not in existing and image.getchannel("A").getextrema() == (0, 255)
            existing.add(digest)
            output = BytesIO()
            image.save(output, format="PNG", optimize=True)
            raw = output.getvalue()
            if not path.exists() or path.read_bytes() != raw:
                path.write_bytes(raw)
            meta = Path(str(path)+".meta")
            if not meta.exists():
                uid = uuid.uuid5(uuid.NAMESPACE_URL, "project-f/skill/"+path.name).hex
                meta.write_text(re.sub(r"(?m)^guid: [a-f0-9]+", "guid: "+uid, template), encoding="utf-8")
    assert len(existing) == len(KITS) * len(SLOTS)
    print(f"{len(existing)} unique, 112x112 RGBA icons")


if __name__ == "__main__": main()
