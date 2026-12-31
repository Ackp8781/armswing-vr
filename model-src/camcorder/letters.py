"""Draws unity-vr/Assets/Textures/osd.png: the letters and marks that the old camera shows, white dots with a dark edge. Needs numpy and Pillow.
usage: python letters.py OUT.png
The order of the cells is the same as Camcorder.Cells."""
import sys
import numpy as np
from PIL import Image, ImageFilter
CELLS = "0123456789:ACEORTP "
G = {'0': '0E 11 13 15 19 11 0E', '1': '04 0C 04 04 04 04 0E', '2': '0E 11 01 02 04 08 1F', '3': '1F 02 04 02 01 11 0E', '4': '02 06 0A 12 1F 02 02', '5': '1F 10 1E 01 01 11 0E', '6': '06 08 10 1E 11 11 0E', '7': '1F 01 02 04 08 08 08',
     '8': '0E 11 11 0E 11 11 0E', '9': '0E 11 11 0F 01 02 0C', ':': '00 04 04 00 04 04 00', 'A': '0E 11 11 11 1F 11 11', 'C': '0E 11 10 10 10 11 0E', 'E': '1F 10 10 1E 10 10 1F', 'O': '0E 11 11 11 11 11 0E', 'R': '1E 11 11 1E 14 12 11',
     'T': '1F 04 04 04 04 04 04', 'P': '1E 11 11 1E 10 10 10', ' ': '00 00 00 00 00 00 00'}
N, D = 128, 13  # size of a cell, and of one dot
sheet = Image.new('RGBA', (N * 8, N * 4))
def put(i, shape, color):
    big = Image.fromarray(shape).filter(ImageFilter.GaussianBlur(1.6)); edge = Image.fromarray((np.minimum(1, np.asarray(big.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(3)), float) / 255) * 165).astype('u1'))
    k = np.asarray(big, float) / 255; a = np.maximum(k * 255, np.asarray(edge, float)); rgb = [(k * 255 * c).astype('u1') for c in color]
    sheet.paste(Image.fromarray(np.dstack(rgb + [a.astype('u1')])), (i % 8 * N, i // 8 * N))
for i, c in enumerate(CELLS):
    s = np.zeros((N, N), 'u1')
    for y, row in enumerate(G[c].split()):
        for x in range(5):
            if int(row, 16) >> (4 - x) & 1: s[18 + y * D:18 + (y + 1) * D, 31 + x * D:31 + (x + 1) * D] = 255
    put(i, s, (1, 1, 1))
y, x = np.mgrid[:N, :N]
put(24, ((np.hypot(x - 63.5, y - 63.5) < 38) * 255).astype('u1'), (1, 0.06, 0.04))                 # the red dot
put(25, np.full((N, N), 255, 'u1'), (1, 1, 1))                                                      # all white, for lines
sheet.save(sys.argv[1])
