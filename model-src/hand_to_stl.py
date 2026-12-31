# Makes pos_hand.stl and neg_hand.stl for stl_to_glb.py straight from hand.part.txt, without a detour through the 3D editor.
# blender --background --python hand_to_stl.py -- hand.part.txt STL_DIR
# Every loft in that file joins two convex outlines, so each piece is the hull of its two outlines; the pieces are then joined into one solid.
import bpy, bmesh, re, sys, os
part, out = sys.argv[sys.argv.index('--')+1:]
text = open(part, encoding='utf8').read()
rings = {n: (-float(o), [(float(x), float(z)) for x, z in re.findall(r'\[s \* ([-\d.]+) mm, ([-\d.]+) mm\]', body)]) for n, o, body in re.findall(r'sketch (\w+) on xz\(([-\d.]+) mm\) \{ outline = polygon\((.*?)\) \}', text)}
for side, name in ((1, 'pos_hand'), (-1, 'neg_hand')):
    bpy.ops.wm.read_factory_settings(use_empty=True); whole = None
    for a, b in re.findall(r'loft\(\[(\w+), (\w+)\]\)', text):
        bm = bmesh.new()
        for r in (a, b):
            for x, z in rings[r][1]: bm.verts.new((side*x, rings[r][0], z))
        bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(a); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(a, me); bpy.context.scene.collection.objects.link(o)
        if whole is None: whole = o; continue
        m = whole.modifiers.new('u', 'BOOLEAN'); m.operation = 'UNION'; m.solver = 'EXACT'; m.object = o
        bpy.context.view_layer.objects.active = whole; bpy.ops.object.modifier_apply(modifier='u'); bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT'); whole.select_set(True)
    bm = bmesh.new(); bm.from_mesh(whole.data); print('HAND', name, len(bm.faces), 'faces, open edges', sum(not e.is_manifold for e in bm.edges)); bm.free()
    bpy.ops.wm.stl_export(filepath=os.path.join(out, name+'.stl'), export_selected_objects=True)
