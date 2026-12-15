"""Shared, metre-scale glove topology in relaxed open-hand coordinates.

U points toward the thumb, V goes from wrist to fingertips, W faces the palm.
Section widths, knuckle positions and pad profiles below are in millimetres.
"""
from math import cos, sin, pi, sqrt


# Four adjoining knuckle bays. The ulnar edge and little finger sit lower.
FINGERS = (
    ('pinky', -38, -21, 74, 54, -.16, 7.1),
    ('ring', -21, -2, 82, 70, -.065, 8.1),
    ('middle', -2, 18, 85, 79, .025, 8.7),
    ('index', 18, 38, 81, 70, .135, 8.4),
)
FRACTIONS = (0, .45, .73, 1)
HAND_SCALE = 1.13


def _fit_proportions(point, finger_weight):
    # Give the grip more reach in the palm plane. Keep the heel substantial
    # and take volume out of the central palm and thumb mound.
    u, v, w = point
    wrist = max(0., min(1., 1-v/.027))
    palm_depth = .76 + .16*wrist
    depth = palm_depth + (1.04-palm_depth)*finger_weight
    return u*HAND_SCALE, v*HAND_SCALE, w*depth


def _finger_point(finger, t):
    _, left, right, v, length, spread, _ = finger
    return ((left + right) / 2 + spread * length * t,
            v + t * length, 1.6 * t + 3.2 * t * t)


def _thumb_point(t):
    # Positive W is palm-facing. Carry the first joint over the thenar pad.
    return (28 + 33 * t, 40 + 28 * t + 6 * t * t, 11 + 18 * t - 2 * t * t)


def rest_joints():
    chains = {f[0]: [_finger_point(f, t) for t in FRACTIONS] for f in FINGERS}
    chains['thumb'] = [_thumb_point(t) for t in FRACTIONS]
    return {name: [_fit_proportions(tuple(x / 1000 for x in p), min(1., i)) for i,p in enumerate(points)]
            for name, points in chains.items()}


def _blend(a, b, t):
    t = min(1., max(0., t))
    if t == 0: return {a: 1.}
    if t == 1: return {b: 1.}
    return {a: 1 - t, b: t}


def _digit_weights(name, t):
    if name == 'thumb' and t < .39:
        # Share the web deformation with the palm until the first free ring.
        s = t / .39
        return _blend('palm', 'thumb0', s*s*(3-2*s))
    for a, b, center, span in [('palm', name+'0', .035, .11),
                                (name+'0', name+'1', .45, .08),
                                (name+'1', name+'2', .73, .07)]:
        if t < center + span:
            return _blend(a, b, (t-center+span)/(2*span))
    return {name+'2': 1.}


