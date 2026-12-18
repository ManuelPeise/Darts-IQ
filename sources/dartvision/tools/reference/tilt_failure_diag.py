"""
Diagnose der Fehlerkennungen bei seitlich geneigten Darts (Lochtest 18.12.2026, Sitzung 20261218-123433).

Reine Analyse: ruft detect_reference.py unverändert auf und rechnet dessen Zwischenschritte nach. Je Fall:
  Stufe 1  Bilddifferenz/Maske: Flächen, größte Fläche (Anker), liegen veränderte Pixel am Loch?
  Stufe 2  Achse: Richtung aus der Kameralage am Anker, gefundene Achse, echte Achse (Loch -> Dartkörper),
           Winkel zwischen ihnen; Grenze MAX_AXIS_DEVIATION
  Stufe 3  Barrel-Ende: Abstand zum Loch (Bild-px, mm), seitlicher Abstand des Lochs zur gefundenen Achse
  Stufe 4  Crop: liegt das Loch im Modell-Ausschnitt? Wo (Crop-Koordinaten)?
  Stufe 5  Modell: Vorhersage, Sicherheit, Abstand zum Loch
  Stufe 6  Homographie: Lochlage im Bild aus der Kalibrierung (gleiche wie bei erfolgreichen Darts)
Ausgabe: prev/reference/tilt_diag/<Fall>.jpg (Diagnosegrafik) und tilt_diag.txt (Bericht).
Aufruf: python tools/reference/tilt_failure_diag.py
"""
import math, os, sys

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
import calibrate_reference as cal  # noqa: E402
import detect_reference as dr  # noqa: E402

SESSION = '20261218-123433'
MODEL = os.path.join(TOOLS, 'ml', 'models', 'tip_net_20261217-0931.onnx')
# Eintrittspunkte aus dem Lochtest (gerade Darts beider Kameras, hole_eval.py)
HOLES = {'T20': (0.1, 100.7), 'T6': (101.2, -0.0), 'T11': (-103.1, -1.7), 'T3': (-0.8, -101.5)}
CASES = [  # Name, Seite, Loch, Neigung, Dart-Foto, Leerbild, Ergebnis im Lochtest
    ('F1_rechts_T6_unten', 'rechts', 'T6', 'Flight unten', 'img_0010', 'img_0009', 'Fehler'),
    ('F2_rechts_T3_oben', 'rechts', 'T3', 'Flight oben', 'img_0018', 'img_0017', 'Fehler'),
    ('F3_links_T6_unten', 'links', 'T6', 'Flight unten', 'img_0029', 'img_0028', 'Fehler'),
    ('F4_links_T11_unten', 'links', 'T11', 'Flight unten', 'img_0033', 'img_0032', 'Fehler'),
    ('F5_links_T3_oben', 'links', 'T3', 'Flight oben', 'img_0037', 'img_0036', 'Fehler'),
    ('OK1_rechts_T20_oben', 'rechts', 'T20', 'Flight oben', 'img_0006', 'img_0005', 'erkannt'),
    ('OK2_links_T20_oben', 'links', 'T20', 'Flight oben', 'img_0025', 'img_0024', 'erkannt'),
    ('OK3_rechts_T11_zurKamera', 'rechts', 'T11', 'Flight rechts', 'img_0012', 'img_0011', 'erkannt'),
    ('OK4_links_T3_zurKamera', 'links', 'T3', 'Flight links', 'img_0035', 'img_0034', 'erkannt'),
]
OUT = os.path.join(ROOT, 'prev', 'reference', 'tilt_diag')


def ang(a, b):
    a, b = np.asarray(a, float), np.asarray(b, float)
    return math.degrees(math.acos(float(np.clip(a @ b / (np.linalg.norm(a) * np.linalg.norm(b)), -1, 1))))


def crop_matrix(anchor, up):
    rot = math.degrees(math.atan2(up[1], up[0])) + 90.0
    M = cv2.getRotationMatrix2D((float(anchor[0]), float(anchor[1])), rot, 1.0)
    M[0, 2] += dr.CROP_AX - anchor[0]
    M[1, 2] += dr.CROP_AY - anchor[1]
    return M


