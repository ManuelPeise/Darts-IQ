"""
Auswertung der Wiederholungsmessung (Neigungstest mit Messschieber), 18.12.2026.

Eigenständiges Werkzeug (ändert keine bestehende Datei). Echte Lage je Dart:
  Drahtmitten im Kalibrierfoto gemessen (wie wire_crossings.py), Abstand der Spitzenmitte zur Drahtmitte aus dem
  Messschieber: Außenmaß über Spitze + Draht minus halbe Drahtbreite minus halber Spitzendurchmesser.
  Ohne Messschieberwert: Annahme „Spitze berührt den Draht“ (Abstand = Draht/2 + Spitze/2), im Bericht markiert.
Damit hängt die Referenz nicht davon ab, wie genau der Dart an der Ecke steckt.

Geometrie: der Ringabstand legt einen Kreis um das Bull fest, der Sektorabstand eine Parallele zum Sektordraht.
Beide schneiden sich in höchstens zwei Punkten auf gegenüberliegenden Seiten der Scheibe; die Ecke (Feld, Seiten der
Drähte) wählt den richtigen. Schneiden sie sich nicht, ist die Messung widersprüchlich und wird gemeldet.

Unsicherheit der Referenz (je Richtung, 1 sigma), aus:
  Messschieber-Ablesung/Ansatz    0,10 mm je Wert (Mittel aus 2 Werten: /sqrt(2))
  Drahtbreite, Spitzendurchmesser je halbe Toleranz der Grundmaße (gemessen: 0,03 mm, sonst 0,10 mm)
  Drahtlage im Kalibrierfoto      Streuung der Einzelprofile / sqrt(Anzahl)
  Höhe der Messung bei Neigung    gerade 0, leicht 0,12 mm, deutlich 0,25 mm
Grundmaße (Drahtbreiten, Spitzendurchmesser) aus tools/reference/messschieber_grundmasse.csv, falls ausgefüllt.

Ausgegeben werden getrennt:
  - Fehler vor (roh) und nach der Korrektur (G = tip_offset.py, A = fester Versatz 1 mm entlang der Achse)
  - Fehler entlang und quer zur Dartachse
  - je Kameraseite, je Neigungsrichtung, je Stärke
  - Methoden roh/A/G/B/D: richtiges Feld, BESTÄTIGT, davon falsch (Regeln wie method_compare.py)
  - Erkennungsfehler und Fehlzuordnungen als eigene Liste (nicht weggelassen)
  - Erfolgskriterium wie corner_eval.py (Schwellen unverändert)

Aufruf (aus sources/dartvision):
  python tools/reference/tilt2_eval.py tools/reference/corner_darts_tilt2_<datum>.csv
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
import corner_eval as ce  # noqa: E402
import method_compare as mc  # noqa: E402
import tip_offset  # noqa: E402
import wire_crossings as wc  # noqa: E402


def num(v):
    try:
        return float(str(v).replace(',', '.'))
    except (TypeError, ValueError):
        return None


def read_table(path):
    text = open(path, encoding='utf-8-sig', errors='replace').read()
    delim = ';' if text.count(';') >= text.count('\t') else '\t'
    return list(csv.DictReader(text.splitlines(), delimiter=delim))


def gap_center(vals, wire_mm, tip_mm):
    """Abstand Drahtmitte -> Spitzenmitte aus Außenmaßen; None wenn keine Werte."""
    v = [x for x in (num(a) for a in vals) if x is not None]
    if not v:
        return None, None
    return float(np.mean(v)) - wire_mm / 2 - tip_mm / 2, (max(v) - min(v)) if len(v) > 1 else None


def read_masse(path):
    """Grundmaße (Mittel der Messwerte) aus der Grundmaß-Datei; fehlende Werte -> None."""
    out = {}
    if not os.path.exists(path):
        return out
    for r in read_table(path):
        v = [x for x in (num(r.get('wert_1')), num(r.get('wert_2')), num(r.get('wert_3'))) if x is not None]
        if v:
            out[r['mass'].strip()] = float(np.mean(v))
    return out


def truth_and_bounds(res, wires, ring, ring_side, wire_name, sector, d_ring, d_sect):
    if ring == 'inner_bull':
        rw = cal.DOUBLE_BULL + ce.BULL_WIRE_MM / 2
        return np.array([0.0, rw - d_ring]), [lambda p: rw - np.linalg.norm(p)]
    wi = ce.wire_index(wire_name)
    m = wires.get((ring, wi))
    if m is None or m['radial_mm'] is None or m['tangential_mm'] is None:
        return None, None
    rw = m['radius_mm'] + m['radial_mm']
    wa = cal.wire_angle(wi)
    d = np.array([math.cos(wa), math.sin(wa)])
    nrm = np.array([-d[1], d[0]])
    s = 1.0 if nrm @ ce.sector_dir(sector) > 0 else -1.0
    t = m['tangential_mm']
    R = rw + ring_side * d_ring
    c = t + s * d_sect
    if abs(c) >= R:
        return None, None      # Kreis und Gerade schneiden sich nicht: Messung widersprüchlich
    T = d * math.sqrt(R * R - c * c) + nrm * c
    return T, [lambda p: ring_side * (np.linalg.norm(p) - rw), lambda p: s * (p @ nrm - t)]


def main():
    ap = argparse.ArgumentParser(description='Neigungstest mit Messschieber auswerten')
    ap.add_argument('table')
    ap.add_argument('--radius', type=float, default=1.0, help='Spitzenradius der Korrektur (fest)')
    ap.add_argument('--tip-mm', type=float, default=ce.TIP_MM, help='Spitzendurchmesser für die Messschieber-Umrechnung')
    ap.add_argument('--out', default='tilt2_eval')
    ap.add_argument('--masse', default=os.path.join(HERE, 'messschieber_grundmasse.csv'), help='Grundmaße (CSV)')
    a = ap.parse_args()
    masse = read_masse(a.masse)
    W_RING = masse.get('drahtbreite_ring', ce.WIRE_MM)
    W_SECT = masse.get('drahtbreite_sektor', ce.WIRE_MM)
    W_BULL = masse.get('drahtbreite_bull', ce.BULL_WIRE_MM)
    if 'spitze_durchmesser' in masse:
        a.tip_mm = masse['spitze_durchmesser']
    tol_w = 0.03 if 'drahtbreite_ring' in masse else 0.10
    tol_t = 0.03 if 'spitze_durchmesser' in masse else 0.10
    rows, cache = [], {}
    for r in read_table(a.table):
        if not (r.get('sitzung') or '').strip() or not (r.get('bild') or '').strip():
            continue
        sess = r['sitzung'].strip()
        img = r['bild'].strip()
        img = img if img.endswith('.jpg') else img + '.jpg'
        ring = r['draht_ring'].strip()
        ring_side = +1 if r['ringseite'].strip().startswith('au') else -1
        wire = (r.get('draht_sektor') or '').strip() or None
        sector = int(r['sektor'])
        direction = (r.get('gesteckt_richtung') or '').strip() or r['richtung'].strip()
        strength = (r.get('gesteckt_staerke') or '').strip() or (r.get('staerke') or '').strip()
        w_ring = W_BULL if 'bull' in ring else W_RING
        d_ring, spread_r = gap_center([r.get('aussen_ring_1'), r.get('aussen_ring_2')], w_ring, a.tip_mm)
        d_sect, spread_s = gap_center([r.get('aussen_sektor_1'), r.get('aussen_sektor_2')], W_SECT, a.tip_mm)
        ref = 'Messschieber'
        if d_ring is None or (wire and d_sect is None):
            ref = 'angenommen (kein Messschieberwert)'
        d_ring = d_ring if d_ring is not None else (w_ring + a.tip_mm) / 2
        d_sect = d_sect if d_sect is not None else (W_SECT + a.tip_mm) / 2
        if d_ring < 0 or d_sect < 0:
            ref = 'Messwert kleiner als Draht + Spitze (bitte prüfen)'
        row = dict(side=r['seite'].strip(), nr=r.get('nr', ''), img=img, sector=sector, field=r['feld'].strip(),
                   dir=direction, strength=strength if direction != 'gerade' else '-', ref=ref,
                   d_ring=d_ring, d_sect=d_sect, note=(r.get('bemerkung') or '').strip(),
                   spread=max([x for x in (spread_r, spread_s) if x is not None], default=None))
        rows.append(row)
        sdir = os.path.join(ROOT, 'DartVision', sess)
        if sess not in cache:
            sb = cp.SessionBoards(sdir)
            calib = sorted(f for f in os.listdir(sdir) if f.startswith('calib_') and f.endswith('.jpg'))[-1]
            res, wrows, _, _ = wc.measure(os.path.join(sdir, calib))
            wires = {(w['ring'], w['wire']): w for w in wrows}
            app = {}
            tp = os.path.join(sdir, 'throws.csv')
            if os.path.exists(tp):
                for line in open(tp, encoding='utf-8'):
                    if line.startswith('img'):
                        fl = line.rstrip('\r\n').split(';')
                        app[fl[0]] = fl
            cache[sess] = (sb, res, wires, app)
        sb, res, wires, app = cache[sess]
        T, bnds = truth_and_bounds(res, wires, ring, ring_side, wire, sector, d_ring, d_sect)
        f = app.get(img)
        if T is None:
            row['kind'] = 'Referenz fehlt (Draht im Kalibrierfoto nicht messbar oder Messwerte widersprüchlich)'
            continue
        # Unsicherheit der Referenz je Richtung (1 sigma)
        tilt_term = {'leicht': 0.12, 'deutlich': 0.25}.get(row['strength'], 0.0)
        cal_term = 0.10 / math.sqrt(2) if ref == 'Messschieber' else 0.35   # ohne Messung: Lage an der Ecke geschätzt
        img_terms = []
        if ring != 'inner_bull':
            wm = wires.get((ring, ce.wire_index(wire)))
            img_terms = [(wm.get('radial_spread_mm') or 0.3) / math.sqrt(10), (wm.get('tangential_spread_mm') or 0.3) / math.sqrt(10)]
        img_term = max(img_terms) if img_terms else 0.15
        row['sigma_ref'] = math.sqrt(cal_term ** 2 + tol_w ** 2 + tol_t ** 2 + img_term ** 2 + tilt_term ** 2)
        if f is None or not f[8]:
            row['kind'] = 'Erkennungsfehler: kein Dart gefunden'
            continue
        board = sb.for_image(img)[0]
        tip = np.array([float(f[8]), float(f[9])])
        axis = np.array([float(f[12]), float(f[13])])
        E = np.array(board.to_board(tip), float)
        if np.linalg.norm(E - T) > 20:
            row['kind'] = f'Fehlzuordnung: anderer Dart/Stelle ({np.linalg.norm(E - T):.0f} mm, App {f[4]})'
            continue
        b1 = np.array(board.to_board(tip + axis * 20.0), float)
        ad = (b1 - E) / np.linalg.norm(b1 - E)
        cd = np.array([-ad[1], ad[0]])
        g = tip_offset.correct(board, tip, axis, a.radius)
        row.update(kind='grob daneben (> 3 mm)' if np.linalg.norm(E - T) > mc.GROSS_MM else 'ok', tilt=g['tilt_deg'],
                   app_field=f[4], app_status=f[5])
        pos = {'roh': E, 'A': E + ad * a.radius, 'G': g['board_corr']}
        for k, p in pos.items():
            e = p - T
            mg = min(fn(p) for fn in bnds)
            row[k] = dict(abs=float(np.linalg.norm(e)), along=float(e @ ad), cross=float(e @ cd), margin=mg,
                          correct=mg > 0, confirmed=mg >= mc.CONFIRM_MM)
        sig = mc.SIGMA_STRAIGHT if row['tilt'] < mc.TILT_STRAIGHT_DEG else mc.SIGMA_TILTED
        row['B'] = dict(row['A'], confirmed=row['A']['margin'] >= 2 * sig)
        seg = [E + ad * x for x in np.linspace(0, mc.D_SEGMENT_MM, 14)]
        mid = E + ad * mc.D_SEGMENT_MM / 2
        e = mid - T
        mgs = min(min(fn(p) for fn in bnds) for p in seg)
        row['D'] = dict(abs=float(np.linalg.norm(e)), along=float(e @ ad), cross=float(e @ cd),
                        margin=min(fn(mid) for fn in bnds), correct=min(fn(mid) for fn in bnds) > 0, confirmed=mgs >= mc.D_MARGIN_MM)

    ok = [r for r in rows if r.get('kind') == 'ok']
    L = [f'Neigungstest {os.path.basename(a.table)} | Korrektur-Radius fest {a.radius} mm | Spitze {a.tip_mm} mm',
         'Fehler = erkannt - echt (mm). entlang: + zum Dartkörper, - vom Dartkörper weg. G = geometrische Korrektur, A = fester Versatz', '',
         'Erkennungsfehler, Fehlzuordnungen, grobe Abweichungen (je Methode gleich, NICHT in den Kennzahlen):']
    probs = [r for r in rows if r.get('kind') != 'ok']
    for r in probs:
        L.append(f"  {r['side']:7s} Nr {r['nr']:>2} {r['img']} {r['field']:9s} {r['dir']}/{r['strength']}: {r.get('kind', '?')}")
    if not probs:
        L.append('  keine')
    if ok:
        sr = [r['sigma_ref'] for r in ok]
        L.append(f"  Unsicherheit der Referenz (1 sigma je Richtung): Median {np.median(sr):.2f} mm, max {max(sr):.2f} mm"
                 f" -> Abweichungen unter etwa {2 * np.median(sr):.2f} mm sind von der Referenz nicht unterscheidbar")
        L.append(f"  Grundmaße: Ringdraht {W_RING} mm, Sektordraht {W_SECT} mm, Bulldraht {W_BULL} mm, Spitze {a.tip_mm} mm"
                 + ('' if masse else ' (Annahmen, Grundmaß-Datei nicht ausgefüllt)'))
    for side in ('rechts', 'links'):
        n = [r for r in rows if r['side'] == side]
        if n:
            L.append(f"  {side}: {len(n)} Darts, auswertbar {sum(r.get('kind') == 'ok' for r in n)}, "
                     f"Referenz per Messschieber {sum(r['ref'] == 'Messschieber' for r in n)}")
    L.append('')

    def grp(title, groups):
        L.append(title)
        L.append(f"  {'Gruppe':34s}{'n':>3s} | {'roh: Median  Max  entlang  quer':>32s} | {'G: Median  Max  entlang  quer':>30s} | {'A: Median  entlang':>18s}")
        for name, g in groups:
            if not g:
                continue
            def st(k):
                e = np.array([[r[k]['abs'], r[k]['along'], r[k]['cross']] for r in g])
                return np.median(e[:, 0]), e[:, 0].max(), np.median(e[:, 1]), np.median(e[:, 2])
            ro, go, ao = st('roh'), st('G'), st('A')
            L.append(f"  {name:34s}{len(g):>3d} | {ro[0]:8.2f} {ro[1]:5.2f} {ro[2]:+7.2f} {ro[3]:+6.2f}    | "
                     f"{go[0]:7.2f} {go[1]:5.2f} {go[2]:+7.2f} {go[3]:+6.2f}  | {ao[0]:7.2f} {ao[2]:+7.2f}")
        L.append('')

    sides = [s for s in ('rechts', 'links') if any(r['side'] == s for r in ok)]
    dirs = sorted({r['dir'] for r in ok})
    grp('Je Seite:', [(s, [r for r in ok if r['side'] == s]) for s in sides] + [('gesamt', ok)])
    grp('Je Seite und Richtung:', [(f'{s} {d}', [r for r in ok if r['side'] == s and r['dir'] == d]) for s in sides for d in dirs])
    grp('Je Seite, Richtung und Stärke:', [(f"{s} {d}/{st}", [r for r in ok if r['side'] == s and r['dir'] == d and r['strength'] == st])
                                          for s in sides for d in dirs for st in ('-', 'leicht', 'deutlich')])
    grp('Je Seite und Sektor:', [(f'{s} Sektor {k}', [r for r in ok if r['side'] == s and r['sector'] == k])
                                 for s in sides for k in (6, 3, 11, 20)])

    L.append('Methoden (Regeln wie method_compare.py): richtiges Feld / BESTÄTIGT / davon falsch / GESCHÄTZT')
    for scope, g in [('gesamt', ok)] + [(s, [r for r in ok if r['side'] == s]) for s in sides] + \
                    [(f'Richtung {d}', [r for r in ok if r['dir'] == d]) for d in dirs]:
        if not g:
            continue
        cells = []
        for k in ('roh', 'A', 'G', 'B', 'D'):
            conf = [r for r in g if r[k]['confirmed']]
            cells.append(f"{k}: {sum(r[k]['correct'] for r in g)}/{len(conf)}/{sum(not r[k]['correct'] for r in conf)}/{len(g) - len(conf)}")
        L.append(f"  {scope:28s} n={len(g):2d}  " + '   '.join(cells))
    L.append('')

    L.append('Erfolgskriterium (Schwellen wie corner_eval.py, für G und A):')
    for k in ('G', 'A'):
        passed = True
        for s in sides:
            for sec in (6, 3, 11, 20):
                g = [r for r in ok if r['side'] == s and r['sector'] == sec]
                if not g:
                    continue
                ro = float(np.median([r['roh']['abs'] for r in g]))
                ko = float(np.median([r[k]['abs'] for r in g]))
                good = ko <= (1 - ce.CRIT_REDUCTION) * ro and ro - ko >= ce.CRIT_MIN_GAIN_MM
                passed &= good
                L.append(f"  {k} {'OK    ' if good else 'NICHT '} {s} Sektor {sec}: {ro:.2f} -> {ko:.2f} mm")
        worse = [r for r in ok if r[k]['abs'] - r['roh']['abs'] > ce.CRIT_WORSE_MM]
        passed &= not worse
        L.append(f"  {k} {'OK    ' if not worse else 'NICHT '} kein Dart > {ce.CRIT_WORSE_MM} mm schlechter"
                 + ('' if not worse else ': ' + ', '.join(f"{r['side']} Nr {r['nr']} {r['roh']['abs']:.2f}->{r[k]['abs']:.2f}" for r in worse)))
        for s in sides:
            for d in dirs:
                g = [r for r in ok if r['side'] == s and r['dir'] == d]
                if g:
                    b = float(np.median([r[k]['along'] for r in g]))
                    good = abs(b) <= ce.CRIT_BIAS_MM
                    passed &= good
                    L.append(f"  {k} {'OK    ' if good else 'NICHT '} {s} {d}: Versatz entlang {b:+.2f} mm (n={len(g)})")
        L.append(f"  {k} => {'BESTANDEN' if passed else 'NICHT BESTANDEN'}")
        L.append('')

    L.append('Je Dart: roh / G / A  |e| entlang quer; Abstand zur Grenze (+ richtig); Referenz')
    for r in rows:
        if r.get('kind') != 'ok':
            continue
        c = lambda k: f"{r[k]['abs']:5.2f} {r[k]['along']:+5.2f} {r[k]['cross']:+5.2f}"
        L.append(f"  {r['side']:7s} Nr {r['nr']:>2} {r['img'][4:8]} {r['field']:9s} {r['dir'] + '/' + r['strength']:28s} "
                 f"Neig.Bild {r['tilt']:4.1f}° | roh {c('roh')} | G {c('G')} | A {c('A')} | Grenze roh {r['roh']['margin']:+.2f} "
                 f"G {r['G']['margin']:+.2f} | Ref ±{r['sigma_ref']:.2f} {r['ref']}" + (f" (Streuung {r['spread']:.2f})" if r['spread'] else '')
                 + (f" | {r['note']}" if r['note'] else ''))
    text = '\n'.join(L) + '\n'
    path = os.path.join(ROOT, 'prev', 'reference', a.out + '.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text + f'gespeichert: {path}')


if __name__ == '__main__':
    main()
