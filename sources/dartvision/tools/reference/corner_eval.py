"""
Auswertung der Eck-Darts (18.12.2026): echte Lage aus den Drähten, nicht aus der KI.

Ein Eck-Dart berührt mit der Stahlspitze einen Ringdraht und einen Sektordraht. Seine Mitte liegt daher
  (Drahtbreite/2 + Spitzendurchmesser/2) neben der Mitte beider Drähte, im angegebenen Feld.
Die Drahtmitten werden im Kalibrierfoto der Sitzung (leere Scheibe) direkt im Bild gemessen (wie wire_crossings.py),
also unabhängig von Spitzen-KI, Markierung und Normmaßen. Ergebnis in Scheiben-mm im Bezugssystem der Kalibrierung.

Verglichen werden:
  roh       Spitze der App (Modell) über die Homographie, ohne Drahtkorrektur
  app       Position der App nach Drahtkorrektur (board_x/board_y in throws.csv)
  korr      roh + Zusatzschritt Spitzenversatz (tip_offset.py) mit Radius --radius (Standard: gemessene Spitze / 2)
Außerdem wird der Spitzenradius aus den Daten geschätzt (je Dart: welcher Radius erklärt den Fehler entlang der
vorhergesagten Versatzrichtung) und mit dem gemessenen verglichen.
Fehler = erkannt - echt, zerlegt entlang der Dartachse (+ = erkannt liegt zum Dartkörper hin, - = vom Dartkörper weg)
und quer dazu.

Aufruf: python tools/reference/corner_eval.py [--radius 1.0]
"""
import math, os, sys

import cv2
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

# Tatsächliche Lage je Bild, aus den Bildern bestimmt (18.12.): Ringdraht, Sektordraht (Index wie cal.wire_angle),
# Seite des Rings (+1 = außerhalb des Drahts, -1 = innerhalb). Sektor 20 liegt zwischen Draht 19 (5|20) und 0 (20|1).
W20_1, W5_20 = 0, 19
CASES = [
    # Sitzung, Bild, Seite, Feld, Ringdraht, Ringseite, Sektordraht, Hinweis
    ('20261218-083955', 'img_0002.jpg', 'rechts', 'T20', 'triple_aussen', -1, W20_1, ''),
    ('20261218-083955', 'img_0004.jpg', 'rechts', 'T20', 'triple_innen', +1, W5_20, ''),
    ('20261218-083955', 'img_0006.jpg', 'rechts', 'D20', 'double_aussen', -1, W20_1, 'Ecke angenommen (App fand den Dart nicht)'),
    ('20261218-083955', 'img_0007.jpg', 'rechts', 'D20', 'double_innen', +1, W5_20, ''),
    ('20261218-083955', 'img_0008.jpg', 'rechts', 'S20', 'triple_aussen', +1, W5_20, ''),
    ('20261218-083955', 'img_0010.jpg', 'rechts', 'S20', 'triple_innen', -1, W20_1, ''),
    ('20261218-083955', 'img_0015.jpg', 'rechts', 'DB', 'inner_bull', -1, None, 'nur radial'),
    ('20261218-085012', 'img_0004.jpg', 'links', 'T20', 'triple_aussen', -1, W20_1, ''),
    ('20261218-085012', 'img_0005.jpg', 'links', 'T20', 'triple_innen', +1, W5_20, ''),
    ('20261218-085012', 'img_0006.jpg', 'links', 'D20', 'double_aussen', -1, W20_1, ''),
    ('20261218-085012', 'img_0007.jpg', 'links', 'D20', 'double_innen', +1, W5_20, ''),
    ('20261218-085012', 'img_0008.jpg', 'links', 'S20', 'triple_aussen', +1, W20_1, ''),
    ('20261218-085012', 'img_0009.jpg', 'links', 'S20', 'triple_innen', -1, W5_20, ''),
]


def measured_wires(calib_path):
    """Ring- und Sektordrahtlagen nahe Sektor 20, im Kalibrierfoto gemessen (Kalibrierungs-Bezugssystem)."""
    res, rows, _, _ = wc.measure(calib_path)
    out = {}
    for r in rows:
        if r['wire'] in (W20_1, W5_20):
            out[(r['ring'], r['wire'])] = r
    return res, out


