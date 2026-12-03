"""Carve and skin the arena cast from their own aligned front, side and rear paintings.

Usage: python sculpt_turnarounds.py [wolf moth ...] [--resolution 208]
Dependencies: numpy, scipy, Pillow, pymeshlab. Source calibration and matte files are
produced by the turnaround extractor. Distances and skeleton coordinates are in Unity metres.
"""
import argparse
import json
import struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
import fighter_anatomy as anatomy


HERE = Path(__file__).resolve().parent
PROJECT = next(p for p in HERE.parents if (p / "ProjectSettings/ProjectVersion.txt").is_file())
SOURCE = PROJECT / "Builds/FoundryQA/Painted/ModelSources"
OUTPUT = HERE / "Sculpts"
HEIGHT = {"wolf": 2.07, "fox": 2.00, "hawk": 1.95, "bear": 2.10, "rhino": 2.10,
          "turtle": 1.81, "dragon": 2.22, "tiger": 2.02, "shark": 2.09, "deer": 2.29,
          "rabbit": 2.10, "owl": 1.91, "panda": 1.93, "bat": 1.92, "lion": 2.12, "moth": 2.20}
WINGS = {"moth", "bat", "hawk", "owl", "dragon"}
# The painted boundary between a folded arm and the adjacent membrane or feather
# fan, traced on each individual front view. Pairs are (height from crown, half-width)
# in fractions of the source's total height. All exterior edges still come from its matte.
WING_BOUNDARIES = {
    "moth": ((.105,.14),(.16,.090),(.23,.065),(.31,.082),(.40,.111),(.50,.144),(.58,.163),(.72,.143),(.93,.123)),
    "bat": ((.218,.097),(.275,.098),(.36,.120),(.44,.132),(.551,.162)),
    "dragon": ((.158,.094),(.235,.103),(.319,.124),(.413,.161),(.511,.198)),
    "hawk": ((.18,.081),(.27,.108),(.42,.143),(.52,.157),(.60,.143),(.74,.147),(.855,.152)),
    "owl": ((.22,.086),(.31,.121),(.43,.154),(.54,.169),(.64,.167),(.74,.161),(.85,.159))
}
TAILS = {"wolf", "fox", "tiger", "dragon", "lion", "shark"}
DEFAULT_LANDMARKS = {"skull_top": .03, "eye": .15, "shoulder": .27, "elbow": .40, "wrist": .52,
                     "belt": .45, "crotch": .57, "knee": .74, "ankle": .91}


class View:
    def __init__(self, source, name, meta, height):
        self.name = name
        self.fox = "fox/" in str(meta["file"]).replace(chr(92),"/").lower()
        self.data = np.asarray(Image.open(source / meta["file"]).convert("RGBA"))
        mask = self.data[:, :, 3] > 110
        self.w, self.h = self.data.shape[1], self.data.shape[0]
        self.axis = float(meta["axis_x"])
        self.floor = float(meta["foot_y"])
        self.scale = (self.floor - float(meta["top_y"])) / height
        self.sign = 1.0 if name == "back" else -1.0
        self.sdf = ((ndimage.distance_transform_edt(mask) - ndimage.distance_transform_edt(~mask))
                    / self.scale).astype(np.float32)
        ys, xs = np.where(mask)
        dist = (xs - self.axis) / (self.sign * self.scale)
        self.lo, self.hi = float(dist.min()), float(dist.max())
        self.character_height = height

    def sample(self, y, axis, image=None, outside=-1.0):
        px, py = np.meshgrid(self.axis + self.sign * axis * self.scale, self.floor - y * self.scale)
        if self.fox and self.name == "back":
            t=1-y/self.character_height
            px -= (.072 * step(.53,.81,t) * self.scale)[:,None]
        return ndimage.map_coordinates(self.sdf if image is None else image, (py, px), order=1,
                                       mode="constant", cval=outside, prefilter=False)

    def uv(self, y, axis):
        u = (self.axis + self.sign * axis * self.scale + .5) / self.w
        if self.fox and self.name=="back":
            u -= .072*step(.53,.81,1-y/self.character_height)*self.scale/self.w
        v = 1 - (self.floor - y * self.scale + .5) / self.h
        return np.clip(np.stack((u, v), axis=1), 0.00001, .99999)


