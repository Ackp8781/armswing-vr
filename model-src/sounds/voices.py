"""Makes the voices of the test dummies from three CC0 packs of opengameart.org. They are only cut and levelled.

usage: python -I voices.py DOWNLOADS OUT     DOWNLOADS: a, b and c hold the three unpacked packs of PACKS; run it after prepare.py, which writes CREDITS.txt anew; needs numpy and imageio_ffmpeg
"""
import sys, os, glob, subprocess
import numpy as np, imageio_ffmpeg
FF, R = imageio_ffmpeg.get_ffmpeg_exe(), 44100
PACKS = {'a': ('Crelam', 'voice-clip-packs-for-visual-novels-and-rpgs', 'Bright Female'), 'b': ('Crelam', 'voice-clip-packs-for-visual-novels-and-rpgs', 'Mature Female'), 'c': ('Kenney', 'voiceover-pack-40-lines', 'male voice')}
VOICES = {
    'ann': ('a', {'hello': ['01-hello', '02-hey', '03-good evening'], 'okay': ['01-okay', '02-i\'m good thank you', '03-thank you'], 'ask': ['01-how are you', '02-what', '03-why'],
                  'talk': ['01-laughter', '02-actually', '01-i\'m a little under the weather today', '03-how are you', '02-hey'], 'gasp': ['01-anime gasp', '02-anime gasp', '03-what']}),
    'bea': ('b', {'hello': ['hello', 'good_evening'], 'okay': ['alright', 'okay_normal', 'im_fine_thank_you', 'no_problem'], 'ask': ['what1', 'who2', 'where1', 'how_are_things_going'],
                  'talk': ['how_are_you_feeling_today', 'laugh', 'sigh1', 'where3', 'okay_happy'], 'gasp': ['gasp1', 'anime_wah', 'what3']}),
    'cal': ('c', {'hello': ['ready'], 'okay': ['correct', 'go'], 'ask': ['ready', 'wrong'], 'talk': ['war_watch_my_back', 'hurry_up', 'war_cover_me', 'war_look_out', 'set'], 'gasp': ['war_get_down', 'war_look_out']}),
}

def main(root, out):
    used = {}
    for name, (pack, lines) in VOICES.items():
        for what, files in lines.items():
            for i, file in enumerate(files):
                found = [f for f in glob.glob(os.path.join(root, pack, '**', glob.escape(file) + '.*'), recursive=True) if 'MACOSX' not in f and (pack != 'c' or os.sep + 'Male' + os.sep in f)]
                raw = subprocess.run([FF, '-v', 'error', '-i', found[0], '-af', 'highpass=f=70', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-'], capture_output=True, check=True).stdout
                x = np.frombuffer(raw, 'f4').astype(float).copy(); loud = np.flatnonzero(np.abs(x) > 0.03 * np.abs(x).max()); x = x[max(0, loud[0] - 400):loud[-1] + 2000]
                n = min(len(x) // 4, R // 30); x[-n:] *= np.linspace(1, 0, n); x[:80] *= np.linspace(0, 1, 80)
                hot = np.sqrt((x ** 2).mean()); x *= min(0.14 / hot, 0.9 / np.abs(x).max())  # one level for all: they stand next to each other
                subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '3', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', f'{out}/{name}{what}_{i + 1}.ogg'], input=x.astype('f4').tobytes(), check=True)
                used.setdefault(pack, set()).add(os.path.basename(found[0])); print(f'{name}{what}_{i + 1}: {file}, {len(x) / R:.1f} s')
    p = f'{out}/CREDITS.txt'; text = open(p, encoding='utf8').read().split('\nVoices of the test dummies')[0].rstrip('\n') + '\n'
    with open(p, 'w', newline='\n', encoding='utf8') as f:
        f.write(text + '\nVoices of the test dummies, also CC0, cut by model-src/sounds/voices.py:\n')
        for pack in sorted(used): f.write(f'{PACKS[pack][0]} - https://opengameart.org/content/{PACKS[pack][1]} ({PACKS[pack][2]})\n    {", ".join(sorted(used[pack]))}\n')

if __name__ == '__main__': main(sys.argv[1], sys.argv[2])
