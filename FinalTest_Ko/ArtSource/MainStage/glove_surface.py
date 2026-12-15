"""Pose a shared, continuous glove mesh on the existing Stage01 animation guides."""
from math import copysign, cos, pi, sin, sqrt
from collections import defaultdict
import bpy
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from hand_anatomy import canonical_hand, rest_joints


def endpoints(obj):
    z = [v.co.z for v in obj.data.vertices]
    return [obj.matrix_world @ Vector((0, 0, h)) for h in (min(z), max(z))]


def path_sample(path, t):
    lengths = [(b-a).length for a, b in zip(path, path[1:])]
    dist = sum(lengths) * t
    for i, length in enumerate(lengths):
        if dist <= length and length > 0:
            return path[i].lerp(path[i+1], dist/length)
        dist -= length
    return path[-1].copy()


def f30_finger_arc(rest, root, digit):
    # Lay the proximal phalanx below the bevel before turning up the side.
    # Stagger the knuckles so long central fingers do not crowd the index.
    a, b, c = [(q-p).length for p,q in zip(rest,rest[1:])]
    outer_knuckle = {'index':.041, 'middle':.051, 'ring':.053, 'pinky':.045}[digit] - .0054
    rise = .003
    sideways = min(outer_knuckle-root.x, .98*a)
    advance = sqrt(max(0., a*a-sideways*sideways-rise*rise))
    knuckle = root + Vector((sideways,-advance,rise))
    side = .0391
    dx = side-knuckle.x
    middle = knuckle + Vector((dx,-.16*b,sqrt(max(0., b*b-dx*dx-(.16*b)**2))))
    tip = middle + Vector((-.001,-.10*c,sqrt(max(0., c*c-.001**2-(.10*c)**2))))
    return [root,knuckle,middle,tip]


def seat_on_f30(point):
    # Cross section of the bevelled F-30 handguard (Blender X/Z). Compress
    # just the leather touching it, including the turn around either corner.
    if not .125 < -point.y < .351:
        return
    x, h = point.x, point.z-.018
    dx, dh = abs(x)-.0256, abs(h)-.034
    normal = Vector((max(dx,0.), max(dh,0.)))
    distance = normal.length + min(max(dx,dh),0.) - .005
    corner = dx > 0 and dh > 0
    clearance = .0008 if corner else (.00008 if dh > dx and h < 0 else .00025)
    if distance >= clearance:
        return
    if normal.length_squared:
        normal.normalize()
    else:
        normal = Vector((1.,0.) if dx > dh else (0.,1.))
    point.x += (1 if x >= 0 else -1)*normal.x*(clearance-distance)
    point.z += (1 if h >= 0 else -1)*normal.y*(clearance-distance)


def bend_digit(source, path, base, basis):
    # Preserve all three phalanx lengths. Seed the solve with the authored curl
    # so a fingertip can find its prop contact without straightening the knuckle.
    lengths = [(b-a).length for a, b in zip(source, source[1:])]
    joints = [path_sample(path, sum(lengths[:i])/sum(lengths)) for i in range(4)]
    for _ in range(12):
        joints[-1] = path[-1].copy()
        for i in (2, 1, 0):
            joints[i] = joints[i+1] + (joints[i]-joints[i+1]).normalized()*lengths[i]
        joints[0] = base.copy()
        for i in range(3):
            joints[i+1] = joints[i] + (joints[i+1]-joints[i]).normalized()*lengths[i]
    frames = []
    orientation = basis.copy()
    for i in range(3):
        # Parallel-transport the cross section around each hinge.
        old_axis = orientation @ (source[i+1]-source[i])
        turn = old_axis.rotation_difference(joints[i+1]-joints[i]).to_matrix()
        orientation = turn @ orientation
        frames.append((joints[i] - orientation @ source[i], orientation.copy()))
    return frames, joints


