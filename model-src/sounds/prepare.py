"""Makes unity-vr/Assets/Sounds from downloaded CC0 recordings. Nothing is synthesised here: files are only cut, joined at their ends for looping, and set to one level.

usage: python -I prepare.py DOWNLOADS OUT     DOWNLOADS holds one folder per page of opengameart.org/content/..., needs numpy and imageio_ffmpeg
"""
import sys, os, glob, subprocess, hashlib
import numpy as np, imageio_ffmpeg
FF, R = imageio_ffmpeg.get_ffmpeg_exe(), 44100
P = {'steps': 'fantozzis-footsteps-grasssand-stone', 'mw': '100-cc0-metal-and-wood-sfx', 'a': '100-cc0-sfx', 'b': '100-cc0-sfx-2', 'bfh': '75-cc0-breaking-falling-hit-sfx', 'c1': '80-cc0-creature-sfx',
     'c2': '80-cc0-creture-sfx-2', 'rpg': '50-rpg-sound-effects', 'ui': 'interface-sounds', 'deep': 'deep-bone-crackbreak-sfx', 'wet': 'fleshy-bone-breaksnap-sfx', 'splat': '8-wet-squish-slurp-impacts',
     'rip': '2-wooden-squish-splatter-sequences', 'wind': 'wind1', 'crickets': 'crickets-ambient-noise-loopable', 'ghost': '4-atmospheric-ghostly-loops', 'moan': 'ghost-monster-voice-moaning-growling',
     'switch': 'sfx-circuit-breaker', 'buzz': 'electric-buzz', 'tree': 'tree-creaking', 'breath': 'horror-breathing', 'growl': '16-monster-growls', 'heart': 'heartbeat-sounds', 'ape': 'some-animal-noise',
     'glass': 'glass-break', 'loops': '30-cc0-sfx-loops', 'scream': 'horror-scream1', 'crow': 'crow', 'crows': 'crows-singing'}
AUTHOR = {'steps': 'qubodup', 'rpg': 'Kenney', 'ui': 'Kenney', 'deep': 'Zane Little Music', 'wet': 'Zane Little Music', 'splat': 'qubodup', 'rip': 'qubodup', 'wind': 'Luke.RUSTLTD', 'crickets': 'Wolfgang_', 'ghost': 'qubodup',
          'moan': 'qubodup', 'switch': 'CleytonKauffman', 'buzz': 'themightyglider', 'tree': 'AntumDeluge', 'breath': 'primbal', 'growl': 'StarNinjas', 'heart': 'bart', 'ape': 'mikeask', 'glass': 'TinyWorlds', 'scream': 'Vinrax', 'crow': 'fvcalderan', 'crows': 'IgnasD'}
