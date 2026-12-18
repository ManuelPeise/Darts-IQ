"""
Auswertung Triple-Messung (18.12.2026, Sitzungen 20261218-112647 und 20261218-115434).

Referenz: Messung des Benutzers je Dart, „Feldgrenze inkl. Draht – Mitte Spitze“ in mm (ganze mm), zu einem
Sektordraht und zum äußeren Triple-Draht. Abstand Drahtmitte -> Spitzenmitte = Messwert - Drahtbreite/2.
Drahtlagen aus dem Kalibrierfoto derselben Kameraposition (wire_crossings.py).

Erkennung: detect_reference.py (unverändert) mit Modell tip_net_20261217-0931, Vorher-Bild = Leerbild derselben
Kameraposition (ähnlichstes Kalibrierfoto ohne Dart). Gibt es keins (App hat mit steckendem Dart neu kalibriert),
wird ein Leerbild einer anderen Kameraposition über die Scheibenebene in die Position des Fotos umgerechnet
(Homographie Bild -> Scheibe -> Bild, beide aus der Kalibrierung); im Bericht als „umgerechnet“ markiert. Ausgewertet: roh, A (fester Versatz 1 mm), G (tip_offset.py).

Ändert keine bestehende Datei. Aufruf: python tools/reference/triple_eval.py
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
import corner_eval as ce  # noqa: E402
import detect_reference as dr  # noqa: E402
import tip_offset  # noqa: E402
import wire_crossings as wc  # noqa: E402

MODEL = os.path.join(TOOLS, 'ml', 'models', 'tip_net_20261217-0931.onnx')
WIRE = 1.0
RADIUS = 1.0
SIGMA_REF = 0.45     # je Richtung: ganze mm (±0,29) + Mitte der Spitze nach Augenmaß (~0,3) + Drahtlage (~0,1)
# Feld, Sektordraht, Abstand Sektordraht (mm, Messwert), Abstand äußerer Triple-Draht (mm, Messwert), Fotos laut Benutzer
DARTS = [('T20', '5|20', 17, 7, [('20261218-112647', 'img_0008'), ('20261218-112647', 'img_0009')]),
         ('T6', '13|6', 16, 6, [('20261218-112647', 'img_0010'), ('20261218-112647', 'img_0012')]),
         ('T11', '11|14', 18, 4, [('20261218-112647', 'img_0014'), ('20261218-112647', 'img_0016')]),
         ('T3', '3|19', 16, 9, [('20261218-115434', 'img_0006'), ('20261218-115434', 'img_0009')])]


def small(path):
    im = cv2.imread(path, cv2.IMREAD_IGNORE_ORIENTATION | cv2.IMREAD_GRAYSCALE)
    return cv2.resize(im, (im.shape[1] // 16, im.shape[0] // 16), interpolation=cv2.INTER_AREA).astype(np.float32)


def frame_path(sess, name):
    p = os.path.join(ROOT, 'DartVision', sess, name + '.jpg')
    if os.path.exists(p):
        return p
    alt = os.path.join(ROOT, 'DartVision', sess, name.replace('img_', 'calib_') + '.jpg')
    return alt if os.path.exists(alt) else None


def try_detect(before_path, after_path, field, sector, calib_from=None):
    """Erkennung mit Vorher-Bild before_path. calib_from: Bild, aus dem die Kalibrierung stammt (Standard: before_path).
    Rückgabe (res, board, det, cls, E) oder None."""
    from PIL import Image
    try:
        _, G, _, _, _, res = cal.calibrate(calib_from or before_path)
    except Exception:   # noqa: BLE001
        return None
    before = dr.load(before_path)
    after = dr.load(after_path)
    h, w = after.shape[:2]
    f35 = float(Image.open(after_path).getexif().get_ifd(0x8769).get(41989) or 23)
    board = dr.Board(res, w, h, f35)
    mask = board.board_mask(w, h)
    gray = cv2.cvtColor(before, cv2.COLOR_BGR2GRAY).astype(np.float32)
    det, cls = dr.detect_and_classify(board, before, after, mask, None, gray)
    if det is None:
        return None
    E = np.array(board.to_board(det['tip']), float)
    sd_ = ce.sector_dir(sector)
    ang = abs((math.degrees(math.atan2(E[1], E[0]) - math.atan2(sd_[1], sd_[0])) + 180) % 360 - 180)
    if board.field(E) == field or (85 < np.hypot(*E) < 120 and ang < 12):
        return res, board, det, cls, E
    return None


def warped_empty(target_path, source_path, tmp_dir):
    """Leerbild source_path in die Kameraposition von target_path umrechnen (über die Scheibenebene)."""
    _, G_t, _, _, _, _ = cal.calibrate(target_path)      # Bild(target) -> Scheibe
    _, G_s, _, _, _, _ = cal.calibrate(source_path)      # Bild(source) -> Scheibe
    M = np.linalg.inv(G_t) @ G_s                          # Bild(source) -> Scheibe -> Bild(target)
    src = dr.load(source_path)
    tgt = dr.load(target_path)
    warped = cv2.warpPerspective(src, M, (tgt.shape[1], tgt.shape[0]), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    os.makedirs(tmp_dir, exist_ok=True)
    out = os.path.join(tmp_dir, f'leer_{os.path.basename(os.path.dirname(source_path))}_{os.path.basename(source_path)[:-4]}'
                                f'_fuer_{os.path.basename(target_path)}')
    cv2.imwrite(out, warped, [cv2.IMWRITE_JPEG_QUALITY, 97])
    from PIL import Image                                 # Brennweite (EXIF) für die Kameralage mitnehmen
    try:
        Image.open(out).save(out, exif=Image.open(target_path).getexif(), quality=97)
    except Exception:   # noqa: BLE001
        pass
    return out


def wires_ok(wr, wire):
    w_ = {(x['ring'], x['wire']): x for x in wr}.get(('triple_aussen', ce.wire_index(wire)))
    return w_ is not None and w_['radial_mm'] is not None and w_['tangential_mm'] is not None


def main():
    import onnxruntime as ort
    dr.TIP_MODEL = ort.InferenceSession(MODEL, providers=['CPUExecutionProvider'])
    L = ['Triple-Messung: Referenz = Benutzer-Maße (ganze mm, bis Mitte Spitze), Unsicherheit ca. ±%.2f mm je Richtung' % SIGMA_REF,
         'Fehler = erkannt - echt; entlang + = zum Dartkörper; roh / A (1 mm fest) / G (geometrisch)', '']
    rows = []
    for field, wire, d_sect_meas, d_ring_meas, shots in DARTS:
        sector = int(field[1:])
        for sess, name in shots:
            path = frame_path(sess, name)
            row = dict(field=field, shot=f'{sess[-6:]}/{name}')
            rows.append(row)
            if path is None:
                row['status'] = 'Foto nicht gefunden'
                continue
            sdir = os.path.dirname(path)
            calibs = sorted(f for f in os.listdir(sdir) if f.startswith('calib_') and f.endswith('.jpg'))
            me = small(path)
            # Leerbild gleicher Kameraposition: ähnlichste Kalibrierfotos, außer dem Foto selbst
            cand = sorted(((float(np.mean(np.abs(small(os.path.join(sdir, c)) - me))), c) for c in calibs
                           if os.path.join(sdir, c) != path))[:4]
            best = None
            for score, c in cand:
                r_ = try_detect(os.path.join(sdir, c), path, field, sector)
                if r_ is not None:
                    best = (os.path.join(sdir, c), c[:-4] + '.') + r_
                    break
            if best is not None:
                wr = wc.measure(best[0])[1]
                if wires_ok(wr, wire):
                    row['empty_kind'] = 'gleiche Position'
                else:
                    best = None
            if best is None:
                # Fallback: Leerbilder anderer Kamerapositionen (beide Sitzungen) umrechnen
                pool = []
                for s2 in sorted({d[0] for x in DARTS for d in x[4]}):
                    d2 = os.path.join(ROOT, 'DartVision', s2)
                    pool += [os.path.join(d2, c) for c in sorted(os.listdir(d2)) if c.startswith('calib_') and c.endswith('.jpg')]
                tmp = os.path.join(ROOT, 'prev', 'reference', 'triple_tmp')
                for src in pool:
                    try:
                        wpath = warped_empty(path, src, tmp)
                    except Exception:   # noqa: BLE001
                        continue
                    r_ = try_detect(wpath, path, field, sector, calib_from=path)
                    if r_ is None:
                        continue
                    wr = wc.measure(wpath)[1]
                    if not wires_ok(wr, wire):
                        continue
                    best = (wpath, 'umgerechnet aus ' + os.path.basename(os.path.dirname(src))[-6:] + '/' + os.path.basename(src)[:-4] + '.') + r_
                    row['empty_kind'] = 'umgerechnet'
                    break
            if best is None:
                row['status'] = 'Dart nicht gefunden (kein brauchbares Leerbild, auch nicht umgerechnet)'
                continue
            _, c, res, board, det, cls, E = best
            wires = {(w_['ring'], w_['wire']): w_ for w_ in wr}
            # echte Lage aus den Benutzer-Maßen
            m = wires.get(('triple_aussen', ce.wire_index(wire)))
            rw = m['radius_mm'] + m['radial_mm']
            wa = cal.wire_angle(ce.wire_index(wire))
            dvec = np.array([math.cos(wa), math.sin(wa)])
            nrm = np.array([-dvec[1], dvec[0]])
            s = 1.0 if nrm @ ce.sector_dir(sector) > 0 else -1.0
            R = rw - (d_ring_meas - WIRE / 2)
            cc = m['tangential_mm'] + s * (d_sect_meas - WIRE / 2)
            T = dvec * math.sqrt(R * R - cc * cc) + nrm * cc
            tip, axis = np.asarray(det['tip'], float), np.asarray(det['axis'], float)
            b1 = np.array(board.to_board(tip + axis * 20.0), float)
            ad = (b1 - E) / np.linalg.norm(b1 - E)
            cd = np.array([-ad[1], ad[0]])
            g = tip_offset.correct(board, tip, axis, RADIUS)
            side = 'rechts' if board.camera[0] > 0 else 'links'     # Kameraposition in Scheiben-mm (x nach rechts)
            row.update(status='ok', empty=c, side=side, cam=board.camera, tilt=g['tilt_deg'], app_field=cls['field'])
            for k, p in (('roh', E), ('A', E + ad * RADIUS), ('G', g['board_corr'])):
                e = p - T
                row[k] = (float(np.linalg.norm(e)), float(e @ ad), float(e @ cd))
    for r in rows:
        if r['status'] != 'ok':
            L.append(f"{r['field']:4s} {r['shot']:22s} NICHT AUSWERTBAR: {r['status']}")
            continue
        fm = lambda e: f'{e[0]:5.2f} {e[1]:+6.2f} {e[2]:+6.2f}'
        L.append(f"{r['field']:4s} {r['shot']:22s} Kamera {r['side']:6s} (x={r['cam'][0]:+5.0f} mm) Leerbild {r['empty'][:-1]:28s} "
                 f"Feld {r['app_field']:4s} Neig.{r['tilt']:4.1f}° | roh {fm(r['roh'])} | A {fm(r['A'])} | G {fm(r['G'])}")
    L.append('')
    ok = [r for r in rows if r['status'] == 'ok']
    for side in ('rechts', 'links', None):
        g = [r for r in ok if side is None or r['side'] == side]
        if not g:
            continue
        parts = []
        for k in ('roh', 'A', 'G'):
            e = np.array([r[k] for r in g])
            parts.append(f"{k}: |e| Median {np.median(e[:, 0]):.2f} Max {e[:, 0].max():.2f}, entlang {np.mean(e[:, 1]):+.2f}±{np.std(e[:, 1]) / math.sqrt(len(g)):.2f}, quer {np.mean(e[:, 2]):+.2f}")
        L.append(f"{side or 'gesamt':7s} n={len(g)} | " + ' | '.join(parts))
    L.append('')
    L.append(f'Hinweis: Referenzunsicherheit ca. ±{SIGMA_REF} mm je Richtung und Dart; Mittelwerte über n Darts entsprechend genauer.')
    text = '\n'.join(L) + '\n'
    path = os.path.join(ROOT, 'prev', 'reference', 'triple_eval.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text)


if __name__ == '__main__':
    main()
