"""
Vergleich einfacher Methoden für den Versatz „sichtbares Spitzenende ↔ Eintrittspunkt“ (18.12.2026).

Eigenständiges Werkzeug: liest nur (Eck-Dart-Tabellen, throws.csv der App, Kalibrierfotos), ändert keine Datei
außer der eigenen Ergebnisdatei. Nutzt die Funktionen aus corner_eval.py / tip_offset.py, ohne sie zu ändern.

Testgrundlage: Eck-Darts. Ihre echte Lage ist aus den im Kalibrierfoto gemessenen Drähten bekannt; jeder steckt
1,5 mm neben zwei Feldgrenzen (Ring- und Sektordraht). Damit lässt sich je Methode prüfen:
  - liegt die ausgegebene Position auf der richtigen Seite beider Drähte (richtiges Feld)?
  - meldet die Methode BESTÄTIGT, obwohl das Feld falsch ist (der teuerste Fehler)?
  - wie weit liegt die Position von der echten Lage (wo die Methode eine Position ausgibt)?

Methoden (Regeln festgelegt VOR der Auswertung, nicht nachträglich anpassen):
  roh  Position = sichtbares Ende (Modell), BESTÄTIGT wenn Abstand zur Grenze >= 0,7 mm (heutige Regel)
  A    fester Versatz: 1,0 mm entlang der Dartachse (auf die Scheibe projiziert) zum Dartkörper hin; Regel wie roh
  G    geometrische Korrektur (tip_offset.py, Radius 1,0 mm); Regel wie roh
  B    Position wie A, Unsicherheit sigma = 0,35 mm (gerade, Bildneigung < 5°) bzw. 0,95 mm (sonst: unbekannte
       Neigung zur Kamera); BESTÄTIGT wenn Abstand zur Grenze >= 2 sigma
  D    keine Korrektur: echte Lage liegt irgendwo auf der Strecke sichtbares Ende -> 1,3 mm zum Dartkörper hin;
       BESTÄTIGT nur, wenn die ganze Strecke >= 0,5 mm von jeder Grenze entfernt im selben Feld liegt;
       ausgegebene Position = Mitte der Strecke
Erkennungsfehler (kein Dart, anderer Dart, > 3 mm daneben) werden je Methode gleich behandelt und getrennt
ausgewiesen, nicht weggelassen.

Aufruf (aus sources/dartvision):
  python tools/reference/method_compare.py                                    # alle vorhandenen Eck-Messungen
  python tools/reference/method_compare.py --cases tools/reference/corner_darts_tilt2_<datum>.csv
"""
import argparse, math, os, sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
sys.path.insert(0, HERE)
import calibrate_reference as cal  # noqa: E402
import compare_pipeline as cp  # noqa: E402
import corner_eval as ce  # noqa: E402
import tip_offset  # noqa: E402
import wire_crossings as wc  # noqa: E402

RADIUS = 1.0
CONFIRM_MM = 0.7           # heutige Regel (DetectionParams.uncertaintyMeasuredMm)
SIGMA_STRAIGHT = 0.35      # Kalibrierung (~0,25) und Modell (~0,25) zusammen
SIGMA_TILTED = 0.95        # + 0,6 mm für die aus dem Bild nicht messbare Neigung zur Kamera
TILT_STRAIGHT_DEG = 5.0
D_SEGMENT_MM = 1.3
D_MARGIN_MM = 0.5
GROSS_MM = 3.0             # darüber: Erkennungsfehler, keine Frage der Versatzbehandlung
DEFAULT_TABLES = ['tools/reference/corner_darts_tilt_20261218.csv']


