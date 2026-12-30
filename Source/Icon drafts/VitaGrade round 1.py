# Draws the VitaGrade icon, a heart shaped toolbox: blender -b --factory-startup -P VitaGrade.py -- C:\full\path\out.png 1024 128
# Optional environment variables: GRID=.03 (faster draft), ROT=0,-5,20 (turn), CAM=3.2 (camera height)
import bpy, sys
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
RED = mat('red', 'e3122b', .42); NAVY = mat('navy', '2b3146', .45); SEAM = mat('seam', '10121c', .6); STEEL = mat('steel', '868b97', .38)

# Heart case: a soft distance field, cut into lid and body, turned into meshes
import os
import numpy as np, openvdb
H = float(os.environ.get('GRID', '.02')); lo = np.array([-2.1, -1.4, -2.1]); n = tuple(int(s/H) for s in (4.2, 2.8, 4.0))
X, Y, Z = np.meshgrid(*[lo[i] + H*np.arange(n[i]) for i in range(3)], indexing='ij')
def join(a, b, k): h = np.clip(.5 + .5*(b - a)/k, 0, 1); return b*(1 - h) + a*h - k*h*(1 - h)
def both(a, b, k): return -join(-a, -b, k)
def heart(s, soft):         # flat heart, distance to the outline, rounded tip
    x, z = np.abs(X)/s, (Z + 1.45)/s
    top = np.sqrt((x - .25)**2 + (z - .75)**2) - sqrt(2)/4
    m = .5*np.maximum(x + z, 0); low = np.sqrt(np.minimum(x**2 + (z - 1)**2, (x - m)**2 + (z - m)**2)) * np.sign(x - z)
    return s*np.where(x + z > 1, top, low) - soft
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
CUT, GAP = .02, .075        # height of the seam and half its width
case = solid(heart(2.1, .36), .86, .62)
parts = [skin('lid', both(case, CUT + GAP - Z, .10), RED), skin('body', both(case, Z - CUT + GAP, .10), RED),
    skin('seam', both(case + .09, np.abs(Z - CUT) - .3, .02), SEAM),
    skin('hinge', box((0, -.88, CUT + .30), (.19, .13, .30), .09), NAVY), skin('latch', box((0, -.93, CUT - .13), (.29, .17, .36), .12), STEEL)]
for s in (-1, 1): parts.append(skin('foot', box((s*.80, 0, 1.12), (.34, .36, .20), .16), NAVY))
parts.append(tube('handle', [(-.80, 0, 1.1), (-.80, 0, 1.45), (-.80, 0, 1.98), (-.45, 0, 2.02), (0, 0, 2.02), (.45, 0, 2.02), (.80, 0, 1.98), (.80, 0, 1.45), (.80, 0, 1.1)], .23, NAVY))
group('case', parts, (0, 0, 0), [float(v) for v in os.environ.get('ROT', '0,-5,20').split(',')])

# Camera and light
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
tgt = Vector((0, 0, -.02)); cam.location = tgt + Vector((0, -20, float(os.environ.get('CAM', '3.2')))); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.sensor_width = 36; cam.data.lens = 36 * 20.1 / 4.95
def light(loc, e, s, col=(1, 1, 1)):
    l = bpy.data.lights.new('l', 'AREA'); l.energy = e; l.size = s; l.color = col; o = bpy.data.objects.new('l', l); sc.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector((0, 0, -.2)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
light((-5, -7, 7), 1000, 5, (1, .97, .92)); light((5, -5, .5), 260, 6); light((3, 5, 5), 300, 3); light((-5, 3, 1), 120, 3)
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
