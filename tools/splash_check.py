# usage: python3 -I splash_check.py <shots dir> <reference png> <tick>...  -> mean abs diff of each tick vs reference
import sys
from PIL import Image, ImageChops, ImageStat
ref = Image.open(sys.argv[2]).convert('RGB')
worst = 0
for t in sys.argv[3:]:
    d = ImageStat.Stat(ImageChops.difference(ref, Image.open(f'{sys.argv[1]}/tick_{t}.png').convert('RGB')).convert('L')).mean[0]
    worst = max(worst, d); print(f'tick {t}: mean abs diff {d:.2f}')
print('PASS' if worst <= 4 else 'FAIL', f'(worst {worst:.2f}, limit 4)')
sys.exit(0 if worst <= 4 else 1)
