"""
Python-Referenz der Dart-Erkennung (Phase 3). Grundlage für die Kotlin-Umsetzung.

Aufruf:
  python detect_reference.py <sitzungsordner> [--gt <groundtruth.csv>] [--calib calib_0006.jpg] [--out <ordner>]

Ablauf je Wurf (Bild vorher → Bild nachher):
  1. Differenzbild, auf die Scheibe begrenzt
  2. Dartachse aus der Kamerapose (Kalibrierung + Brennweite aus EXIF): Richtung, in die ein Dart im Bild
     von der Scheibe absteht; Spitze = Ende entgegen dieser Richtung (Barrel-Ende)
  3. Feinsuche entlang der Achse: schmale Linie im Differenzbild (Stahlspitze), quer nachgeführt;
     Schatten (breit, weich) werden nicht verfolgt; Höchstlänge begrenzt
  4. Drähte nahe der Spitze im Bild VOR dem Wurf messen und die Spitze dagegen prüfen
  5. Status: BESTÄTIGT, wenn die Spitze mindestens UNC mm von jeder Feldgrenze entfernt ist, sonst GESCHÄTZT
Scheibenkoordinaten in mm: Bull = Ursprung, x rechts, y oben, 20 oben.
"""
import argparse, csv, glob, json, math, os, sys
import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import calibrate_reference as cal

# --- Parameter (vorläufig, an Sitzung 20261214-140322 eingestellt) ---
DIFF_THRESHOLD = 25        # Graustufen, Erkennung des Dartkörpers
MIN_AREA = 400             # px, kleinste Teilfläche
AXIS_CORRIDOR = 60         # px, Breite des Korridors um die Achse
MAX_TIP_EXT = 45           # px, Höchstlänge der Feinsuche ab Barrel-Ende
RIDGE_MIN = 4.0            # Mindeststärke der Linie im Differenzbild
RIDGE_REL = 0.2            # relativ zur Stärke am Barrel-Ende
RIDGE_GAP = 6              # px, erlaubte Lücke (z. B. beim Kreuzen eines Drahts)
WIRE_CONTRAST = 15         # Graustufen, Draht hebt sich von beiden Seiten ab
UNC_MEASURED = 0.7         # mm, Unsicherheit wenn Draht im Bild gemessen
UNC_CALIB = 2.0            # mm, Unsicherheit wenn Draht nur aus der Kalibrierung


