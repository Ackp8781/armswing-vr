# Reads and writes the few parts of GLB files the game uses. Everything stays in the axes of the file: y up, -z forward for the monkey.
import json, struct, numpy as np
KIND = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}
WIDE = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def read(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; doc = json.loads(b[20:20 + n]); data = b[28 + n:]
    def get(i):
        a = doc['accessors'][i]; v = doc['bufferViews'][a['bufferView']]; k = np.dtype(KIND[a['componentType']]); w = WIDE[a['type']]
        at = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride', k.itemsize * w)
        raw = np.frombuffer(data, 'u1', step * (a['count'] - 1) + k.itemsize * w, at)
        o = np.lib.stride_tricks.as_strided(raw, (a['count'], k.itemsize * w), (step, 1)).copy().view(k).reshape(a['count'], w).astype(float)
        if a.get('normalized') or (a['componentType'] in (5121, 5123) and a['type'] == 'VEC4' and False): o /= np.iinfo(k).max
        return o
    out = {}
    for node in doc['nodes']:
        if 'mesh' not in node: continue
        for p in doc['meshes'][node['mesh']]['primitives'][:1]:
            m = {k: get(i) for k, i in p['attributes'].items()}; m['tri'] = get(p['indices']).astype(int).reshape(-1, 3); m['at'] = np.array(node.get('translation', [0, 0, 0])); out[node['name']] = m
    bones = []
    if doc.get('skins'):
        s = doc['skins'][0]; inv = get(s['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)
        bones = [(doc['nodes'][j]['name'], np.linalg.inv(inv[i])) for i, j in enumerate(s['joints'])]
        kids = {doc['nodes'][c]['name']: doc['nodes'][j]['name'] for j in s['joints'] for c in doc['nodes'][j].get('children', [])}
        return out, bones, kids
    return out, bones, {}