def canonical_hand():
    verts, faces, weights = [], [], []

    def vertex(position, binding):
        verts.append(tuple(x / 1000 for x in position))
        weights.append(binding)
        return len(verts)-1

    def connect(loop, following):
        for i, index in enumerate(loop):
            j = (i+1) % len(loop)
            faces.append((index, loop[j], following[j], following[i]))

    # A closed wrist and eight transverse palm sections; front and back carry
    # separate profiles so the heel, thumb mound and hollow form one surface.
    sections = [
        (-14, -22, 24, 12.8, 12.0), (0, -22.5, 24, 12.0, 11.4),
        (13, -25, 27, 13.2, 11.9), (22, -28.5, 30, 14.7, 12.1),
        (34, -33, 33, 15.2, 12.0), (46, -36.5, 36, 14.1, 11.8),
        (57, -38.5, 38, 12.4, 11.2), (69, -39, 38.7, 10.2, 10.4),
        (81, -38, 38, 8.3, 8.5)]
    bay = [f[1] + (f[2]-f[1])*j/4 for f in FINGERS for j in range(4)] + [38]
    # Knuckles form an arc across the four rays, including the recessed webs.
    web_v = (72, 78, 83, 83, 78)
    rings = []
    for row, (v, left, right, front, back) in enumerate(sections):
        sides = [[], []]
        for j, x in enumerate(bay):
            digit = min(j // 4, 3)
            frac = (j - digit*4)/4
            u = left + (right-left)*(x+38)/76
            transverse = 2*(u-left)/(right-left)-1
            # Rounded rather than rectangular sides. Thenar and hypothenar pads
            # rise towards the sides, leaving a slight central concavity.
            profile = sqrt(max(.13, 1 - .86 * transverse**2))
            pad = 3.4 * sin(pi * min(1, max(0,v/86))) * (
                1.4 * max(0,1-abs(transverse-.45)*2.3)
                + max(0,1-abs(transverse+.56)*2.6) - .45)
            v_tip = ((1-frac)*web_v[digit] + frac*web_v[digit+1]
                     + (FINGERS[digit][3]-(web_v[digit]+web_v[digit+1])/2)*sin(pi*frac))
            vv = v + max(0.,(v-30)/51)*(v_tip-81)
            wave = sin(pi*frac)
            upper = front*profile+pad
            lower = -back*profile
            # The palm side stays full over the ball of the thumb. Reduce
            # the abrupt edge where the radial wall becomes the thumb web.
            if row in (3,4,5,6):
                upper += (2.,5.,5.,2.)[row-3] * max(0,transverse)**2
                # Round the palm into the base of the thumb across the web.
                upper += (1.,3.,3.,1.)[row-3] * max(0.,1-abs(j-14)/4)
            if row >= 7:
                mix = .26 if row == 7 else .84
                upper += mix * (2.9 + 4.7*wave - upper)
                lower += mix * (-3.3 - 5.4*wave - lower)
            bind = _blend('wrist','palm',(v+4)/28)
            for k, w in enumerate((upper, lower)):
                sides[k].append(vertex((u,vv,w), bind))
        if row:
            for i in range(16):
                for k in (0,1):
                    # Leave the thumb socket on the palmar sheet. The dorsal
                    # sheet and the radial edge continue past it uninterrupted.
                    if k == 0 and 4 <= row <= 6 and 12 <= i < 16:
                        continue
                    prev = rings[-1][k]
                    faces.append((prev[i],prev[i+1],sides[k][i+1],sides[k][i]))
            for i in (0,16):
                faces.append((rings[-1][0][i],rings[-1][1][i],sides[1][i],sides[0][i]))
        rings.append(sides)
    for i in range(16):
        a,b=rings[0]
        faces.append((a[i],b[i],b[i+1],a[i+1]))

    def extrude_digit(name, start, point_at, radius, is_thumb=False):
        # Alternating slight swellings and constrictions suggest the joints without
        # putting gaps in the glove. The final rings turn into a domed fingertip.
        loop = start
        half = len(start)//2
        profile = [(.09,1.04,1.04),(.23,.99,.97),
                (.39,.92,.91),(.46,.99,.95),(.53,.92,.89),
                (.65,.84,.83),(.73,.90,.86),(.81,.84,.80),
                (.90,.77,.78),(.955,.66,.70),(.989,.41,.47)]
        if is_thumb:
            # A broad web narrows through the proximal segment into a rounded pad.
            profile = [(.09,1.32,1.25),(.23,1.26,1.20),(.39,1.14,1.10),
                       (.46,1.07,1.03),(.53,1.00,.97),(.65,.91,.89),
                       (.73,.85,.84),(.81,.79,.80),(.90,.72,.75),
                       (.955,.59,.65),(.989,.36,.43)]
        for t, width, thickness in profile:
            # The thumb emerges from a long opening over the thenar pad.
            # Blend towards its first free cross-section beyond the web;
            # a complete cylindrical ring inside the palm would fold back.
            free_t = max(.39,t) if is_thumb else t
            mid = point_at(free_t)
            a,b = point_at(free_t-.005),point_at(free_t+.005)
            dx,dy=b[0]-a[0],b[1]-a[1]
            norm=sqrt(dx*dx+dy*dy)
            # Start at the pinky side of fingers or the proximal side of thumb.
            lateral = ((-dy/norm,dx/norm) if is_thumb else (dy/norm,-dx/norm))
            following=[]
            for side in (0,1):
                for j in (range(half) if side==0 else reversed(range(half))):
                    angle = pi*(j+.5)/half
                    offset = -radius*width*cos(angle)
                    w = radius*thickness*(.84 if side==0 else -.79)*sin(angle)
                    p = (mid[0]+lateral[0]*offset, mid[1]+lateral[1]*offset, mid[2]+w)
                    if is_thumb and t<free_t:
                        base = verts[start[len(following)]]
                        blend = t/free_t
                        p = tuple(1000*x*(1-blend)+y*blend for x,y in zip(base,p))
                    following.append(vertex(p, _digit_weights(name,t)))
            connect(loop, following)
            loop = following
        tip = vertex(point_at(1), {name+'2': 1.})
        for i,index in enumerate(loop):
            faces.append((index,loop[(i+1)%len(loop)],tip))

    for i,f in enumerate(FINGERS):
        front,back=rings[-1]
        root = front[4*i:4*i+5] + back[4*i:4*i+5][::-1]
        extrude_digit(f[0],root,lambda t: _finger_point(f,t),f[6])
    # Carry the web all the way to the palm silhouette. Walk the full
    # boundary so the old outer strip cannot form a ledge beside the thumb.
    thumb_root = ([rings[3][0][j] for j in (14,13)]
                  + [rings[i][0][12] for i in range(3,7)]
                  + [rings[6][0][j] for j in (13,14,15)]
                  + [rings[i][0][16] for i in range(6,2,-1)]
                  + [rings[3][0][15]])
    extrude_digit('thumb',thumb_root,_thumb_point,10.9,True)
    verts = [_fit_proportions(p, 1-bind.get('palm',0)-bind.get('wrist',0)) for p,bind in zip(verts,weights)]
    used = sorted({i for f in faces for i in f})
    remap = {old:new for new,old in enumerate(used)}
    oriented = _orient(verts,faces)
    return ([verts[i] for i in used], [tuple(remap[i] for i in f) for f in oriented],
            [weights[i] for i in used])


def _orient(verts,faces):
    # The mirrored loft patches have different construction order. Orient the
    # connected shell consistently before exposing it to either renderer.
    neighbors = {}
    for i, face in enumerate(faces):
        for a,b in zip(face,face[1:]+face[:1]):
            neighbors.setdefault((min(a,b),max(a,b)),[]).append((i,a<b))
    flips = {0:False}
    todo=[0]
    while todo:
        i=todo.pop()
        face=faces[i]
        for a,b in zip(face,face[1:]+face[:1]):
            for other, forward in neighbors[(min(a,b),max(a,b))]:
                if other not in flips:
                    flips[other]=flips[i] ^ (forward==(a<b))
                    todo.append(other)
    oriented=[tuple(reversed(f)) if flips[i] else f for i,f in enumerate(faces)]
    volume=0
    for f in oriented:
        a=verts[f[0]]
        for j in range(1,len(f)-1):
            b,c=verts[f[j]],verts[f[j+1]]
            volume+=(a[0]*(b[1]*c[2]-b[2]*c[1])+a[1]*(b[2]*c[0]-b[0]*c[2])+a[2]*(b[0]*c[1]-b[1]*c[0]))
    return [tuple(reversed(f)) for f in oriented] if volume<0 else oriented