def runs(sdf, axis, minimum):
    """1-D connected silhouettes at a particular elevation, with subvoxel boundaries."""
    yes = sdf > 0
    edges = np.diff(np.pad(yes.astype(np.int8), 1))
    ans = []
    for a, b in zip(np.flatnonzero(edges == 1), np.flatnonzero(edges == -1)):
        a0 = max(0, a - 1)
        b1 = min(len(axis) - 1, b)
        left = np.interp(0, [sdf[a0], sdf[a]], [axis[a0], axis[a]]) if a0 < a else axis[a]
        right = np.interp(0, [sdf[b1], sdf[b - 1]], [axis[b1], axis[b - 1]]) if b1 >= b else axis[b - 1]
        if right - left >= minimum:
            ans.append((left, right))
    return ans


def step(a, b, t):
    q = np.clip((t - a) / (b - a), 0.0, 1.0)
    return q * q * (3 - 2 * q)


def cross_section(xx, zz, left, right, back, front, power=2.05):
    """An ellipse spanning both photographed profiles, measured as a signed approximate distance."""
    rx, rz = max(.001, (right - left) / 2), max(.001, (front - back) / 2)
    dx = np.abs((xx - (right + left) / 2) / rx)
    dz = np.abs((zz - (front + back) / 2) / rz)
    return (1.0 - (dx ** power + dz ** power) ** (1.0 / power)) * min(rx, rz)