def boundaries(res, wires, ring, ring_side, wire_name, sector):
    """Liste von Funktionen p -> vorzeichenbehafteter Abstand (mm, + = richtige Seite) zu den Grenzen der Ecke."""
    out = []
    if ring == 'inner_bull':
        r_wire = cal.DOUBLE_BULL + ce.BULL_WIRE_MM / 2
        out.append(lambda p: r_wire - np.linalg.norm(p))
        return out
    wi = ce.wire_index(wire_name)
    m = wires.get((ring, wi))
    if m is None or m['radial_mm'] is None or m['tangential_mm'] is None:
        return None
    rw = m['radius_mm'] + m['radial_mm']
    out.append(lambda p, rw=rw: ring_side * (np.linalg.norm(p) - rw))
    wa = cal.wire_angle(wi)
    nrm = np.array([-math.sin(wa), math.cos(wa)])
    s = 1.0 if nrm @ ce.sector_dir(sector) > 0 else -1.0
    t = m['tangential_mm']
    out.append(lambda p, nrm=nrm, s=s, t=t: s * (p @ nrm - t))
    return out


def margin(bnds, p):
    return min(f(p) for f in bnds)


def evaluate_case(sb, res, wires, app, case):
    sess, img, side, sector, field, ring, ring_side, wire, tilt_soll, direction, note = case
    row = dict(sess=sess, img=img, side=side, sector=sector, field=field, dir=direction, note=note)
    truth, _ = ce.truth(res, wires, ring, ring_side, wire, sector)
    bnds = boundaries(res, wires, ring, ring_side, wire, sector)
    f = app.get(img)
    if truth is None or bnds is None:
        row['kind'] = 'Referenz fehlt (Draht nicht messbar)'
        return row
    if f is None or not f[8]:
        row['kind'] = 'Erkennungsfehler: kein Dart gefunden'
        return row
    board = sb.for_image(img)[0]
    tip = np.array([float(f[8]), float(f[9])])
    axis = np.array([float(f[12]), float(f[13])])
    E = np.array(board.to_board(tip), float)
    err = float(np.linalg.norm(E - truth))
    if err > 20:
        row['kind'] = f'Erkennungsfehler: anderer Dart/Stelle ({err:.0f} mm, App {f[4]})'
        return row
    b1 = np.array(board.to_board(tip + axis * 20.0), float)
    ad = (b1 - E) / np.linalg.norm(b1 - E)                  # Dartachse auf der Scheibe, zum Dartkörper
    g = tip_offset.correct(board, tip, axis, RADIUS)
    tilt = g['tilt_deg']
    row.update(kind='grob daneben (> 3 mm)' if err > GROSS_MM else 'ok', tilt=tilt, err_raw=err)
    pos = {'roh': E, 'A': E + ad * RADIUS, 'G': g['board_corr']}
    res_m = {}
    for k, p in pos.items():
        m = margin(bnds, p)
        res_m[k] = dict(pos_err=float(np.linalg.norm(p - truth)), correct=m > 0, confirmed=m >= CONFIRM_MM, margin=m)
    sig = SIGMA_STRAIGHT if tilt < TILT_STRAIGHT_DEG else SIGMA_TILTED
    mA = margin(bnds, pos['A'])
    res_m['B'] = dict(pos_err=res_m['A']['pos_err'], correct=mA > 0, confirmed=mA >= 2 * sig, margin=mA, sigma=sig)
    seg = [E + ad * x for x in np.linspace(0, D_SEGMENT_MM, 14)]
    ms = [margin(bnds, p) for p in seg]
    mid = E + ad * D_SEGMENT_MM / 2
    res_m['D'] = dict(pos_err=float(np.linalg.norm(mid - truth)), correct=margin(bnds, mid) > 0,
                      confirmed=min(ms) >= D_MARGIN_MM, margin=min(ms))
    row['m'] = res_m
    return row


def summarize(rows, title):
    L = [title]
    ok = [r for r in rows if r.get('m')]
    bad = [r for r in rows if not r.get('m')]
    L.append(f"  Darts: {len(rows)} | auswertbar {len(ok)} | davon grob daneben {sum(r['kind'] != 'ok' for r in ok)} | "
             f"nicht auswertbar {len(bad)}")
    if not ok:
        return L
    L.append(f"  {'Methode':8s}{'Pos.-Fehler Median':>20s}{'Max':>7s}{'Feld richtig':>14s}{'BESTÄTIGT':>11s}"
             f"{'davon falsch':>14s}{'GESCHÄTZT':>11s}")
    for k in ('roh', 'A', 'G', 'B', 'D'):
        e = [r['m'][k]['pos_err'] for r in ok]
        corr = sum(r['m'][k]['correct'] for r in ok)
        conf = [r for r in ok if r['m'][k]['confirmed']]
        wrong = sum(not r['m'][k]['correct'] for r in conf)
        L.append(f"  {k:8s}{np.median(e):>17.2f} mm{max(e):>7.2f}{corr:>9d}/{len(ok):<4d}{len(conf):>9d}{wrong:>12d}"
                 f"{len(ok) - len(conf):>12d}")
    return L


