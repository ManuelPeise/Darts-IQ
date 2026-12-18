"""
Triple-Messung, Wiederholung 18.12.2026 (Sitzung 20261218-121847): je Dart ein Foto und das Leerbild davor aus
derselben Kameraposition. Die Darts stecken in denselben Löchern wie bei der Messung des Benutzers, also gelten
dessen Maße (Feldgrenze inkl. Draht – Mitte Spitze, ganze mm) für beide Kameraseiten.

Kalibrierung und Drahtlagen je Paar aus dem Leerbild (calibrate_reference.py / wire_crossings.py, unverändert).
Erkennung: detect_reference.py (unverändert), Modell tip_net_20261217-0931. Verglichen: roh, A (1 mm fest), G (geometrisch).
Ändert keine bestehende Datei. Aufruf: python tools/reference/triple_eval2.py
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
import corner_eval as ce  # noqa: E402
import detect_reference as dr  # noqa: E402
import tip_offset  # noqa: E402
import wire_crossings as wc  # noqa: E402

SESSION = '20261218-121847'
PAIRS = {'rechts': [('img_0003', 'img_0002'), ('img_0005', 'img_0004'), ('img_0007', 'img_0008'), ('img_0009', 'img_0008')],
         'links': [('img_0011', 'calib_0010'), ('img_0013', 'img_0012'), ('img_0015', 'img_0014'), ('img_0017', 'img_0016')]}
# Feld -> (Sektordraht, Abstand Sektordraht, Abstand äußerer Triple-Draht), Maße des Benutzers in mm inkl. Draht bis Mitte Spitze
REF = {20: ('5|20', 17.0, 7.0), 6: ('13|6', 16.0, 6.0), 11: ('11|14', 18.0, 4.0), 3: ('3|19', 16.0, 9.0)}
WIRE = 1.0
RADIUS = 1.0
SIGMA_REF = 0.45
MODEL = os.path.join(TOOLS, 'ml', 'models', 'tip_net_20261217-0931.onnx')


def nearest_triple(E):
    best = None
    for s in REF:
        d = ce.sector_dir(s)
        ang = abs((math.degrees(math.atan2(E[1], E[0]) - math.atan2(d[1], d[0])) + 180) % 360 - 180)
        if best is None or ang < best[1]:
            best = (s, ang)
    return best


def main():
    import onnxruntime as ort
    from PIL import Image
    dr.TIP_MODEL = ort.InferenceSession(MODEL, providers=['CPUExecutionProvider'])
    sdir = os.path.join(ROOT, 'DartVision', SESSION)
    rows = []
    for side, pairs in PAIRS.items():
        for dart, empty in pairs:
            row = dict(side=side, dart=dart, empty=empty)
            rows.append(row)
            ep, dp = os.path.join(sdir, empty + '.jpg'), os.path.join(sdir, dart + '.jpg')
            try:
                _, G, _, _, _, res = cal.calibrate(ep)
            except Exception as e:   # noqa: BLE001
                row['status'] = f'Kalibrierung des Leerbilds fehlgeschlagen ({e})'
                continue
            before, after = dr.load(ep), dr.load(dp)
            h, w = after.shape[:2]
            f35 = float(Image.open(ep).getexif().get_ifd(0x8769).get(41989) or 23)
            board = dr.Board(res, w, h, f35)
            gray = cv2.cvtColor(before, cv2.COLOR_BGR2GRAY).astype(np.float32)
            det, cls = dr.detect_and_classify(board, before, after, board.board_mask(w, h), None, gray)
            if det is None:
                row['status'] = 'Erkennung: kein Dart gefunden'
                continue
            E = np.array(board.to_board(det['tip']), float)
            sector, ang = nearest_triple(E)
            row.update(app_field=cls['field'], sector=sector)
            if ang > 12 or not (85 < np.hypot(*E) < 120):
                row['status'] = f"Erkennung außerhalb der vier Triple-Felder ({cls['field']}, r={np.hypot(*E):.0f} mm)"
                continue
            wire, d_sect, d_ring = REF[sector]
            wr = {(x['ring'], x['wire']): x for x in wc.measure(ep)[1]}
            m = wr.get(('triple_aussen', ce.wire_index(wire)))
            row['wire_src'] = 'gemessen'
            if m is None or m['radial_mm'] is None or m['tangential_mm'] is None:
                # Ersatz: Drahtlage aus der Kalibrierung (Profil), schlechter belegt -> gekennzeichnet
                p = res['profile']
                m = dict(radius_mm=p['triple_center'] + p['triple_width'] / 2 + 0.5, radial_mm=0.0, tangential_mm=0.0)
                row['wire_src'] = 'aus Kalibrierung (+0,5 mm Bandkante->Drahtmitte)'
            rw = m['radius_mm'] + m['radial_mm']
            wa = cal.wire_angle(ce.wire_index(wire))
            dv = np.array([math.cos(wa), math.sin(wa)])
            nrm = np.array([-dv[1], dv[0]])
            s = 1.0 if nrm @ ce.sector_dir(sector) > 0 else -1.0
            R = rw - (d_ring - WIRE / 2)
            c = m['tangential_mm'] + s * (d_sect - WIRE / 2)
            T = dv * math.sqrt(R * R - c * c) + nrm * c
            tip, axis = np.asarray(det['tip'], float), np.asarray(det['axis'], float)
            b1 = np.array(board.to_board(tip + axis * 20.0), float)
            ad = (b1 - E) / np.linalg.norm(b1 - E)
            cd = np.array([-ad[1], ad[0]])
            g = tip_offset.correct(board, tip, axis, RADIUS)
            row.update(status='ok', tilt=g['tilt_deg'], cam_x=float(board.camera[0]),
                       wire_spacing=None)
            for k, p in (('roh', E), ('A', E + ad * RADIUS), ('G', g['board_corr'])):
                e = p - T
                row[k] = (float(np.linalg.norm(e)), float(e @ ad), float(e @ cd))
    L = [f'Triple-Messung {SESSION}: Referenz = Maße des Benutzers (ganze mm, bis Mitte Spitze), ca. ±{SIGMA_REF} mm je Richtung',
         'Fehler = erkannt - echt; entlang + = zum Dartkörper, - = vom Dartkörper weg; roh / A (1 mm fest) / G (geometrisch)', '']
    fm = lambda e: f'{e[0]:5.2f} {e[1]:+6.2f} {e[2]:+6.2f}'
    for r in rows:
        if r.get('status') != 'ok':
            L.append(f"{r['side']:7s} {r['dart']} (Leer {r['empty']}): NICHT AUSWERTBAR – {r.get('status')}")
            continue
        L.append(f"{r['side']:7s} {r['dart']} T{r['sector']:<3d} App {r['app_field']:4s} Kamera x={r['cam_x']:+5.0f} mm Neig.{r['tilt']:4.1f}° | "
                 f"roh {fm(r['roh'])} | A {fm(r['A'])} | G {fm(r['G'])}" + ('' if r['wire_src'] == 'gemessen' else '  [Draht ' + r['wire_src'] + ']'))
    L.append('')
    ok = [r for r in rows if r.get('status') == 'ok']
    for side in ('rechts', 'links', None):
        g = [r for r in ok if side is None or r['side'] == side]
        if not g:
            continue
        parts = []
        for k in ('roh', 'A', 'G'):
            e = np.array([r[k] for r in g])
            se = np.std(e[:, 1], ddof=1) / math.sqrt(len(g)) if len(g) > 1 else float('nan')
            parts.append(f"{k}: |e| Median {np.median(e[:, 0]):.2f} Max {e[:, 0].max():.2f}, entlang Mittel {np.mean(e[:, 1]):+.2f} (±{se:.2f}), quer Mittel {np.mean(e[:, 2]):+.2f}")
        L.append(f"{side or 'gesamt':7s} n={len(g)} | " + ' | '.join(parts))
    L += ['', f'Referenz: ganze mm bis Mitte Spitze -> je Dart und Richtung etwa ±{SIGMA_REF} mm; dieselben Löcher für beide Seiten,',
          'ein Referenzfehler wirkt also links und rechts gleich (in Scheiben-mm), die Dartachse zeigt aber je Seite anders.']
    text = '\n'.join(L) + '\n'
    out = os.path.join(ROOT, 'prev', 'reference', 'triple_eval2.txt')
    open(out, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text)


if __name__ == '__main__':
    main()