def field_from_sheets(hero, views, landmarks, resolution):
    front, side, back = views
    height = front.character_height
    pitch = height / resolution
    def axis(lo, hi):
        return np.arange(np.floor(lo / pitch) - 3, np.ceil(hi / pitch) + 4, dtype=np.float32) * pitch
    x = axis(min(front.lo, back.lo), max(front.hi, back.hi))
    y = axis(0, height)
    z = axis(side.lo, side.hi)
    xx, zz = x[:, None], z[None, :]
    original_f, original_s, original_b=front.sample(y,x),side.sample(y,z),back.sample(y,x)
    normalized=1-y/height
    wing_mask=None
    if hero in WING_BOUNDARIES:
        curve=np.array(WING_BOUNDARIES[hero])
        boundary=np.interp(normalized,curve[:,0],curve[:,1])*height
        band=(normalized>=curve[0,0]) & (normalized<=curve[-1,0])
        # The closed body and the two membranes are solved separately so a profile
        # with a folded wing cannot extrude another copy of the head, hand or feet.
        wing_mask=np.minimum(original_f,np.abs(x)[None,:]-boundary[:,None])
        wing_mask[~band]=-1
        trim=step(curve[0,0]-.03,curve[0,0]+.037,normalized)*(1-step(curve[-1,0]-.037,curve[-1,0]+.03,normalized))
        front_body=np.minimum(original_f,boundary[:,None]-np.abs(x)[None,:]+.032+.50*(1-trim[:,None]))
        back_body=np.minimum(original_b,boundary[:,None]-np.abs(x)[None,:]+.032+.50*(1-trim[:,None]))
        body_rear=-.115*height/2-.035*np.sin(np.clip(normalized,0,1)*np.pi)
        side_body=np.minimum(original_s,z[None,:]-body_rear[:,None]+.55*(1-trim[:,None]))
        body_f=np.where(band[:,None],front_body,original_f)
        body_b=np.where(band[:,None],back_body,original_b)
        body_s=np.where(band[:,None],side_body,original_s)
    else:
        body_f,body_s,body_b=original_f,original_s,original_b
    # Separate the underlying anatomical envelope from fine edge details. Inflating each
    # sawtooth of a painted fur silhouette around an entire cross-section creates rings.
    # Restore those tufts only on the side of the body to which their view is tangent.
    sigma=(max(1.5,.018*resolution), max(.9,.006*resolution))
    df=ndimage.gaussian_filter(body_f,sigma)
    ds=ndimage.gaussian_filter(body_s,sigma)
    db=ndimage.gaussian_filter(body_b,sigma)
    # One row of armour/tufts is allowed to differ between independent drawings, while
    # strong agreement preserves holes between legs, antennae, fingers and ears.
    shared = np.minimum(df, np.maximum(df - .032, db + .018))
    f = np.full((len(y), len(x), len(z)), -1, np.float32)

    # Painted light and shadow gives small-scale relief to eyebrows, the nasal bridge,
    # armor seams and cloth ridges without displacing the orthographic outlines.
    luma = front.data[:, :, :3].astype(np.float32) @ np.array([.26, .54, .20], np.float32) / 255.0
    luma[front.data[:, :, 3] < 90] = .5
    broad = ndimage.gaussian_filter(luma, max(1, front.scale * .027))
    relief = front.sample(y, x, ndimage.gaussian_filter(luma, max(.8, front.scale * .006)) - broad, 0)

    previous_tail_x=0.0
    for j, t in enumerate(normalized):
        # As a painted tail crosses behind the legs it changes sides between the
        # two silhouettes. Both leg views must support the standing body there.
        body_front = (np.minimum(df[j],db[j]+.026) if hero in TAILS and t>landmarks["crotch"]+.055 else df[j])
        fr, sr, br = runs(body_front, x, pitch * .35), runs(ds[j], z, pitch * .35), runs(db[j], x, pitch * .35)
        if not fr or not sr:
            continue
        row = np.full((len(x), len(z)), -1, np.float32)
        belt, knee, shoulder = landmarks["belt"], landmarks["knee"], landmarks["shoulder"]
        has_tail = hero in TAILS and belt - .05 < t < .998
        head = t < shoulder + .02
        # Estimate the photographed body's depth around its side-view axis, while
        # preserving independent side contours that belong to the foot or the head.
        anatomical = max(sr, key=lambda r: min(r[1], .18) - max(r[0], -.18))
        if hero=="fox" and t>.59:
            offset_l=np.interp(t,[.59,.72,.81,.91,1],[-.050,-.066,-.055,-.053,-.091])
            offset_r=np.interp(t,[.59,.72,.81,.91,1],[.107,.139,.15,.165,.206])
            limb_r=np.interp(t,[.59,.69,.765,.81,.91,.96,1],[.167,.146,.124,.061,.052,.065,.096])
            # Both front paws are in different horizontal locations from the back
            # reference. The frontal painting owns their distinct standing silhouettes.
            support=np.maximum(limb_r-np.abs(x-offset_l),limb_r-np.abs(x-offset_r))
            body_front=np.minimum(df[j],support)
            fr=runs(body_front,x,pitch*.30)
        for ix,(xl, xr) in enumerate(fr):
            cx, width = (xl + xr) / 2, xr - xl
            outside = min(abs(xl), abs(xr)) if xl * xr > 0 else 0
            arm = not head and shoulder - .04 < t < landmarks["wrist"] + .145 and outside > .16
            core_side=[anatomical] if hero=="fox" and t>.61 else sr
            for iz,(zl, zr) in enumerate(core_side):
                if t<landmarks["eye"]-.025 and len(fr)>=2 and len(sr)>=2 and iz!=min(len(sr)-1,int((ix+.5)*len(sr)/len(fr))):
                    continue
                if has_tail:
                    limit = -.18 if t < knee else -.13
                    if zr < limit:
                        continue
                    zl = max(limit, zl)
                if arm and width < .35:
                    # The profile view superposes both arms on the torso. Their own
                    # frontal breadth determines their round section instead of extruding them through the chest.
                    anchor = np.clip(.018 + .062 * step(shoulder, landmarks["wrist"], t), zl+.025, zr-.025)
                    half = np.clip(width*.49, .033, .145)
                    zl, zr = max(zl, anchor-half), min(zr, anchor+half)
                if zr <= zl:
                    continue
                sec = cross_section(xx, zz, xl, xr, zl, zr, 2.03 if head or arm else 2.30)
                row = np.maximum(row, sec)
        body_match=df[j] if hero=="fox" and t>.59 else shared[j]
        row = np.minimum(row, np.minimum(body_match[:,None]+pitch*.36, ds[j,None,:]+pitch*.16))
        if has_tail:
            # The back plate locates a pendulous tail that overlaps a different leg in
            # the front illustration. Reconstruct it from the posterior side contour
            # and the nearest plausible rear silhouette instead of duplicating it on both limbs.
            for zl, zr in sr:
                if zl > -.181:
                    continue
                zr = min(zr, -.085)
                if zr - zl < pitch:
                    continue
                candidates = [r for r in br if r[0] < .42 and r[1] > -.42]
                if not candidates:
                    continue
                best = min(candidates, key=lambda r: abs((r[0]+r[1])*.5))
                target=np.clip((best[0]+best[1])/2, -.30, .30)
                xc=0 if hero in {"wolf","tiger","lion"} else np.clip(target,previous_tail_x-.014,previous_tail_x+.014)
                if hero=="fox":
                    xc=np.interp(t,[.37,.48,.58,.66,.74,.82,.88,.92],[.021,.044,.135,.214,.286,.353,.353,.329])
                previous_tail_x=xc
                half = min((best[1]-best[0])/2, np.clip((zr-zl)*.50, .038, .157))
                if hero=="fox":
                    half=np.interp(t,[.38,.47,.59,.69,.78,.86,.92],[.055,.092,.145,.165,.148,.093,.004])
                if hero in {"wolf","tiger","lion"}:
                    half=np.clip((zr-zl)*.44,.025,.155)
                tail = cross_section(xx, zz, xc-half, xc+half, zl, zr, 2.0)
                tail -= (1-step(.185,.267,-zl))*.105
                tail = np.minimum(tail, np.minimum(ds[j,None,:]+pitch*.10,db[j,:,None]+.035))
                row = np.maximum(row, tail)
        near_face = step(landmarks["eye"]-.12, landmarks["eye"]-.025, t) * (1-step(landmarks["eye"]+.06, shoulder+.02, t))
        zfront = step(-.015, max(.055, anatomical[1]*.75), zz)
        row += np.clip(relief[j,:,None], -.6, .6) * (.010+.038*near_face) * zfront
        f[j] = row
    # A true 3-D signed distance rounds transitions between an arm, torso, muzzle or tail,
    # and closes the thin ridges that appear if unrelated horizontal contours merely touch.
    occupancy=f>0
    occupancy=ndimage.binary_closing(occupancy,iterations=2)
    signed=(ndimage.distance_transform_edt(occupancy)-ndimage.distance_transform_edt(~occupancy)).astype(np.float32)*pitch
    f=ndimage.gaussian_filter(signed,sigma=(max(1.2,resolution*.010),1.0,1.0))
    # Project each plate's high frequencies back as localized relief. A left-facing
    # cheek, for example, cannot carve a groove around the back of the entire head.
    gx,gy,gz=np.gradient(f,pitch)
    length=np.maximum(np.sqrt(gx*gx+gy*gy+gz*gz),.10)
    lateral=np.minimum(1,np.abs(gy)/length)**2.4
    sagittal=np.minimum(1,np.abs(gz)/length)**2.4
    tangent_front=(body_f-df)[:,:,None]
    tangent_back=(body_b-db)[:,:,None]
    posterior=1-step(-.09,.04,z[None,None,:])
    detail=((1-posterior)*tangent_front+posterior*tangent_back)*lateral
    detail+=(body_s-ds)[:,None,:]*sagittal
    f+=np.clip(detail,-.027,.027)*.8
    eye_mask=np.exp(-((normalized-landmarks["eye"])/.095)**2)[:,None,None]
    facing_front=np.maximum(0,-gz/length)
    f+=np.clip(relief,-.48,.48)[:,:,None]*(.014+.051*eye_mask)*facing_front**2
    # Ear tips and antlers can occupy only a few pixels in one of the three views.
    # At the top of the face, reconstruct their narrow intervening sections from
    # the original edge rather than erasing them with the broader shoulder smoothing.
    for j,t in enumerate(normalized):
        if t >= landmarks["eye"]-.020 or t < 0:
            continue
        nose=original_s[j]
        peak_x=runs(original_f[j],x,pitch*.28)
        peak_z=runs(nose,z,pitch*.28)
        for ix,(xl,xr) in enumerate(peak_x):
            for iz,(zl,zr) in enumerate(peak_z):
                if len(peak_x)>=2 and len(peak_z)>=2 and iz!=min(len(peak_z)-1,int((ix+.5)*len(peak_z)/len(peak_x))):
                    continue
                # Broad continuous sections already belong to the main cranium;
                # the narrow contour rescue is for tips and detached upper profiles.
                if xr-xl>.235 and zr-zl>.19:
                    continue
                sec=cross_section(xx,zz,xl,xr,zl,zr,2.03)
                f[j]=np.maximum(f[j],np.minimum(sec,original_b[j,:,None]+.032))
    if hero == "fox":
        # The paintings show separated wrapped ankles and splayed toes. Their narrow
        # cross-sections disappear under torso-scale smoothing; preserve each calibrated
        # foot using its original front toe contour and the measured near side profile.
        for j,t in enumerate(normalized):
            if not landmarks["knee"]+.068 < t <= 1.001:
                continue
            left=np.interp(t,[.77,.83,.91,1],[-.062,-.052,-.052,-.091])
            right=np.interp(t,[.77,.83,.91,1],[.147,.152,.165,.206])
            width=np.interp(t,[.77,.83,.91,.955,1],[.111,.073,.057,.081,.112])
            reserve=np.maximum(width-np.abs(x-left),width-np.abs(x-right))
            spans=runs(np.minimum(original_f[j],reserve),x,pitch*.18)
            profiles=runs(original_s[j],z,pitch*.16)
            if not spans or not profiles:
                continue
            target_z=np.interp(t,[.77,.91,.975,1],[-.034,-.035,.022,.085])
            low,high=min(profiles,key=lambda p:abs(target_z-np.clip(target_z,*p)))
            for lo,hi in spans:
                sole=cross_section(xx,zz,lo,hi,low,high,2.10)
                f[j]=np.maximum(f[j],sole)
    if hero in anatomy.ARMS:
        anatomy.clear_old_limbs(hero,f,(y,x,z),height)
    if hero in ("bat","moth"):
        # The high-resolution cutouts retain splayed toes. The source figures' shins
        # end above the sole if the torso smoothing kernel is applied to these tiny paws.
        for j,t in enumerate(normalized):
            if not .905<t<1.004:
                continue
            paws=runs(np.minimum(original_f[j],.20-abs(x)),x,pitch*.18)
            profiles=runs(original_s[j],z,pitch*.18)
            if not profiles:
                continue
            lo,hi=min(profiles,key=lambda r:abs(np.clip(.015,r[0],r[1])-.015))
            for left,right in paws:
                if abs((left+right)*.5)<.018 or right-left>.18:
                    continue
                f[j]=np.maximum(f[j],cross_section(xx,zz,left,right,lo,hi,2.08))
    if hero=="owl":
        wing_mask=anatomy.clean_owl_mantle(wing_mask,normalized,x,height)
    if wing_mask is not None:
        wing_tip_depth=np.full(len(y),np.nan)
        wing_tip_width=np.full(len(y),np.nan)
        outer_vane=np.zeros(len(y))
        for j,t in enumerate(normalized):
            span=x[wing_mask[j]>=-.006]
            profiles=runs(original_s[j],z,pitch*.40)
            if not band[j] or not len(span) or not profiles:
                continue
            lo,hi=profiles[0]
            separate=1-step(-.13,-.045,hi) if len(profiles)>1 else 0
            narrow=step(.49,.60,t) if hero=="moth" else step(.52,.65,t) if hero in {"hawk","owl"} else 0
            outer_vane[j]=separate*narrow
            wing_tip_depth[j]=(1-outer_vane[j])*(lo+.020)+outer_vane[j]*(lo+hi)/2
            wing_tip_width[j]=max(abs(span.min()),abs(span.max()))
        def continuous(samples,span):
            ix=np.arange(len(samples))
            valid=np.isfinite(samples)
            interpolated=np.interp(ix,ix[valid],samples[valid])
            return ndimage.gaussian_filter1d(ndimage.median_filter(interpolated,size=5),span)
        # Both the sweep and the chord vary continuously along the membrane. Independent
        # profile readings can jump at an overlapping arm; never turn those jumps into shelves.
        wing_tip_depth=continuous(wing_tip_depth,resolution*.035)
        wing_tip_width=continuous(wing_tip_width,resolution*.021)
        outer_vane=ndimage.gaussian_filter1d(outer_vane,resolution*.036)
        for j,t in enumerate(normalized):
            if not band[j]:
                continue
            far=wing_tip_width[j]
            root=boundary[j]-.016
            across=np.clip((np.abs(x)-root)/max(.018,far-root),0,1)
            deep=wing_tip_depth[j]
            root_z=-.075 if hero in {"hawk","owl"} else -.063
            sweep=root_z+(deep-root_z)*(across**.91)-.014*np.sin(across*np.pi)
            center=(1-outer_vane[j])*sweep+outer_vane[j]*(deep+.017*(across-.5))
            thickness=.014+.019*(1-across)+.016*np.clip(wing_mask[j]/.10,0,1)
            rim=wing_mask[j,:,None]+min(.006,pitch*.54)
            depth=thickness[:,None]-np.abs(zz-center[:,None])
            # Smooth intersection of the original two-dimensional outline with camber/thickness.
            k=.013
            membrane=np.minimum(rim,depth)-np.maximum(k-np.abs(rim-depth),0)**2/(4*k)
            f[j]=np.maximum(f[j],membrane)
    # Bound the scalar field on every side so all resulting surfaces close.
    f[[0,-1],:,:] = f[:,[0,-1],:] = f[:,:,[0,-1]] = -1
    return f,(y,x,z),pitch