def main():
    ap = argparse.ArgumentParser(description='Methoden für den Spitzenversatz an Eck-Darts vergleichen')
    ap.add_argument('--cases', nargs='*', help='zusätzliche Eck-Tabellen (CSV)')
    ap.add_argument('--out', default='method_compare')
    a = ap.parse_args()
    sets = [('Sektor 20, gerade (18.12. früh)', ce.DEFAULT_CASES)]
    for path in DEFAULT_TABLES + (a.cases or []):
        full = os.path.join(ROOT, path) if not os.path.isabs(path) else path
        if os.path.exists(full):
            sets.append((os.path.basename(path), ce.read_cases(full)))
    cache, all_rows, L = {}, [], []
    for name, cases in sets:
        rows = []
        for case in cases:
            sess = case[0]
            sdir = os.path.join(ROOT, 'DartVision', sess)
            if sess not in cache:
                sb = cp.SessionBoards(sdir)
                calib = sorted(f for f in os.listdir(sdir) if f.startswith('calib_') and f.endswith('.jpg'))[-1]
                res, wrows, _, _ = wc.measure(os.path.join(sdir, calib))
                wires = {(w['ring'], w['wire']): w for w in wrows}
                app = {}
                for line in open(os.path.join(sdir, 'throws.csv'), encoding='utf-8'):
                    if line.startswith('img'):
                        fl = line.rstrip('\r\n').split(';')
                        app[fl[0]] = fl
                cache[sess] = (sb, res, wires, app)
            r = evaluate_case(*cache[sess], case)
            r['set'] = name
            rows.append(r)
        all_rows += rows
        L += summarize(rows, f'== {name}')
        for side in ('rechts', 'links'):
            L += summarize([r for r in rows if r['side'] == side], f'   {side}')
        L.append('')
    L += summarize(all_rows, '== alle Eck-Messungen zusammen')
    for grp, sel in (('gerade (Bildneigung < 5°)', lambda r: r['tilt'] < TILT_STRAIGHT_DEG),
                     ('geneigt (Bildneigung >= 5°)', lambda r: r['tilt'] >= TILT_STRAIGHT_DEG)):
        L += summarize([r for r in all_rows if r.get('m') and sel(r)], f'   {grp}')
    L += ['', 'Erkennungsfehler und nicht auswertbare Darts (je Methode gleich, nicht weggelassen):']
    for r in all_rows:
        if r.get('kind', 'ok') != 'ok':
            L.append(f"  {r['set'][:30]:30s} {r['side']:7s} {r['img']} {r['field']:9s} {r['dir']:26s} {r['kind']}")
    L += ['', 'Je Dart (Abstand zur nächsten Grenze in mm, + = richtige Seite; * = BESTÄTIGT):']
    for r in all_rows:
        if not r.get('m'):
            continue
        cells = ' '.join(f"{k}:{r['m'][k]['margin']:+5.2f}{'*' if r['m'][k]['confirmed'] else ' '}" for k in ('roh', 'A', 'G', 'B', 'D'))
        L.append(f"  {r['side']:7s} {r['img'][4:8]} {r['field']:9s} {r['dir'][:22]:22s} Neig.{r['tilt']:5.1f}° echt +1.50  {cells}")
    text = '\n'.join(L) + '\n'
    path = os.path.join(ROOT, 'prev', 'reference', a.out + '.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text + f'gespeichert: {path}')


if __name__ == '__main__':
    main()
