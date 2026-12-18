"""
Auswertung der Eck-Darts: echte Lage aus den Drähten, nicht aus der KI.

Ein Eck-Dart berührt mit der Stahlspitze (am Sisal) einen Ringdraht und einen Sektordraht. Seine Mitte liegt daher
(Drahtbreite/2 + Spitzendurchmesser/2) neben der Mitte beider Drähte, im angegebenen Feld. Die Drahtmitten werden
im Kalibrierfoto der Sitzung (leere Scheibe) direkt im Bild gemessen (wie wire_crossings.py), also unabhängig von
Spitzen-KI, Markierung und Normmaßen. Diese Definition ist für alle Eck-Messungen gleich.

Verglichen werden:
  roh   Spitze der App (Modell) über die Homographie, ohne Drahtkorrektur
  app   Position der App nach Drahtkorrektur (board_x/board_y in throws.csv)
  korr  roh + Zusatzschritt Spitzenversatz (tip_offset.py), Radius fest --radius (Standard: gemessen, 1,0 mm)
Fehler = erkannt - echt, zerlegt entlang der Dartachse (+ = zum Dartkörper hin, - = vom Dartkörper weg) und quer.
Je Dart wird außerdem der Spitzenradius geschätzt, der den Rohfehler erklären würde (nur protokolliert, nie zum
Einstellen verwendet).

Aufrufe (aus sources/dartvision):
  python tools/reference/corner_eval.py                                   # Eck-Darts Sektor 20 (18.12.)
  python tools/reference/corner_eval.py --cases tools/reference/corner_darts_tilt_<datum>.csv --out corner_tilt
  … --redetect tools/ml/models/tip_net_20261217-0931.onnx
      Erkennung neu (detect_reference.py, unverändert) mit der leeren Scheibe (letztes Kalibrierfoto) als Vorher-Bild,
      statt der App-Ergebnisse. Für Sitzungen, in denen zwischen den Darts kein Leerbild entstand.
"""
import argparse, csv, math, os, sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
sys.path.insert(0, HERE)
import calibrate_reference as cal  # noqa: E402
import compare_pipeline as cp  # noqa: E402
import tip_offset  # noqa: E402
import wire_crossings as wc  # noqa: E402

WIRE_MM = 1.0        # Breite Ring- und Sektordraht am Sisal (Messung Benutzer 18.12.)
BULL_WIRE_MM = 2.0   # Inner-/Outer-Bull-Draht
TIP_MM = 2.0         # Spitzendurchmesser am Sisal (Messung Benutzer 18.12.)

# Erfolgskriterium (festgelegt 18.12. VOR der Zusatzmessung, nicht nachträglich ändern)
CRIT_REDUCTION = 0.40     # je Sektor und Seite: Median korr <= (1 - 0,40) × Median roh …
CRIT_MIN_GAIN_MM = 0.30   # … und mindestens 0,30 mm besser
CRIT_WORSE_MM = 0.30      # kein einzelner Dart mehr als 0,30 mm schlechter als roh
CRIT_BIAS_MM = 0.40       # je Neigungsrichtung und Seite: |Median entlang| nach Korrektur <= 0,40 mm


def wire_index(name):
    """'13|6' -> Index i des Drahts zwischen SECTORS[i] und SECTORS[i+1]."""
    a, b = (int(x) for x in name.split('|'))
    n = len(cal.SECTORS)
    for i in range(n):
        if {cal.SECTORS[i], cal.SECTORS[(i + 1) % n]} == {a, b}:
            return i
    raise ValueError(f'unbekannter Sektordraht {name}')


def sector_dir(sector):
    k = cal.SECTORS.index(sector)
    a = math.pi / 2 - k * cal.SECTOR
    return np.array([math.cos(a), math.sin(a)])