CORNERS = np.array(((0,0,0),(0,0,1),(0,1,0),(0,1,1),(1,0,0),(1,0,1),(1,1,0),(1,1,1)))
TETS = ((0,1,3,7),(0,3,2,7),(0,2,6,7),(0,6,4,7),(0,4,5,7),(0,5,1,7))


def iso_surface(field, axes, pitch):
    """March coherent tetrahedra and weld intersections by their two integer lattice endpoints."""
    inside = field > 0
    parts = [inside[a:a+field.shape[0]-1,b:b+field.shape[1]-1,c:c+field.shape[2]-1] for a,b,c in CORNERS]
    crossing = np.logical_or.reduce(parts) & ~np.logical_and.reduce(parts)
    cubes = np.argwhere(crossing)
    strides = np.array([field.shape[1]*field.shape[2],field.shape[2],1])
    ids = (cubes @ strides)[:,None]+(CORNERS @ strides)[None,:]
    flat = field.ravel()
    edges = []
    for tet in TETS:
        vertices=ids[:,tet]
        case=(flat[vertices]>0) @ np.array([1,2,4,8],np.uint8)
        for config in range(1,15):
            selected=vertices[case==config]
            if not len(selected):
                continue
            inn=[i for i in range(4) if config & (1<<i)]
            out=[i for i in range(4) if not config & (1<<i)]
            if len(inn)==3:
                inn,out=out,inn
            if len(inn)==1:
                triangles=[[(inn[0],o) for o in out]]
            else:
                a,b=(inn[0],out[0]),(inn[0],out[1])
                c,d=(inn[1],out[0]),(inn[1],out[1])
                triangles=[(a,b,d),(a,d,c)]
            for triangle in triangles:
                e=np.asarray(triangle,dtype=np.intp)
                pa,pb=selected[:,e[:,0]],selected[:,e[:,1]]
                edges.append((np.minimum(pa,pb).astype(np.uint64)<<32)|np.maximum(pa,pb).astype(np.uint64))
    if not edges:
        raise ValueError("No closed object in the aligned masks.")
    edge_id, rev=np.unique(np.concatenate(edges).ravel(),return_inverse=True)
    faces=rev.reshape(-1,3).astype(np.int32)
    a=(edge_id>>32).astype(np.intp)
    b=(edge_id&0xffffffff).astype(np.intp)
    t=(flat[a]/(flat[a]-flat[b]))[:,None]
    ia=np.stack(np.unravel_index(a,field.shape),axis=1)
    ib=np.stack(np.unravel_index(b,field.shape),axis=1)
    coord=(ia+(ib-ia)*t).astype(np.float32)
    pos=(np.asarray([v[0] for v in axes])+coord*pitch)[:,[1,0,2]]
    deriv=[]
    for axis in range(3):
        epsilon=np.zeros((3,1),np.float32)
        epsilon[axis,0]=.40
        deriv.append(ndimage.map_coordinates(field,coord.T-epsilon,order=1,prefilter=False)
                     -ndimage.map_coordinates(field,coord.T+epsilon,order=1,prefilter=False))
    outward=np.stack(deriv,axis=1)[:,[1,0,2]]
    p,q,r=pos[faces[:,0]],pos[faces[:,1]],pos[faces[:,2]]
    wrong=(np.cross(q-p,r-p)*outward[faces].mean(axis=1)).sum(axis=1)<0
    faces[wrong]=faces[wrong][:,[0,2,1]]
    return pos,faces


