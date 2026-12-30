# Draws the VitaGrade icon, a balloon heart as a toolbox: blender -b --factory-startup -P VitaGrade.py -- C:\full\path\out.png 1024 128
# Optional environment variables: STRAP=1 (navy strap above the buckle), GRID=.03 (faster draft), ROT=0,-3,-10 (turn), CAM=4 (camera height)
import bpy, sys, os
from math import sin, cos, pi, sqrt, radians, exp
from mathutils import Vector
out, size, samples = sys.argv[sys.argv.index('--') + 1:][:3]
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
sc = bpy.context.scene

def lin(h):
    return [((c / 12.92) if c <= .04045 else ((c + .055) / 1.055) ** 2.4) for c in (int(h[i:i+2], 16) / 255 for i in (0, 2, 4))] + [1]
def mat(name, col, rough=.45, coat=0, sss=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = lin(col); b.inputs['Roughness'].default_value = rough
    b.inputs['Specular IOR Level'].default_value = .5 if coat else .28; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .12
    if sss: b.inputs['Subsurface Weight'].default_value = sss; b.inputs['Subsurface Radius'].default_value = (.3, .15, .05)
    return m
def mesh(name, v, f, m, solid=0, sub=2, offset=0, bevel=0):
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.update(); o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o); me.materials.append(m)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(); bpy.ops.object.mode_set(mode='OBJECT')
    o.select_set(False)
    if solid: s = o.modifiers.new('s', 'SOLIDIFY'); s.thickness = solid; s.offset = offset
    if bevel: b = o.modifiers.new('b', 'BEVEL'); b.width = bevel; b.segments = 4; b.limit_method = 'ANGLE'; b.angle_limit = radians(50)
    if sub: s = o.modifiers.new('u', 'SUBSURF'); s.levels = s.render_levels = sub
    for p in me.polygons: p.use_smooth = True
    return o
def tube(name, pts, r, m, radii=None):
    c = bpy.data.curves.new(name, 'CURVE'); c.dimensions = '3D'; c.bevel_depth = r; c.bevel_resolution = 6; c.use_fill_caps = True; c.resolution_u = 16
    s = c.splines.new('NURBS'); s.points.add(len(pts)-1); s.use_endpoint_u = True; s.order_u = 4
    for i, p in enumerate(pts): s.points[i].co = (*p, 1); s.points[i].radius = radii[i] if radii else 1
    o = bpy.data.objects.new(name, c); sc.collection.objects.link(o); c.materials.append(m); return o
def group(name, objs, loc, rot, scale=1):
    e = bpy.data.objects.new(name, None); sc.collection.objects.link(e); e.location = loc; e.rotation_euler = [radians(a) for a in rot]; e.scale = (scale,)*3
    for o in objs: o.parent = e
    return e
RED = mat('red', 'e3122b', .42); NAVY = mat('navy', '2b3146', .45); SEAM = mat('seam', '10121c', .6); STEEL = mat('steel', 'b9b2b0', .46); STEEL.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value = .7
def sheen(m, col, shine, rough):    # dark satin of the OpusGrade handle: a broad soft sheen on top, no pale rim
    n, l = m.node_tree.nodes, m.node_tree.links; a = n.new('ShaderNodeAddShader'); d = n.new('ShaderNodeBsdfDiffuse'); g = n.new('ShaderNodeBsdfAnisotropic')
    d.inputs['Color'].default_value = lin(col); g.inputs['Color'].default_value = lin(shine); g.inputs['Roughness'].default_value = rough
    l.new(d.outputs[0], a.inputs[0]); l.new(g.outputs[0], a.inputs[1]); geo, sep, ramp, mix, low = [n.new('ShaderNode' + k) for k in ('NewGeometry', 'SeparateXYZ', 'MapRange', 'MixShader', 'BsdfDiffuse')]
    ramp.inputs[1].default_value, ramp.inputs[2].default_value = -.75, .05; low.inputs['Color'].default_value = lin('34373f')     # undersides fade to near black
    l.new(geo.outputs['Normal'], sep.inputs[0]); l.new(sep.outputs['Z'], ramp.inputs[0]); l.new(ramp.outputs[0], mix.inputs[0])
    l.new(low.outputs[0], mix.inputs[1]); l.new(a.outputs[0], mix.inputs[2]); l.new(mix.outputs[0], n['Material Output'].inputs['Surface'])
