"""
Zweitmarkierung einer Stichprobe (Schritt A2): wie genau sind die bisherigen CVAT-Markierungen?

  select   wählt 30 sichtbare Spitzen aus den Prüfsätzen (15 rechts, 15 links, fester Zufall), kopiert die Bilder
           nach DartVision/relabel-<datum>/ (CVAT-Share) und schreibt die Liste relabel_list.csv dazu.
           Die Liste nennt nur das Feld des neuen Darts, nicht die alte Lage (Blindmarkierung).
  compare  liest den CVAT-Export der Zweitmarkierung und vergleicht je Spitze mit der bisherigen Markierung:
           Abstand in Pixeln und mm, zerlegt entlang/quer zur Dartachse, getrennt nach Seite.

Aufrufe (aus sources/dartvision):
  python tools/reference/relabel.py select
  python tools/reference/relabel.py compare <cvat_export.zip> [--dir DartVision/relabel-20261218]

Die Zweitmarkierung gilt als unabhängig nur, wenn sie OHNE Vormarkierung in einer neuen CVAT-Aufgabe gesetzt wird.
"""
import argparse, csv, glob, math, os, shutil, sys, time

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
import compare_pipeline as cp  # noqa: E402
import detect_reference as dr  # noqa: E402
import import_cvat as ic  # noqa: E402

N_PER_SIDE = 15
SEED = 20261217
LIST_NAME = 'relabel_list.csv'


def select(a):
    rng = np.random.default_rng(SEED)
    cand = {}
    for s, first, last, side in cp.test_sessions():
        gt = os.path.join(cp.GT_DIR, f'{s}_tips.csv')
        if not os.path.exists(gt):
            continue
        for r in dr.read_ground_truth(gt):
            if (r['reference'] and 'tip_px' in r and r.get('visibility') == 'sichtbar'
                    and (not first or r['image'] >= first) and (not last or r['image'] <= last)):
                cand.setdefault(side, []).append((s, r))
    out_dir = a.dir or os.path.join(ROOT, 'DartVision', 'relabel-' + time.strftime('%Y%m%d'))
    os.makedirs(out_dir, exist_ok=True)
    rows = []
    for side, lst in sorted(cand.items()):
        pick = rng.choice(len(lst), size=min(N_PER_SIDE, len(lst)), replace=False)
        for i in sorted(pick):
            s, r = lst[i]
            new = f'{s}_{r["image"]}'
            shutil.copy2(os.path.join(ROOT, 'DartVision', s, r['image']), os.path.join(out_dir, new))
            rows.append(dict(file=new, session=s, image=r['image'], side=side, field=r['field']))
    with open(os.path.join(out_dir, LIST_NAME), 'w', encoding='utf-8', newline='') as f:
        f.write('# Zweitmarkierung: je Bild NUR die Spitze des neuen Darts (Feld laut Spalte field) markieren,\r\n'
                '# Label tip, stark vergrößert, auf das Ende der sichtbaren Stahlspitze. Ohne Vormarkierung.\r\n')
        f.write('file;session;image;side;field\r\n')
        for r in rows:
            f.write(f"{r['file']};{r['session']};{r['image']};{r['side']};{r['field']}\r\n")
    print(f'{len(rows)} Bilder nach {out_dir} kopiert, Liste {LIST_NAME}')


