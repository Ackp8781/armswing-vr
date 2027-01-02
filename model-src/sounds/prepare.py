"""Makes unity-vr/Assets/Sounds from downloaded CC0 recordings. Nothing is synthesised here: files are only cut, joined at their ends for looping, and set to one level.

usage: python -I prepare.py DOWNLOADS OUT [NAME ...]     DOWNLOADS holds one folder per page of opengameart.org/content/..., needs numpy and imageio_ffmpeg. With names only these sounds are made, and only their pages have to be there
"""
import sys, os, glob, subprocess, hashlib
import numpy as np, imageio_ffmpeg
FF, R = imageio_ffmpeg.get_ffmpeg_exe(), 44100
P = {'steps': 'fantozzis-footsteps-grasssand-stone', 'mw': '100-cc0-metal-and-wood-sfx', 'a': '100-cc0-sfx', 'b': '100-cc0-sfx-2', 'bfh': '75-cc0-breaking-falling-hit-sfx', 'c1': '80-cc0-creature-sfx',
     'c2': '80-cc0-creture-sfx-2', 'rpg': '50-rpg-sound-effects', 'ui': 'interface-sounds', 'deep': 'deep-bone-crackbreak-sfx', 'wet': 'fleshy-bone-breaksnap-sfx', 'splat': '8-wet-squish-slurp-impacts',
     'rip': '2-wooden-squish-splatter-sequences', 'wind': 'wind1', 'crickets': 'crickets-ambient-noise-loopable', 'ghost': '4-atmospheric-ghostly-loops', 'moan': 'ghost-monster-voice-moaning-growling',
     'switch': 'sfx-circuit-breaker', 'buzz': 'electric-buzz', 'tree': 'tree-creaking', 'breath': 'horror-breathing', 'growl': '16-monster-growls', 'heart': 'heartbeat-sounds', 'ape': 'some-animal-noise',
     'glass': 'glass-break', 'loops': '30-cc0-sfx-loops', 'scream': 'horror-scream1', 'crow': 'crow', 'crows': 'crows-singing', 'goo': '40-cc0-water-splash-slime-sfx', 'mud': '25-cc0-mud-sfx',
     'squish': 'squish-sounds-effects', 'slimy': 'slimy-monster-or-murder-sounds9', 'ghoul': 'hungry-ghoul', 'zombie': 'zombie-moans', 'zombies': 'zombies-sound-pack'}
AUTHOR = {'steps': 'qubodup', 'rpg': 'Kenney', 'ui': 'Kenney', 'deep': 'Zane Little Music', 'wet': 'Zane Little Music', 'splat': 'qubodup', 'rip': 'qubodup', 'wind': 'Luke.RUSTLTD', 'crickets': 'Wolfgang_', 'ghost': 'qubodup',
          'moan': 'qubodup', 'switch': 'CleytonKauffman', 'buzz': 'themightyglider', 'tree': 'AntumDeluge', 'breath': 'primbal', 'growl': 'StarNinjas', 'heart': 'bart', 'ape': 'mikeask', 'glass': 'TinyWorlds', 'scream': 'Vinrax', 'crow': 'fvcalderan', 'crows': 'IgnasD',
          'squish': 'EZduzziteh', 'slimy': 'pauliuw', 'ghoul': 'Darsycho', 'zombie': 'Darsycho', 'zombies': 'artisticdude'}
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
    'chitter': [('c2', 'bug_06.ogg'), ('c2', 'bug_10.ogg'), ('c1', 'bug_02.ogg'), ('c2', 'bug_12.ogg')], 'hiss': [('c2', 'monster_19.ogg'), ('c1', 'monster_01.ogg'), ('c2', 'monster_17.ogg')],
    'snarl': [('growl', f'monster.{i}.ogg') for i in (6, 9, 16, 7)], 'shriek': [('c1', 'scream_01.ogg'), ('c1', 'scream_02.ogg')], 'gurgle': [('c1', 'burble_01.ogg'), ('c1', 'burble_02.ogg')],
    'claw': [('ui', 'scratch_004.ogg'), ('ui', 'scratch_005.ogg'), ('mw', 'wood_cracking_01.ogg'), ('mw', 'wood_cracking_03.ogg')],
    'drip': [('ui', f'drop_00{i}.ogg') for i in (2, 3, 4)], 'splash': [('a', 'splash_01.ogg'), ('a', 'splash_02.ogg')],
    'bell': [('a', 'gong_01.ogg')], 'crow': [('crow', 'crow_0.ogg'), ('crows', 'Crows.ogg', 0, 4.5)],
    'suck': [('mud', f'mud_{i}.ogg') for i in ('04', '19', '02', '17')], 'gulp': [('mud', 'mud_18.ogg'), ('mud', 'mud_03.ogg'), ('goo', 'slime_10.ogg')],
    # the goo: those who are in it, what it calls when it has heard you, its breath, its skin, its hands, and how it eats
    'wail': [('zombie', 'darsycho__zombie-moans.ogg', 0.2, 2.8), ('zombie', 'darsycho__zombie-moans.ogg', 3.6, 6.25), ('zombie', 'darsycho__zombie-moans.ogg', 11.5, 14.3), ('zombies', 'zombie-16.wav'), ('zombies', 'zombie-17.wav')],
    'bellow': [('c2', 'monster_20.ogg'), ('c1', 'monster_07.ogg'), ('c1', 'monster_04.ogg')],
    'rasp': [('ghoul', 'hungry-ghoul.ogg', 5.35, 7.65), ('ghoul', 'hungry-ghoul.ogg', 8.4, 10.8), ('ghoul', 'hungry-ghoul.ogg', 28.35, 30.4), ('ghoul', 'hungry-ghoul.ogg', 31.95, 34.35)],
    'bubble': [('goo', f'bubble_0{i}.ogg') for i in (1, 2, 3)], 'creep': [('mud', 'mud_16.ogg'), ('mud', 'mud_20.ogg'), ('goo', 'slime_05.ogg'), ('goo', 'slime_06.ogg')],
    'blink': [('squish', 'squishpop.mp3'), ('squish', 'squish_05.mp3'), ('goo', 'slime_12.ogg')], 'snatch': [('mud', 'mud_08.ogg'), ('mud', 'mud_09.ogg'), ('mud', 'mud_13.ogg')],
    'squeeze': [('squish', f'squish_0{i}.mp3') for i in (1, 2, 4, 6)], 'chew': [('c1', f'eat_0{i}.ogg') for i in (1, 2, 4)],
    'digest': [('slimy', f'slimy_monster_or_murderd_sound{i}.mp3') for i in ('', '_2', '_3', '_7')],
    'camera': [('a', 'other_01.ogg')], 'glitch': [('a', 'noise_01.ogg'), ('a', 'noise_02.ogg')],
}
# these go round and round: name: file, seconds, and how long the end is laid over the beginning
LOOP = {'drown': ('goo', 'loop_bubbles_1.ogg', 99, 0.25), 'dread': ('ghost', 'atmoseerie04.mp3.flac', 30, 2), 'ooze': ('goo', 'loop_bubbles_02.ogg', 99, 0.25), 'deep': ('ghost', 'atmoseerie01.mp3.flac', 30, 2), 'flow': ('b', 'sfx100v2_loop_water_03.ogg', 20, 1), 'tape': ('loops', 'machine_06.ogg', 99, 0.3), 'wind': ('wind', 'wind1.wav', 40, 3), 'rush': ('wind', 'wind2.wav', 15, 2), 'crickets': ('crickets', 'crickets_1.mp3', 99, 0.3), 'ghost': ('ghost', 'atmoseerie03.mp3.flac', 30, 2), 'hum': ('buzz', 'buzz_0.ogg', 99, 0.2), 'breath': ('breath', 'horrorbreathing.wav', 99, 0.4)}

