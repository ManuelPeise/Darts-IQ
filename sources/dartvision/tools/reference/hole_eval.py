"""
Lochtest (18.12.2026): Spitzenversatz bei geraden und geneigten Darts, ohne Messschieber.

Prinzip
  Jedes Loch (T20, T6, T11, T3 – vorhandene Löcher) wird von beiden Kameras fotografiert: gerade, seitlich geneigt (Flight links/rechts),
  senkrecht geneigt (Flight oben/unten). Der Dart steckt dabei immer im selben, sichtbaren Loch.
  Erkannt wird das sichtbare Ende E_k = C - beta * a_k (+ Rauschen); C = Eintrittspunkt, a_k = Dartachse auf der
  Scheibe (zum Dartkörper) für Kamera k, beta = Versatz.
  Aus den GERADEN Fotos beider Kameras: beta_loch = (E_L - E_R)·(a_R - a_L) / |a_R - a_L|^2,
  C = Mittel von E_k + beta_loch * a_k. Keine Handmessung, keine Annahme „entgegengesetzte Achsen“: die tatsächlichen
  Achsrichtungen aus den Kalibrierungen gehen ein. Gemeldet werden der Achsenwinkel und die Restabweichung
  |C_R - C_L| (Übereinstimmung der beiden Kalibrierungen).
  Geneigte Fotos werden gegen C ausgewertet: roh, A (fester Versatz 1,0 mm entlang der Achse), G (tip_offset.py,
  Radius 1,0 mm). Fehler entlang/quer zur Achse, wirksamer Versatz beta_t = -(E - C)·a.
  Kontrolle Lochsitz: Fehler quer zur Achse > 0,5 mm -> Spitze saß vermutlich nicht im Loch (gemeldet).

Zuordnung der Fotos
  Je Kameraseite eine eigene Sitzung. Erstes Foto = leere Scheibe, danach strikt abwechselnd Dart / leer in der
  Reihenfolge von PLAN. Passt die Anzahl nicht, wird eine Zuordnungstabelle zum Korrigieren geschrieben
  (prev/reference/lochtest_zuordnung.csv) und mit --map erneut eingelesen.

Aufruf (aus sources/dartvision):
  python tools/reference/hole_eval.py --rechts <Sitzung> --links <Sitzung>
  python tools/reference/hole_eval.py --map prev/reference/lochtest_zuordnung.csv
Ändert keine bestehende Datei; Zwischenergebnisse in prev/reference/lochtest_cache.json (Fortsetzen möglich).
"""
import argparse, csv, json, math, os, sys, time

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
sys.path.insert(0, HERE)
import calibrate_reference as cal  # noqa: E402
import detect_reference as dr  # noqa: E402
import tip_offset  # noqa: E402

MODEL = os.path.join(TOOLS, 'ml', 'models', 'tip_net_20261217-0931.onnx')
OUT = os.path.join(ROOT, 'prev', 'reference')
FIXED_MM = 1.0           # Korrektur A und G: fest, nicht aus diesen Daten eingestellt
SEAT_MM = 0.5            # quer zur Achse darüber: Spitze saß vermutlich nicht im Loch
MIN_ANGLE_DEG = 120      # Achsenwinkel links/rechts darunter: beta zu unsicher
# Reihenfolge je Kameraseite: (Loch, Zustand, Flight zeigt nach)
PLAN = [('T20', 'gerade', '-'), ('T20', 'waagerecht', 'rechts'), ('T20', 'senkrecht', 'oben'),
        ('T6', 'gerade', '-'), ('T6', 'waagerecht', 'links'), ('T6', 'senkrecht', 'unten'),
        ('T11', 'gerade', '-'), ('T11', 'waagerecht', 'rechts'), ('T11', 'senkrecht', 'unten'),
        ('T3', 'gerade', '-'), ('T3', 'waagerecht', 'links'), ('T3', 'senkrecht', 'oben')]


def category(side, state, flight):
    if state == 'gerade':
        return 'gerade'
    if state == 'senkrecht':
        return 'seitlich (oben/unten)'
    return 'zur Kamera' if flight == side else 'von der Kamera weg'


def images(session):
    d = os.path.join(ROOT, 'DartVision', session)
    return sorted(f[:-4] for f in os.listdir(d) if f.startswith('img_') and f.endswith('.jpg'))


def build_map(a):
    path = os.path.join(OUT, 'lochtest_zuordnung.csv')
    if a.map:
        with open(a.map, encoding='utf-8-sig') as fh:
            return [r for r in csv.DictReader(fh, delimiter=';') if r.get('dart')], None
    rows, problems = [], []
    for side, sess in (('rechts', a.rechts), ('links', a.links)):
        if not sess:
            continue
        imgs = images(sess)
        need = 2 * len(PLAN) + 1
        if len(imgs) != need:
            problems.append(f'{side} ({sess}): {len(imgs)} Fotos statt {need} – bitte Zuordnung prüfen')
        for i, (hole, state, flight) in enumerate(PLAN):
            e = imgs[2 * i] if 2 * i < len(imgs) else ''
            d = imgs[2 * i + 1] if 2 * i + 1 < len(imgs) else ''
            rows.append(dict(seite=side, sitzung=sess, loch=hole, zustand=state, flight=flight, leer=e, dart=d))
    os.makedirs(OUT, exist_ok=True)
    with open(path, 'w', encoding='utf-8-sig', newline='') as fh:
        w = csv.DictWriter(fh, ['seite', 'sitzung', 'loch', 'zustand', 'flight', 'leer', 'dart'], delimiter=';', lineterminator='\r\n')
        w.writeheader()
        w.writerows(rows)
    return rows, (problems, path)