def compare(a):
    out_dir = a.dir or sorted(glob.glob(os.path.join(ROOT, 'DartVision', 'relabel-*')))[-1]
    lst = {}
    with open(os.path.join(out_dir, LIST_NAME), encoding='utf-8') as f:
        for line in f:
            if line.startswith('#') or line.startswith('file;') or not line.strip():
                continue
            file, s, image, side, field = line.rstrip('\r\n').split(';')
            lst[file] = dict(session=s, image=image, side=side, field=field)
    old = {}
    for s in {v['session'] for v in lst.values()}:
        for r in dr.read_ground_truth(os.path.join(cp.GT_DIR, f'{s}_tips.csv')):
            if 'tip_px' in r:
                old[(s, r['image'])] = r
    boards = {}
    root = ic.read_xml(a.export)
    res = []
    for im in root.iter('image'):
        file = os.path.basename(im.get('name'))
        if file not in lst:
            continue
        info = lst[file]
        s = info['session']
        if s not in boards:
            boards[s] = cp.SessionBoards(os.path.join(ROOT, 'DartVision', s))
        board = boards[s].for_image(info['image'])[0]
        path = os.path.join(out_dir, file)
        w_raw, h_raw = Image.open(path).size
        orient = Image.open(path).getexif().get(274, 1)
        w_xml, h_xml = int(float(im.get('width'))), int(float(im.get('height')))
        o = old[(s, info['image'])]
        p_old = np.array(o['tip_px'])
        pts = [np.array(ic.to_raw(*map(float, pt.get('points').split(';')[0].split(',')), w_xml, h_xml, w_raw, h_raw, orient))
               for pt in im.iter('points') if pt.get('label') == 'tip']
        if not pts:
            print(f'{file}: keine neue Markierung')
            continue
        p_new = min(pts, key=lambda q: np.linalg.norm(q - p_old))   # die Spitze des neuen Darts
        d_px = float(np.linalg.norm(p_new - p_old))
        if d_px > 40:
            print(f'{file}: nächste Markierung {d_px:.0f} px entfernt – anderer Dart markiert? übersprungen')
            continue
        b_old, b_new = np.array(board.to_board(p_old)), np.array(board.to_board(p_new))
        u = board.dart_direction(p_old)          # Bildrichtung vom Brett zum Dart (Kameralage)
        b1 = np.array(board.to_board(p_old + u * 20))
        ad = (b1 - b_old) / np.linalg.norm(b1 - b_old)
        e = b_new - b_old
        res.append(dict(file=file, side=info['side'], d_px=d_px, d_mm=float(np.linalg.norm(e)),
                        along=float(e @ ad), cross=float(e @ np.array([-ad[1], ad[0]]))))
    if not res:
        sys.exit('keine vergleichbaren Markierungen gefunden')
    lines = [f'Zweitmarkierung vs. bisherige Markierung ({len(res)} Spitzen, Export {os.path.basename(a.export)})',
             'entlang = entlang der Dartachse, + = neue Markierung liegt weiter zum Dartkörper hin', '']
    for grp in ('gesamt', 'rechts', 'links'):
        g = [r for r in res if grp == 'gesamt' or r['side'] == grp]
        if not g:
            continue
        d = np.array([r['d_mm'] for r in g])
        al = np.array([r['along'] for r in g])
        cr = np.array([r['cross'] for r in g])
        lines.append(f"{grp:7s} n={len(g):2d}  Abstand Median {np.median(d):.2f} mm ({np.median([r['d_px'] for r in g]):.1f} px), "
                     f"P90 {np.percentile(d, 90):.2f} mm, Max {d.max():.2f} mm | entlang |Median| {np.median(np.abs(al)):.2f}, "
                     f"Versatz {np.median(al):+.2f} mm | quer |Median| {np.median(np.abs(cr)):.2f}, Versatz {np.median(cr):+.2f} mm")
    lines += ['', 'Einzelwerte:'] + [f"  {r['file']}: {r['d_mm']:.2f} mm ({r['d_px']:.1f} px), entlang {r['along']:+.2f}, quer {r['cross']:+.2f}"
                                     for r in sorted(res, key=lambda r: -r['d_mm'])]
    lines += ['', 'Lesart: Die Streuung zweier Markierungen ist etwa √2 × die Streuung einer einzelnen. '
              'Ein Modellfehler unter dem Median/√2 ist mit diesen Markierungen nicht mehr messbar.']
    text = '\n'.join(lines) + '\n'
    os.makedirs(os.path.join(ROOT, 'prev', 'reference'), exist_ok=True)
    out = os.path.join(ROOT, 'prev', 'reference', 'relabel_compare.txt')
    open(out, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text + f'gespeichert: {out}')


def main():
    ap = argparse.ArgumentParser(description='Zweitmarkierung auswählen und vergleichen')
    sub = ap.add_subparsers(dest='cmd', required=True)
    s = sub.add_parser('select')
    s.add_argument('--dir')
    c = sub.add_parser('compare')
    c.add_argument('export')
    c.add_argument('--dir')
    a = ap.parse_args()
    select(a) if a.cmd == 'select' else compare(a)


if __name__ == '__main__':
    main()
