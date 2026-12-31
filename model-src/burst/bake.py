# Works the whole scene out and keeps it in scene.npz: python bake.py
import sys, os, time; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, warnings; warnings.simplefilter('ignore')
import victim as v, gore, glb, anim as a, sim
from rig import *
from multiprocessing import Pool
D = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.abspath(__file__)) + '/../../'
def flat(bones): return np.array([b.at for b in bones]), np.array([quat(b.R) for b in bones]), np.array([b.size for b in bones])
if __name__ == '__main__':
    t0 = time.time(); skin_, raw, face, stubs, x = v.build(ROOT + 'unity-vr/Assets/Models/ape.glb.bytes'); g = gore.together(raw, stubs)
    m, bones, parents = glb.read(ROOT + 'unity-vr/Assets/Models/monster.glb.bytes'); rig = a.MonsterRig(bones, parents, m['Monster'])
    with Pool(8) as pool: whole, beast, ape, mon, info = sim.run(rig, pool)
    print('worked out', round(time.time() - t0, 1), 's'); A = [flat(b) for b in whole]; M = [flat([b[n] for n in rig.names]) for b in beast]
    np.savez(D + '/scene.npz', at=np.array([q[0] for q in A]), turn=np.array([q[1] for q in A]), size=np.array([q[2] for q in A]), mat_=np.array([q[0] for q in M]), mturn=np.array([q[1] for q in M]), msize=np.array([q[2] for q in M]), pivot=sim.PV, mpivot=np.array([rig.piv[n] for n in rig.names]), names=np.array(sim.NAMES), mnames=np.array(rig.names),
        **{'skin_' + k: x for k, x in skin_.items()}, **{'face_' + k: x for k, x in face.items()}, **{'gore_' + k: x for k, x in g.items()}, land=np.array([[q[0][0], *q[0][1], q[1]] for q in info['land'] if q[0] is not None]))
    print('kept', round(time.time() - t0, 1), 's, frames', len(A), 'bones', len(sim.NAMES), '+', len(rig.names))