def load(root, page, file, low=30):
    found = glob.glob(os.path.join(glob.escape(os.path.join(root, P[page])), '**', glob.escape(file)), recursive=True)
    raw = subprocess.run([FF, '-v', 'error', '-i', found[0], '-af', f'highpass=f={low}', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, 'f4').astype(float).copy()

def save(x, path, peak=0.85):
    x = x * peak / np.abs(x).max()
    subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(R), '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', path], input=x.astype('f4').tobytes(), check=True)

def main(root, out, only=()):
    os.makedirs(out, exist_ok=True); used = {}
    for name, files in ONE.items():
        for i, (page, file, *cut) in enumerate(files):
            used.setdefault(page, set()).add(file)
            if only and name not in only: continue
            x = load(root, page, file)
            if cut: x = x[int(cut[0] * R):int(cut[1] * R)]
            loud = np.flatnonzero(np.abs(x) > 0.02 * np.abs(x).max()); x = x[max(0, loud[0] - 90):loud[-1] + 1]  # no waiting before a sound, it has to come at once
            n = min(len(x) // 3, R // 40); x[-n:] *= np.linspace(1, 0, n); x[:40] *= np.linspace(0, 1, 40)
            save(x, f'{out}/{name}_{i + 1}.ogg')
    for name, (page, file, long, over) in LOOP.items():
        used.setdefault(page, set()).add(file)
        if only and name not in only: continue
        x = load(root, page, file, 60); x = x[:int(min(long + over, len(x) / R) * R)]; n = int(over * R); k = np.linspace(0, 1, n)
        y = x[:-n].copy(); y[:n] = y[:n] * np.sqrt(k) + x[-n:] * np.sqrt(1 - k)
        save(y, f'{out}/{name}_loop.ogg', 0.7)
    # demon, caught, stare, escape and theme are not from there, see given.py. What voices.py has written at the end stays
    credits = f'{out}/CREDITS.txt'; more = open(credits, encoding='utf8').read().partition('\nVoices of the test dummies') if only and os.path.exists(credits) else ('', '', '')
    with open(credits, 'w', encoding='utf8', newline='\n') as f:
        f.write('Every sound in the game but five is a recording from opengameart.org that its author gave away under CC0 1.0 (public domain).\nThey were cut and levelled by model-src/sounds/prepare.py.\nThe five others, demon_1.ogg, caught_1.ogg, stare_loop.ogg, escape_loop.ogg and theme_loop.ogg, were supplied by the owner of the game, see model-src/sounds/given.py. They are not CC0.\n\n')
        for page in sorted(used): f.write(f"{AUTHOR.get(page, 'rubberduck')} - https://opengameart.org/content/{P[page]}\n    {', '.join(sorted(used[page]))}\n")
        f.write(more[1] + more[2])

if __name__ == '__main__': main(sys.argv[1], sys.argv[2], sys.argv[3:])
