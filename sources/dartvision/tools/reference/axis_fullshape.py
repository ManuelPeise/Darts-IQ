"""
Prüfwerkzeug: Dartachse aus der gesamten Dartform (Vorschlag 1 aus der Diagnose vom 18.12.2026).

Reine Untersuchung, KEINE Integration: detect_reference.py bleibt unverändert. Das neue Verfahren wird nur zur
Laufzeit vor detect_dart gehängt (enable()). Ablauf je Wurf:
  1. Maske und Teilflächen exakt wie detect_dart (inkl. Leerbild-Abgleich).
  2. Gerade durch ALLE Teilflächen (Flight, Schaft, Barrel): Kandidaten = Hauptachse aller Pixel und Geraden durch
     je zwei Flächenschwerpunkte; gewählt wird die Gerade mit den meisten Pixeln im Band ±BAND_PX, danach
     Hauptachse (PCA) der Band-Pixel.
  3. Plausibilität rein geometrisch: Länge/Breite der Band-Pixel >= MIN_ELONGATION, Band enthält >= MIN_INLIER_FRAC
     der Pixel, die größte Fläche liegt auf der Geraden (sonst wäre der Anker von detect_dart nicht auf dem Dart).
  4. Kameralage nur für das Vorzeichen (welches Ende zur Scheibe zeigt). Steht die Achse fast quer zur Kameralage
     (|cos| < MIN_POSE_COS), ist das Ende nicht sicher bestimmbar -> bisheriges Verfahren. Zusätzlich muss das
     scheibenseitige Ende schmaler sein als das Flight-Ende (Breitenprüfung), sonst -> bisheriges Verfahren.
  5. Schutz: Weicht die neue Achse höchstens SAME_AXIS_DEG von der bisher gefundenen Achse ab, bleibt das
     bisherige Ergebnis unverändert (bisher richtige Würfe können so nicht schlechter werden).
     Nur bei deutlicher Abweichung und plausibler neuer Achse läuft detect_dart mit der neuen Richtung erneut
     (Korridor, Barrel-Ende, Spurverfolgung, Modell, Gegenprüfungen wie bisher). Ergebnis bekommt
     axis_source='gesamtform'. Mit --force-estimated werden solche Würfe zusätzlich nie BESTÄTIGT.

Aufrufe:
  python tools/reference/axis_fullshape.py cases                 # 9 Neigungsfälle: Tabelle + Diagnosebilder
  python tools/reference/axis_fullshape.py pipeline --name X ... # 137 Würfe über compare_pipeline.run (neu)
Ausgabe: prev/reference/axis_fullshape/ (Bilder, cases.txt/.csv)
"""
import argparse, csv, math, os, sys

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
sys.path.insert(0, HERE)
import calibrate_reference as cal  # noqa: E402
import detect_reference as dr  # noqa: E402

BAND_PX = 30            # px: halbe Breite des Bands um die Kandidatengerade
MIN_ELONGATION = 5.0    # Länge / Breite der Band-Pixel
MIN_INLIER_FRAC = 0.8   # Flächenanteil der Teilflächen, deren Schwerpunkt auf der Geraden liegt
MAX_BIG_OFF_PX = 25     # px: Schwerpunkt der größten Fläche höchstens so weit neben der Geraden
MIN_POSE_COS = 0.26     # |cos| zwischen Achse und Kameralage (~75°): darüber ist das Ende eindeutig
SAME_AXIS_DEG = 10.0    # bis hierhin gilt die bisherige Achse als bestätigt -> bisheriges Ergebnis
END_FRAC = 0.15         # Anteil der Länge je Ende für die Breitenprüfung

ORIGINAL_DETECT = dr.detect_dart
FORCE_ESTIMATED = False


def ang(a, b):
    a, b = np.asarray(a, float), np.asarray(b, float)
    return math.degrees(math.acos(float(np.clip(abs(a @ b) / (np.linalg.norm(a) * np.linalg.norm(b)), 0, 1))))


