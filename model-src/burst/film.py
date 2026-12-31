# blender -b -P film.py -- FRAMES_DIR OUT.mp4 : the saved frames as a film
import bpy, sys, glob, os
frames, out = sys.argv[sys.argv.index('--') + 1:]
sc = bpy.context.scene; ed = sc.sequence_editor_create(); names = sorted(glob.glob(frames + '/f_*.png')); r = sc.render; r.fps = 24; r.fps_base = 1
pic = ed.strips.new_image(name='film', filepath=names[0], channel=1, frame_start=1)
for n in names[1:]: pic.elements.append(os.path.basename(n))
r.resolution_x, r.resolution_y, r.resolution_percentage = 800, 600, 100; sc.frame_start, sc.frame_end = 1, len(names); r.use_sequencer = True; sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'
if hasattr(r.image_settings, 'media_type'): r.image_settings.media_type = 'VIDEO'
r.image_settings.file_format = 'FFMPEG'; r.ffmpeg.format = 'MPEG4'; r.ffmpeg.codec = 'H264'; r.ffmpeg.constant_rate_factor = 'HIGH'; r.ffmpeg.ffmpeg_preset = 'GOOD'
r.use_file_extension = False; r.filepath = out; bpy.ops.render.render(animation=True); print('FILM', len(names), 'frames')
