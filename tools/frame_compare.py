# usage: python3 -I frame_compare.py --ticks DIR                     -> the shot ticks (shots[].state.frame), comma-separated
#        python3 -I frame_compare.py --script DIR                    -> the inputLog as a RUNNY_INPUT_SCRIPT value
#        python3 -I frame_compare.py DIR SHOTS [--limits FILE]       -> per-shot mean abs diff (0-255 over R, G, B)
# DIR holds manifest.json and the reference PNGs (the reference asset's frames/); SHOTS holds the port's tick_<N>.png.
# The reference is composited over black (rgb * alpha / 255); the port PNG is read as opaque RGB. --limits FILE is a
# JSON object keyed by the two-digit shot prefix ("02": 6.0, ...) plus an optional "mean"; a breach or a missing port
# PNG prints FAIL and exits 1. Python 3 + Pillow only (Pillow is needed only for the comparison).
import json
import os
import sys


def load_manifest(directory):
    with open(os.path.join(directory, 'manifest.json'), encoding='utf-8') as f:
        return json.load(f)


def ticks(directory):
    return ','.join(str(shot['state']['frame']) for shot in load_manifest(directory)['shots'])


def number(v):
    return str(int(v)) if float(v).is_integer() else str(v)


def script(directory):
    # An event logged at frame F takes effect in the step that produces frame F + 1 (InputScriptSettings syntax).
    out = []
    for e in load_manifest(directory)['inputLog']:
        t = e['frame'] + 1
        move = f"{t}:move={number(e['x'])}/{number(e['y'])}"
        kind = e['type']
        if kind == 'mousemove':
            out.append(move)
        elif kind == 'mousedown':
            out += [move, f'{t}:press']
        elif kind == 'mouseup':
            out += [move, f'{t}:release']
        else:
            raise SystemExit(f'unexpected inputLog type {kind}')
    return ','.join(out)


def shot_diff(ref_path, port_path):
    from PIL import Image
    ref = Image.open(ref_path).convert('RGBA')
    port = Image.open(port_path).convert('RGB')
    if ref.size != port.size:
        raise SystemExit(f'size mismatch: {ref_path} {ref.size} vs {port_path} {port.size}')
    total = 0.0
    for (r, g, b, a), (pr, pg, pb) in zip(ref.getdata(), port.getdata()):
        k = a / 255.0
        total += abs(r * k - pr) + abs(g * k - pg) + abs(b * k - pb)
    return total / (3 * ref.size[0] * ref.size[1])


def compare(directory, shots_dir, limits_path):
    limits = {}
    if limits_path is not None:
        with open(limits_path, encoding='utf-8') as f:
            limits = json.load(f)
    failed = False
    values = []
    for shot in load_manifest(directory)['shots']:
        name = shot['file']
        prefix = name.split('_')[0]
        tick = shot['state']['frame']
        port = os.path.join(shots_dir, f'tick_{tick}.png')
        if not os.path.exists(port):
            print(f'{prefix} tick {tick}: FAIL missing {port}')
            failed = True
            continue
        d = shot_diff(os.path.join(directory, name), port)
        values.append(d)
        line = f'{prefix} tick {tick}: {d:.2f}'
        if prefix in limits and d > float(limits[prefix]):
            line += f' FAIL (limit {float(limits[prefix]):.2f})'
            failed = True
        print(line)
    mean = sum(values) / len(values) if values else 0.0
    worst = max(values) if values else 0.0
    line = f'mean {mean:.2f}'
    if 'mean' in limits and mean > float(limits['mean']):
        line += f" FAIL (limit {float(limits['mean']):.2f})"
        failed = True
    print(line)
    print(f'max {worst:.2f}')
    print('FAIL' if failed else 'PASS')
    return 1 if failed else 0


def main(argv):
    if len(argv) == 2 and argv[0] == '--ticks':
        print(ticks(argv[1]))
        return 0
    if len(argv) == 2 and argv[0] == '--script':
        print(script(argv[1]))
        return 0
    if len(argv) == 2:
        return compare(argv[0], argv[1], None)
    if len(argv) == 4 and argv[2] == '--limits':
        return compare(argv[0], argv[1], argv[3])
    print('usage: frame_compare.py --ticks DIR | --script DIR | DIR SHOTS [--limits FILE]', file=sys.stderr)
    return 2


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
