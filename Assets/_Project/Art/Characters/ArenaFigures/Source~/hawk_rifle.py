"""The hawk's long skyglass rifle, sculpted in the hero's neutral bind pose."""
import numpy as np

from hero_regalia import bezier, blade, rod, track, unit


# Authoring coordinates are across the weapon, along the sight line and up.
# Grip, forward and tip are matched by ArenaRangedSockets and the HawkShot pose.
GRIP = np.array([.318, .899, .093])
FORWARD = unit([-.20, -.73, .654])
UP = unit([.36, .50, .85])
UP = unit(UP - FORWARD * np.dot(UP, FORWARD))
SIDE = unit(np.cross(UP, FORWARD))
SECTION = np.array([[1,.44],[.71,.90],[.26,1],[-.26,1],[-.71,.90],
                    [-1,.44],[-1,-.50],[-.64,-.96],[.64,-.96],[1,-.50]])


def on(points):
    p = np.asarray(points)
    return GRIP + p[..., 0, None]*SIDE + p[..., 1, None]*FORWARD + p[..., 2, None]*UP


def hawk_sleeves(mesh):
    # Separate closed sleeves sit underneath the broad folded feather mantle.
    # Both volumes overlap the articulated elbow so flexion stays watertight.
    circle=np.arange(16)*2*np.pi/16
    for sign in (-1,1):
        flip=np.array([sign,1,1])
        shoulder=np.array([.282,1.4029,0])*flip
        elbow=np.array([.3666,1.1119,.03325])*flip
        wrist=GRIP*flip
        for upper in (True,False):
            mesh.bone=(5 if upper else 6) if sign==1 else (3 if upper else 4)
            root,end=(shoulder,elbow) if upper else (elbow,wrist)
            axis=unit(end-root)
            side=unit(np.cross(axis,[0,0,sign]));front=unit(np.cross(side,axis))
            if front[2]<0:front=-front
            def point(t,across=0,depth=0):
                return root+(end-root)*t+side*across+front*depth
            if upper:
                levels=[(-.09,.045,.047),(.02,.074,.073),(.18,.084,.080),(.32,.077,.072),
                        (.48,.065,.060),(.70,.051,.053),(.90,.048,.049),(1.10,.043,.041)]
                paint=["leather","leather","gunmetal","leather","strap","leather","leather","strap"]*2
            else:
                levels=[(-.14,.043,.042),(0,.057,.056),(.18,.062,.060),(.34,.061,.058),
                        (.48,.055,.053),(.62,.047,.046),(.80,.039,.039),(.93,.031,.032)]
                paint=["strap","leather","leather","strap","leather","gunmetal","leather","leather"]*2
            rings=[point(t)+np.cos(circle)[:,None]*across*side+np.sin(circle)[:,None]*depth*front for t,across,depth in levels]
            mesh.loft(rings,paint,.12)
            # Imbricated cream and grey coverts echo the feather colour on the
            # original shoulder, while the dark cuff and gold hem separate the hand.
            for angle in (-.95,-.12,.70,1.48):
                out=front*np.cos(angle)+side*np.sin(angle)
                across=unit(np.cross(axis,out))
                t0,t1=(.04,.59) if upper else (-.03,.48)
                rad=.076 if upper else .057
                pts=bezier(point(t0)+out*(rad*.72),point(t0+.055)+out*(rad*1.13),
                           point(t1-.15)+out*(rad*1.02)+across*.009,
                           point(t1)+out*(rad*.91)+across*.015,count=11)
                blade(mesh,pts,track(11,[.011,.034 if upper else .023,.021,.0007]),
                      track(11,[.007,.012,.006,.0008]),across,
                      ["cream","feather","feather","strap","leather","leather","feather","cream"])
            for t,rad in ((.72,.051),(.86,.049)) if upper else ((.44,.056),(.57,.049)):
                bands=[point(t+offset)+radius*(np.cos(circle)[:,None]*side+np.sin(circle)[:,None]*front)
                       for offset,radius in ((-.025,rad),(-.013,rad+.005),(.020,rad+.004),(.028,rad))]
                mesh.loft(bands,"brass" if t<.6 else "strap",.22)