sheen(NAVY, '151d2f', '4b4e57', .46)     # same values, light and undersides in LudoGrade.py and VitaGrade.py, matched to OpusGrade

# Heart case: a soft distance field, cut into lid and body, turned into meshes
import os
import numpy as np, openvdb
H = float(os.environ.get('GRID', '.02')); lo = np.array([-2.1, -1.4, -2.1]); n = tuple(int(s/H) for s in (4.2, 2.8, 4.0))
X, Y, Z = np.meshgrid(*[lo[i] + H*np.arange(n[i]) for i in range(3)], indexing='ij')
def join(a, b, k): h = np.clip(.5 + .5*(b - a)/k, 0, 1); return b*(1 - h) + a*h - k*h*(1 - h)
def both(a, b, k): return -join(-a, -b, k)
def perfect(c, R, big, turn, tip, zc):   # flat heart from circle arcs: bumps (c, R) that run on to turn degrees below their widest point, then sides (big), round tip
    k = radians(turn); xb, zb = c - (big - R)*cos(k), (big - R)*sin(k); Rb = big - tip; low = sqrt(Rb**2 - xb**2) - zb; h = low
    def f(x, z):
        x = np.abs(x); z = z - zc; L = np.maximum(np.sqrt((x - xb)**2 + (z - zb)**2), 1e-6)
        side = np.where((xb + Rb*(x - xb)/L < 0) & (L > Rb), np.sqrt(x**2 + (z + low)**2), L - Rb) - tip
        steep = (zb - z)*cos(k) > (x - xb)*sin(k)
        return np.where((z < 0) & steep, side, join(np.sqrt((x - c)**2 + z**2) - R, np.sqrt((x + c)**2 + z**2) - R, .12))
    q = np.linspace(0, 2*pi, 900, endpoint=False); m = zc - .3*h; near, far = np.zeros(900), np.full(900, 3.*R + h)
    for _ in range(40):
        s = (near + far)/2; inside = f(s*np.sin(q), m + s*np.cos(q)) < 0; near, far = np.where(inside, s, near), np.where(inside, far, s)
    x, z = X[:, 0, :], Z[:, 0, :]; best = np.full(x.shape, 1e9)
    for px, pz in zip(near*np.sin(q), m + near*np.cos(q)): np.minimum(best, (x - px)**2 + (z - pz)**2, out=best)
    return (np.sqrt(best)*np.where(f(x, z) < 0, -1, 1))[:, None, :]
def solid(d, half, r):      # gives the flat shape a thickness with round edges
    a, b = d + r, np.abs(Y) - half + r
    return np.sqrt(np.maximum(a, 0)**2 + np.maximum(b, 0)**2) + np.minimum(np.maximum(a, b), 0) - r
def box(c, h, r):
    q = [np.abs(v - c[i]) - h[i] + r for i, v in enumerate((X, Y, Z))]
    return np.sqrt(sum(np.maximum(v, 0)**2 for v in q)) + np.minimum(np.maximum(np.maximum(q[0], q[1]), q[2]), 0) - r
def skin(name, d, m):
    g = openvdb.FloatGrid(1.0); g.copyFromArray(d.astype(np.float32)); v, q = g.convertToQuads(0.0)
    o = mesh(name, [tuple(p) for p in (v*H + lo).tolist()], [tuple(f) for f in q.tolist()], m, sub=0)
    s = o.modifiers.new('sm', 'SMOOTH'); s.factor = .5; s.iterations = int(.0048/H**2); return o