# Eck-Darts vom 18.12. (Sektor 20), aus den Bildern bestimmt
DEFAULT_CASES = [
    # Sitzung, Bild, Seite, Sektor, Feld, Ringdraht, Ringseite (+1 außerhalb / -1 innerhalb), Sektordraht, Neigung, Richtung, Hinweis
    ('20261218-083955', 'img_0002.jpg', 'rechts', 20, 'T20', 'triple_aussen', -1, '20|1', 'gerade', '-', ''),
    ('20261218-083955', 'img_0004.jpg', 'rechts', 20, 'T20', 'triple_innen', +1, '5|20', 'gerade', '-', ''),
    ('20261218-083955', 'img_0006.jpg', 'rechts', 20, 'D20', 'double_aussen', -1, '20|1', 'gerade', '-', 'Ecke angenommen (App fand den Dart nicht)'),
    ('20261218-083955', 'img_0007.jpg', 'rechts', 20, 'D20', 'double_innen', +1, '5|20', 'gerade', '-', ''),
    ('20261218-083955', 'img_0008.jpg', 'rechts', 20, 'S20', 'triple_aussen', +1, '5|20', 'gerade', '-', ''),
    ('20261218-083955', 'img_0010.jpg', 'rechts', 20, 'S20', 'triple_innen', -1, '20|1', 'gerade', '-', ''),
    ('20261218-083955', 'img_0015.jpg', 'rechts', 20, 'DB', 'inner_bull', -1, None, 'gerade', '-', 'nur radial'),
    ('20261218-085012', 'img_0004.jpg', 'links', 20, 'T20', 'triple_aussen', -1, '20|1', 'gerade', '-', ''),
    ('20261218-085012', 'img_0005.jpg', 'links', 20, 'T20', 'triple_innen', +1, '5|20', 'gerade', '-', ''),
    ('20261218-085012', 'img_0006.jpg', 'links', 20, 'D20', 'double_aussen', -1, '20|1', 'gerade', '-', ''),
    ('20261218-085012', 'img_0007.jpg', 'links', 20, 'D20', 'double_innen', +1, '5|20', 'gerade', '-', ''),
    ('20261218-085012', 'img_0008.jpg', 'links', 20, 'S20', 'triple_aussen', +1, '20|1', 'gerade', '-', ''),
    ('20261218-085012', 'img_0009.jpg', 'links', 20, 'S20', 'triple_innen', -1, '5|20', 'gerade', '-', ''),
]


def read_cases(path):
    out = []
    with open(path, encoding='utf-8-sig', errors='replace') as f:
        text = f.read()
    delim = ';' if text.count(';') >= text.count('\t') else '\t'      # Excel speichert evtl. mit Tab
    for r in csv.DictReader(text.splitlines(), delimiter=delim):
        if not r.get('bild') or not r.get('sitzung'):
            continue
        img = r['bild'].strip()
        img = img if img.endswith('.jpg') else img + '.jpg'
        side_ring = +1 if r['ringseite'].strip().startswith('au') else -1
        strength = (r.get('staerke') or '').strip()
        direction = r['richtung'].strip()
        # Was tatsächlich gesteckt wurde, hat Vorrang vor dem Plan (Spalten gesteckt_*, falls ausgefüllt)
        direction = (r.get('gesteckt_richtung') or '').strip() or direction
        strength = (r.get('gesteckt_staerke') or '').strip() or strength
        tilt = (r.get('neigung_soll') or strength or '').strip()
        if strength and strength != '-' and direction != 'gerade':
            direction = f'{direction}/{strength}'
        note = '; '.join(x for x in ((r.get('bemerkung') or '').strip(), (r.get('referenzfoto') or '').strip()) if x)
        out.append((r['sitzung'].strip(), img, r['seite'].strip(), int(r['sektor']), r['feld'].strip(),
                    r['draht_ring'].strip(), side_ring, r['draht_sektor'].strip() or None, tilt, direction, note))
    return out