def analyze_view(r, cache, calib_cache):
    key = f"{r['sitzung']}/{r['dart']}/{r['leer']}"
    if key in cache:
        return cache[key]
    from PIL import Image
    d = os.path.join(ROOT, 'DartVision', r['sitzung'])
    ep, dp = os.path.join(d, r['leer'] + '.jpg'), os.path.join(d, r['dart'] + '.jpg')
    out = dict()
    try:
        if r['leer'] not in calib_cache:
            calib_cache[r['leer']] = cal.calibrate(ep)[5]
        res = calib_cache[r['leer']]
        before, after = dr.load(ep), dr.load(dp)
        h, w = after.shape[:2]
        board = dr.Board(res, w, h, float(Image.open(ep).getexif().get_ifd(0x8769).get(41989) or 23))
        gray = cv2.cvtColor(before, cv2.COLOR_BGR2GRAY).astype(np.float32)
        det, cls = dr.detect_and_classify(board, before, after, board.board_mask(w, h), None, gray)
        if det is None:
            out['fehler'] = 'kein Dart gefunden'
        else:
            tip, axis = np.asarray(det['tip'], float), np.asarray(det['axis'], float)
            E = np.array(board.to_board(tip), float)
            b1 = np.array(board.to_board(tip + axis * 20.0), float)
            a_ = (b1 - E) / np.linalg.norm(b1 - E)
            g = tip_offset.correct(board, tip, axis, FIXED_MM)
            out.update(E=E.tolist(), a=a_.tolist(), G=g['board_corr'].tolist(), tilt=g['tilt_deg'], feld=cls['field'],
                       status=cls['status'], cam_x=float(board.camera[0]))
    except Exception as e:   # noqa: BLE001
        out['fehler'] = f'Auswertung fehlgeschlagen ({e})'
    cache[key] = out
    return out