def truth(res, wires, ring, ring_side, wire):
    off = (WIRE_MM + TIP_MM) / 2
    p = res['profile']
    if ring == 'inner_bull':
        r = cal.DOUBLE_BULL - TIP_MM / 2      # Spitze berührt die Innenkante des Bull-Drahts, oben (Richtung 20)
        return np.array([0.0, r]), 'radial'
    m = wires[(ring, wire)]
    if m['radial_mm'] is None or m['tangential_mm'] is None:
        return None, 'Draht nicht messbar'
    R = m['radius_mm'] + m['radial_mm'] + ring_side * off
    wa = cal.wire_angle(wire)
    d = np.array([math.cos(wa), math.sin(wa)])
    nrm = np.array([-d[1], d[0]])
    s = 1.0 if nrm @ np.array([0.0, 1.0]) > 0 else -1.0    # Richtung ins Innere von Sektor 20
    c = m['tangential_mm'] + s * off
    return d * math.sqrt(R * R - c * c) + nrm * c, ''


def board_field_ok(r, k):
    """Feld aus der Position k (roh/korr) gleich dem Feld der echten Lage (Profil der Kalibrierung)."""
    return r.get(f'{k}_field', r.get('app_field')) == r['truth_field'] if k == 'korr' else r['app_field'] == r['truth_field']


