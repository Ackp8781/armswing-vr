"""Makes the two screams of the mimic, and what is heard while everybody stares at you, from the recordings the owner of the game supplied. They are only cut and levelled.

usage: python -I given.py FIRST SECOND OUT     FIRST: the long scream, SECOND: the short one (video or sound files); needs numpy and imageio_ffmpeg
       python -I given.py SONG OUT             SONG: the one for the stare
       python -I given.py SONG OUT escape      SONG: the one for the last ten seconds
       python -I given.py SONG OUT theme       SONG: the one that goes round the hunter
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

def song(file, out):
    raw = subprocess.run([FF, '-v', 'error', '-i', file, '-vn', '-f', 'f32le', '-ac', '2', '-ar', str(R), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, 'f4').astype(float).reshape(-1, 2).copy()
    x = x[int(0.6 * R):-int(0.15 * R)]; n = R                                       # without its soft beginning: it has to be there at once
    fade = np.linspace(0, 1, n)[:, None]; end = x[-n:] * np.sqrt(1 - fade) + x[:n] * np.sqrt(fade); x = np.vstack([x[n:-n], end])   # the end runs into the beginning
    x *= min(0.95 / np.abs(x).max(), 0.2 / np.sqrt((x ** 2).mean()))
    subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '2', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', out], input=x.astype('f4').tobytes(), check=True)
    print(out, f'{len(x) / R:.2f} s, rms {np.sqrt((x ** 2).mean()):.2f}, top {np.abs(x).max():.2f}')

def last(file, out):
    raw = subprocess.run([FF, '-v', 'error', '-i', file, '-vn', '-f', 'f32le', '-ac', '2', '-ar', str(R), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, 'f4').astype(float).reshape(-1, 2).copy(); n = int(0.03 * R)
    x = x[np.flatnonzero(np.abs(x).max(1) > 0.01)[0]:]; x[:200] *= np.linspace(0, 1, 200)[:, None]; x[-n:] *= np.linspace(1, 0, n)[:, None]   # all of it, from its first sound on
    x *= min(0.95 / np.abs(x).max(), 0.2 / np.sqrt((x ** 2).mean()))
    subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '2', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', out], input=x.astype('f4').tobytes(), check=True)
    print(out, f'{len(x) / R:.2f} s, rms {np.sqrt((x ** 2).mean()):.2f}, top {np.abs(x).max():.2f}')

# Its notes come every 0.1995 s. The loop is exactly forty of them, and the end fades into what was before the beginning, so the next note comes on time and nobody hears where it goes round.
NOTE, FIRST, NOTES = 0.1995, 0.4035, 40
def theme(file, out):
    raw = subprocess.run([FF, '-v', 'error', '-i', file, '-vn', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, 'f4').astype(float); a = int(FIRST * R) - 400; b = a + round(NOTE * NOTES * R); n = int(0.16 * R)   # 400: a little before the note, so its beginning stays whole
    k = np.linspace(0, 1, n); y = x[a:b].copy(); y[-n:] = x[b - n:b] * np.cos(k * np.pi / 2) + x[a - n:a] * np.sin(k * np.pi / 2)
    y *= min(0.9 / np.abs(y).max(), 0.2 / np.sqrt((y ** 2).mean()))
    subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '6', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', out], input=y.astype('f4').tobytes(), check=True)
    print(out, f'{len(y) / R:.3f} s, rms {np.sqrt((y ** 2).mean()):.2f}, top {np.abs(y).max():.2f}')

if __name__ == '__main__' and sys.argv[-1] == 'theme': theme(sys.argv[1], sys.argv[2] + '/theme_loop.ogg')
elif __name__ == '__main__' and sys.argv[-1] == 'escape': last(sys.argv[1], sys.argv[2] + '/escape_loop.ogg')
elif __name__ == '__main__' and len(sys.argv) == 3: song(sys.argv[1], sys.argv[2] + '/stare_loop.ogg')
elif __name__ == '__main__': cut(sys.argv[1], sys.argv[3] + '/demon_1.ogg'); cut(sys.argv[2], sys.argv[3] + '/caught_1.ogg')