def finish_surface(positions, triangles, limit):
    import pymeshlab
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    # Projected flecks with no anatomical connection or appreciable volume do not become floating geometry.
    links=triangles[:,[0,1,1,2,2,0]].reshape(-1,2)
    graph=coo_matrix((np.ones(len(links),np.uint8),(links[:,0],links[:,1])),
                     shape=(len(positions),len(positions))).tocsr()
    _, labels=connected_components(graph,directed=False)
    counts=np.bincount(labels)
    min_component=max(80,int(counts.max()*.008))
    triangles=triangles[counts[labels[triangles[:,0]]] >= min_component]
    used, index=np.unique(triangles,return_inverse=True)
    m=pymeshlab.MeshSet()
    m.add_mesh(pymeshlab.Mesh(positions[used].astype(np.float64),index.reshape(-1,3).astype(np.int32)))
    m.meshing_remove_duplicate_vertices()
    m.meshing_remove_null_faces()
    m.apply_coord_taubin_smoothing(lambda_=.38,mu=-.41,stepsmoothnum=2)
    if m.current_mesh().face_number()>limit:
        m.meshing_decimation_quadric_edge_collapse(targetfacenum=limit,preserveboundary=True,
            preservenormal=True,qualitythr=.40,optimalplacement=True,autoclean=True)
    m.meshing_remove_unreferenced_vertices()
    mesh=m.current_mesh()
    v=np.asarray(mesh.vertex_matrix(),np.float32)
    f=np.asarray(mesh.face_matrix(),np.int32)
    # QEM works in double precision. A few distinct boundary vertices can become
    # the same point on conversion to game floats. Weld that microscopic seam.
    directed=f[:,[0,1,1,2,2,0]].reshape(-1,2)
    canonical=np.sort(directed,axis=1)
    _,where,incidence=np.unique(canonical[:,0].astype(np.int64)*len(v)+canonical[:,1],
                                return_index=True,return_counts=True)
    boundary=directed[where[incidence==1]]
    if len(boundary):
        from scipy.spatial import cKDTree
        ids=np.unique(boundary)
        remap=np.arange(len(v))
        for a,b in sorted(cKDTree(v[ids]).query_pairs(1e-6)):
            remap[ids[b]]=remap[ids[a]]
        f=remap[f]
        f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,2]!=f[:,0])]
        used,inverse=np.unique(f,return_inverse=True)
        v=v[used];f=inverse.reshape(-1,3).astype(np.int32)
    # Area-weighted normals are continuous across material views since each character is one skinned mesh.
    fn=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]])
    n=np.zeros_like(v)
    for i in range(3):
        np.add.at(n,f[:,i],fn)
    mag=np.linalg.norm(n,axis=1)
    n/=np.maximum(mag[:,None],1e-12)
    if np.any(mag<1e-10):
        n[mag<1e-10]=np.array([0,1,0],np.float32)
    return v,f,n