def main():
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument('--radius', type=float, default=TIP_MM / 2)
    radius = ap.parse_args().radius
    out_rows = []
    cache = {}
    for sess, img, side, field, ring, ring_side, wire, note in CASES:
        sdir = os.path.join(ROOT, 'DartVision', sess)
        if sess not in cache:
            sb = cp.SessionBoards(sdir)
            calib = sorted(f for f in os.listdir(sdir) if f.startswith('calib_') and f.endswith('.jpg'))[-1]
            res, wires = measured_wires(os.path.join(sdir, calib))
            app = {}
            for line in open(os.path.join(sdir, 'throws.csv'), encoding='utf-8'):
                if line.startswith('img'):
                    f = line.rstrip('\r\n').split(';')
                    app[f[0]] = f
            cache[sess] = (sb, res, wires, app)
        sb, res, wires, app = cache[sess]
        t, kind = truth(res, wires, ring, ring_side, wire)
        row = dict(sess=sess, img=img, side=side, field=field, ring=ring, note=note or kind)
        out_rows.append(row)
        f = app.get(img)
        if t is None or f is None or not f[8]:
            row['status'] = 'App ohne Position' if t is not None else kind
            continue
        board = sb.for_image(img)[0]
        tip = np.array([float(f[8]), float(f[9])])
        axis = np.array([float(f[12]), float(f[13])])
        raw = np.array(board.to_board(tip), float)
        appmm = np.array([float(f[14]), float(f[15])])
        b1 = np.array(board.to_board(tip + axis * 20.0), float)
        ad = (b1 - raw) / np.linalg.norm(b1 - raw)
        cd = np.array([-ad[1], ad[0]])
        cr = tip_offset.correct(board, tip, axis, radius)
        o1 = tip_offset.correct(board, tip, axis, 1.0)['offset']     # Versatz bei Radius 1 mm
        row.update(status='ok', truth=t, app_field=f[4], app_status=f[5], tilt=cr['tilt_deg'], off=cr['offset_mm'],
                   korr_field=board.field(cr['board_corr']), truth_field=board.field(t))
        if ring != 'inner_bull':
            row['rho_fit'] = float(-((raw - t) @ o1) / (o1 @ o1))
        for k, v in (('roh', raw), ('app', appmm), ('korr', cr['board_corr'])):
            e = v - t
            if ring == 'inner_bull':        # nur radial bekannt
                e = (np.linalg.norm(v) - np.linalg.norm(t)) * (t / np.linalg.norm(t))
            row[k] = (float(np.linalg.norm(e)), float(e @ ad), float(e @ cd))

    lines = [f'Eck-Darts: echte Lage aus gemessenen Drähten (Draht {WIRE_MM} mm, Spitze {TIP_MM} mm)',
             'Fehler = erkannt - echt; entlang + = erkannte Spitze liegt zum Dartkörper hin, - = vom Dartkörper weg', '',
             f"{'Seite':7s}{'Bild':6s}{'Feld':5s}{'Ecke':15s}{'App':12s}{'roh: |e| entlang quer':>24s}{'app: |e| entlang quer':>24s}"
             f"{'korr: |e| entlang quer':>25s}{'Neig.':>7s}{'rho':>6s}  Hinweis"]
    for r in out_rows:
        if r['status'] != 'ok':
            lines.append(f"{r['side']:7s}{r['img'][4:8]:6s}{r['field']:5s}{r['ring']:15s}{'-':12s}{'':>86s}  {r['status']}; {r['note']}")
            continue
        fmt = lambda e: f'{e[0]:6.2f} {e[1]:+7.2f} {e[2]:+6.2f}'
        rho = f"{r['rho_fit']:6.2f}" if 'rho_fit' in r else f"{'-':>6s}"
        lines.append(f"{r['side']:7s}{r['img'][4:8]:6s}{r['field']:5s}{r['ring']:15s}{r['app_field'] + ' ' + r['app_status'][:5]:12s}"
                     f"{fmt(r['roh']):>24s}{fmt(r['app']):>24s}{fmt(r['korr']):>25s}{r['tilt']:6.1f}°{rho}  {r['note']}")
    lines.append('')
    lines.insert(1, f'Zusatzschritt Spitzenversatz: Radius {radius:.2f} mm (gemessene Spitze {TIP_MM} mm)')
    ok = [r for r in out_rows if r['status'] == 'ok' and r['roh'][0] < 20]   # Erkennungsausfälle getrennt
    fails = [r for r in out_rows if r['status'] == 'ok' and r['roh'][0] >= 20]
    for side in ('rechts', 'links', 'gesamt'):
        g = [r for r in ok if side == 'gesamt' or r['side'] == side]
        if not g:
            continue
        rf = [r['rho_fit'] for r in g if 'rho_fit' in r]
        if rf:
            lines.append(f"{side:7s} Spitzenradius aus den Daten: Median {np.median(rf):.2f} mm (Bereich {min(rf):.2f} … {max(rf):.2f}, n={len(rf)})"
                         f" | Feld laut Profil gleich echter Lage: App {sum(board_field_ok(r, 'roh') for r in g)}/{len(g)}, korr {sum(board_field_ok(r, 'korr') for r in g)}/{len(g)}")
        for k in ('roh', 'app', 'korr'):
            e = np.array([r[k] for r in g])
            lines.append(f"{side:7s} {k:4s} n={len(g):2d}  |Fehler| Median {np.median(e[:, 0]):.2f} mm, Max {e[:, 0].max():.2f} | "
                         f"entlang Median {np.median(e[:, 1]):+.2f} mm | quer Median {np.median(e[:, 2]):+.2f} mm")
    if fails:
        lines.append('Erkennungsausfälle (nicht in den Kennzahlen): ' + ', '.join(f"{r['side']} {r['img']} ({r['app_field']})" for r in fails))
    lines.append('')
    lines.append('Gemessene Drahtmitten bei Sektor 20 (Kalibrierungs-Bezugssystem), Norm in Klammern:')
    norm = dict(triple_innen=98.5, triple_aussen=107.5, double_innen=161.5, double_aussen=169.5)
    for sess, (sb, res, wires, app) in cache.items():
        parts = []
        for ring in ('triple_innen', 'triple_aussen', 'double_innen', 'double_aussen'):
            v = [w['radius_mm'] + w['radial_mm'] for (rg, _), w in wires.items() if rg == ring and w['radial_mm'] is not None]
            if v:
                parts.append(f'{ring} {np.mean(v):.2f} ({norm[ring]})')
        lines.append(f'  {sess}: ' + ', '.join(parts))
    text = '\n'.join(lines) + '\n'
    os.makedirs(os.path.join(ROOT, 'prev', 'reference'), exist_ok=True)
    path = os.path.join(ROOT, 'prev', 'reference', 'corner_eval.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text + f'gespeichert: {path}')


if __name__ == '__main__':
    main()