def truth(res, wires, ring, ring_side, wire_name, sector):
    off = (WIRE_MM + TIP_MM) / 2
    if ring == 'inner_bull':
        return np.array([0.0, cal.DOUBLE_BULL - TIP_MM / 2]), 'nur radial'
    wi = wire_index(wire_name)
    m = wires.get((ring, wi))
    if m is None or m['radial_mm'] is None or m['tangential_mm'] is None:
        return None, 'Draht nicht messbar'
    R = m['radius_mm'] + m['radial_mm'] + ring_side * off
    wa = cal.wire_angle(wi)
    d = np.array([math.cos(wa), math.sin(wa)])
    nrm = np.array([-d[1], d[0]])
    s = 1.0 if nrm @ sector_dir(sector) > 0 else -1.0        # ins Innere des Sektors
    c = m['tangential_mm'] + s * off
    return d * math.sqrt(R * R - c * c) + nrm * c, ''


def stats(g, k):
    e = np.array([r[k] for r in g])
    return float(np.median(e[:, 0])), float(e[:, 0].max()), float(np.median(e[:, 1])), float(np.median(e[:, 2]))


def main():
    ap = argparse.ArgumentParser(description='Eck-Darts gegen die echte Lage auswerten')
    ap.add_argument('--radius', type=float, default=TIP_MM / 2, help='Spitzenradius für die Korrektur (fest, mm)')
    ap.add_argument('--cases', help='Tabelle der Eck-Darts (CSV); ohne: Sektor-20-Messung vom 18.12.')
    ap.add_argument('--out', default='corner_eval', help='Name der Ergebnisdatei unter prev/reference')
    ap.add_argument('--redetect', help='Spitzen-Modell (ONNX): Erkennung je Bild gegen die leere Scheibe wiederholen')
    a = ap.parse_args()
    radius = a.radius
    cases = read_cases(a.cases) if a.cases else DEFAULT_CASES
    if a.redetect:
        import onnxruntime as ort
        import detect_reference as dr
        dr.TIP_MODEL = ort.InferenceSession(a.redetect, providers=['CPUExecutionProvider'])
    rows, cache = [], {}
    for sess, img, side, sector, field, ring, ring_side, wire, tilt_soll, direction, note in cases:
        sdir = os.path.join(ROOT, 'DartVision', sess)
        if sess not in cache:
            sb = cp.SessionBoards(sdir)
            calib = sorted(f for f in os.listdir(sdir) if f.startswith('calib_') and f.endswith('.jpg'))[-1]
            res, wrows, _, _ = wc.measure(os.path.join(sdir, calib))
            wires = {(w['ring'], w['wire']): w for w in wrows}
            app = {}
            for line in open(os.path.join(sdir, 'throws.csv'), encoding='utf-8'):
                if line.startswith('img'):
                    f = line.rstrip('\r\n').split(';')
                    app[f[0]] = f
            if a.redetect:
                app = {}
                empty_img = dr.load(os.path.join(sdir, calib))
                gray = dr.cv2.cvtColor(empty_img, dr.cv2.COLOR_BGR2GRAY).astype(np.float32)
                for case in cases:
                    if case[0] != sess:
                        continue
                    bd, mask = sb.for_image(case[1])[:2]
                    det, c = dr.detect_and_classify(bd, empty_img, dr.load(os.path.join(sdir, case[1])), mask, None, gray)
                    if det is not None:
                        app[case[1]] = ['', '', '', '', c['field'], c['status'], '', '', det['tip'][0], det['tip'][1], '', '',
                                        det['axis'][0], det['axis'][1], c['board_mm'][0], c['board_mm'][1]]
            cache[sess] = (sb, res, wires, app)
        sb, res, wires, app = cache[sess]
        t, kind = truth(res, wires, ring, ring_side, wire, sector)
        row = dict(sess=sess, img=img, side=side, sector=sector, field=field, ring=ring, wire=wire or '',
                   tilt_soll=tilt_soll, dir=direction, note=note or kind)
        rows.append(row)
        f = app.get(img)
        if t is None or f is None or not f[8]:
            row['status'] = 'App ohne Position' if t is not None else kind
            continue
        board = sb.for_image(img)[0]
        tip = np.array([float(f[8]), float(f[9])])
        axis = np.array([float(f[12]), float(f[13])])
        raw = np.array(board.to_board(tip), float)
        cr = tip_offset.correct(board, tip, axis, radius)
        o1 = tip_offset.correct(board, tip, axis, 1.0)['offset']
        b1 = np.array(board.to_board(tip + axis * 20.0), float)
        ad = (b1 - raw) / np.linalg.norm(b1 - raw)
        cd = np.array([-ad[1], ad[0]])
        row.update(status='ok', app_field=f[4], app_status=f[5], tilt_est=cr['tilt_deg'])
        if ring != 'inner_bull':
            row['rho_fit'] = float(-((raw - t) @ o1) / (o1 @ o1))
        for k, v in (('roh', raw), ('app', np.array([float(f[14]), float(f[15])])), ('korr', cr['board_corr'])):
            e = v - t
            if ring == 'inner_bull':
                e = (np.linalg.norm(v) - np.linalg.norm(t)) * (t / np.linalg.norm(t))
            row[k] = (float(np.linalg.norm(e)), float(e @ ad), float(e @ cd))

    ok = [r for r in rows if r['status'] == 'ok' and r['roh'][0] < 20]
    fails = [r for r in rows if r['status'] == 'ok' and r['roh'][0] >= 20]
    missing = [r for r in rows if r['status'] != 'ok']
    fmt = lambda e: f'{e[0]:5.2f} {e[1]:+6.2f} {e[2]:+6.2f}'
    L = [('Erkennung neu gegen leere Scheibe, Modell ' + os.path.basename(a.redetect)) if a.redetect else 'Erkennung: App (throws.csv)',
         f'Eck-Darts gegen echte Lage (Draht {WIRE_MM} mm, Spitze {TIP_MM} mm, Korrektur-Radius fest {radius:.2f} mm)',
         'Fehler = erkannt - echt in mm: |e|, entlang Achse (+ zum Dartkörper, - vom Dartkörper weg), quer', '',
         f"{'Seite':7s}{'Bild':6s}{'Sek':4s}{'Feld':10s}{'Ecke':14s}{'Neig.':8s}{'Richtung':28s}{'App':11s}"
         f"{'roh |e| entl. quer':>21s}{'korr |e| entl. quer':>22s}{'Neig.Bild':>10s}{'rho':>6s}  Hinweis"]
    for r in rows:
        head = f"{r['side']:7s}{r['img'][4:8]:6s}{r['sector']:<4d}{r['field']:10s}{r['ring']:14s}{r['tilt_soll']:8s}{r['dir']:28s}"
        if r['status'] != 'ok':
            L.append(head + f"{'-':11s}{'':>59s}  {r['status']}; {r['note']}")
            continue
        rho = f"{r['rho_fit']:6.2f}" if 'rho_fit' in r else f"{'-':>6s}"
        L.append(head + f"{r['app_field'] + ' ' + r['app_status'][:5]:11s}{fmt(r['roh']):>21s}{fmt(r['korr']):>22s}"
                        f"{r['tilt_est']:9.1f}°{rho}  {r['note']}")
    L.append('')

    def block(title, groups):
        L.append(title)
        for name, g in groups:
            if not g:
                continue
            ro, ko = stats(g, 'roh'), stats(g, 'korr')
            rf = [r['rho_fit'] for r in g if 'rho_fit' in r]
            L.append(f"  {name:22s} n={len(g):2d} | roh: Median {ro[0]:.2f}, Max {ro[1]:.2f}, entlang {ro[2]:+.2f}, quer {ro[3]:+.2f}"
                     f" | korr: Median {ko[0]:.2f}, Max {ko[1]:.2f}, entlang {ko[2]:+.2f}, quer {ko[3]:+.2f}"
                     + (f" | Radius aus Daten {np.median(rf):.2f}" if rf else ''))

    sides = [s for s in ('rechts', 'links') if any(r['side'] == s for r in ok)]
    block('Je Seite:', [(s, [r for r in ok if r['side'] == s]) for s in sides] + [('gesamt', ok)])
    sectors = sorted({r['sector'] for r in ok})
    block('Je Sektor und Seite:', [(f'{s} Sektor {k}', [r for r in ok if r['side'] == s and r['sector'] == k])
                                   for s in sides for k in sectors])
    dirs = sorted({r['dir'] for r in ok})
    base_dirs = sorted({r['dir'].split('/')[0] for r in ok})
    if base_dirs != dirs:
        block('Je Richtung und Seite (Stärken zusammen):', [(f'{s} {d}', [r for r in ok if r['side'] == s and r['dir'].split('/')[0] == d])
                                                          for s in sides for d in base_dirs])
    block('Je Neigungsrichtung und Seite (- = gerade):', [(f'{s} {d}', [r for r in ok if r['side'] == s and r['dir'] == d])
                                                          for s in sides for d in dirs])
    if fails or missing:
        L.append('Nicht gewertet: ' + ', '.join(f"{r['side']} {r['img']} ({r.get('app_field', r['status'])})" for r in fails + missing))

    # Erfolgskriterium
    L += ['', 'Erfolgskriterium (festgelegt vor der Messung):']
    passed = True
    for s in sides:
        for k in sectors:
            g = [r for r in ok if r['side'] == s and r['sector'] == k]
            if not g:
                continue
            ro, ko = stats(g, 'roh')[0], stats(g, 'korr')[0]
            good = ko <= (1 - CRIT_REDUCTION) * ro and ro - ko >= CRIT_MIN_GAIN_MM
            passed &= good
            L.append(f"  {'OK    ' if good else 'NICHT '} {s} Sektor {k}: Median {ro:.2f} -> {ko:.2f} mm "
                     f"(verlangt <= {(1 - CRIT_REDUCTION) * ro:.2f} und >= {CRIT_MIN_GAIN_MM} mm besser)")
    worse = [r for r in ok if r['korr'][0] - r['roh'][0] > CRIT_WORSE_MM]
    passed &= not worse
    L.append(f"  {'OK    ' if not worse else 'NICHT '} kein Dart mehr als {CRIT_WORSE_MM} mm schlechter"
             + ('' if not worse else ': ' + ', '.join(f"{r['side']} {r['img']} {r['roh'][0]:.2f}->{r['korr'][0]:.2f}" for r in worse)))
    for s in sides:
        for d in dirs:
            g = [r for r in ok if r['side'] == s and r['dir'] == d]
            if not g:
                continue
            b = stats(g, 'korr')[2]
            good = abs(b) <= CRIT_BIAS_MM
            passed &= good
            L.append(f"  {'OK    ' if good else 'NICHT '} {s} Richtung {d}: Versatz entlang nach Korrektur {b:+.2f} mm (n={len(g)}, verlangt |…| <= {CRIT_BIAS_MM})")
    L.append(f"  => {'BESTANDEN' if passed else 'NICHT BESTANDEN'}")

    L += ['', 'Gemessene Drahtmitten (Mittel über alle Sektoren, Kalibrierungs-Bezugssystem), Norm in Klammern:']
    norm = dict(triple_innen=98.5, triple_aussen=107.5, double_innen=161.5, double_aussen=169.5)
    for sess, (sb, res, wires, app) in cache.items():
        parts = []
        for ring in norm:
            v = [w['radius_mm'] + w['radial_mm'] for (rg, _), w in wires.items() if rg == ring and w['radial_mm'] is not None]
            if v:
                parts.append(f'{ring} {np.mean(v):.2f} ({norm[ring]})')
        L.append(f'  {sess}: ' + ', '.join(parts))
    text = '\n'.join(L) + '\n'
    os.makedirs(os.path.join(ROOT, 'prev', 'reference'), exist_ok=True)
    path = os.path.join(ROOT, 'prev', 'reference', a.out + '.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text + f'gespeichert: {path}')


if __name__ == '__main__':
    main()