def balloon(d, thick):      # blows the flat shape up like a balloon: full round lobes, no edge and no ridge
    d = d[:, 0, :]; inside = d < 0; u = np.zeros_like(d)
    around = lambda v: (np.roll(v, 1, 0) + np.roll(v, -1, 0) + np.roll(v, 1, 1) + np.roll(v, -1, 1))/4
    for _ in range(int(3.2/H**2)): u = np.where(inside, around(u) + H*H/4, 0)
    deep = d < -4*H; w = np.where(deep, u/np.maximum(-d, H), 0); w = np.where(deep, w, w[deep].min())
    for _ in range(400): w = np.where(deep, w, around(w))
    u = np.where(deep, u, -d*w); u = (u + u[::-1])/2; u /= u.max()
    fade = np.clip((Z[:, 0, :] + .5)/1.3, 0, 1); u = u*(1 - .42*np.exp(-(X[:, 0, :]/.42)**2)*fade**2*(3 - 2*fade))   # same on both sides
    F = (Y/thick)**2 - u[:, None, :]; g = np.gradient(F, H); return F/np.sqrt(sum(v*v for v in g) + .15), thick*np.sqrt(np.maximum(u, 0))
def latch(y, z):            # the buckle of OpusGrade and LudoGrade: a bracket around a flap, with a dark gap between them
    h = .008; c = np.array([-.42, -.32, -.62]); m = (105, 80, 145)
    x, d, v = np.meshgrid(*[c[i] + h*np.arange(m[i]) for i in range(3)], indexing='ij')
    def flat(cz, hx, hz, r): p, q = np.abs(x) - hx + r, np.abs(v - cz) - hz + r; return np.sqrt(np.maximum(p, 0)**2 + np.maximum(q, 0)**2) + np.minimum(np.maximum(p, q), 0) - r
    def plate(name, e, out, r, mt):     # flat shape e, standing out from the heart, with a small round edge r
        p, q = e + r, np.maximum(-d - out, d - .28) + r
        f = np.sqrt(np.maximum(p, 0)**2 + np.maximum(q, 0)**2) + np.minimum(np.maximum(p, q), 0) - r
        g = openvdb.FloatGrid(1.0); g.copyFromArray(f.astype(np.float32)); w, k = g.convertToQuads(0.0)
        o = mesh(name, [tuple(s) for s in (w*h + c + np.array([0, y, z])).tolist()], [tuple(s) for s in k.tolist()], mt, sub=0)
        s = o.modifiers.new('sm', 'SMOOTH'); s.factor = .5; s.iterations = 6; return o
    slot = flat(-.19, .258, .36, .10)
    return [plate('bracket', np.maximum(flat(.15, .345, .20, .11), -slot), .15, .045, STEEL), plate('flap', flat(-.19, .228, .33, .09), .19, .05, STEEL),
        plate('gap', flat(.13, .28, .14, .08), .06, .02, SEAM)]
def handle(x, z, top, foot):
    w, d, high = foot; p = []     # the bases follow the curve of the heart, so they sit on it with the same height all around
    for s in (-1, 1):
        a, b = np.abs(X - s*x) - w + .13, np.abs(Y) - d + .13; e = np.sqrt(np.maximum(a, 0)**2 + np.maximum(b, 0)**2) + np.minimum(np.maximum(a, b), 0) - .13 + .055
        t = np.where(Z > .5, .65*(case - high) + .35*(Z - z - high), 1) + .055
        p.append(skin('foot', np.maximum(np.sqrt(np.maximum(e, 0)**2 + np.maximum(t, 0)**2) + np.minimum(np.maximum(e, t), 0) - .055, -case - .15), NAVY))
    k = top - z; c = .52*x
    return p + [tube('handle', [(-x, 0, z), (-x, 0, z + .35*k), (-x, 0, z + .8*k), (-c, 0, top), (0, 0, top), (c, 0, top), (x, 0, z + .8*k), (x, 0, z + .35*k), (x, 0, z)], .23, NAVY)]
