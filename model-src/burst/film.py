# blender -b -P film.py -- FRAMES_DIR SOUND.wav OUT.mp4 : the saved frames with the sound of the scene
import bpy, sys, glob, os
frames, sound, out = sys.argv[sys.argv.index('--') + 1:]
sc = bpy.context.scene; ed = sc.sequence_editor_create(); names = sorted(glob.glob(frames + '/f_*.png')); r = sc.render; r.fps = 24; r.fps_base = 1
pic = ed.strips.new_image(name='film', filepath=names[0], channel=1, frame_start=1)
for n in names[1:]: pic.elements.append(os.path.basename(n))
s = ed.strips.new_sound(name='sound', filepath=sound, channel=2, frame_start=1); s.volume = 0.85
r.resolution_x, r.resolution_y, r.resolution_percentage = 800, 600, 100; sc.frame_start, sc.frame_end = 1, len(names); r.use_sequencer = True; sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'
if hasattr(r.image_settings, 'media_type'): r.image_settings.media_type = 'VIDEO'
r.image_settings.file_format = 'FFMPEG'; r.ffmpeg.format = 'MPEG4'; r.ffmpeg.codec = 'H264'; r.ffmpeg.constant_rate_factor = 'HIGH'; r.ffmpeg.ffmpeg_preset = 'GOOD'; r.ffmpeg.audio_codec = 'AAC'; r.ffmpeg.audio_bitrate = 192
r.use_file_extension = False; r.filepath = out; bpy.ops.render.render(animation=True); print('FILM', len(names), 'frames')