def components(board, before, after, mask, empty=None):
    """Maske und Teilflächen exakt wie detect_dart."""
    bb_, ba_ = cv2.GaussianBlur(before, (5, 5), 0), cv2.GaussianBlur(after, (5, 5), 0)
    d = cv2.absdiff(bb_, ba_).max(axis=2)
    m = ((d > dr.DIFF_THRESHOLD) & (mask > 0)).astype(np.uint8)
    if empty is not None:
        be_ = cv2.GaussianBlur(empty, (5, 5), 0)
        old = (cv2.absdiff(bb_, be_).max(axis=2) > dr.DIFF_THRESHOLD).astype(np.uint8)
        old = cv2.dilate(old, np.ones((dr.OLD_DART_MARGIN * 2 + 1,) * 2, np.uint8))
        new = (cv2.absdiff(ba_, be_).max(axis=2) > dr.DIFF_THRESHOLD) & (old == 0)
        m = (m & new).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lab, st, cen = cv2.connectedComponentsWithStats(m)
    keep = [i for i in range(1, n) if st[i, 4] > dr.MIN_AREA]
    return m, lab, st, cen, keep


def fullshape_axis(board, lab, st, cen, keep):
    """Gerade durch die gesamte Dartform. Rückgabe dict (ok, Gründe, Achse, Enden, Kennzahlen)."""
    r = dict(ok=False, reasons=[])
    if not keep:
        r['reasons'].append('keine Fläche')
        return r
    yy, xx = np.nonzero(np.isin(lab, keep))
    P = np.c_[xx, yy].astype(float)
    if len(P) > 60000:   # Geschwindigkeit: gleichmäßig ausdünnen
        P = P[:: len(P) // 60000 + 1]
    mu = P.mean(0)
    _, _, vt = np.linalg.svd(P - mu, full_matrices=False)
    cands = [(mu, vt[0])]
    top = sorted(keep, key=lambda i: -st[i, 4])[:6]
    for a in range(len(top)):
        for b in range(a + 1, len(top)):
            v = cen[top[b]] - cen[top[a]]
            if np.linalg.norm(v) > 20:
                cands.append((cen[top[a]], v / np.linalg.norm(v)))
    best = None
    for c0, v in cands:
        pp = np.array([-v[1], v[0]])
        cnt = int(np.sum(np.abs((P - c0) @ pp) < BAND_PX))
        if best is None or cnt > best[0]:
            best = (cnt, c0, v)
    _, c0, v = best
    for _ in range(3):   # Hauptachse der Band-Pixel, Band neu legen
        pp = np.array([-v[1], v[0]])
        inl = P[np.abs((P - c0) @ pp) < BAND_PX]
        c0 = inl.mean(0)
        _, sv, vt = np.linalg.svd(inl - c0, full_matrices=False)
        v = vt[0] if vt[0] @ v > 0 else -vt[0]
    pp = np.array([-v[1], v[0]])
    t = (inl - c0) @ v
    s = (inl - c0) @ pp
    length = float(np.percentile(t, 99) - np.percentile(t, 1))
    width = float(np.percentile(s, 95) - np.percentile(s, 5))
    big = max(keep, key=lambda i: st[i, 4])
    big_off = float(abs((cen[big] - c0) @ pp))
    # Zugehörigkeit je Teilfläche: Schwerpunkt auf der Geraden (der breite Flight liegt nur mit seinem
    # Mittelstreifen im Band, gehört aber als Ganzes zur Form)
    on = [i for i in keep if abs((cen[i] - c0) @ pp) <= MAX_BIG_OFF_PX]
    area_frac = float(sum(st[i, 4] for i in on) / sum(st[i, 4] for i in keep))
    # Kameralage nur für das Vorzeichen
    u_pose = board.dart_direction(c0)
    cosp = float(v @ u_pose)
    d = v if cosp > 0 else -v
    t = (inl - c0) @ d
    lo, hi = np.percentile(t, 1), np.percentile(t, 99)
    def w_at(sel):
        q = (inl[sel] - c0) @ pp
        return float(np.percentile(q, 95) - np.percentile(q, 5)) if sel.sum() > 20 else 0.0
    w_tip = w_at(t < lo + END_FRAC * (hi - lo))
    w_fl = w_at(t > hi - END_FRAC * (hi - lo))
    r.update(axis=d, center=c0, length=length, width=width, elong=length / max(width, 1.0),
             inlier_frac=area_frac, big_off=big_off, pose_deg=ang(d, u_pose), pose_cos=abs(cosp),
             tip_end=c0 + d * lo, flight_end=c0 + d * hi, w_tip=w_tip, w_flight=w_fl, n_parts=len(keep),
             inl=inl)
    if r['elong'] < MIN_ELONGATION:
        r['reasons'].append(f'nicht länglich ({r["elong"]:.1f})')
    if r['inlier_frac'] < MIN_INLIER_FRAC:
        r['reasons'].append(f'nur {r["inlier_frac"]:.0%} der Fläche auf der Geraden')
    if big_off > MAX_BIG_OFF_PX:
        r['reasons'].append(f'größte Fläche {big_off:.0f} px neben der Geraden')
    if abs(cosp) < MIN_POSE_COS:
        r['reasons'].append(f'Ende unklar (Achse {r["pose_deg"]:.0f}° zur Kameralage)')
    if w_tip > w_fl:
        r['reasons'].append(f'Scheibenende breiter als Flight-Ende ({w_tip:.0f}/{w_fl:.0f} px)')
    r['ok'] = not r['reasons']
    return r


class _AxisBoard:
    """Board, dessen dart_direction die neue Achse liefert (alles andere unverändert)."""
    def __init__(self, board, u):
        self._b, self._u = board, np.asarray(u, float)

    def dart_direction(self, img_pt):
        return self._u

    def __getattr__(self, k):
        return getattr(self._b, k)


def detect_dart_v2(board, before, after, mask, empty=None):
    old = ORIGINAL_DETECT(board, before, after, mask, empty)
    m, lab, st, cen, keep = components(board, before, after, mask, empty)
    fa = fullshape_axis(board, lab, st, cen, keep)
    info = dict(fs_ok=fa['ok'], fs_reasons=fa['reasons'], fs_axis=fa.get('axis'), fs_elong=fa.get('elong'),
                fs_pose_deg=fa.get('pose_deg'), axis_old=None if old is None else old['axis'])
    if old is not None and fa.get('axis') is not None and ang(old['axis'], fa['axis']) <= SAME_AXIS_DEG:
        info['axis_source'] = 'bisher (bestätigt)'
        return dict(old, **info) if old is not None else None
    if not fa['ok']:
        info['axis_source'] = 'bisher (neu unsicher)'
        return dict(old, **info) if old is not None else None
    saved = dr.SHAFT_FIT
    dr.SHAFT_FIT = False   # Richtung kommt aus der Gesamtform, nicht schrittweise aus der Kameralage
    try:
        new = ORIGINAL_DETECT(_AxisBoard(board, fa['axis']), before, after, mask, empty)
    finally:
        dr.SHAFT_FIT = saved
    if new is None:
        info['axis_source'] = 'bisher (neu ohne Ergebnis)'
        return dict(old, **info) if old is not None else None
    info['axis_source'] = 'gesamtform'
    return dict(new, **info)


def enable(force_estimated=False):
    global FORCE_ESTIMATED
    FORCE_ESTIMATED = force_estimated
    dr.detect_dart = detect_dart_v2
    if force_estimated:
        orig_classify = dr.classify
        # Markierung über apply_model: Würfe mit neuer Achse bekommen ein "Problem" -> GESCHÄTZT
        orig_apply = dr.apply_model

        def apply(det, after):
            det2 = orig_apply(det, after)
            if det2 is not None and det2.get('axis_source') == 'gesamtform':
                det2 = dict(det2)
                det2['model_problems'] = list(det2.get('model_problems') or []) + ['Achse aus Gesamtform (ungeprüft)']
            return det2
        dr.apply_model = apply
        _ = orig_classify


def disable():
    dr.detect_dart = ORIGINAL_DETECT


# ---------------------------------------------------------------- Neigungsfälle (Lochtest 18.12.)
import tilt_failure_diag as tfd  # noqa: E402

OUT = os.path.join(ROOT, 'prev', 'reference', 'axis_fullshape')


def run_cases(a):
    import onnxruntime as ort
    from PIL import Image
    dr.TIP_MODEL = ort.InferenceSession(tfd.MODEL, providers=['CPUExecutionProvider'])
    os.makedirs(OUT, exist_ok=True)
    sdir = os.path.join(ROOT, 'DartVision', tfd.SESSION)
    rows, calib = [], {}
    for name, side, hole, tilt, dart, emp, result in tfd.CASES:
        ep, dp = os.path.join(sdir, emp + '.jpg'), os.path.join(sdir, dart + '.jpg')
        if emp not in calib:
            calib[emp] = cal.calibrate(ep)[5]
        before, after = dr.load(ep), dr.load(dp)
        h, w = after.shape[:2]
        board = dr.Board(calib[emp], w, h, float(Image.open(ep).getexif().get_ifd(0x8769).get(41989) or 23))
        mask = board.board_mask(w, h)
        gray = cv2.cvtColor(before, cv2.COLOR_BGR2GRAY).astype(np.float32)
        H = np.array(tfd.HOLES[hole])
        C_img = np.array(board.to_image(H), float)
        want = board.field(H)
        m, lab, st, cen, keep = components(board, before, after, mask)
        # echte Achse wie in tilt_failure_diag: Hauptachse der Fläche am Loch
        yy, xx = np.nonzero(m)
        j = int(np.argmin(np.hypot(xx - C_img[0], yy - C_img[1])))
        comp = lab[yy[j], xx[j]]
        pix = np.c_[xx, yy][lab[yy, xx] == comp].astype(float)
        _, _, vt = np.linalg.svd(pix - pix.mean(0), full_matrices=False)
        true_ax = vt[0]
        res = {}
        for variant in ('alt', 'neu'):
            if variant == 'neu':
                enable()
            else:
                disable()
            det, c = dr.detect_and_classify(board, before, after, mask, None, gray)
            disable()
            if det is None:
                res[variant] = dict(field='-', status='übersehen')
                continue
            tip = np.asarray(det['tip'], float)
            res[variant] = dict(field=c['field'], status=c['status'], axis=np.asarray(det['axis'], float),
                                barrel=np.asarray(det['barrel'], float),
                                ax_err=ang(det['axis'], true_ax),
                                barrel_mm=np.linalg.norm(np.array(board.to_board(det['barrel'])) - H),
                                tip_mm=np.linalg.norm(np.array(c['board_mm']) - H), conf=det.get('model_conf'),
                                src=det.get('axis_source', 'bisher'), tip=tip,
                                notes=' | '.join(c['notes']))
        fa = fullshape_axis(board, lab, st, cen, keep)
        rows.append(dict(case=name, hole=hole, want=want, tilt=tilt, result_hole_test=result, fs=fa, **{
            f'{k}_{v}': res[v].get(k) for v in ('alt', 'neu') for k in ('field', 'status', 'ax_err', 'barrel_mm',
                                                                        'tip_mm', 'conf', 'src', 'notes')}))
        draw(name, after, m, lab, st, keep, fa, res, C_img, a)
    write_cases(rows)


def draw(name, after, m, lab, st, keep, fa, res, C_img, a):
    h, w = after.shape[:2]
    P_ = lambda p: (int(round(p[0])), int(round(p[1])))
    pts = [C_img]
    for v in res.values():
        if 'barrel' in v:
            pts.append(v['barrel'])
    if fa.get('axis') is not None:
        pts += [fa['tip_end'], fa['flight_end']]
    P = np.array(pts)
    x0, y0 = np.maximum((P.min(0) - 120).astype(int), 0)
    x1, y1 = (P.max(0) + 120).astype(int)
    x1, y1 = min(x1, w), min(y1, h)

    def tile(img):
        c = img[y0:y1, x0:x1].copy()
        k = 560 / max(c.shape[:2])
        return cv2.resize(c, None, fx=k, fy=k, interpolation=cv2.INTER_AREA)
    # Kachel 1: Gesamtmaske + Teilflächen (je Farbe)
    col = np.zeros_like(after)
    rng = np.random.default_rng(3)
    for i in keep:
        col[lab == i] = rng.integers(70, 255, 3)
    t1 = tile(cv2.addWeighted(after, 0.35, col, 0.9, 0))
    # Kachel 2: Achsen
    over = after.copy()
    if 'axis' in res.get('alt', {}):
        b, u = res['alt']['barrel'], res['alt']['axis']
        cv2.line(over, P_(b - u * 60), P_(b + u * 900), (255, 255, 0), 2)          # alte Achse cyan
        cv2.circle(over, P_(b), 9, (255, 255, 0), 2)
    if fa.get('axis') is not None:
        colr = (0, 220, 0) if fa['ok'] else (0, 140, 255)
        cv2.line(over, P_(fa['tip_end'] - fa['axis'] * 40), P_(fa['flight_end'] + fa['axis'] * 40), colr, 2)  # neue Achse
        cv2.drawMarker(over, P_(fa['flight_end']), (255, 0, 255), cv2.MARKER_DIAMOND, 22, 3)   # Flight-Ende
    if 'axis' in res.get('neu', {}) and res['neu']['src'] == 'gesamtform':
        cv2.circle(over, P_(res['neu']['barrel']), 9, (0, 255, 0), 3)                          # neues Barrel-Ende
        cv2.drawMarker(over, P_(res['neu']['tip']), (0, 255, 255), cv2.MARKER_CROSS, 20, 2)
    cv2.circle(over, P_(C_img), 7, (0, 0, 255), 2)                                             # Eintrittspunkt
    t2 = tile(over)
    for img_, lab_ in ((t1, 'Maske: Teilflaechen je Farbe'), (t2, 'Achsen / Enden')):
        cv2.putText(img_, lab_, (6, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 255, 255), 2)
    hh = max(t1.shape[0], t2.shape[0])
    pad = lambda t: np.vstack([t, np.zeros((hh - t.shape[0], t.shape[1], 3), np.uint8)])
    row = np.hstack([pad(t1), pad(t2)])
    al, ne = res.get('alt', {}), res.get('neu', {})
    txt = [f'{name}  Teilflaechen {fa.get("n_parts", 0)}  Laenge/Breite {fa.get("elong", 0):.1f}  '
           f'neue Achse {"plausibel" if fa["ok"] else "verworfen: " + "; ".join(fa["reasons"])}',
           f'alt: {al.get("field")} {al.get("status")}  Achsfehler {al.get("ax_err", float("nan")):.0f} Grad  '
           f'Barrel {al.get("barrel_mm", float("nan")):.0f} mm  Spitze {al.get("tip_mm", float("nan")):.1f} mm',
           f'neu: {ne.get("field")} {ne.get("status")}  Achsfehler {ne.get("ax_err", float("nan")):.0f} Grad  '
           f'Barrel {ne.get("barrel_mm", float("nan")):.0f} mm  Spitze {ne.get("tip_mm", float("nan")):.1f} mm  ({ne.get("src")})',
           'cyan=alte Achse/Barrel-Ende, gruen=neue Achse (orange=verworfen), gruener Kreis=neues Barrel-Ende, '
           'magenta Raute=Flight-Ende, gelb+=Spitze neu, rot o=Eintrittspunkt']
    leg = np.zeros((26 * len(txt) + 10, row.shape[1], 3), np.uint8)
    for i, s in enumerate(txt):
        s = s.replace('ä', 'ae').replace('ö', 'oe').replace('ü', 'ue').replace('Ä', 'Ae').replace('ß', 'ss').replace('Ü', 'Ue')
        cv2.putText(leg, s, (6, 22 + 26 * i), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (255, 255, 255), 1)
    cv2.imwrite(os.path.join(OUT, name + '.jpg'), np.vstack([row, leg]), [cv2.IMWRITE_JPEG_QUALITY, 88])


def write_cases(rows):
    f = lambda x, p=1: '-' if x is None or (isinstance(x, float) and math.isnan(x)) else f'{x:.{p}f}'
    L = ['Vergleich Achsbestimmung alt (detect_reference.py unverändert) / neu (Gesamtform), Lochtest 18.12.2026',
         'Spitze = Abstand ausgegebene Position (nach Drahtkorrektur, ohne Spitzenkorrektur) zum Eintrittspunkt.', '',
         f'{"Fall":26s} {"soll":4s} | {"alt":20s} {"Achs°":>5s} {"Barrel":>6s} {"Spitze":>6s} {"Konf":>4s} | '
         f'{"neu":20s} {"Achs°":>5s} {"Barrel":>6s} {"Spitze":>6s} {"Konf":>4s} | Quelle / neue Achse']
    for r in rows:
        fa = r['fs']
        L.append(f'{r["case"]:26s} {r["want"]:4s} | {str(r["field_alt"]) + " " + str(r["status_alt"]):20s} '
                 f'{f(r["ax_err_alt"], 0):>5s} {f(r["barrel_mm_alt"], 0):>6s} {f(r["tip_mm_alt"]):>6s} {f(r["conf_alt"], 2):>4s} | '
                 f'{str(r["field_neu"]) + " " + str(r["status_neu"]):20s} {f(r["ax_err_neu"], 0):>5s} '
                 f'{f(r["barrel_mm_neu"], 0):>6s} {f(r["tip_mm_neu"]):>6s} {f(r["conf_neu"], 2):>4s} | {r["src_neu"]}; '
                 f'L/B {f(fa.get("elong"))}, {fa.get("n_parts")} Flächen'
                 + ('' if fa['ok'] else ' – verworfen: ' + '; '.join(fa['reasons'])))
    L.append('')
    for r in rows:
        if r['notes_neu']:
            L.append(f'{r["case"]}: Hinweise neu: {r["notes_neu"]}')
    text = '\n'.join(L) + '\n'
    open(os.path.join(OUT, 'cases.txt'), 'w', encoding='utf-8', newline='\r\n').write(text)
    keys = [k for k in rows[0] if k != 'fs']
    with open(os.path.join(OUT, 'cases.csv'), 'w', encoding='utf-8-sig', newline='') as fh:
        wr = csv.writer(fh, delimiter=';', lineterminator='\r\n')
        wr.writerow(keys + ['elong', 'n_parts', 'fs_ok', 'fs_reasons'])
        for r in rows:
            wr.writerow([r[k] for k in keys] + [r['fs'].get('elong'), r['fs'].get('n_parts'), r['fs']['ok'],
                                                 '; '.join(r['fs']['reasons'])])
    print(text)


def run_pipeline(a):
    import compare_pipeline as cp
    enable(force_estimated=a.force_estimated)
    # zusätzliche Spalten je Wurf: Quelle der Achse, Winkel alt/neu
    orig_save = cp.save
    last = {}
    orig_dac = dr.detect_and_classify

    def dac(*args, **kw):
        det, c = orig_dac(*args, **kw)
        last.clear()
        if det is not None:
            last.update(axis_source=det.get('axis_source'),
                        axis_old_deg=None if det.get('axis_old') is None else math.degrees(math.atan2(det['axis_old'][1], det['axis_old'][0])),
                        axis_new_deg=math.degrees(math.atan2(det['axis'][1], det['axis'][0])),
                        fs_elong=det.get('fs_elong'), fs_reasons='; '.join(det.get('fs_reasons') or []),
                        barrel_x=float(det['barrel'][0]), barrel_y=float(det['barrel'][1]))
        return det, c
    dr.detect_and_classify = dac

    def save(fh, row):
        row.update(last)
        last.clear()
        orig_save(fh, row)
    cp.save = save
    cp.run(argparse.Namespace(name=a.name, model=a.model, classic=False, sessions=a.sessions, tip_radius=0.0,
                              resume=a.resume, budget=a.budget))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[1])
    sp = ap.add_subparsers(dest='cmd', required=True)
    sp.add_parser('cases')
    p = sp.add_parser('pipeline')
    p.add_argument('--name', required=True)
    p.add_argument('--model', default=tfd.MODEL)
    p.add_argument('--sessions', nargs='*')
    p.add_argument('--force-estimated', action='store_true')
    p.add_argument('--resume', action='store_true')
    p.add_argument('--budget', type=float, default=0)
    a = ap.parse_args()
    if a.cmd == 'cases':
        run_cases(a)
    else:
        run_pipeline(a)


if __name__ == '__main__':
    main()