def replace_mesh(obj, vertices, faces):
    mesh = obj.data
    obj.modifiers.clear()
    mesh.clear_geometry()
    inverse = obj.matrix_world.inverted()
    mesh.from_pydata([inverse @ p for p in vertices], [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()


def tube_mesh(obj, rings):
    count = len(rings[0])
    faces = [tuple(reversed(range(count)))]
    for i in range(len(rings)-1):
        for j in range(count):
            k = (j+1)%count
            faces.append((i*count+j, i*count+k, (i+1)*count+k, (i+1)*count+j))
    faces.append(tuple(range((len(rings)-1)*count, len(rings)*count)))
    replace_mesh(obj, sum(rings, []), faces)


def sleeve(parts, origin, axes, rifle_support=False):
    u, v, w = axes
    jacket = parts['jacket forearm']
    elbow = endpoints(jacket)[-1]
    # The stitched cuff begins below the wrist crease and the sleeve flares
    # toward the elbow. The wrist opening shares the hand's cross section.
    def ring(center, width, depth, across=u, thick=w):
        points = []
        for i in range(12):
            x, y = cos(2*pi*i/12), sin(2*pi*i/12)
            if rifle_support:
                # Match the flatter oval of the glove heel at the cuff opening.
                x, y = copysign(abs(x)**.67,x), copysign(abs(y)**.67,y)
            points.append(center + across*(width*x) + thick*(depth*y))
        return points
    cuff_end = origin-v*.018
    # Place the cuff pivot inside the seam, including in the exported FBX.
    cuff = parts['cuff']
    cuff.location = (cuff_end+origin)*.5
    cuff.rotation_euler = (0,0,0)
    bpy.context.view_layer.update()
    direction = (elbow-cuff_end).normalized()
    broad = (u-u.dot(direction)*direction).normalized()
    thin = direction.cross(broad).normalized()
    if thin.dot(w)<0: thin.negate()
    if rifle_support:
        cuff_outer = ring(cuff_end,.030,.017)
        tube_mesh(cuff,[ring(origin-v*.002,.0295,.016),ring(origin-v*.005,.030,.0165),cuff_outer])
        # Continue the wrist tangent down and back towards the player.
        sections = []
        cuff_weights = []
        for t in (0,.12,.25,.40,.58,.78,1.):
            centre = cuff_end - v*(.44*t)
            sections.append(ring(centre,.030+.020*t,.017+.024*t))
            cuff_weights.append(1-t*t*(3-2*t))
        tube_mesh(jacket,sections)
    else:
        cuff_outer = ring(cuff_end,.031,.021)
        tube_mesh(cuff,[ring(origin-v*.002,.0285,.0195),ring(origin-v*.004,.030,.0205),cuff_outer])
        near = cuff_end-v*.045
        tube_mesh(jacket,[cuff_outer,ring(near,.033,.024),
                          ring(near.lerp(elbow,.52),.043,.035,broad,thin),ring(elbow,.050,.041,broad,thin)])
        cuff_weights = (1., .86, .30, 0.)
    while jacket.data.uv_layers:
        jacket.data.uv_layers.remove(jacket.data.uv_layers[0])
    layer = jacket.data.uv_layers.new(name='Cuff movement')
    # The opening moves with the cuff, fading to the elbow.
    for loop in jacket.data.loops:
        layer.data[loop.index].uv = (cuff_weights[loop.vertex_index//12], 0.)


def dorsal_panel(pad, vertices, faces, origin, basis):
    # Sample the actual dorsum so the leather reinforcement follows its contour.
    surf = BVHTree.FromPolygons(vertices, faces)
    outer = [(-.018,.029),(-.010,.023),(.008,.024),(.019,.032),
             (.023,.054),(.015,.064),(-.005,.067),(-.023,.058),(-.024,.040)]
    uv_center = Vector((0,.045))
    rings = []
    for scale, lift in [(1,.00035),(.87,.0014),(.45,.0019)]:
        ring = []
        for uv in outer:
            u, v = uv_center.lerp(Vector(uv),scale)
            normal = basis.col[2]
            start = origin + basis @ Vector((u,v,-.065))
            hit = surf.ray_cast(start,normal,.1)[0]
            ring.append((hit if hit is not None else start+normal*.052)-normal*lift)
        rings.append(ring)
    # A shallow, closed appliqué avoids a coplanar backing across a curved palm.
    tube_mesh(pad, rings)


def sculpt_glove(prefix, kind, coord, glove):
    cradle = prefix == 'Left support' and kind != 'Pistol'
    rifle_support = cradle and kind == 'Rifle'
    parts = {o.name[len(prefix)+1:]:o for o in bpy.context.scene.objects
             if o.name.startswith(prefix+' ')}
    guides = sorted((o for o in parts.values() if o.data.materials[0] == glove),key=lambda o:o.name)
    indices = {o:i for i,o in enumerate(guides)}
    rest = {digit:[Vector(p) for p in chain] for digit,chain in rest_joints().items()}
    pistol = 'finger return' in parts
    digits = ('index','middle','ring','pinky')
    paths, drivers = {}, {}
    for i, digit in enumerate((*digits,'thumb')):
        if digit=='thumb':
            names = (['thumb base','thumb'] if cradle else
                     ['thumb','thumb distal'] if 'thumb distal' in parts else ['thumb'])
        elif i==0 and ('index base' in parts or not (pistol or cradle)):
            names = ['index base','index bend','trigger index'] if pistol else ['trigger index']
        else:
            four = cradle or (pistol and prefix=='Right')
            suffix = '' if i==int(not four) else '.%03d'%(i-int(not four))
            segments = (['finger base','finger under','fingertip'] if cradle else
                        ['finger proximal','finger curled','fingertip','finger return'] if pistol else
                        ['finger proximal','finger curled'])
            names = [n+suffix for n in segments]
        objects = [parts[n] for n in names]
        paths[digit] = [endpoints(objects[0])[0]] + [endpoints(o)[1] for o in objects]
        if kind == 'Rifle' and not cradle:
            for point in paths[digit]:
                point.x *= .85
        # Match the three canonical phalanges to their corresponding animation drivers.
        drivers[digit] = [objects[round(i*(len(objects)-1)/2)] for i in range(3)]

    # First align the MCP row and palm plane, then curl each digit separately.
    if cradle:
        forward = Vector((.758,0,.652) if rifle_support else (.63,.515,.577)).normalized()
        across = Vector((-forward.z,0,forward.x)).normalized()
        axes = [coord(across),coord(forward),coord(across.cross(forward))]
    else:
        side = 1 if prefix=='Right' else -1
        axes = [coord((0,.978,-.21)),coord((0,.21,.978)),coord((-side,0,0))]
    axes = [axis.normalized() for axis in axes]
    basis = Matrix(axes).transposed()
    origin = sum((paths[d][0] - basis @ rest[d][0] for d in digits),Vector())/4
    wrist_origin, wrist_basis = origin, basis
    if rifle_support:
        # The F-30 handguard is 61.2 mm wide. Its flat underside is 21 mm
        # below the weapon axis. Plant the palm and keep the wrist in its plane.
        # Turn the palm towards the forearm around the same contact patch.
        origin = coord((-.01065,-.029,.1862)) - axes[1]*.056
        # From the player's view the sleeve enters from the bottom of the
        # frame. Pivot the heel below the planted palm and let its existing
        # wrist/palm weights blend this approach into the contact surface.
        approach = coord((.49,.54,.80)).normalized()
        turn = axes[1].rotation_difference(approach).to_matrix()
        wrist_basis = turn @ basis
        pivot = Vector((0,.027,0))
        wrist_origin = origin + basis @ pivot - wrist_basis @ pivot
    frames = {'palm':(origin,basis),'wrist':(wrist_origin,wrist_basis)}
    bindings = {'palm':parts['palm'],'wrist':parts['wrist']}
    for d,path in paths.items():
        root = origin + basis @ rest[d][0]
        if cradle and d=='thumb':
            root.z += .004
            reach = sum((b-a).length for a,b in zip(rest[d],rest[d][1:]))
            # Put the target a full thumb length away to keep the joints extended.
            if rifle_support:
                root.x += .0012
                slide = coord((0., .23, 1.)).normalized()
                offset = -.0366 - root.x
                tip = root + Vector((offset,0,0)) + slide*sqrt(reach**2-offset**2)
            else:
                tip = Vector((-.040,root.y,-.029))
                tip.y -= sqrt(max(0.,reach**2-(tip-root).length_squared))
            path = [root, tip]
        elif rifle_support:
            path = f30_finger_arc(rest[d],root,d)
        if pistol and d=='thumb':
            if prefix=='Right':
                # The support thumb stays along the outside of the handle.
                path = [root, coord((.031,-.029,-.050)),
                        coord((.032,-.025,-.028)), coord((.029,-.025,-.006))]
            else:
                # Lead the opposing thumb behind the raked backstrap. A direct
                # span from one side to the other would disappear inside it.
                path = [root, coord((-.023,-.022,-.054)),
                        coord((.003,-.019,-.054)), coord((.023,-.015,-.047))]
        if pistol and d != 'thumb':
            # A shorter digit finishes earlier on the same curved grip surface.
            # Aiming directly for an unreachable endpoint would cut across it.
            arc = sum((b-a).length for a,b in zip(path,path[1:]))
            reach = sum((b-a).length for a,b in zip(rest[d],rest[d][1:]))
            if arc > reach:
                end = path_sample(path,reach/arc)
                length = 0
                for j in range(len(path)-1):
                    length += (path[j+1]-path[j]).length
                    if length >= reach:
                        path = path[:j+1] + [end]
                        break
        chain, joints = bend_digit(rest[d],path,root,basis)
        if cradle and d=='thumb':
            # Reload reads two animated spans plus their endpoint. Keep the
            # guide pivots registered to the same joints as the visible glove.
            for driver, a, b in [(parts['thumb base'],joints[0],joints[2]),
                                 (parts['thumb'],joints[2],joints[3])]:
                driver.location = (a+b)*.5
                driver.rotation_euler = (b-a).to_track_quat('Z','Y').to_euler()
            parts['thumb end'].location = joints[-1]
        if not cradle and d=='thumb':
            parts['thumb'].location = (joints[0]+joints[1])*.5
            if 'thumb distal' in parts:
                parts['thumb distal'].location = (joints[1]+joints[3])*.5
                parts['thumb end'].location = joints[-1]
        if d != 'thumb' and (cradle or pistol):
            for i, driver in enumerate(drivers[d]):
                driver.location = (joints[i]+joints[i+1])*.5
                driver.rotation_euler = (joints[i+1]-joints[i]).to_track_quat('Z','Y').to_euler()
        if d != 'thumb' and cradle:
            suffix = '' if d=='index' else '.%03d'%digits.index(d)
            parts['finger end'+suffix].location = joints[-1]
        elif pistol and d!='thumb' and (prefix=='Right' or d!='index'):
            number = digits.index(d) - int(prefix!='Right')
            suffix = '.%03d'%number if number else ''
            parts['finger end'+suffix].location = joints[-1]
            parts['finger curled'+suffix].location = joints[1]
        for i,frame in enumerate(chain):
            frames[d+str(i)] = frame
            bindings[d+str(i)] = drivers[d][i]

    points, faces, influences = canonical_hand()
    positions, weights = [], []
    for point, influence in zip(points,influences):
        vertex = Vector(point)
        posed = Vector()
        mix = defaultdict(float)
        for name, weight in influence.items():
            shift, rot = frames[name]
            posed += (shift + rot @ vertex)*weight
            mix[indices[bindings[name]]] += weight
        if rifle_support and influence.get('palm',0) > 0 and vertex.z > 0:
            # Compress the palm-facing leather over the flat contact patch.
            # Feather into the free heel and into the handguard's bevel.
            side = max(0.,min(1.,(.0296-abs(posed.x))/.008))
            heel = max(0.,min(1.,(vertex.y-.023)/.012))
            amount = side*heel*influence['palm']
            posed.z += (-.02108-posed.z)*amount
        if rifle_support:
            seat_on_f30(posed)
        positions.append(posed)
        strongest = sorted(mix.items(), key=lambda item:-item[1])[:3]
        total = sum(weight for _,weight in strongest)
        uv = [(index+.25,weight/total) for index,weight in strongest]
        weights.append((uv+[(.25,0)]*2)[:3])
    mesh=bpy.data.meshes.new(prefix+' leather')
    skin=bpy.data.objects.new('Glove surface '+prefix,mesh)
    bpy.context.collection.objects.link(skin)
    replace_mesh(skin,positions,faces)
    mesh.materials.append(glove)
    for face in mesh.polygons: face.use_smooth=False
    for i in range(3):
        layer=mesh.uv_layers.new(name='Influence'+str(i))
        for loop in mesh.loops:
            layer.data[loop.index].uv=weights[loop.vertex_index][i]
    sleeve(parts,wrist_origin,[wrist_basis.col[i] for i in range(3)],rifle_support)
    dorsal_panel(parts['knuckle pad'],positions,faces,origin,basis)
    parts['wrist'].location=wrist_origin
    for guide in guides:
        guide.hide_set(True)
        guide.hide_render=True
    print('Anatomical glove:',prefix,len(positions),'vertices')