def skin(hero, v, height, landmarks, front):
    """Blend the art's measured joints to the fourteen production bones, including the tail and wings."""
    x,y,z=v.T
    t=1-y/height
    ax=np.abs(x)
    shoulder,elbow,wrist=(landmarks[k] for k in ("shoulder","elbow","wrist"))
    belt,crotch,knee=(landmarks[k] for k in ("belt","crotch","knee"))
    # Estimate the actual spread of the depicted A-pose rather than pinning wrists indiscriminately to .41 m.
    xx=np.linspace(0,max(.71,front.hi),240)
    arm_centers=[]
    for h,expected in ((shoulder,.26),(elbow,.39),(wrist,.47)):
        spans=runs(front.sample(np.array([height*(1-h)]),xx)[0],xx,.022)
        picked=min(spans,key=lambda r:abs(expected-np.clip(expected,*r)),default=(expected-.04,expected+.04))
        center=(picked[0]+picked[1])/2 if picked[0]>.15 and picked[1]-picked[0]<.31 else expected
        arm_centers.append(float(np.clip(center,expected-.10,expected+.17)))
    arm_x=np.interp(t,[shoulder,elbow,wrist],arm_centers)
    arm=step(arm_x-.15,arm_x-.035,ax)*step(shoulder-.075,shoulder+.07,t)*(1-step(wrist+.105,wrist+.20,t))
    if hero in anatomy.ARMS:
        # All arm skin lives on the independent paired volumes. The flank is a coat
        # surface and keeps following the chest/pelvis when the sleeves are raised.
        arm.fill(0)
    wings=np.zeros_like(x)
    if hero in WINGS:
        # The wing root belongs to chest; its free span follows the articulated wing even above the head.
        span=step(.24,.48,ax)
        aft=1-step(-.095,.055,z)
        wings=np.maximum(span*aft,step(.58,.83,ax))*(1-step(crotch+.13,knee+.13,t))
    tail=np.zeros_like(x)
    if hero in TAILS:
        tail=(1-step(-.22,-.096,z))*step(belt-.06,belt+.07,t)*(1-step(.40,.70,ax))
    w=np.zeros((len(v),14),np.float64)
    w[:,11]=tail
    balance=1-tail
    for sign,bone in ((-1,12),(1,13)):
        w[:,bone]=balance*wings*(x*sign>=0)
    balance*=1-wings
    forearm=step(elbow-.065,elbow+.052,t)
    for sign,upper,fore in ((-1,3,4),(1,5,6)):
        amount=balance*arm*(x*sign>=0)
        w[:,upper]=amount*(1-forearm);w[:,fore]=amount*forearm
    balance*=1-arm
    head=(1-step(shoulder-.094,shoulder+.006,t))
    w[:,2]=balance*head
    balance*=1-head
    leg=step(crotch-.092,crotch+.065,t)
    left=1-step(-.045,.045,x)
    if hero in anatomy.ARMS:
        # Both wide crossover hems bridge the upper thighs. A blended transition
        # at the hip and across the hanging center panel avoids the diagonal hip spike.
        panel=step(.045,.14,z)*(1-step(.055,.165,ax))
        leg*=1-.42*panel*(1-step(crotch+.06,knee+.03,t))
        left=1-step(-.045-.048*panel,.045+.048*panel,x)
    lower=step(knee-.074,knee+.062,t)
    for split,thigh,shin in ((left,7,8),(1-left,9,10)):
        amount=balance*leg*split
        w[:,thigh]=amount*(1-lower);w[:,shin]=amount*lower
    balance*=1-leg
    chest=1-step(belt-.10,belt+.068,t)
    w[:,1]=balance*chest
    w[:,0]=balance*(1-chest)
    order=np.argsort(-w,axis=1,kind="stable")[:,:4]
    values=np.take_along_axis(w,order,axis=1)
    values/=np.maximum(values.sum(axis=1,keepdims=True),1e-18)
    return order.astype(np.uint8),values.astype(np.float32)