class Board:
    """Kalibrierung + Kamerapose + Scheibenprofil."""

    def __init__(self, calib_result, width, height, focal35):
        self.G = np.array(calib_result['boardFromImage']).reshape(3, 3)
        self.H = np.linalg.inv(self.G)
        p = calib_result['profile']
        tw, dw = p['triple_width'], p['double_width']
        self.rings = dict(db=cal.DOUBLE_BULL, ob=cal.OUTER_BULL,
                          ti=p['triple_center'] - tw / 2, to=p['triple_center'] + tw / 2,
                          di=p['double_center'] - dw / 2, do=p['double_center'] + dw / 2)
        f = focal35 * math.hypot(width, height) / 43.27
        K = np.array([[f, 0, width / 2], [0, f, height / 2], [0, 0, 1.0]])
        M = np.linalg.inv(K) @ (self.H / self.H[2, 2])
        lam = 1 / np.linalg.norm(M[:, 0])
        r1, r2, t = M[:, 0] * lam, M[:, 1] * lam, M[:, 2] * lam
        if t[2] < 0:
            r1, r2, t = -r1, -r2, -t
        self.R = np.c_[r1, r2, np.cross(r1, r2)]
        self.t, self.K = t, K
        self.camera = -self.R.T @ t
        self.up_sign = np.sign(self.camera[2])

    def to_board(self, p):
        return cal.h_apply(self.G, [p])[0]

    def to_image(self, b):
        return cal.h_apply(self.H, [b])[0]

    def project(self, P):
        x = self.K @ (self.R @ P + self.t)
        return x[:2] / x[2]

    def dart_direction(self, img_pt):
        """Bildrichtung, in die ein senkrecht steckender Dart von der Scheibe absteht."""
        b = self.to_board(img_pt)
        p0 = self.project(np.array([b[0], b[1], 0.0]))
        p1 = self.project(np.array([b[0], b[1], self.up_sign * 60.0]))
        v = p1 - p0
        return v / np.linalg.norm(v)

    def field(self, b):
        r = math.hypot(*b)
        a = math.atan2(b[1], b[0])
        n = cal.SECTORS[int(((math.pi / 2 + cal.SECTOR / 2 - a) % (2 * math.pi)) // cal.SECTOR)]
        g = self.rings
        if r < g['db']: return 'DB'
        if r < g['ob']: return 'SB'
        if g['ti'] <= r <= g['to']: return f'T{n}'
        if g['di'] <= r <= g['do']: return f'D{n}'
        if r > g['do']: return 'Miss'
        return f'S{n}'

    def board_mask(self, width, height):
        ys, xs = np.mgrid[0:height:4, 0:width:4]
        q = cal.h_apply(self.G, np.c_[xs.ravel(), ys.ravel()])
        m = (np.hypot(q[:, 0], q[:, 1]) < self.rings['do'] + 30).reshape(xs.shape).astype(np.uint8)
        return cv2.resize(m, (width, height), interpolation=cv2.INTER_NEAREST)

    def nearby_boundaries(self, b, maxd=3.0):
        r = math.hypot(*b)
        a = math.atan2(b[1], b[0])
        out = []
        for R in self.rings.values():
            if abs(r - R) < maxd:
                out.append(('ring', R, r - R))
        if r > self.rings['ob']:
            for i in range(20):
                wa = cal.wire_angle(i)
                if math.cos(a - wa) > 0:
                    d = r * math.sin(a - wa)
                    if abs(d) < maxd:
                        out.append(('radial', wa, d))
        return out


def load(path):
    return cv2.imread(path, cv2.IMREAD_IGNORE_ORIENTATION | cv2.IMREAD_COLOR)


def detect_dart(board, before, after, mask):
    """Neuer Dart zwischen zwei Bildern. Rückgabe dict oder None."""
    d = cv2.absdiff(cv2.GaussianBlur(before, (5, 5), 0), cv2.GaussianBlur(after, (5, 5), 0)).max(axis=2)
    m = ((d > DIFF_THRESHOLD) & (mask > 0)).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lab, st, cen = cv2.connectedComponentsWithStats(m)
    keep = [i for i in range(1, n) if st[i, 4] > MIN_AREA]
    if not keep:
        return None
    big = max(keep, key=lambda i: st[i, 4])
    anchor = cen[big]
    u = board.dart_direction(anchor)
    perp = np.array([-u[1], u[0]])
    yy, xx = np.nonzero(np.isin(lab, keep))
    P = np.c_[xx, yy].astype(float)
    P = P[np.abs((P - anchor) @ perp) < AXIS_CORRIDOR]
    tt = (P - anchor) @ u
    lo = np.percentile(tt, 0.3)
    low = P[tt < lo + 60]
    barrel = anchor + u * lo + perp * np.median((low - anchor) @ perp)

    dg = d.astype(np.float32)
    h, w = dg.shape

    def at(p, k):
        x, y = int(round(p[0] + perp[0] * k)), int(round(p[1] + perp[1] * k))
        return dg[min(max(y, 0), h - 1), min(max(x, 0), w - 1)]

    def ridge_at(p, k0):
        cen_ = np.mean([at(p, k) for k in (k0 - 1, k0, k0 + 1)])
        l_ = np.mean([at(p, k) for k in (k0 - 5, k0 - 4)])
        r_ = np.mean([at(p, k) for k in (k0 + 4, k0 + 5)])
        return min(abs(cen_ - l_), abs(cen_ - r_)) if (cen_ - l_) * (cen_ - r_) > 0 else 0.0

    def ridge(p, k_prev):
        best = (0.0, k_prev)
        for k in range(k_prev - 2, k_prev + 3):
            if abs(k) <= 4:
                v = ridge_at(p, k)
                if v > best[0]:
                    best = (v, k)
        return best

    ref = np.median([ridge(barrel + u * k, 0)[0] for k in range(2, 12)])
    last, k_cur, lateral = 0, 0, 0
    for s in range(1, MAX_TIP_EXT + 1):
        p = barrel - u * s
        vals = [at(p, k) for k in range(-4, 5)]
        ring = [at(p, k) for k in (-12, -10, 10, 12)]
        changed = max(vals) > 10 and max(vals) > 2.0 * max(np.median(ring), 3)
        rv, k_new = ridge(p, k_cur)
        if changed and rv > max(RIDGE_MIN, RIDGE_REL * ref):
            last, k_cur, lateral = s, k_new, k_new
        elif s - last > RIDGE_GAP:
            break
    tip = barrel + perp * lateral - u * last
    return dict(barrel=barrel, tip=tip, axis=u, extension=last, mask=m)


def wire_offset(board, gray_before, kind, val, tip_b, half_len=8.0, half_w=2.5, step=0.05):
    """Versatz (mm) des im Bild vor dem Wurf gemessenen Drahts gegenüber der Kalibrierung, oder None."""
    ws = np.arange(-half_w, half_w + 1e-9, step)
    k = int(round(0.8 / step))

    def sample(pts_mm):
        p = cal.h_apply(board.H, pts_mm).astype(np.float32)
        return cv2.remap(gray_before, p[:, 0].reshape(-1, 1), p[:, 1].reshape(-1, 1), cv2.INTER_LINEAR).ravel()

    def peak(v):
        v = cv2.GaussianBlur(v.reshape(1, -1), (1, 5), 0).ravel()
        hh = np.full_like(v, -1e9)
        for i in range(k, len(v) - k):
            if abs(ws[i]) <= 1.5:
                hh[i] = v[i] - max(v[i - k], v[i + k])
        i = int(np.argmax(hh))
        if hh[i] < WIRE_CONTRAST or hh[i - 1] < -1e8 or hh[i + 1] < -1e8:
            return None
        den = hh[i - 1] - 2 * hh[i] + hh[i + 1]
        return ws[i] + (0.5 * (hh[i - 1] - hh[i + 1]) / den if den != 0 else 0) * step

    offs = []
    if kind == 'radial':
        d = np.array([math.cos(val), math.sin(val)])
        n = np.array([-d[1], d[0]])
        r0 = float(tip_b @ d)
        for t in np.arange(r0 - half_len, r0 + half_len, 1.0):
            if t >= 17:
                offs.append(peak(sample(d * t + np.outer(ws, n))))
    else:
        a0 = math.atan2(tip_b[1], tip_b[0])
        for t in np.arange(-half_len, half_len, 1.0):
            a = a0 + t / val
            offs.append(peak(sample(np.outer(val + ws, [math.cos(a), math.sin(a)]))))
    offs = [o for o in offs if o is not None]
    return (float(np.median(offs)), len(offs)) if len(offs) >= 4 else (None, len(offs))


def classify(board, tip, axis, gray_before):
    """Feld, Abstand zur nächsten (gemessenen) Grenze, Status, Auswahl und Notizen."""
    b = board.to_board(tip)
    corrected = b.copy()
    min_d = 99.0
    notes = []
    spread = UNC_MEASURED
    for kind, val, dist in board.nearby_boundaries(b):
        off, n = wire_offset(board, gray_before, kind, val, b)
        if off is None:
            notes.append(f'{kind} nicht messbar')
            spread = UNC_CALIB
            min_d = min(min_d, abs(dist) * UNC_MEASURED / UNC_CALIB)
            continue
        nrm = np.array([-math.sin(val), math.cos(val)]) if kind == 'radial' else b / np.linalg.norm(b)
        corrected = corrected - nrm * off
        min_d = min(min_d, abs(dist - off))
        notes.append(f'{kind} {off:+.2f} mm -> {dist - off:+.2f} mm')
    field = board.field(corrected)
    status = 'BESTÄTIGT' if min_d >= UNC_MEASURED else 'GESCHÄTZT'
    choices = sorted({board.field(corrected + np.array([dx, dy]))
                      for dx in (-spread, 0, spread) for dy in (-spread, 0, spread)})
    return dict(field=field, board_mm=[float(x) for x in corrected], boundary_mm=float(min_d),
                status=status, choices=choices if status == 'GESCHÄTZT' else [field], notes=notes)


def read_ground_truth(path):
    rows = []
    with open(path, encoding='utf-8') as f:
        for r in csv.reader((l for l in f if l.strip() and not l.startswith('#')), delimiter=';'):
            rows.append(dict(image=r[0], reference=r[1], dart=r[2], field=r[3], note=r[4] if len(r) > 4 else ''))
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('session')
    ap.add_argument('--gt', help='Ground-Truth-CSV (image;reference;dart;field;note)')
    ap.add_argument('--calib', help='Kalibrierbild (Standard: letztes calib_*.jpg der Sitzung)')
    ap.add_argument('--out', default='detect_out')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)

    calib_path = os.path.join(a.session, a.calib) if a.calib else sorted(glob.glob(os.path.join(a.session, 'calib_*.jpg')))[-1]
    _, _, _, _, _, cres = cal.calibrate(calib_path)
    exif = Image.open(calib_path).getexif().get_ifd(0x8769)
    focal35 = float(exif.get(41989) or 23)
    before0 = load(calib_path)
    h, w = before0.shape[:2]
    board = Board(cres, w, h, focal35)
    mask = board.board_mask(w, h)
    print(f'Kalibrierung {os.path.basename(calib_path)}: Ringe {cres["rings"]["rms"]:.2f} mm, Drähte {cres["wires"]["rms"]:.2f} mm, '
          f'Kamera {np.round(board.camera)} mm (Abstand {np.linalg.norm(board.camera):.0f} mm)')

    if a.gt:
        throws = [r for r in read_ground_truth(a.gt) if r['reference']]
    else:
        imgs = sorted(glob.glob(os.path.join(a.session, 'img_*.jpg')))
        throws = [dict(image=os.path.basename(imgs[i]), reference=os.path.basename(imgs[i - 1]), dart='', field='', note='')
                  for i in range(1, len(imgs))]

    results = []
    stats = dict(total=0, correct=0, confirmed=0, confirmed_wrong=0, estimated=0, in_choices=0, skipped=0)
    for t in throws:
        if t['field'] in ('occluded', 'unknown'):
            stats['skipped'] += 1
            print(f"{t['image']}: übersprungen ({t['field']})")
            continue
        before = load(os.path.join(a.session, t['reference']))
        after = load(os.path.join(a.session, t['image']))
        det = detect_dart(board, before, after, mask)
        if det is None:
            res = dict(image=t['image'], detected=False, expected=t['field'])
            print(f"{t['image']}: kein Dart gefunden (soll {t['field']})")
            results.append(res)
            stats['total'] += 1
            continue
        gray = cv2.cvtColor(before, cv2.COLOR_BGR2GRAY).astype(np.float32)
        c = classify(board, det['tip'], det['axis'], gray)
        res = dict(image=t['image'], detected=True, expected=t['field'], tip_px=[float(x) for x in det['tip']],
                   extension_px=int(det['extension']), **c)
        results.append(res)
        verdict = ''
        if t['field']:
            stats['total'] += 1
            ok = c['field'] == t['field']
            stats['correct'] += ok
            if c['status'] == 'BESTÄTIGT':
                stats['confirmed'] += 1
                stats['confirmed_wrong'] += not ok
            else:
                stats['estimated'] += 1
                stats['in_choices'] += t['field'] in c['choices']
            verdict = f"soll {t['field']:4s} {'OK    ' if ok else 'FALSCH'}"
        print(f"{t['image']}: {c['field']:4s} {verdict} | {c['status']:9s} Grenze {c['boundary_mm']:5.2f} mm"
              + (f" | Auswahl {'/'.join(c['choices'])}" if c['status'] == 'GESCHÄTZT' else '')
              + (f" | {'; '.join(c['notes'])}" if c['notes'] else ''))

        # Ausschnitt mit Barrel-Ende (magenta), Spitze (gelb) und Achse
        vis = after.copy()
        x, y = det['tip'].astype(int)
        cv2.circle(vis, (x, y), 4, (0, 255, 255), 2)
        bx, by = det['barrel'].astype(int)
        cv2.circle(vis, (bx, by), 4, (255, 0, 255), 2)
        cv2.line(vis, (x, y), tuple((det['tip'] + det['axis'] * 150).astype(int)), (255, 255, 0), 1)
        crop = vis[max(0, y - 150):y + 150, max(0, x - 150):x + 150]
        cv2.putText(crop, f"{t['image'][4:8]} {c['field']} {c['status'][:4]}", (5, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 255), 2)
        cv2.imwrite(os.path.join(a.out, t['image'].replace('.jpg', '_tip.jpg')), crop)

    if a.gt and stats['total']:
        print(f"\nRichtig {stats['correct']}/{stats['total']} | BESTÄTIGT {stats['confirmed']} (davon falsch {stats['confirmed_wrong']}) | "
              f"GESCHÄTZT {stats['estimated']} (richtiges Feld in Auswahl {stats['in_choices']}) | übersprungen {stats['skipped']}")
    json.dump(dict(stats=stats, results=results), open(os.path.join(a.out, 'detections.json'), 'w'), indent=2, ensure_ascii=False)


if __name__ == '__main__':
    main()