def main():
    import onnxruntime as ort
    from PIL import Image
    dr.TIP_MODEL = ort.InferenceSession(MODEL, providers=['CPUExecutionProvider'])
    os.makedirs(OUT, exist_ok=True)
    sdir = os.path.join(ROOT, 'DartVision', SESSION)
    calib = {}
    L = ['Diagnose seitlich geneigter Darts (Sitzung %s). Winkel in Grad, Abstände in Bild-px und mm.' % SESSION,
         f'Grenzen: MAX_AXIS_DEVIATION {dr.MAX_AXIS_DEVIATION}°, AXIS_CORRIDOR {dr.AXIS_CORRIDOR} px, '
         f'Modell: lateral <= {dr.MODEL_MAX_LATERAL_PX} px, Sicherheit >= {dr.MODEL_CONF_MIN}', '']
    for name, side, hole, tilt, dart, empty, result in CASES:
        ep, dp = os.path.join(sdir, empty + '.jpg'), os.path.join(sdir, dart + '.jpg')
        if empty not in calib:
            calib[empty] = cal.calibrate(ep)[5]
        res = calib[empty]
        before, after = dr.load(ep), dr.load(dp)
        h, w = after.shape[:2]
        board = dr.Board(res, w, h, float(Image.open(ep).getexif().get_ifd(0x8769).get(41989) or 23))
        mask = board.board_mask(w, h)
        C_img = np.array(board.to_image(np.array(HOLES[hole])), float)
        px_mm = np.linalg.norm(np.array(board.to_image(np.array(HOLES[hole]) + [1, 0])) - C_img)
        # Stufe 1: Maske wie in detect_dart
        bb_, ba_ = cv2.GaussianBlur(before, (5, 5), 0), cv2.GaussianBlur(after, (5, 5), 0)
        d = cv2.absdiff(bb_, ba_).max(axis=2)
        m = ((d > dr.DIFF_THRESHOLD) & (mask > 0)).astype(np.uint8)
        m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        n, lab, st, cen = cv2.connectedComponentsWithStats(m)
        keep = [i for i in range(1, n) if st[i, 4] > dr.MIN_AREA]
        big = max(keep, key=lambda i: st[i, 4]) if keep else None
        cx, cy = int(round(C_img[0])), int(round(C_img[1]))
        r_ = int(round(3 * px_mm))
        near_hole = int(m[max(cy - r_, 0):cy + r_ + 1, max(cx - r_, 0):cx + r_ + 1].sum())
        hole_label = lab[min(max(cy, 0), h - 1), min(max(cx, 0), w - 1)]
        # Komponente, die dem Loch am nächsten liegt
        yy, xx = np.nonzero(m)
        dist_hole = float(np.min(np.hypot(xx - C_img[0], yy - C_img[1]))) if len(xx) else float('inf')
        if len(xx):
            j = int(np.argmin(np.hypot(xx - C_img[0], yy - C_img[1])))
            comp_at_hole = lab[yy[j], xx[j]]
        else:
            comp_at_hole = 0
        # Stufe 2–5: Erkennung unverändert
        det = dr.detect_dart(board, before, after, mask)
        u0_anchor = board.dart_direction(cen[big]) if big else None
        u_pose_hole = board.dart_direction(C_img)
        line = [f'== {name}: {side}, Loch {hole}, {tilt}, {dart} (leer {empty}) – im Lochtest {result}']
        line.append(f'  Stufe 1 Maske: {len(keep)} Flächen > {dr.MIN_AREA} px (größte {st[big, 4] if big else 0} px'
                    f'{", " + str(sorted([int(st[i, 4]) for i in keep], reverse=True)[:5]) if keep else ""}); '
                    f'veränderte Pixel im Umkreis 3 mm ums Loch: {near_hole}; nächstes verändertes Pixel {dist_hole:.0f} px vom Loch; '
                    f'Fläche am Loch = größte Fläche: {comp_at_hole == big}')
        if det is None:
            line.append('  -> kein Dart gefunden (Stufe 1)')
            L += line + ['']
            continue
        u, barrel = np.asarray(det['axis'], float), np.asarray(det['barrel'], float)
        body = cen[comp_at_hole] if comp_at_hole else cen[big]
        true_axis = body - C_img                       # Loch -> Schwerpunkt der Fläche am Loch (Dartkörper)
        dart_pixels = np.c_[xx, yy][lab[yy, xx] == comp_at_hole] if comp_at_hole else None
        if dart_pixels is not None and len(dart_pixels) > 50:
            # Richtung des Dartkörpers: Hauptachse der Fläche am Loch, zum Körper orientiert
            mu = dart_pixels.mean(0)
            _, _, vt = np.linalg.svd(dart_pixels - mu, full_matrices=False)
            ta = vt[0] if vt[0] @ true_axis > 0 else -vt[0]
        else:
            ta = true_axis / np.linalg.norm(true_axis)
        line.append(f'  Stufe 2 Achse: Kameralage am Loch vs. echte Dartachse (Hauptachse der Fläche am Loch): {ang(u_pose_hole, ta):5.1f}° '
                    f'(Grenze {dr.MAX_AXIS_DEVIATION}°); gefundene Achse vs. echte: {ang(u, ta):5.1f}°; '
                    f'Anker-Kameralage vs. gefundene: {ang(u0_anchor, u) if u0_anchor is not None else float("nan"):5.1f}°')
        v = C_img - barrel
        lateral_hole = abs(v @ np.array([-u[1], u[0]]))
        along_hole = -(v @ u)
        line.append(f'  Stufe 3 Barrel-Ende: {np.linalg.norm(v):.0f} px ({np.linalg.norm(v) / px_mm:.1f} mm) vom Loch; '
                    f'Loch liegt {lateral_hole:.0f} px seitlich der gefundenen Achse (Korridor ±{dr.AXIS_CORRIDOR}) und '
                    f'{along_hole:.0f} px vor dem Barrel-Ende')
        M = crop_matrix(barrel, u)
        hc = M @ np.array([C_img[0], C_img[1], 1.0])
        inside = 0 <= hc[0] < dr.CROP_W and 0 <= hc[1] < dr.CROP_H
        line.append(f'  Stufe 4 Crop: Loch im Ausschnitt bei ({hc[0]:.0f}, {hc[1]:.0f}) von {dr.CROP_W}×{dr.CROP_H} -> '
                    f'{"IM Ausschnitt" if inside else "AUSSERHALB des Ausschnitts"}')
        tip_m, conf = dr.model_tip(after, barrel, u)
        tc = M @ np.array([tip_m[0], tip_m[1], 1.0])
        e_img = np.linalg.norm(tip_m - C_img)
        e_mm = np.linalg.norm(np.array(board.to_board(tip_m)) - np.array(HOLES[hole]))
        line.append(f'  Stufe 5 Modell: Spitze bei Crop ({tc[0]:.0f}, {tc[1]:.0f}), Sicherheit {conf:.2f}; '
                    f'{e_img:.0f} px / {e_mm:.1f} mm vom Loch; klassische Spitze {np.linalg.norm(np.asarray(det["tip"]) - C_img):.0f} px vom Loch')
        line.append(f'  Stufe 6 Homographie: Loch im Bild aus derselben Kalibrierung; Bildmaßstab {px_mm:.2f} px/mm')
        L += line + ['']

        # ---- Diagnosegrafik
        pts = [C_img, barrel, tip_m] + ([cen[big]] if big else [])
        if comp_at_hole:
            x0_, y0_, ww_, hh_ = st[comp_at_hole, :4]
            pts += [np.array([x0_, y0_]), np.array([x0_ + ww_, y0_ + hh_])]
        P = np.array(pts)
        x0, y0 = (P.min(0) - 120).astype(int)
        x1, y1 = (P.max(0) + 120).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, w), min(y1, h)
        def to_tile(img):
            c = img[y0:y1, x0:x1].copy()
            k = 520 / max(c.shape[:2])
            return cv2.resize(c, None, fx=k, fy=k, interpolation=cv2.INTER_AREA), k
        orig, k = to_tile(after)
        dn = cv2.cvtColor(cv2.normalize(d, None, 0, 255, cv2.NORM_MINMAX), cv2.COLOR_GRAY2BGR)
        col = np.zeros_like(after)
        rng = np.random.default_rng(1)
        for i in keep:
            col[lab == i] = rng.integers(80, 255, 3)
        if big:
            col[lab == big] = (0, 0, 255)
        diffv = cv2.addWeighted(dn, 0.6, col, 0.4, 0)
        diff_t, _ = to_tile(diffv)
        over = after.copy()
        P_ = lambda p: (int(round(p[0])), int(round(p[1])))
        cv2.line(over, P_(barrel), P_(barrel + u * 400), (255, 255, 0), 2)                  # gefundene Achse
        perp = np.array([-u[1], u[0]])
        for sgn in (-1, 1):
            cv2.line(over, P_(barrel + perp * sgn * dr.AXIS_CORRIDOR), P_(barrel + perp * sgn * dr.AXIS_CORRIDOR + u * 400), (255, 255, 0), 1)
        cv2.line(over, P_(C_img), P_(C_img + ta * 400), (0, 200, 0), 2)                       # echte Achse
        cv2.line(over, P_(C_img), P_(C_img + u_pose_hole * 250), (255, 0, 255), 2)            # Kameralage
        Mi = cv2.invertAffineTransform(M)
        box = np.array([[0, 0], [dr.CROP_W, 0], [dr.CROP_W, dr.CROP_H], [0, dr.CROP_H]], float)
        boxi = (Mi @ np.c_[box, np.ones(4)].T).T
        cv2.polylines(over, [boxi.astype(np.int32)], True, (0, 165, 255), 2)                  # Crop
        cv2.circle(over, P_(barrel), 7, (255, 0, 255), 2)
        cv2.drawMarker(over, P_(det['tip']), (255, 255, 255), cv2.MARKER_TILTED_CROSS, 14, 2) # klassische Spitze
        cv2.drawMarker(over, P_(tip_m), (0, 255, 255), cv2.MARKER_CROSS, 18, 2)               # Modell
        cv2.circle(over, P_(C_img), 6, (0, 0, 255), 2)                                        # Loch
        over_t, _ = to_tile(over)
        crop = cv2.warpAffine(after, M, (dr.CROP_W, dr.CROP_H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
        crop = cv2.resize(crop, (dr.CROP_W * 3, dr.CROP_H * 3), interpolation=cv2.INTER_NEAREST)
        cv2.drawMarker(crop, (int(tc[0] * 3), int(tc[1] * 3)), (0, 255, 255), cv2.MARKER_CROSS, 20, 2)
        if inside:
            cv2.circle(crop, (int(hc[0] * 3), int(hc[1] * 3)), 8, (0, 0, 255), 2)
        ch = orig.shape[0]
        crop_t = np.zeros((ch, 300, 3), np.uint8)
        cr = cv2.resize(crop, (min(300, int(crop.shape[1] * ch / crop.shape[0])), ch))
        crop_t[:, :cr.shape[1]] = cr
        for img_, lab_ in ((orig, 'Original'), (diff_t, 'Differenz (rot = groesste Flaeche)'), (over_t, 'Achse/Crop/Spitzen'), (crop_t, 'Modell-Ausschnitt')):
            cv2.putText(img_, lab_, (5, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0, 255, 255), 2)
        row = np.hstack([orig, diff_t, over_t, crop_t])
        legend = np.zeros((44, row.shape[1], 3), np.uint8)
        cv2.putText(legend, f'{name}: cyan=gefundene Achse+Korridor, gruen=echte Achse, magenta=Kameralage/Barrel-Ende, orange=Crop, '
                            f'gelb+=Modell, weiss x=klassisch, rot o=Loch', (5, 28), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (255, 255, 255), 1)
        cv2.imwrite(os.path.join(OUT, name + '.jpg'), np.vstack([row, legend]), [cv2.IMWRITE_JPEG_QUALITY, 88])
    text = '\n'.join(L) + '\n'
    open(os.path.join(ROOT, 'prev', 'reference', 'tilt_diag.txt'), 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text)


if __name__ == '__main__':
    main()