def split(d, cut, gap):     # lid, body and the dark band between them
    return [skin('lid', both(d, cut + gap - Z, .07), RED), skin('body', both(d, Z - cut + gap, .07), RED), skin('seam', both(d + .05, np.abs(Z - cut) - .3, .02), SEAM)]
case, depth = balloon(perfect(.86, 1.0, 5.5, 32, .34, .28), 1.06)     # one inflated surface, no separate parts
col = case[n[0]//2, :, int((.02 - lo[2])/H)]; front = lo[1] + H*int(np.argmax(col < 0))     # y of the surface behind the buckle
parts = split(case, .02, .05) + latch(front - .04, .02) + handle(.82, 1.27, 1.98, (.34, .34, .13))
if os.environ.get('STRAP', '0') == '1':
    parts.append(skin('strap', both(case - .075, np.maximum(np.maximum(np.abs(X) - .21, np.abs(Z - .42) - .22), Y), .05), NAVY))
group('case', parts, (0, 0, 0), [float(v) for v in os.environ.get('ROT', '0,-3,-10').split(',')])

# Camera and light
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
tgt = Vector((0, 0, -.02)); cam.location = tgt + Vector((0, -20, float(os.environ.get('CAM', '4')))); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.sensor_width = 36; cam.data.lens = 36 * 20.1 / 4.95
def light(loc, e, s, col=(1, 1, 1)):
    l = bpy.data.lights.new('l', 'AREA'); l.energy = e; l.size = s; l.color = col; o = bpy.data.objects.new('l', l); sc.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector((0, 0, -.2)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
light((-5, -7, 7), 1000, 5, (1, .97, .92)); light((5, -5, .5), 260, 6); light((3, 5, 5), 300, 3); light((-5, 3, 1), 120, 3)
# The handle has its own main light, higher up, so the sheen sits where OpusGrade has it. No other light reaches it
rest = bpy.data.collections.new('rest')
for o in bpy.data.objects:
    if o.type in ('MESH', 'CURVE') and o.data.materials[0] != NAVY: rest.objects.link(o)
for o in [o for o in bpy.data.objects if o.type == 'LIGHT']: o.light_linking.receiver_collection = rest
navy = bpy.data.collections.new('navy')
for o in bpy.data.objects:
    if o.type in ('MESH', 'CURVE') and o.data.materials[0] == NAVY: navy.objects.link(o)
light((-4.6, -4.4, 8.9), 1000, 5, (1, .97, .92)); bpy.context.view_layer.update()
[o for o in bpy.data.objects if o.type == 'LIGHT' and not o.light_linking.receiver_collection][0].light_linking.receiver_collection = navy
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .42
sc.render.engine = 'CYCLES'; sc.cycles.samples = int(samples); sc.cycles.use_denoising = True
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for d in p.devices: d.use = d.type == 'OPTIX'
    sc.cycles.device = 'GPU'
except Exception as e: print('CPU render:', e)
sc.render.film_transparent = True; sc.view_settings.view_transform = 'Standard'
sc.render.resolution_x = sc.render.resolution_y = int(size); sc.render.image_settings.color_mode = 'RGBA'
# Fit the object to the frame
from bpy_extras.object_utils import world_to_camera_view as view
sc.render.resolution_percentage = 100; bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); P = []
for o in parts:
    ev = o.evaluated_get(dg); me = ev.to_mesh(); P += [view(sc, cam, ev.matrix_world @ v.co) for v in me.vertices]; ev.to_mesh_clear()
x0, x1, y0, y1 = min(p.x for p in P), max(p.x for p in P), min(p.y for p in P), max(p.y for p in P); z = .96 / max(x1 - x0, y1 - y0)
cam.data.lens *= z; cam.data.shift_x = ((x0 + x1)/2 - .5) * z; cam.data.shift_y = ((y0 + y1)/2 - .5) * z
sc.render.filepath = out; bpy.ops.render.render(write_still=True)