def main():
    ap = argparse.ArgumentParser(description='Lochtest auswerten')
    ap.add_argument('--rechts')
    ap.add_argument('--links')
    ap.add_argument('--map', help='korrigierte Zuordnungstabelle (CSV)')
    ap.add_argument('--budget', type=float, default=0, help='nach so vielen Sekunden anhalten, mit gleichem Aufruf fortsetzen')
    a = ap.parse_args()
    rows, info = build_map(a)
    if info and info[0]:
        print('Zuordnung unsicher:\n  ' + '\n  '.join(info[0]) + f'\nBitte {info[1]} prüfen/korrigieren und mit --map {info[1]} erneut starten.')
        return
    import onnxruntime as ort
    dr.TIP_MODEL = ort.InferenceSession(MODEL, providers=['CPUExecutionProvider'])
    cpath = os.path.join(OUT, 'lochtest_cache.json')
    cache = json.load(open(cpath, encoding='utf-8')) if os.path.exists(cpath) else {}
    calib_cache, t0 = {}, time.time()
    for r in rows:
        if a.budget and time.time() - t0 > a.budget:
            json.dump(cache, open(cpath, 'w', encoding='utf-8'))
            print('Zeitbudget erreicht – gleichen Aufruf wiederholen.')
            return
        r['v'] = analyze_view(r, cache, calib_cache)
        json.dump(cache, open(cpath, 'w', encoding='utf-8'))

    L = ['Lochtest: Eintrittspunkt C je Loch aus den GERADEN Fotos beider Kameras (ohne Handmessung)',
         f'Korrekturen fest {FIXED_MM} mm. Fehler = erkannt - C; entlang + = zum Dartkörper; beta_t = wirksamer Versatz (+ = sichtbares Ende vom Dartkörper weg)', '']
    holes = {}
    for h in sorted({r['loch'] for r in rows}, key=lambda x: [p[0] for p in PLAN].index(x)):
        st = {r['seite']: r['v'] for r in rows if r['loch'] == h and r['zustand'] == 'gerade'}
        R, Lf = st.get('rechts', {}), st.get('links', {})
        if 'E' not in R or 'E' not in Lf:
            holes[h] = None
            L.append(f'{h}: kein Eintrittspunkt (gerades Foto fehlt/nicht erkannt rechts: {R.get("fehler", "ok")}, links: {Lf.get("fehler", "ok")})')
            continue
        ER, aR, EL, aL = (np.array(x) for x in (R['E'], R['a'], Lf['E'], Lf['a']))
        ang = math.degrees(math.acos(float(np.clip(aR @ aL, -1, 1))))
        d = aR - aL
        beta = float((EL - ER) @ d / (d @ d))
        CR, CL = ER + beta * aR, EL + beta * aL
        C = (CR + CL) / 2
        holes[h] = dict(C=C, beta=beta, ang=ang, resid=float(np.linalg.norm(CR - CL)))
        flag = '' if ang >= MIN_ANGLE_DEG else f'  ACHTUNG Achsenwinkel < {MIN_ANGLE_DEG}°: beta unsicher'
        L.append(f'{h}: Achsenwinkel {ang:5.1f}°, Versatz gerade beta = {beta:+.2f} mm, Übereinstimmung |C_R - C_L| = '
                 f'{np.linalg.norm(CR - CL):.2f} mm, C = ({C[0]:.1f}, {C[1]:.1f}) mm{flag}')
    L.append('')

    res_rows, probs = [], []
    for r in rows:
        v, h = r['v'], holes.get(r['loch'])
        cat = category(r['seite'], r['zustand'], r['flight'])
        tag = f"{r['seite']:7s} {r['loch']:4s} {cat:22s} {r['dart']}"
        if 'E' not in v:
            probs.append(f'{tag}: Erkennungsfehler – {v.get("fehler")}')
            continue
        if h is None:
            probs.append(f'{tag}: kein Eintrittspunkt für dieses Loch')
            continue
        E, a_, G = np.array(v['E']), np.array(v['a']), np.array(v['G'])
        c_ = np.array([-a_[1], a_[0]])
        x = dict(tag=tag, side=r['seite'], cat=cat, state=r['zustand'], tilt=v['tilt'])
        for k, p in (('roh', E), ('A', E + FIXED_MM * a_), ('G', G)):
            e = p - h['C']
            x[k] = (float(np.linalg.norm(e)), float(e @ a_), float(e @ c_))
        x['beta_t'] = -x['roh'][1]
        if np.linalg.norm(E - h['C']) > 6:
            probs.append(f'{tag}: Erkennung {np.linalg.norm(E - h["C"]):.1f} mm vom Loch entfernt (anderer Punkt erkannt?)')
            continue
        if abs(x['roh'][2]) > SEAT_MM and r['zustand'] != 'gerade':
            x['seat'] = f"quer {x['roh'][2]:+.2f} mm > {SEAT_MM}: Spitze evtl. nicht im Loch"
        res_rows.append(x)

    fm = lambda e: f'{e[0]:5.2f} {e[1]:+6.2f} {e[2]:+6.2f}'
    L.append('Je Foto: |e| entlang quer (mm) für roh / A (1 mm fest) / G (geometrisch); beta_t; Bildneigung')
    for x in res_rows:
        L.append(f"  {x['tag']} | roh {fm(x['roh'])} | A {fm(x['A'])} | G {fm(x['G'])} | beta_t {x['beta_t']:+.2f} | "
                 f"Neig. {x['tilt']:4.1f}°" + (f"  !! {x['seat']}" if 'seat' in x else ''))
    L += ['', 'Hinweis: gerade Fotos dienen als Referenz; ihre Fehler entlang sind per Konstruktion -beta_loch (keine unabhängige Prüfung).', '']

    def summary(title, sel):
        g = [x for x in res_rows if sel(x) and 'seat' not in x]
        if not g:
            return
        parts = []
        for k in ('roh', 'A', 'G'):
            e = np.array([x[k] for x in g])
            parts.append(f"{k}: Median {np.median(e[:, 0]):.2f}, Max {e[:, 0].max():.2f}, entlang {np.mean(e[:, 1]):+.2f}, quer {np.mean(e[:, 2]):+.2f}")
        L.append(f"  {title:42s} n={len(g):2d} | beta_t {np.mean([x['beta_t'] for x in g]):+.2f} | " + ' | '.join(parts))

    L.append('Zusammenfassung (ohne Fotos mit fraglichem Lochsitz):')
    cats = ['zur Kamera', 'von der Kamera weg', 'seitlich (oben/unten)']
    for side in ('rechts', 'links', None):
        summary(f"{side or 'beide'} – alle geneigten", lambda x, s=side: x['state'] != 'gerade' and (s is None or x['side'] == s))
        for c in cats:
            summary(f"{side or 'beide'} – {c}", lambda x, s=side, c=c: x['cat'] == c and (s is None or x['side'] == s))
    L.append('')
    if holes:
        b = [h['beta'] for h in holes.values() if h]
        if b:
            L.append(f'Versatz gerader Darts (Referenz): Mittel {np.mean(b):+.2f} mm über {len(b)} Löcher (Einzelwerte {", ".join(f"{x:+.2f}" for x in b)})')
            L.append('Lesart: Haben geneigte Darts beta_t ≈ Versatz gerader Darts, wirkt eine feste Korrektur auch bei Neigung.')
            L.append('Weicht beta_t je Richtung deutlich ab (> 0,4 mm), braucht die Korrektur eine Neigungsabhängigkeit oder eine Unsicherheit.')
    L += ['', 'Nicht auswertbar / auffällig (nicht weggelassen):'] + ([f'  {p}' for p in probs] or ['  keine'])
    text = '\n'.join(L) + '\n'
    path = os.path.join(OUT, 'lochtest_eval.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text + f'gespeichert: {path}')


if __name__ == '__main__':
    main()
