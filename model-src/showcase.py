# Makes a video out of what Showcase.cs filmed: the scenes one after the other, each with its label, and the sounds of the game where they were heard.
# usage: python showcase.py FOLDER SOUNDS OUT.mp4 "scene=label" ...     SOUNDS: unity-vr/Assets/Sounds. Needs numpy, Pillow and imageio_ffmpeg.
import glob, os, subprocess, sys, zlib
import numpy as np, imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont

FF, FPS, RATE = imageio_ffmpeg.get_ffmpeg_exe(), 24, 44100
folder, sounds, out, scenes = sys.argv[1], sys.argv[2], sys.argv[3], [s.split('=', 1) for s in sys.argv[4:]]
font = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 40)
known = {}

def clip(name, pick):
    files = sorted(glob.glob(f'{sounds}/{name}_[0-9]*.ogg')) or glob.glob(f'{sounds}/{name}_loop.ogg')
    if not files: return None
    f = files[pick % len(files)]
    if f not in known:
        raw = subprocess.run([FF, '-v', 'error', '-i', f, '-ac', '1', '-ar', str(RATE), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
        known[f] = np.frombuffer(raw, np.float32)
    return known[f]

def ears(side): return np.sqrt(0.5 - 0.35 * side), np.sqrt(0.5 + 0.35 * side)

def label(picture, text):
    d = ImageDraw.Draw(picture); x0, y0, x1, y1 = d.textbbox((0, 0), text, font=font)
    d.rectangle((28, 28, 28 + x1 + 32, 28 + y1 + 24), fill=(0, 0, 0)); d.text((44, 38), text, font=font, fill=(235, 235, 235))
    return picture

total = sum(len(glob.glob(f'{folder}/{s}/*.png')) for s, _ in scenes)
mix = np.zeros((int((total / FPS + 1) * RATE), 2))
video = subprocess.Popen([FF, '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '1280x720', '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-crf', '21', '-pix_fmt', 'yuv420p', out + '.part.mp4'], stdin=subprocess.PIPE)
LIFT = [round(255 * (i / 255) ** 0.62) for i in range(256)] * 3 # a flat screen shows less of the dark than a headset
n = 0
for scene, text in scenes:
    files = sorted(glob.glob(f'{folder}/{scene}/*.png')); begin, end = n / FPS, (n + len(files)) / FPS; last = {}
    lasting = {}
    for i, line in enumerate(open(f'{folder}/{scene}/sounds.txt')):
        at, name, loud, pitch, side = line.split(); at, loud, pitch, side = float(at), float(loud), float(pitch), float(side)
        if os.path.exists(f'{sounds}/{name}_loop.ogg'): lasting.setdefault((name, pitch > 0.7), []).append((at, loud, pitch, side)); continue
        if name in last and at - last[name] < 0.05: continue
        last[name] = at; c = clip(name, zlib.crc32(f'{scene}{i}'.encode()))
        if c is None: continue
        c = np.interp(np.arange(0, len(c) - 1, pitch), np.arange(len(c)), c); a = int((begin + at) * RATE); c = c[:max(0, int(end * RATE) - a)]; k = min(len(c), 2000)
        if k: c[-k:] *= np.linspace(1, 0, k)
        mix[a:a + len(c)] += np.outer(c * loud, ears(side))
    # the lasting ones: told anew every moment, so that is how their loudness goes
    for (name, _), told in lasting.items():
        told = np.array(told); c = clip(name, 0); a, m = int(begin * RATE), int((end - begin) * RATE); when = np.arange(m) / RATE
        loud = np.interp(when, told[:, 0], told[:, 1], 0, 0) * np.minimum(1, np.minimum(when, when[::-1]) / 0.3); gone = np.cumsum(np.interp(when, told[:, 0], told[:, 2])) % (len(c) - 1)
        sound = np.interp(gone, np.arange(len(c)), c) * loud; both = np.stack([np.interp(when, told[:, 0], [ears(x)[e] for x in told[:, 3]]) for e in (0, 1)], 1); mix[a:a + m] += sound[:, None] * both
    for f in files: video.stdin.write(label(Image.open(f).convert('RGB').point(LIFT), text).tobytes())
    print(f'{begin:5.1f} s  {text}'); n += len(files)
video.stdin.close(); assert video.wait() == 0
mix = np.tanh(mix)[:int(n / FPS * RATE)]
subprocess.run([FF, '-v', 'error', '-y', '-i', out + '.part.mp4', '-f', 'f32le', '-ar', str(RATE), '-ac', '2', '-i', '-', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '160k', '-movflags', '+faststart', out], input=mix.astype(np.float32).tobytes(), check=True)
os.remove(out + '.part.mp4'); print(f'{n / FPS:.1f} s, {os.path.getsize(out) / 1e6:.1f} MB, loudest {np.abs(mix).max():.2f}')