def hawk_hands(mesh):
    # Each palm follows its own forearm through the reload. This is the relative
    # rotation of the two forearms in the authored two-handed HawkAim pose.
    right_to_left = np.array([[.876709,.304977,-.371983],
                              [-.446482,.803683,-.393380],
                              [.178984,.510963,.840762]])
    support = on([0,.262,.033])
    left_grip = GRIP * [-1,1,1]
    elbow = np.array([.3666,1.1119,.03325])
    wrist_axis = unit(elbow-GRIP)
    theta = np.arange(12)*2*np.pi/12
    joint_section = np.stack((np.cos(theta),np.sin(theta)),axis=1)

    for left in (False,True):
        mesh.bone = 4 if left else 6
        def bind(points):
            neutral = on(points)
            return left_grip + (neutral-support)@right_to_left.T if left else neutral

        def finger(path, radii):
            points = bezier(*path,count=10)
            rod(mesh,bind(points),track(len(points),radii),"strap",UP,9)
            nail = bezier(points[-2],points[-1],points[-1]+(points[-1]-points[-2])*.64,
                          points[-1]+(points[-1]-points[-2])*.95+[0,0,-.005],count=5)
            rod(mesh,bind(nail),track(len(nail),[radii[-1]*1.10,radii[-1]*.91,.0008]),"ivory",FORWARD,9)

        # Tapered leather cuffs cover the existing wrist skin. Bronze lips
        # and an ochre binding separate the wrist from the dark folded wings.
        axis=wrist_axis*([-1,1,1] if left else [1,1,1])
        wrist=left_grip if left else GRIP
        cross=unit(np.cross(axis,[0,0,1]));normal=unit(np.cross(axis,cross))
        def cuff_ring(dist,rx,rz):
            return wrist+axis*dist+joint_section[:,:1]*rx*cross+joint_section[:,1:]*rz*normal
        levels=[(.038,.039,.036),(.044,.044,.038),(.052,.045,.039),(.071,.047,.042),
                (.111,.054,.048),(.122,.055,.048),(.128,.053,.047)]
        rings=[cuff_ring(*level) for level in levels]
        for k,finish in enumerate(("brass","cream","leather","strap","brass","gold")):
            mesh.loft(rings[k:k+2],finish,.26,(k==0,k==len(levels)-2))

        if left:
            centres=[(-.068,.227,.004),(-.057,.240,.002),(-.027,.249,.001),
                     (.004,.261,.002),(.022,.275,.010)]
            width=[.027,.036,.039,.036,.026]
            height=[.021,.027,.031,.028,.020]
            direction=np.array([.26,.96,0]);vertical=np.array([0,0,1])
        else:
            centres=[(-.013,-.052,.014),(.001,-.030,.006),(.017,-.017,.001),
                     (.031,-.008,-.003),(.036,.006,-.004)]
            width=[.027,.032,.037,.037,.031]
            height=[.026,.036,.045,.045,.036]
            direction=np.array([.63,-.77,0]);vertical=np.array([0,0,1])
        palm=[]
        for center,span,depth in zip(centres,width,height):
            palm.append(bind(center+joint_section[:,:1]*span*direction+joint_section[:,1:]*depth*vertical))
        mesh.loft(palm,["leather","strap","strap","feather","strap","leather"]*2,.16)

        if left:
            # The supporting palm cups the underside. Three bronze-scaled
            # digits reach up the visible outer face of the fore-end.
            for along,reach in ((.225,.060),(.252,.072),(.279,.065)):
                finger([(-.016,along,-.011),(.012,along-.006,-.033),
                        (.062,along+.002,-.011),(.043,along+.006,reach)],
                       [.015,.018,.014,.009])
            finger([(-.054,.235,.003),(-.070,.242,.031),
                    (-.056,.265,.067),(-.036,.283,.071)],[.015,.019,.014,.008])
        else:
            # The lower digits curl around the grip and the raised digit falls
            # just below the jade housing so the hand reads beside the stock.
            for altitude,along in ((-.029,-.009),(-.004,-.004),(.021,.001)):
                finger([(.035,along-.010,altitude),(.055,along+.013,altitude+.004),
                        (.036,along+.043,altitude+.002),(-.013,along+.027,altitude+.004)],
                       [.012,.015,.012,.0075])
            finger([(.020,-.035,.017),(.040,-.041,.049),
                    (.038,-.013,.067),(.020,.009,.067)],[.014,.018,.013,.008])
    mesh.bone=6