def save_sculpt(path, v, normals, uvs, bones, weights, triangles):
    if not (np.isfinite(v).all() and np.isfinite(normals).all() and np.isfinite(uvs).all() and
            np.allclose(weights.sum(axis=1),1,atol=1e-6) and triangles.min()>=0 and triangles.max()<len(v)):
        raise ValueError("The carved mesh has an invalid geometry, UV or skin channel.")
    dtype=np.dtype([("pos","<f4",3),("normal","<f4",3),("projection","<f4",6),("bones","u1",4),("weights","<f4",4)])
    assert dtype.itemsize==68
    data=np.empty(len(v),dtype)
    data["pos"],data["normal"],data["projection"],data["bones"],data["weights"]=v,normals,uvs,bones,weights
    temp=path.with_suffix(".partial")
    with temp.open("wb") as dest:
        dest.write(struct.pack("<4sIII",b"PFSC",1,len(v),len(triangles)))
        dest.write(data.tobytes())
        dest.write(triangles.astype("<u4").tobytes())
    temp.replace(path)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("heroes",nargs="*",choices=None)
    parser.add_argument("--resolution",type=int,default=208)
    parser.add_argument("--triangles",type=int,default=44000)
    parser.add_argument("--source",type=Path,default=SOURCE)
    parser.add_argument("--output",type=Path,default=OUTPUT)
    args=parser.parse_args()
    heroes=json.loads((args.source/"manifest.json").read_text("utf-8-sig"))["heroes"]
    args.output.mkdir(parents=True,exist_ok=True)
    for hero in args.heroes or heroes:
        record=heroes[hero]
        views=[View(args.source,name,record["views"][name],HEIGHT[hero]) for name in ("front","side","back")]
        lm={**DEFAULT_LANDMARKS,**record.get("landmarks",{})}
        field,axes,pitch=field_from_sheets(hero,views,lm,args.resolution)
        pos,faces=iso_surface(field,axes,pitch)
        arm_budget=min(4400,max(1800,int(args.triangles*.093))) if hero in anatomy.ARMS else 0
        pos,faces,normals=finish_surface(pos,faces,args.triangles-2*arm_budget)
        inds,weights=skin(hero,pos,HEIGHT[hero],lm,views[0])
        tags=np.zeros(len(pos),np.uint8)
        if arm_budget:
            for side in (-1,1):
                ap,af,an,ai,aw,at=anatomy.build_arm(hero,side,HEIGHT[hero],lm,iso_surface,finish_surface,arm_budget)
                faces=np.concatenate((faces,af+len(pos)))
                pos=np.concatenate((pos,ap));normals=np.concatenate((normals,an))
                inds=np.concatenate((inds,ai));weights=np.concatenate((weights,aw));tags=np.concatenate((tags,at))
            # No triangle spans parts with incompatible ownership: median only assigns
            # a stable label to the skin around the elbow and at the cuff opening.
            joints=anatomy.grips_and_pivots(hero,HEIGHT[hero],lm)
            part_path=args.output/(hero+".parts.npz")
            temp=part_path.with_suffix(".partial")
            with temp.open("wb") as out:
                np.savez_compressed(out,vertex=tags,triangle=np.median(tags[faces],1).astype("u1"),
                                    grip=joints[:,2],shoulder=joints[:,0],elbow=joints[:,1])
            temp.replace(part_path)
        uv=np.concatenate([view.uv(pos[:,1],pos[:,2] if view.name=="side" else pos[:,0]) for view in views],axis=1)
        save_sculpt(args.output/(hero+".bin"),pos,normals,uv,inds,weights,faces)
        print(f"{hero}: {len(pos):,} vertices, {len(faces):,} triangles, "
              f"{np.mean(weights[:,1]>.01):.1%} blended joints, "
              f"dimensions {np.round(np.ptp(pos,axis=0),3)} m",flush=True)


if __name__=="__main__":
    main()
