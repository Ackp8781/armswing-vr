"""Makes the two screams of the mimic from the recordings the owner of the game supplied. They are only cut and levelled.

usage: python -I given.py FIRST SECOND OUT     FIRST: the long scream, SECOND: the short one (video or sound files); needs numpy and imageio_ffmpeg
"""
import sys, subprocess
import numpy as np, imageio_ffmpeg
FF, R = imageio_ffmpeg.get_ffmpeg_exe(), 44100

def cut(file, out):
    raw = subprocess.run([FF, '-v', 'error', '-i', file, '-vn', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, 'f4').astype(float).copy()
    loud = np.flatnonzero(np.abs(x) > 0.05 * np.abs(x).max()); x = x[max(0, loud[0] - 90):loud[-1] + 1]  # it has to come at once
    x[-R // 20:] *= np.linspace(1, 0, R // 20); x[:40] *= np.linspace(0, 1, 40); x *= 0.95 / np.abs(x).max()
    subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', out], input=x.astype('f4').tobytes(), check=True)
    print(out, f'{len(x) / R:.2f} s, rms {np.sqrt((x ** 2).mean()):.2f}')

if __name__ == '__main__': cut(sys.argv[1], sys.argv[3] + '/demon_1.ogg'); cut(sys.argv[2], sys.argv[3] + '/caught_1.ogg')