def rifle(mesh):
    mesh.bone = 6

    def hull(sections, finish, section=SECTION, hard=.58):
        rings = []
        for along, centre, width, height in sections:
            points = np.column_stack((section[:, 0]*width,
                                      np.full(len(section),along),
                                      centre+section[:, 1]*height))
            rings.append(on(points))
        mesh.loft(rings, finish, hard)

    def line(coords, width, finish, sides=10, normal=SIDE):
        points = bezier(*coords, count=21) if len(coords)==4 else np.asarray(coords)
        rod(mesh,on(points),track(len(points),width),finish,normal,sides)

    # Swept walnut cheek stock and a pale chipped butt plate echo the hawk's
    # curved beak. The butt sits below the face when the weapon is shouldered.
    hull([(-.316,.132,.047,.066),(-.303,.132,.050,.071),
          (-.263,.137,.052,.064),(-.216,.139,.045,.049),
          (-.160,.129,.037,.036),(-.082,.087,.032,.031),(-.026,.062,.031,.035)],
         ["walnut","strap","walnut","walnut","leather","walnut","strap","brass","walnut","walnut"])
    hull([(-.329,.132,.044,.062),(-.320,.133,.050,.068),(-.310,.132,.051,.069)],
         ["brass","edge","cream","ivory","edge","brass","strap","brass","strap","brass"])
    for sign in (-1,1):
        line([(sign*.051,-.273,.126),(sign*.052,-.235,.132),
              (sign*.043,-.171,.142),(sign*.034,-.107,.106)],[.002,.006,.004,.0009],"gold",8)

    # Split jade body with a broad upper comb and a recessed central channel.
    hull([(-.100,.083,.030,.028),(-.063,.085,.045,.042),
          (.016,.086,.047,.046),(.094,.090,.050,.043),(.158,.092,.044,.032),
          (.228,.092,.039,.026),(.285,.092,.035,.027)],
         ["teal","brass","steel","gunmetal","brass","teal","patina","gunmetal","patina","teal"])
    hull([(-.074,.124,.024,.008),(-.042,.132,.037,.012),
          (.101,.133,.038,.011),(.138,.123,.026,.008)],"brass")
    # A separate grip and a turquoise energy cell under the central housing
    # give the reload hand a clear destination between the two palms.
    line([(0,-.012,.066),(0,.003,.027),(0,-.004,-.025),(0,-.032,-.077)],
         [.022,.030,.024,.018],"leather",14)
    line([(0,-.033,-.081),(0,-.029,-.071)],[.021,.022],"brass",12)
    line([(0,.064,.061),(0,.092,-.028),(0,.047,-.057),(0,-.015,-.040)],
         [.004,.012,.008,.004],"brass",10)
    hull([(.063,.006,.024,.043),(.079,-.004,.031,.062),
          (.128,-.006,.034,.065),(.153,.010,.029,.047)],
         ["patina","copper","brass","brass","copper","patina","teal","gunmetal","teal","teal"])

    # A cutaway front saddle leaves a real gap under the coloured glass spine.
    hull([(.142,.053,.031,.014),(.202,.050,.038,.018),
          (.262,.051,.035,.019),(.322,.054,.038,.017),(.360,.068,.029,.012)],
         ["brass","patina","teal","teal","patina","brass","leather","leather","strap","leather"])
    # Faceted, ink-dark rails become finer toward the muzzle. The bright core
    # between them remains visible from the over-the-shoulder camera.
    round_section = np.column_stack((np.cos(np.arange(22)*2*np.pi/22),np.sin(np.arange(22)*2*np.pi/22)))
    hull([(.207,.093,.027,.026),(.245,.092,.033,.032),
          (.322,.092,.030,.030),(.521,.092,.022,.022),(.654,.092,.023,.022),
          (.706,.092,.031,.030)],"gunmetal",round_section,.12)
    for along, radius in ((.255,.034),(.360,.032),(.535,.028),(.650,.030)):
        hull([(along-.009,.092,radius*.91,radius*.91),(along-.004,.092,radius,radius),
              (along+.007,.092,radius,radius),(along+.010,.092,radius*.90,radius*.90)],
             "brass",round_section,.23)

    for sign in (-1,1):
        # Each swept flight-feather panel has separate antique edging and a
        # lighter quill. An incised gap separates the panel from the barrel.
        for along, length, rise, half_width in ((.028,.155,.047,.024),
                                               (.138,.151,.049,.019),
                                               (.247,.122,.043,.015)):
            q = bezier((sign*.040,along,.079),(sign*.058,along+.045,.075),
                       (sign*.061,along+.090,.087+rise),(sign*.044,along+length,.099+rise),23)
            qwidth=track(len(q),[.009,half_width,half_width*.72,.001])
            blade(mesh,on(q),qwidth,track(len(q),[.006,.010,.006,.0013]),UP,
                  ["gold","brass","teal","teal","edge","gunmetal","patina","brass"])
            line([(sign*.048,along+.012,.086),(sign*.065,along+.045,.088),
                  (sign*.063,along+.085,.092+rise*.7),(sign*.046,along+length-.009,.097+rise)],
                 [.0015,.0034,.003,.0007],"gold",7)
        line([(sign*.024,.351,.089),(sign*.041,.36,.101),(sign*.030,.52,.104),
              (sign*.027,.64,.092)],[.006,.013,.009,.002],"teal",9)
        line([(sign*.023,.389,.100),(sign*.031,.425,.105),(sign*.026,.535,.107),
              (sign*.026,.603,.096)],[.0015,.0034,.0025,.0007],"gem",8)

    # A winged sun jewel makes the rear sight identifiable at gameplay scale.
    jewel = np.array([[1,0],[.64,.75],[0,1],[-.64,.75],[-1,0],[-.61,-.74],[0,-1],[.61,-.74]])
    hull([(-.052,.150,.022,.026),(-.043,.156,.032,.034),
          (-.027,.155,.031,.034),(-.019,.150,.020,.024)],"gold",jewel)
    hull([(-.060,.155,.016,.019),(-.055,.156,.021,.025),
          (-.049,.155,.021,.025)],"gem",jewel,.85)
    # Petalled prow encloses a recessed luminous pupil; the nose plane itself
    # contains the exact socket used by traces and the flash.
    hull([(.655,.092,.030,.030),(.675,.092,.049,.047),
          (.704,.092,.054,.052),(.730,.092,.045,.044),(.751,.092,.042,.041)],
         "teal",round_section,.30)
    ring=[]
    for along,radius in ((.742,.043),(.752,.046),(.758,.042),(.758,.028),(.747,.024)):
        ring.append(on(np.column_stack((round_section[:,0]*radius,np.full(22,along),.092+round_section[:,1]*radius))))
    for i,finish in enumerate(("brass","gold","edge","gunmetal")):
        mesh.loft(ring[i:i+2],finish,.25,(False,False))
    hull([(.746,.092,.023,.023),(.748,.092,.023,.023)],"gem",round_section,.24)
    hawk_hands(mesh)
    hawk_sleeves(mesh)