# name in the game: files. A file may have a cut (from, to) in seconds after it.
ONE = {
    'grass': [('steps', f'Fantozzi-Sand{s}{i}.ogg') for s in 'LR' for i in (1, 2, 3)], 'stone': [('steps', f'Fantozzi-Stone{s}{i}.ogg') for s in 'LR' for i in (1, 2)],
    'wood': [('b', 'sfx100v2_wood_hit_01.ogg'), ('b', 'sfx100v2_wood_hit_02.ogg'), ('mw', 'wood_hit_07.ogg'), ('mw', 'wood_hit_08.ogg')],
    'metal': [('bfh', f'bfh1_metal_hit_0{i}.ogg') for i in (2, 4, 5, 6)], 'soft': [('rpg', f'footstep0{i}.ogg') for i in (4, 5, 6, 9)],
    'land': [('c2', 'stomp_01.ogg')], 'jump': [('b', 'sfx100v2_air_03.ogg')], 'turn': [('rpg', 'cloth4.ogg'), ('rpg', 'cloth3.ogg')],
    'thunder': [('b', 'sfx100v2_thunder_01.ogg', 0.4, 5.26)], 'moan': [('moan', 'qubodup-GhostMoan02.wav'), ('moan', 'qubodup-GhostMoan04.wav')],
    'lampoff': [('switch', 'switch_off.wav', 0.42, 0.92)], 'lampon': [('switch', 'switch_on.wav', 0.46, 0.94)],
    'creak': [('rpg', 'creak1.ogg', 0.12, 0.66), ('rpg', 'creak3.ogg')], 'squeak': [('mw', 'wood_squeak_01.ogg'), ('mw', 'wood_squeak_02.ogg')], 'tree': [('tree', 'tree_creak.flac')],
    'growl': [('growl', f'monster.{i}.ogg') for i in (8, 11, 5)], 'neck': [('deep', 'Deep_Break_9.wav'), ('deep', 'Deep_Break_10.wav')],
    'heart': [('heart', 'heartbeat_slow_0.wav', 0, 0.85)],
    'open': [('rpg', 'creak2.ogg')], 'close': [('mw', 'wood_close_02.ogg')], 'point': [('ui', 'scratch_001.ogg'), ('ui', 'scratch_002.ogg')], 'press': [('mw', 'wood_hit_04.ogg')],
    'notice': [('ui', 'bong_001.ogg')], 'request': [('ui', 'confirmation_001.ogg')], 'join': [('a', 'bell_01.ogg')], 'leave': [('rpg', 'doorClose_1.ogg')],
    'crack': [('bfh', 'bfh1_glass_breaking_02.ogg')], 'smash': [('glass', 'glass_breaking.wav')], 'shards': [('bfh', 'bfh1_glass_falling_02.ogg')], 'bang': [('a', 'slam_02.ogg')], 'roar': [('c2', 'roar_06.ogg')],
    'snap': [('deep', f'Deep_Break_{i}.wav') for i in (1, 7, 2)], 'wet': [('wet', f'Wet_Break_{i}.wav') for i in (1, 3, 4, 7)], 'rip': [('rip', 'crack11.mp3.flac', 0, 3), ('rip', 'crack12.mp3.flac', 0, 3)],
    'splat': [('splat', f'impactsplat0{i}.mp3.flac') for i in (1, 2, 3, 4)], 'slime': [('c2', f'slime_0{i}.ogg') for i in (1, 2, 4, 8)], 'scream': [('scream', 'scream_horror1_0.mp3', 0.8, 4.6)],
    'bell': [('a', 'gong_01.ogg')], 'crow': [('crow', 'crow_0.ogg'), ('crows', 'Crows.ogg', 0, 4.5)],
    'camera': [('a', 'other_01.ogg')], 'glitch': [('a', 'noise_01.ogg'), ('a', 'noise_02.ogg')],
}
# these go round and round: name: file, seconds, and how long the end is laid over the beginning
LOOP = {'tape': ('loops', 'machine_06.ogg', 99, 0.3), 'wind': ('wind', 'wind1.wav', 40, 3), 'rush': ('wind', 'wind2.wav', 15, 2), 'crickets': ('crickets', 'crickets_1.mp3', 99, 0.3), 'ghost': ('ghost', 'atmoseerie03.mp3.flac', 30, 2), 'hum': ('buzz', 'buzz_0.ogg', 99, 0.2), 'breath': ('breath', 'horrorbreathing.wav', 99, 0.4)}

def load(root, page, file, low=30):
    found = glob.glob(os.path.join(glob.escape(os.path.join(root, P[page])), '**', glob.escape(file)), recursive=True)
    raw = subprocess.run([FF, '-v', 'error', '-i', found[0], '-af', f'highpass=f={low}', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, 'f4').astype(float).copy()

def save(x, path, peak=0.85):
    x = x * peak / np.abs(x).max()
    subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', path], input=x.astype('f4').tobytes(), check=True)

def main(root, out):
    os.makedirs(out, exist_ok=True); used = {}
    for name, files in ONE.items():
        for i, (page, file, *cut) in enumerate(files):
            x = load(root, page, file)
            if cut: x = x[int(cut[0] * R):int(cut[1] * R)]
            loud = np.flatnonzero(np.abs(x) > 0.02 * np.abs(x).max()); x = x[max(0, loud[0] - 90):loud[-1] + 1]  # no waiting before a sound, it has to come at once
            n = min(len(x) // 3, R // 40); x[-n:] *= np.linspace(1, 0, n); x[:40] *= np.linspace(0, 1, 40)
            save(x, f'{out}/{name}_{i + 1}.ogg'); used.setdefault(page, set()).add(file)
    for name, (page, file, long, over) in LOOP.items():
        x = load(root, page, file, 60); x = x[:int(min(long + over, len(x) / R) * R)]; n = int(over * R); k = np.linspace(0, 1, n)
        y = x[:-n].copy(); y[:n] = y[:n] * np.sqrt(k) + x[-n:] * np.sqrt(1 - k)
        save(y, f'{out}/{name}_loop.ogg', 0.7); used.setdefault(page, set()).add(file)
    # demon, caught and stare are not from there, see given.py
    with open(f'{out}/CREDITS.txt', 'w', newline='\n') as f:
        f.write('Every sound in the game but three is a recording from opengameart.org that its author gave away under CC0 1.0 (public domain).\nThey were cut and levelled by model-src/sounds/prepare.py.\nThe three others, demon_1.ogg, caught_1.ogg and stare_loop.ogg, were supplied by the owner of the game, see model-src/sounds/given.py. They are not CC0.\n\n')
        for page in sorted(used): f.write(f"{AUTHOR.get(page, 'rubberduck')} - https://opengameart.org/content/{P[page]}\n    {', '.join(sorted(used[page]))}\n")

if __name__ == '__main__': main(sys.argv[1], sys.argv[2])
